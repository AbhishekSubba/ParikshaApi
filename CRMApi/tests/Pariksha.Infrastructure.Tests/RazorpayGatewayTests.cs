using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Payments;

namespace Pariksha.Infrastructure.Tests;

/// <summary>A stand-in for Razorpay: it records each call and answers with what the test gives it.</summary>
internal sealed class StubRazorpay : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubRazorpay(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

    public static StubRazorpay Answering(HttpStatusCode status, string body) =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Calls.Add((request, body));
        return _respond(request);
    }
}

public sealed class RazorpayGatewayTests
{
    private static readonly RazorpayCredentials Keys = new("rzp_test_AbCdEfGh123456", "super-secret-value");

    private static RazorpayGateway Gateway(StubRazorpay handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.razorpay.com/v1/") }, NullLogger<RazorpayGateway>.Instance);

    private static IReadOnlyDictionary<string, string> Notes => new Dictionary<string, string> { ["kind"] = "series" };

    // ---- Orders ----

    [Fact]
    public async Task An_order_is_posted_with_the_amount_in_paise_and_the_keys_as_basic_authentication()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"id":"order_Nx1","currency":"INR","amount":135000}""");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 135000, "receipt-1", Notes, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("order_Nx1", result.Value.Id);
        Assert.Equal(135000L, result.Value.AmountPaise);
        Assert.Equal("INR", result.Value.Currency);

        var (request, body) = Assert.Single(stub.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.razorpay.com/v1/orders", request.RequestUri!.ToString());
        Assert.Equal("Basic", request.Headers.Authorization!.Scheme);
        Assert.Equal("rzp_test_AbCdEfGh123456:super-secret-value", Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization.Parameter!)));

        using var json = JsonDocument.Parse(body);
        Assert.Equal(135000, json.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal("INR", json.RootElement.GetProperty("currency").GetString());
        Assert.Equal("receipt-1", json.RootElement.GetProperty("receipt").GetString());
        Assert.Equal("series", json.RootElement.GetProperty("notes").GetProperty("kind").GetString());
    }

    [Fact]
    public async Task The_secret_is_never_part_of_the_address()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"id":"order_Nx1"}""");

        await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.DoesNotContain("super-secret-value", stub.Calls[0].Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Keys_razorpay_does_not_accept_are_reported_as_invalid_keys()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.Unauthorized, """{"error":{"code":"BAD_REQUEST_ERROR","description":"Authentication failed"}}""");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Equal("RAZORPAY_KEYS_INVALID", result.Error.Code);
    }

    [Fact]
    public async Task A_request_razorpay_refuses_shows_razorpays_own_words()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.BadRequest, """{"error":{"code":"BAD_REQUEST_ERROR","description":"The amount must be at least INR 1.00"}}""");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 50, "r", Notes, CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
        Assert.Equal("The amount must be at least INR 1.00", result.Error.Message);
    }

    [Fact]
    public async Task A_refusal_without_a_description_gets_a_plain_message()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.BadRequest, "nope");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 50, "r", Notes, CancellationToken.None);

        Assert.Equal("Razorpay did not accept this request.", result.Error.Message);
    }

    [Fact]
    public async Task A_long_description_is_cut_short()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.BadRequest, "{\"error\":{\"description\":\"" + new string('x', 1000) + "\"}}");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 50, "r", Notes, CancellationToken.None);

        Assert.Equal(300, result.Error.Message.Length);
    }

    [Fact]
    public async Task A_server_error_at_razorpay_is_called_what_it_is_and_hides_the_details()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.BadGateway, """{"error":{"description":"upstream detail that is not for the student"}}""");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Contains("not available", result.Error.Message);
        Assert.DoesNotContain("upstream", result.Error.Message);
    }

    [Fact]
    public async Task A_network_failure_asks_to_try_again()
    {
        var stub = new StubRazorpay(_ => throw new HttpRequestException("connection refused"));

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
        Assert.Contains("could not reach", result.Error.Message);
    }

    [Fact]
    public async Task A_timeout_asks_to_try_again()
    {
        var stub = new StubRazorpay(_ => throw new TaskCanceledException("timed out"));

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Contains("took too long", result.Error.Message);
    }

    [Fact]
    public async Task When_the_caller_cancels_the_cancellation_is_not_turned_into_a_message()
    {
        using var source = new CancellationTokenSource();
        var stub = new StubRazorpay(_ =>
        {
            source.Cancel();
            throw new TaskCanceledException("cancelled");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, source.Token));
    }

    [Fact]
    public async Task An_answer_that_is_not_json_is_not_trusted()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, "<html>maintenance</html>");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
    }

    [Fact]
    public async Task An_order_without_an_id_is_not_trusted()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"currency":"INR"}""");

        var result = await Gateway(stub).CreateOrderAsync(Keys, 100, "r", Notes, CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
    }

    // ---- Refunds ----

    [Fact]
    public async Task A_refund_is_posted_to_the_payment_with_the_amount_and_the_reason()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"id":"rfnd_1","status":"processed"}""");

        var result = await Gateway(stub).RefundAsync(Keys, "pay_Nx1", 118000, "Student left the city", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("rfnd_1", result.Value.Id);

        var (request, body) = Assert.Single(stub.Calls);
        Assert.Equal("https://api.razorpay.com/v1/payments/pay_Nx1/refund", request.RequestUri!.ToString());
        using var json = JsonDocument.Parse(body);
        Assert.Equal(118000, json.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal("Student left the city", json.RootElement.GetProperty("notes").GetProperty("reason").GetString());
    }

    [Fact]
    public async Task A_payment_id_cannot_change_the_address_it_is_sent_to()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"id":"rfnd_1"}""");

        await Gateway(stub).RefundAsync(Keys, "pay_x/../../orders", 100, "reason", CancellationToken.None);

        Assert.DoesNotContain("/../", stub.Calls[0].Request.RequestUri!.AbsolutePath);
        Assert.StartsWith("/v1/payments/", stub.Calls[0].Request.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task A_refund_reason_is_cut_to_what_razorpay_allows()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"id":"rfnd_1"}""");

        await Gateway(stub).RefundAsync(Keys, "pay_Nx1", 100, new string('x', 600), CancellationToken.None);

        using var json = JsonDocument.Parse(stub.Calls[0].Body);
        Assert.Equal(250, json.RootElement.GetProperty("notes").GetProperty("reason").GetString()!.Length);
    }

    [Fact]
    public async Task A_refund_razorpay_has_done_already_shows_razorpays_words()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.BadRequest, """{"error":{"description":"The payment has been fully refunded already"}}""");

        var result = await Gateway(stub).RefundAsync(Keys, "pay_Nx1", 100, "reason", CancellationToken.None);

        Assert.Equal("The payment has been fully refunded already", result.Error.Message);
    }

    [Fact]
    public async Task A_refund_without_an_id_asks_the_admin_to_check_the_dashboard()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, "{}");

        var result = await Gateway(stub).RefundAsync(Keys, "pay_Nx1", 100, "reason", CancellationToken.None);

        Assert.Contains("dashboard", result.Error.Message);
    }

    // ---- Checking keys ----

    [Fact]
    public async Task Good_keys_pass_the_check_with_a_cheap_read()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.OK, """{"entity":"collection","count":0,"items":[]}""");

        var result = await Gateway(stub).CheckCredentialsAsync(Keys, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var (request, _) = Assert.Single(stub.Calls);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.razorpay.com/v1/orders?count=1", request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Wrong_keys_fail_the_check_with_the_invalid_keys_error()
    {
        var stub = StubRazorpay.Answering(HttpStatusCode.Unauthorized, """{"error":{"description":"Authentication failed"}}""");

        var result = await Gateway(stub).CheckCredentialsAsync(Keys, CancellationToken.None);

        Assert.Equal("RAZORPAY_KEYS_INVALID", result.Error.Code);
        Assert.Contains("keySecret", result.Error.Details!.Keys);
    }
}
