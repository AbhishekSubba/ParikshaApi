namespace Pariksha.Application.Abstractions;

/// <summary>
/// What filling an institute with demo data did. Code is "ok", "already_seeded" (the institute already has a batch, so nothing
/// was touched), "no_staff" (nobody to look after the leads) or "email_taken" (a demo address belongs to another institute).
/// </summary>
public sealed record DemoSeedRecord(string Code, int Students, int Batches, int Leads, int Payments, int Tests);

public interface IDemoDataRepository
{
    /// <summary>
    /// Makes ten students, three batches, fee plans with payments and receipts, nine leads, two published series, a test and the
    /// WhatsApp templates in one institute, once. All or nothing.
    /// </summary>
    Task<DemoSeedRecord> SeedAsync(Guid tenantId, Guid adminId, DateOnly today, CancellationToken cancellationToken);

    /// <summary>Makes seven free sample papers from the sample questions, once. Returns how many it made.</summary>
    Task<int> SeedPreviousYearAsync(Guid tenantId, Guid adminId, DateTimeOffset now, CancellationToken cancellationToken);
}
