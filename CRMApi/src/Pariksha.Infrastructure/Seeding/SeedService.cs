using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// Makes the platform row, the first SuperAdmin and, if asked, some demo people. Every step checks first, so starting the
/// API many times changes nothing after the first.
/// </summary>
public sealed class SeedService : IHostedService
{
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

        await using var scope = _scopes.CreateAsyncScope();
        var platform = await scope.ServiceProvider.GetRequiredService<ITenantRepository>()
            .EnsurePlatformAsync(PlatformDefaults.New(), cancellationToken);

        if (wantsSuperAdmin)
        {
            await EnsureSuperAdminAsync(scope.ServiceProvider, platform.Id, cancellationToken);
        }

        if (wantsDemo)
        {
            if (_environment.IsProduction())
            {
                _logger.LogWarning("Seed:DemoData is on, but demo data is never created in Production. Skipped.");
            }
            else
            {
                await EnsureDemoPeopleAsync(scope.ServiceProvider, platform.Id, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task EnsureSuperAdminAsync(IServiceProvider services, Guid platformId, CancellationToken cancellationToken)
    {
        if (!EmailNormalizer.TryNormalize(_options.SuperAdminEmail, out var email, out var emailKey))
        {
            throw new InvalidOperationException("Seed:SuperAdminEmail is not a valid email address.");
        }

        var accounts = services.GetRequiredService<IAccountRepository>();
        var existing = await accounts.FindForLoginAsync(emailKey, null, cancellationToken);
        if (existing is { Role: Roles.SuperAdmin })
        {
            return;
        }

        // Somebody who signed in before this setting was made is a Student by now, and the routine promotes that account.
        if (existing is not null && existing.Role is not (Roles.Student or Roles.Applicant))
        {
            _logger.LogWarning("Seed:SuperAdminEmail belongs to an account with the role {Role}, so no SuperAdmin was created. Use another email.", existing.Role);
            return;
        }

        var created = await accounts.CreateSuperAdminAsync(platformId, Guid.CreateVersion7(), email, emailKey, _options.SuperAdminName, cancellationToken);
        if (created.IsFailure)
        {
            throw new InvalidOperationException($"Could not create the SuperAdmin: {created.Error.Message}");
        }

        _logger.LogInformation("Created the platform SuperAdmin {Email}.", email);
    }

    private async Task EnsureDemoPeopleAsync(IServiceProvider services, Guid platformId, CancellationToken cancellationToken)
    {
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

        var staff = services.GetRequiredService<IStaffRepository>();
        var accounts = services.GetRequiredService<IAccountRepository>();
        if (await accounts.FindForLoginAsync(adminEmailKey, null, cancellationToken) is not null)
        {
            // The demo people are there already, or they were changed on purpose.
            await EnsureDemoTeacherSubjectsAsync(services, platformId, cancellationToken);
            return;
        }

        (string Name, string Email, string Role, string Area)[] people =
        [
            (_options.DemoAdminName, adminEmail, Roles.Admin, "Everything"),
            ("Rajesh Kulkarni", "demo.teacher@example.com", Roles.Teacher, "Physics"),
            ("Kavita Joshi", "demo.counsellor@example.com", Roles.Counsellor, "Pune"),
            ("Sunil Rane", "demo.accounts@example.com", Roles.Accounts, "Fees desk"),
        ];

        foreach (var person in people)
        {
            EmailNormalizer.TryNormalize(person.Email, out var email, out var key);
            var result = await staff.CreateAsync(platformId, new NewStaff(Guid.CreateVersion7(), email, key, person.Name, person.Role, person.Area), cancellationToken);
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
                platformId,
                new NewStudent(Guid.CreateVersion7(), email, key, student.Name, null, student.City),
                cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Could not create demo student {student.Name}: {result.Error.Message}");
            }
        }

        await EnsureDemoTeacherSubjectsAsync(services, platformId, cancellationToken);
        _logger.LogInformation("Created the demo people. The demo admin is {Email}.", adminEmail);
    }

    /// <summary>A teacher needs subjects before they can make tests. The demo teacher gets Physics, unless an Admin chose something already.</summary>
    private static async Task EnsureDemoTeacherSubjectsAsync(IServiceProvider services, Guid platformId, CancellationToken cancellationToken)
    {
        EmailNormalizer.TryNormalize("demo.teacher@example.com", out _, out var key);
        var teacher = await services.GetRequiredService<IAccountRepository>().FindForLoginAsync(key, null, cancellationToken);
        if (teacher is not { Role: Roles.Teacher })
        {
            return;
        }

        var teacherSubjects = services.GetRequiredService<ITeacherSubjectRepository>();
        if ((await teacherSubjects.ListAsync(platformId, teacher.Id, cancellationToken)).Count > 0)
        {
            return;
        }

        var physics = (await services.GetRequiredService<ITaxonomyRepository>().ListAsync(platformId, cancellationToken))
            .Where(row => row.SubjectName == "Physics")
            .Select(row => row.SubjectId)
            .Distinct()
            .ToList();
        await teacherSubjects.ReplaceAsync(platformId, teacher.Id, physics, cancellationToken);
    }
}
