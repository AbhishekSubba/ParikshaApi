using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;

namespace Pariksha.Infrastructure.Payments;

/// <summary>
/// Razorpay's REST API, called with the institute's own keys. The keys are sent as basic authentication on each call and are never
/// logged. Nothing here keeps state: one client serves every institute.
/// </summary>
public sealed class RazorpayGateway : IRazorpayGateway
{
    private readonly HttpClient _http;
    private readonly ILogger<RazorpayGateway> _logger;

    public RazorpayGateway(HttpClient http, ILogger<RazorpayGateway> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Result<RazorpayOrder>> CreateOrderAsync(
        RazorpayCredentials credentials,
        long amountPaise,
        string receipt,
        IReadOnlyDictionary<string, string> notes,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(
            credentials,
            HttpMethod.Post,
            "orders",
            new { amount = amountPaise, currency = "INR", receipt, notes },
            cancellationToken);

        if (response.IsFailure)
        {
            return response.Error;
        }

        using var document = response.Value;
        var root = document.RootElement;
        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        if (string.IsNullOrEmpty(id))
        {
            _logger.LogError("Razorpay accepted an order but sent no order id.");
            return Errors.GatewayFailed("Razorpay did not answer as expected. Please try again.");
        }

        var currency = root.TryGetProperty("currency", out var currencyElement) ? currencyElement.GetString() ?? "INR" : "INR";
        return new RazorpayOrder(id, amountPaise, currency);
    }

    public async Task<Result<RazorpayRefund>> RefundAsync(
        RazorpayCredentials credentials,
        string razorpayPaymentId,
        long amountPaise,
        string reason,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(
            credentials,
            HttpMethod.Post,
            $"payments/{Uri.EscapeDataString(razorpayPaymentId)}/refund",
            new { amount = amountPaise, speed = "normal", notes = new { reason = Truncate(reason, 250) } },
            cancellationToken);

        if (response.IsFailure)
        {
            return response.Error;
        }

        using var document = response.Value;
        var id = document.RootElement.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        if (string.IsNullOrEmpty(id))
        {
            _logger.LogError("Razorpay accepted a refund but sent no refund id.");
            return Errors.GatewayFailed("Razorpay did not answer as expected. Check the refund in Razorpay's dashboard before trying again.");
        }

        return new RazorpayRefund(id);
    }

    public async Task<Result> CheckCredentialsAsync(RazorpayCredentials credentials, CancellationToken cancellationToken)
    {
        // The cheapest call that needs a valid key: the newest order, which may be none.
        var response = await SendAsync(credentials, HttpMethod.Get, "orders?count=1", null, cancellationToken);
        if (response.IsFailure)
        {
            return response.Error;
        }

        response.Value.Dispose();
        return Result.Success();
    }

    private async Task<Result<JsonDocument>> SendAsync(
        RazorpayCredentials credentials,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credentials.KeyId}:{credentials.KeySecret}")));

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return JsonDocument.Parse(text);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return Errors.RazorpayKeysInvalid;
            }

            var description = DescribeError(text);
            _logger.LogWarning("Razorpay answered {Status} for {Method} {Path}: {Description}", (int)response.StatusCode, method, path.Split('?')[0], description);

            // A 4xx is about this request (for example a payment that was refunded already): say what Razorpay said.
            // A 5xx is Razorpay's trouble: say so, and the person can try again.
            return (int)response.StatusCode >= 500
                ? Errors.GatewayFailed("Razorpay is not available right now. Please try again in a few minutes.")
                : Errors.GatewayFailed(string.IsNullOrWhiteSpace(description) ? "Razorpay did not accept this request." : description);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Razorpay could not be reached for {Method} {Path}.", method, path.Split('?')[0]);
            return Errors.GatewayFailed("We could not reach Razorpay. Please try again in a few minutes.");
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Razorpay did not answer in time for {Method} {Path}.", method, path.Split('?')[0]);
            return Errors.GatewayFailed("Razorpay took too long to answer. Please try again.");
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Razorpay sent an answer that is not JSON for {Method} {Path}.", method, path.Split('?')[0]);
            return Errors.GatewayFailed("Razorpay did not answer as expected. Please try again.");
        }
    }

    /// <summary>Razorpay's errors look like { "error": { "code": "BAD_REQUEST_ERROR", "description": "..." } }.</summary>
    private static string DescribeError(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("description", out var description)
                && description.ValueKind == JsonValueKind.String)
            {
                return Truncate(description.GetString() ?? string.Empty, 300);
            }
        }
        catch (JsonException)
        {
            // Not JSON: nothing useful to show.
        }

        return string.Empty;
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}
