using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _payments;
    private readonly IFeeRepository _fees;
    private readonly ISeriesRepository _seriesRepository;
    private readonly ISeriesService _seriesService;
    private readonly IExamPlanService _examPlans;
    private readonly ITenantRepository _tenants;
    private readonly IAccountRepository _accounts;
    private readonly IRazorpayGateway _gateway;
    private readonly ISecretProtector _secrets;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<CheckoutRequest> _checkoutValidator;
    private readonly IValidator<VerifyPaymentRequest> _verifyValidator;

    public PaymentService(
        IPaymentRepository payments,
        IFeeRepository fees,
        ISeriesRepository seriesRepository,
        ISeriesService seriesService,
        IExamPlanService examPlans,
        ITenantRepository tenants,
        IAccountRepository accounts,
        IRazorpayGateway gateway,
        ISecretProtector secrets,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<CheckoutRequest> checkoutValidator,
        IValidator<VerifyPaymentRequest> verifyValidator)
    {
        _payments = payments;
        _fees = fees;
        _seriesRepository = seriesRepository;
        _seriesService = seriesService;
        _examPlans = examPlans;
        _tenants = tenants;
        _accounts = accounts;
        _gateway = gateway;
        _secrets = secrets;
        _currentUser = currentUser;
        _clock = clock;
        _checkoutValidator = checkoutValidator;
        _verifyValidator = verifyValidator;
    }

    // ------------------------------------------------------------------ Checkout

    public async Task<Result<CheckoutDto>> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CheckoutRequest()) with
        {
            Kind = (request?.Kind ?? string.Empty).Trim(),
            SeriesSlug = request?.SeriesSlug?.Trim().ToLowerInvariant(),
            CouponCode = request?.CouponCode?.Trim(),
        };

        if (await _checkoutValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var settings = await _payments.GetSettingsAsync(tenantId, cancellationToken);
        if (settings is null || !settings.Enabled)
        {
            return Errors.PaymentsNotEnabled;
        }

        var credentials = new RazorpayCredentials(settings.RazorpayKeyId, _secrets.Unprotect(settings.RazorpayKeySecretEnc, settings.KeyVersion));

        var what = request.Kind switch
        {
            PaymentKinds.Series => await PriceSeriesAsync(tenantId, request, cancellationToken),
            PaymentKinds.Plan => await PricePlanAsync(tenantId, request, cancellationToken),
            _ => await PriceFeeAsync(tenantId, studentId, request, cancellationToken),
        };
        if (what.IsFailure)
        {
            return what.Error;
        }

        var item = what.Value;
        if (item.Amount < 1m)
        {
            return Errors.ValidationField(
                request.Kind == PaymentKinds.Fee ? "amount" : "couponCode",
                "Razorpay needs at least ₹1 to take. Ask the institute to add this for you.");
        }

        var paymentId = Guid.CreateVersion7();
        var paise = decimal.ToInt64(decimal.Round(item.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        var notes = new Dictionary<string, string>
        {
            ["payment_id"] = paymentId.ToString(),
            ["kind"] = request.Kind,
            ["student_id"] = studentId.ToString(),
        };

        var order = await _gateway.CreateOrderAsync(credentials, paise, paymentId.ToString("N"), notes, cancellationToken);
        if (order.IsFailure)
        {
            return order.Error;
        }

        var created = await _payments.CreateAsync(
            tenantId,
            new NewOnlinePayment(paymentId, studentId, request.Kind, item.SeriesId, item.CouponId, item.ListPrice, item.Discount, item.Amount, order.Value.Id, item.ExamPlanId),
            cancellationToken);

        switch (created)
        {
            case "ok":
                break;
            case "series_not_found":
                return Errors.SeriesNotFound;
            case "exam_plan_not_found":
                return Errors.ExamPlanNotFound;
            case "plan_not_found":
                return Errors.FeePlanNotFound;
            case "exceeds_balance":
                return Errors.ValidationField("amount", "This is more than what is still due.");
            default:
                throw new InvalidOperationException($"fn_payments_create answered '{created}'.");
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken);
        var account = await _accounts.GetAsync(studentId, cancellationToken);

        return new CheckoutDto
        {
            PaymentId = paymentId,
            OrderId = order.Value.Id,
            KeyId = settings.RazorpayKeyId,
            Amount = item.Amount,
            AmountPaise = paise,
            Currency = order.Value.Currency,
            Name = tenant?.Name ?? string.Empty,
            Description = item.Description,
            Prefill = new CheckoutPrefillDto { Name = account?.FullName ?? string.Empty, Email = account?.Email ?? string.Empty },
        };
    }

    public async Task<Result<PaymentResultDto>> VerifyAsync(VerifyPaymentRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new VerifyPaymentRequest()) with
        {
            RazorpayOrderId = (request?.RazorpayOrderId ?? string.Empty).Trim(),
            RazorpayPaymentId = (request?.RazorpayPaymentId ?? string.Empty).Trim(),
            RazorpaySignature = (request?.RazorpaySignature ?? string.Empty).Trim(),
        };

        if (await _verifyValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var payment = await _payments.FindAsync(tenantId, request.PaymentId, null, null, cancellationToken);
        if (payment is null || payment.StudentId != studentId)
        {
            return Errors.PaymentNotFound;
        }

        if (payment.RazorpayOrderId != request.RazorpayOrderId)
        {
            return Errors.PaymentSignatureInvalid;
        }

        var settings = await _payments.GetSettingsAsync(tenantId, cancellationToken);
        if (settings is null)
        {
            return Errors.PaymentsNotEnabled;
        }

        var secret = _secrets.Unprotect(settings.RazorpayKeySecretEnc, settings.KeyVersion);
        if (!RazorpaySignatures.VerifyCheckout(request.RazorpayOrderId, request.RazorpayPaymentId, request.RazorpaySignature, secret))
        {
            return Errors.PaymentSignatureInvalid;
        }

        var paid = await _payments.MarkPaidAsync(tenantId, payment.Id, request.RazorpayPaymentId, null, _clock.UtcNow, cancellationToken);
        return paid.Code switch
        {
            "ok" => new PaymentResultDto { PaymentId = payment.Id, Status = "paid", ReceiptId = paid.ReceiptId, ReceiptNumber = paid.ReceiptNumber },
            "refunded" => Errors.PaymentNotPending,
            "not_found" => Errors.PaymentNotFound,
            _ => throw new InvalidOperationException($"fn_payments_mark_paid answered '{paid.Code}'."),
        };
    }

    public async Task<Result> ReportFailureAsync(PaymentFailedRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        if (request is null || request.PaymentId == Guid.Empty)
        {
            return Errors.ValidationField("paymentId", "The payment is missing.");
        }

        var payment = await _payments.FindAsync(tenantId, request.PaymentId, null, null, cancellationToken);
        if (payment is null || payment.StudentId != studentId)
        {
            return Errors.PaymentNotFound;
        }

        await _payments.MarkFailedAsync(tenantId, payment.Id, request.Reason?.Trim(), cancellationToken);
        return Result.Success();
    }

    // ------------------------------------------------------------------ The student's own money

    public async Task<Result<IReadOnlyList<PaymentDto>>> ListMineAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        var history = await _payments.ListMineAsync(tenantId, studentId, cancellationToken);
        IReadOnlyList<PaymentDto> items = history.Select(item => item.ToDto()).ToList();
        return Result<IReadOnlyList<PaymentDto>>.Success(items);
    }

    public async Task<Result<ReceiptDto>> GetMyReceiptAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } studentId)
        {
            return Errors.TenantRequired;
        }

        var receipt = await _fees.GetReceiptAsync(tenantId, id, studentId, cancellationToken);
        return receipt is null ? Errors.ReceiptNotFound : receipt.ToDto();
    }

    // ------------------------------------------------------------------ Webhook

    public async Task<Result> HandleWebhookAsync(string tenantSlug, string body, string? signature, string? eventId, CancellationToken cancellationToken)
    {
        var tenant = await _tenants.GetBySlugAsync((tenantSlug ?? string.Empty).Trim().ToLowerInvariant(), cancellationToken);
        if (tenant is null)
        {
            return Errors.InstituteNotFound;
        }

        var settings = await _payments.GetSettingsAsync(tenant.Id, cancellationToken);
        if (settings is null || settings.RazorpayWebhookSecretEnc.Length == 0)
        {
            return Errors.WebhookSignatureInvalid;
        }

        var webhookSecret = _secrets.Unprotect(settings.RazorpayWebhookSecretEnc, settings.KeyVersion);
        if (!RazorpaySignatures.VerifyWebhook(body ?? string.Empty, signature, webhookSecret))
        {
            return Errors.WebhookSignatureInvalid;
        }

        RazorpayEvent parsed;
        try
        {
            parsed = RazorpayEvent.Parse(body!);
        }
        catch (JsonException)
        {
            // The signature is right, so this is Razorpay's own message in a shape we do not know. Retrying will not change it.
            return Result.Success();
        }

        var id = string.IsNullOrWhiteSpace(eventId) ? Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body!))) : eventId.Trim();
        if (!await _payments.ClaimEventAsync(tenant.Id, id, parsed.Name, cancellationToken))
        {
            return Result.Success();
        }

        try
        {
            var outcome = await ApplyAsync(tenant.Id, parsed, cancellationToken);
            await _payments.FinishEventAsync(tenant.Id, id, outcome, cancellationToken);
            return Result.Success();
        }
        catch
        {
            // Let Razorpay's next retry of this event be handled. CancellationToken.None: the request may be the one that was cancelled.
            await _payments.ReleaseEventAsync(tenant.Id, id, CancellationToken.None);
            throw;
        }
    }

    private async Task<string> ApplyAsync(Guid tenantId, RazorpayEvent parsed, CancellationToken cancellationToken)
    {
        switch (parsed.Name)
        {
            case "payment.captured":
            case "order.paid":
            {
                var payment = await FindByOrderAsync(tenantId, parsed, cancellationToken);
                if (payment is null)
                {
                    return "ignored";
                }

                var paidAt = parsed.PaymentCreatedAt ?? _clock.UtcNow;
                var paid = await _payments.MarkPaidAsync(tenantId, payment.Id, parsed.PaymentId, parsed.Method, paidAt, cancellationToken);
                return paid.Code == "ok" ? (paid.NewlyPaid ? "paid" : "already-paid") : "ignored";
            }

            case "payment.failed":
            {
                var payment = await FindByOrderAsync(tenantId, parsed, cancellationToken);
                if (payment is null)
                {
                    return "ignored";
                }

                var changed = await _payments.MarkFailedAsync(tenantId, payment.Id, parsed.FailureReason, cancellationToken);
                return changed ? "failed" : "ignored";
            }

            default:
                return "ignored";
        }
    }

    private Task<PaymentLookupRecord?> FindByOrderAsync(Guid tenantId, RazorpayEvent parsed, CancellationToken cancellationToken) =>
        parsed.OrderId is null
            ? Task.FromResult<PaymentLookupRecord?>(null)
            : _payments.FindAsync(tenantId, null, parsed.OrderId, null, cancellationToken);

    // ------------------------------------------------------------------ Pricing

    private sealed record Priced(Guid? SeriesId, Guid? CouponId, decimal ListPrice, decimal Discount, decimal Amount, string Description, Guid? ExamPlanId = null);

    private async Task<Result<Priced>> PriceSeriesAsync(Guid tenantId, CheckoutRequest request, CancellationToken cancellationToken)
    {
        // The quote applies the same coupon rules as the price on the series page, so the two can never disagree.
        var quote = await _seriesService.QuoteAsync(request.SeriesSlug!, request.CouponCode, cancellationToken);
        if (quote.IsFailure)
        {
            return quote.Error;
        }

        var series = await _seriesRepository.GetPublishedBySlugAsync(tenantId, request.SeriesSlug!, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        if (series.Kind == SeriesKinds.PreviousYear)
        {
            return Errors.ValidationField("seriesSlug", "These papers are free. There is nothing to pay.");
        }

        Guid? couponId = null;
        var code = Pricing.NormalizeCode(request.CouponCode);
        if (code.Length > 0)
        {
            couponId = (await _seriesRepository.FindCouponAsync(tenantId, code, cancellationToken))?.Id;
        }

        var value = quote.Value;
        return new Priced(series.Id, couponId, value.Price, value.Discount, value.Payable, series.Name);
    }

    private async Task<Result<Priced>> PricePlanAsync(Guid tenantId, CheckoutRequest request, CancellationToken cancellationToken)
    {
        var quote = await _examPlans.QuoteAsync(request.PlanId!.Value, request.CouponCode, cancellationToken);
        if (quote.IsFailure)
        {
            return quote.Error;
        }

        var value = quote.Value;
        var couponId = value.CouponCode is null ? null : (await _seriesRepository.FindCouponAsync(tenantId, value.CouponCode, cancellationToken))?.Id;
        return new Priced(null, couponId, value.Price, value.Discount, value.Payable, value.Name, value.PlanId);
    }

    private async Task<Result<Priced>> PriceFeeAsync(Guid tenantId, Guid studentId, CheckoutRequest request, CancellationToken cancellationToken)
    {
        var rows = await _fees.ListAsync(
            tenantId,
            new FeeFilter(studentId, null, null, null, IndiaTime.Today(_clock.UtcNow), 0, 1),
            cancellationToken);

        if (rows.Count == 0)
        {
            return Errors.FeePlanNotFound;
        }

        var row = rows[0];
        if (row.Balance <= 0m)
        {
            return Errors.ValidationField("amount", "Nothing is due on your fee plan.");
        }

        var amount = request.Amount ?? row.NextAmount ?? row.Balance;
        if (amount > row.Balance)
        {
            return Errors.PaymentExceedsBalance(row.Balance);
        }

        var description = request.Amount is null && row.NextNo is { } no ? $"Course fee, instalment {no.ToString(CultureInfo.InvariantCulture)}" : "Course fee";
        return new Priced(null, null, amount, 0m, amount, description);
    }

    // ------------------------------------------------------------------ Razorpay's event, read

    /// <summary>The few fields of Razorpay's webhook that we use.</summary>
    private sealed record RazorpayEvent(string Name, string? OrderId, string? PaymentId, string? Method, DateTimeOffset? PaymentCreatedAt, string? FailureReason)
    {
        public static RazorpayEvent Parse(string body)
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var name = Text(root, "event") ?? string.Empty;

            JsonElement payload = default;
            var hasPayload = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("payload", out payload);

            var payment = hasPayload ? Entity(payload, "payment") : null;
            var order = hasPayload ? Entity(payload, "order") : null;

            var orderId = payment is { } p ? Text(p, "order_id") : null;
            orderId ??= order is { } o ? Text(o, "id") : null;

            DateTimeOffset? createdAt = null;
            if (payment is { } created
                && created.TryGetProperty("created_at", out var seconds)
                && seconds.ValueKind == JsonValueKind.Number
                && seconds.TryGetInt64(out var epoch))
            {
                createdAt = DateTimeOffset.FromUnixTimeSeconds(epoch);
            }

            return new RazorpayEvent(
                name,
                orderId,
                payment is { } id ? Text(id, "id") : null,
                payment is { } method ? Text(method, "method") : null,
                createdAt,
                payment is { } failure ? Text(failure, "error_description") : null);
        }

        private static JsonElement? Entity(JsonElement payload, string kind) =>
            payload.ValueKind == JsonValueKind.Object
            && payload.TryGetProperty(kind, out var wrapper)
            && wrapper.ValueKind == JsonValueKind.Object
            && wrapper.TryGetProperty("entity", out var entity)
            && entity.ValueKind == JsonValueKind.Object
                ? entity
                : null;

        private static string? Text(JsonElement element, string property) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }
}
