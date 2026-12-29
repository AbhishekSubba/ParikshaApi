using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// Creates the first SuperAdmin and, if asked, a demo institute. Every step checks first, so starting the
/// API many times changes nothing after the first.
/// </summary>
public sealed class SeedService : IHostedService
{
    private const string DemoSlug = "demo-institute";

    private readonly IServiceScopeFactory _scopes;
    private readonly SeedOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<SeedService> _logger;

    public SeedService(
        IServiceScopeFactory scopes,
        IOptions<SeedOptions> options,
        IHostEnvironment environment,
        ILogger<SeedService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var wantsSuperAdmin = !string.IsNullOrWhiteSpace(_options.SuperAdminEmail);
        var wantsDemo = _options.DemoData;

        if (!wantsSuperAdmin && !wantsDemo)
        {
            return;
        }

        await using var scope = _scopes.CreateAsyncScope();

        if (wantsSuperAdmin)
        {
            await EnsureSuperAdminAsync(scope.ServiceProvider, cancellationToken);
        }

        if (wantsDemo)
        {
            if (_environment.IsProduction())
            {
                _logger.LogWarning("Seed:DemoData is on, but demo data is never created in Production. Skipped.");
            }
            else
            {
                await EnsureDemoInstituteAsync(scope.ServiceProvider, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task EnsureSuperAdminAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!EmailNormalizer.TryNormalize(_options.SuperAdminEmail, out var email, out var emailKey))
        {
            throw new InvalidOperationException("Seed:SuperAdminEmail is not a valid email address.");
        }

        var accounts = services.GetRequiredService<IAccountRepository>();
        if (await accounts.FindForLoginAsync(emailKey, null, cancellationToken) is not null)
        {
            return;
        }

        var created = await accounts.CreateSuperAdminAsync(Guid.CreateVersion7(), email, emailKey, _options.SuperAdminName, cancellationToken);
        if (created.IsFailure)
        {
            throw new InvalidOperationException($"Could not create the SuperAdmin: {created.Error.Message}");
        }

        _logger.LogInformation("Created the platform SuperAdmin {Email}.", email);
    }

    private async Task EnsureDemoInstituteAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var tenants = services.GetRequiredService<ITenantRepository>();
        if (await tenants.GetBySlugAsync(DemoSlug, cancellationToken) is not null)
        {
            return;
        }

        var adminEmailText = string.IsNullOrWhiteSpace(_options.DemoAdminEmail) ? "demo.admin@example.com" : _options.DemoAdminEmail;
        if (!EmailNormalizer.TryNormalize(adminEmailText, out var adminEmail, out var adminEmailKey))
        {
            throw new InvalidOperationException("Seed:DemoAdminEmail is not a valid email address.");
        }

        // One Gmail can belong to only one account, so the demo admin cannot also be the SuperAdmin.
        if (EmailNormalizer.TryNormalize(_options.SuperAdminEmail, out _, out var superAdminKey) && superAdminKey == adminEmailKey)
        {
            throw new InvalidOperationException(
                "Seed:DemoAdminEmail is the same Gmail as Seed:SuperAdminEmail, and one Gmail can belong to only one account. "
                + "Use a second Gmail, or leave Seed:DemoAdminEmail empty to use demo.admin@example.com with the development login.");
        }

        var created = await tenants.CreateAsync(
            new NewTenant(
                Id: Guid.CreateVersion7(),
                Slug: DemoSlug,
                Name: "Pariksha Demo Institute",
                LegalName: "Pariksha Demo Institute Pvt Ltd",
                Status: TenantStatuses.Active,
                Plan: "growth",
                ContactEmail: "contact@example.com",
                ContactPhone: null,
                AddressLine1: "12 MG Road",
                AddressLine2: null,
                City: "Pune",
                StateCode: "27",
                Pincode: "411001",
                GstRegistered: false,
                Gstin: null,
                TrialEndsAt: null,
                AdminUserId: Guid.CreateVersion7(),
                AdminEmail: adminEmail,
                AdminEmailKey: adminEmailKey,
                AdminName: _options.DemoAdminName),
            cancellationToken);

        if (created.IsFailure)
        {
            throw new InvalidOperationException($"Could not create the demo institute: {created.Error.Message}");
        }

        var tenantId = created.Value.Id;
        var staff = services.GetRequiredService<IStaffRepository>();
        var accounts = services.GetRequiredService<IAccountRepository>();

        (string Name, string Email, string Role, string Area)[] people =
        [
            ("Rajesh Kulkarni", "demo.teacher@example.com", Roles.Teacher, "Physics"),
            ("Kavita Joshi", "demo.counsellor@example.com", Roles.Counsellor, "Pune"),
            ("Sunil Rane", "demo.accounts@example.com", Roles.Accounts, "Fees desk"),
        ];

        foreach (var person in people)
        {
            EmailNormalizer.TryNormalize(person.Email, out var email, out var key);
            var result = await staff.CreateAsync(tenantId, new NewStaff(Guid.CreateVersion7(), email, key, person.Name, person.Role, person.Area), cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Could not create demo staff {person.Name}: {result.Error.Message}");
            }
        }

        (string Name, string Email, string City)[] students =
        [
            ("Aarav Sharma", "demo.student1@example.com", "Pune"),
            ("Diya Mehta", "demo.student2@example.com", "Kota"),
        ];

        foreach (var student in students)
        {
            EmailNormalizer.TryNormalize(student.Email, out var email, out var key);
            var result = await accounts.CreateStudentAsync(
                tenantId,
                new NewStudent(Guid.CreateVersion7(), email, key, student.Name, null, student.City),
                cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Could not create demo student {student.Name}: {result.Error.Message}");
            }
        }

        _logger.LogInformation("Created the demo institute '{Slug}' with its admin {Email}.", DemoSlug, adminEmail);
    }
}
