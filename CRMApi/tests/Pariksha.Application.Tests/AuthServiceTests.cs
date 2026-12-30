using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class AuthServiceTests
{
    private static readonly ClientInfo Client = new("203.0.113.7", "TestBrowser/1.0");
    private static readonly byte[] NewHash = [9, 9, 9];
    private static readonly byte[] OldHash = [1, 1, 1];

    private readonly IGoogleTokenVerifier _google = Substitute.For<IGoogleTokenVerifier>();
    private readonly IAccountRepository _accounts = Substitute.For<IAccountRepository>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        var expires = _clock.UtcNow.AddDays(30);
        _tokens.CreateRefreshToken().Returns(new RefreshTokenIssue("new-refresh-token", NewHash, expires));
        _tokens.CreateAccessToken(Arg.Any<UserAccount>()).Returns(new AccessTokenResult("access.jwt.token", _clock.UtcNow.AddMinutes(15)));
        _tokens.HashRefreshToken(Arg.Any<string>()).Returns(OldHash);
        _accounts.RecordLoginAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(Result.Success());

        _tenants.GetPlatformAsync(Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant(TenantStatuses.Active));

        _service = new AuthService(
            _google,
            _accounts,
            _tenants,
            _refreshTokens,
            _tokens,
            _clock,
            _currentUser,
            new GoogleSignInRequestValidator(),
            new RefreshTokenRequestValidator(),
            NullLogger<AuthService>.Instance);
    }

    private static GoogleSignInRequest SignInRequest => new("google-id-token");

    private void GoogleSays(GoogleIdentity? identity) =>
        _google.VerifyAsync("google-id-token", Arg.Any<CancellationToken>()).Returns(identity);

    private void AccountIs(UserAccount? account) =>
        _accounts.FindForLoginAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(account);

    private void AccountAfterLoginIs(UserAccount? account) =>
        _accounts.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(account);

    // ---- Google sign-in ----

    [Fact]
    public async Task An_empty_token_is_a_validation_error_and_never_reaches_google()
    {
        var result = await _service.SignInWithGoogleAsync(new GoogleSignInRequest(""), Client, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("idToken", result.Error.Details!.Keys);
        await _google.DidNotReceiveWithAnyArgs().VerifyAsync(default!, default);
    }

    [Fact]
    public async Task A_token_google_does_not_accept_is_refused()
    {
        GoogleSays(null);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("INVALID_GOOGLE_TOKEN", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task An_unverified_google_email_is_refused()
    {
        GoogleSays(TestData.Google(verified: false));

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("EMAIL_NOT_VERIFIED", result.Error.Code);
    }

    [Fact]
    public async Task The_lookup_uses_the_gmail_key_so_dots_and_plus_tags_do_not_matter()
    {
        GoogleSays(TestData.Google("Rajesh.Phy+exam@gmail.com"));
        AccountIs(TestData.Teacher());
        AccountAfterLoginIs(TestData.Teacher());

        await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        await _accounts.Received(1).FindForLoginAsync("rajeshphy@gmail.com", "sub-rajesh", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_user_who_signed_in_with_another_google_account_is_refused()
    {
        GoogleSays(TestData.Google(subject: "sub-someone-else"));
        AccountIs(TestData.Teacher(options => options.GoogleSubject = "sub-rajesh"));

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("GOOGLE_ACCOUNT_MISMATCH", result.Error.Code);
        await _accounts.DidNotReceiveWithAnyArgs().RecordLoginAsync(default, default!, default, default);
    }

    [Fact]
    public async Task A_disabled_user_is_refused()
    {
        GoogleSays(TestData.Google());
        AccountIs(TestData.Teacher(options => options.Status = UserStatuses.Disabled));

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("ACCOUNT_DISABLED", result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task A_user_of_a_suspended_institute_is_refused()
    {
        GoogleSays(TestData.Google());
        AccountIs(TestData.Teacher(options => options.TenantStatus = TenantStatuses.Suspended));

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("PLATFORM_SUSPENDED", result.Error.Code);
    }

    [Fact]
    public async Task A_user_whose_institute_is_gone_is_treated_as_unknown()
    {
        GoogleSays(TestData.Google());
        var account = TestData.Teacher();
        AccountIs(new UserAccount
        {
            Id = account.Id,
            TenantId = account.TenantId,
            Email = account.Email,
            FullName = account.FullName,
            Role = account.Role,
            Status = account.Status,
            GoogleSubject = account.GoogleSubject,
            TenantStatus = null,
        });

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("ACCOUNT_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_person_who_was_removed_does_not_get_a_new_account()
    {
        GoogleSays(new GoogleIdentity("google-subject", "removed@gmail.com", true, "Removed Person", null));
        _accounts.FindForLoginAsync(default!, default, default).ReturnsForAnyArgs((UserAccount?)null);
        _accounts.WasRemovedAsync(default!, default, default).ReturnsForAnyArgs(true);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("ACCOUNT_REMOVED", result.Error.Code);
        await _accounts.DidNotReceiveWithAnyArgs().CreateStudentAsync(default, default!, default);
    }

    [Fact]
    public async Task A_good_sign_in_records_the_login_stores_a_hashed_refresh_token_and_returns_the_session()
    {
        GoogleSays(TestData.Google());
        var teacher = TestData.Teacher();
        AccountIs(teacher);
        AccountAfterLoginIs(teacher);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var session = result.Value;
        Assert.Equal("access.jwt.token", session.AccessToken);
        Assert.Equal("new-refresh-token", session.RefreshToken);
        Assert.Equal(_clock.UtcNow, session.IssuedAt);
        Assert.Equal(_clock.UtcNow.AddMinutes(15), session.AccessTokenExpiresAt);
        Assert.Equal(_clock.UtcNow.AddDays(30), session.RefreshTokenExpiresAt);

        // The React shape: role is "teacher", with a label under the name.
        Assert.Equal("teacher", session.User.Role);
        Assert.Equal("Teacher · Physics", session.User.RoleLabel);
        Assert.Equal("Rajesh Kulkarni", session.User.Name);
        Assert.Equal("kota-classes", session.User.TenantSlug);

        await _accounts.Received(1).RecordLoginAsync(TestData.TeacherId, "sub-rajesh", "https://pic.example/rajesh.png", Arg.Any<CancellationToken>());

        // Only the hash is stored, with the client details and the tenant.
        await _refreshTokens.Received(1).InsertAsync(
            Arg.Is<NewRefreshToken>(token =>
                token.UserId == TestData.TeacherId
                && token.TenantId == TestData.TenantId
                && token.Hash == NewHash
                && token.IpAddress == "203.0.113.7"
                && token.UserAgent == "TestBrowser/1.0"
                && token.FamilyId != Guid.Empty),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_from_before_the_platform_row_can_still_sign_in()
    {
        GoogleSays(TestData.Google());
        var boss = TestData.Teacher(options =>
        {
            options.Role = Roles.SuperAdmin;
            options.NoTenant = true;
        });
        AccountIs(boss);
        AccountAfterLoginIs(boss);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("superadmin", result.Value.User.Role);
        Assert.Null(result.Value.User.TenantSlug);
        await _refreshTokens.Received(1).InsertAsync(Arg.Is<NewRefreshToken>(token => token.TenantId == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task If_recording_the_login_fails_no_token_is_issued()
    {
        GoogleSays(TestData.Google());
        AccountIs(TestData.Teacher());
        _accounts.RecordLoginAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Errors.GoogleAccountMismatch));

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.Equal("GOOGLE_ACCOUNT_MISMATCH", result.Error.Code);
        await _refreshTokens.DidNotReceiveWithAnyArgs().InsertAsync(default!, default);
    }

    // ---- Signing up ----

    private static UserAccount NewStudentAccount() => new()
    {
        Id = Guid.NewGuid(),
        TenantId = TestData.TenantId,
        Email = "stranger@gmail.com",
        FullName = "Rajesh Kulkarni",
        Role = Roles.Student,
        Status = UserStatuses.Invited,
        TenantSlug = "pariksha",
        TenantStatus = TenantStatuses.Active,
    };

    [Fact]
    public async Task An_email_nobody_added_joins_as_a_student_and_as_nothing_else()
    {
        GoogleSays(TestData.Google("stranger@gmail.com", "sub-stranger"));
        var student = NewStudentAccount();
        _accounts.FindForLoginAsync("stranger@gmail.com", Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(null, student);
        _accounts.CreateStudentAsync(Arg.Any<Guid>(), Arg.Any<NewStudent>(), Arg.Any<CancellationToken>()).Returns(Result<Guid>.Success(student.Id));
        AccountAfterLoginIs(student);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("student", result.Value.User.Role);
        await _accounts.Received(1).CreateStudentAsync(
            TestData.TenantId,
            Arg.Is<NewStudent>(created => created.Email == "stranger@gmail.com" && created.FullName == "Rajesh Kulkarni"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Two_tabs_that_sign_up_together_make_one_account()
    {
        GoogleSays(TestData.Google("stranger@gmail.com", "sub-stranger"));
        var student = NewStudentAccount();
        _accounts.FindForLoginAsync("stranger@gmail.com", Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(null, student);
        _accounts.CreateStudentAsync(Arg.Any<Guid>(), Arg.Any<NewStudent>(), Arg.Any<CancellationToken>()).Returns(Result<Guid>.Failure(Errors.EmailTaken));
        AccountAfterLoginIs(student);

        var result = await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Nobody_joins_with_an_email_google_has_not_verified()
    {
        GoogleSays(TestData.Google("stranger@gmail.com", "sub-stranger", verified: false));
        AccountIs(null);

        await _service.SignInWithGoogleAsync(SignInRequest, Client, CancellationToken.None);

        await _accounts.DidNotReceiveWithAnyArgs().CreateStudentAsync(default, default!, default);
    }

    [Fact]
    public async Task Nobody_signs_in_as_a_visitor()
    {
        AccountIs(new UserAccount { Id = Guid.NewGuid(), TenantId = TestData.TenantId, Role = Roles.Guest, Status = UserStatuses.Active, TenantStatus = TenantStatuses.Active });

        var result = await _service.SignInForDevelopmentAsync("guest-1@guest.invalid", Client, CancellationToken.None);

        Assert.Equal("ACCOUNT_NOT_FOUND", result.Error.Code);
        await _refreshTokens.DidNotReceiveWithAnyArgs().InsertAsync(default!, default);
    }

    // ---- Refresh ----

    private void RotationIs(RotationOutcome outcome, Guid? userId = null) =>
        _refreshTokens
            .RotateAsync(Arg.Any<byte[]>(), Arg.Any<Guid>(), Arg.Any<RefreshTokenIssue>(), Arg.Any<ClientInfo>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new RotationResult(outcome, userId, TestData.TenantId, Guid.NewGuid()));

    [Fact]
    public async Task Refresh_swaps_the_token_and_returns_a_new_session()
    {
        RotationIs(RotationOutcome.Ok, TestData.TeacherId);
        AccountAfterLoginIs(TestData.Teacher());

        var result = await _service.RefreshAsync(new RefreshTokenRequest("old-refresh-token"), Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("new-refresh-token", result.Value.RefreshToken);
        Assert.Equal("access.jwt.token", result.Value.AccessToken);
        await _refreshTokens.Received(1).RotateAsync(OldHash, Arg.Any<Guid>(), Arg.Is<RefreshTokenIssue>(next => next.Hash == NewHash), Client, 10, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(RotationOutcome.NotFound)]
    [InlineData(RotationOutcome.Expired)]
    [InlineData(RotationOutcome.Revoked)]
    [InlineData(RotationOutcome.RecentlyRotated)]
    public async Task A_token_that_cannot_be_used_ends_the_session(RotationOutcome outcome)
    {
        RotationIs(outcome, TestData.TeacherId);

        var result = await _service.RefreshAsync(new RefreshTokenRequest("old-refresh-token"), Client, CancellationToken.None);

        Assert.Equal("INVALID_REFRESH_TOKEN", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task A_replayed_token_is_reported_as_reuse()
    {
        RotationIs(RotationOutcome.Reused, TestData.TeacherId);

        var result = await _service.RefreshAsync(new RefreshTokenRequest("old-refresh-token"), Client, CancellationToken.None);

        Assert.Equal("REFRESH_TOKEN_REUSED", result.Error.Code);
    }

    [Fact]
    public async Task Refresh_for_a_user_who_was_disabled_meanwhile_revokes_everything()
    {
        RotationIs(RotationOutcome.Ok, TestData.TeacherId);
        AccountAfterLoginIs(TestData.Teacher(options => options.Status = UserStatuses.Disabled));

        var result = await _service.RefreshAsync(new RefreshTokenRequest("old-refresh-token"), Client, CancellationToken.None);

        Assert.Equal("ACCOUNT_DISABLED", result.Error.Code);
        await _refreshTokens.Received(1).RevokeUserTokensAsync(TestData.TeacherId, "account_disabled", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refresh_for_a_removed_user_ends_the_session()
    {
        RotationIs(RotationOutcome.Ok, TestData.TeacherId);
        AccountAfterLoginIs(null);

        var result = await _service.RefreshAsync(new RefreshTokenRequest("old-refresh-token"), Client, CancellationToken.None);

        Assert.Equal("INVALID_REFRESH_TOKEN", result.Error.Code);
    }

    [Fact]
    public async Task An_empty_refresh_token_is_a_validation_error()
    {
        var result = await _service.RefreshAsync(new RefreshTokenRequest(""), Client, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default!, default, default!, default!, default, default);
    }

    // ---- Logout ----

    [Fact]
    public async Task Logout_revokes_the_family_of_the_presented_token()
    {
        var result = await _service.LogoutAsync(new RefreshTokenRequest("old-refresh-token"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _refreshTokens.Received(1).RevokeFamilyAsync(OldHash, "logout", Arg.Any<CancellationToken>());
    }

    // ---- Me ----

    [Fact]
    public async Task Me_without_a_signed_in_user_is_unauthenticated()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _service.GetCurrentUserAsync(CancellationToken.None);

        Assert.Equal("UNAUTHENTICATED", result.Error.Code);
    }

    [Fact]
    public async Task Me_returns_the_user_from_the_database()
    {
        _currentUser.UserId.Returns(TestData.TeacherId);
        AccountAfterLoginIs(TestData.Teacher());

        var result = await _service.GetCurrentUserAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("teacher", result.Value.Role);
        Assert.Equal(TestData.TeacherId, result.Value.Id);
    }

    [Fact]
    public async Task Me_for_a_disabled_user_is_unauthenticated()
    {
        _currentUser.UserId.Returns(TestData.TeacherId);
        AccountAfterLoginIs(TestData.Teacher(options => options.Status = UserStatuses.Disabled));

        var result = await _service.GetCurrentUserAsync(CancellationToken.None);

        Assert.Equal("UNAUTHENTICATED", result.Error.Code);
    }

    // ---- Development sign-in ----

    [Fact]
    public async Task Development_sign_in_never_binds_a_google_subject()
    {
        var teacher = TestData.Teacher(options => options.GoogleSubject = null);
        AccountIs(teacher);

        var result = await _service.SignInForDevelopmentAsync("Rajesh.Phy@gmail.com", Client, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _accounts.Received(1).FindForLoginAsync("rajeshphy@gmail.com", null, Arg.Any<CancellationToken>());
        await _accounts.DidNotReceiveWithAnyArgs().RecordLoginAsync(default, default!, default, default);
        await _google.DidNotReceiveWithAnyArgs().VerifyAsync(default!, default);
    }

    [Fact]
    public async Task Development_sign_in_still_respects_suspended_institutes()
    {
        AccountIs(TestData.Teacher(options => options.TenantStatus = TenantStatuses.Suspended));

        var result = await _service.SignInForDevelopmentAsync("rajesh.phy@gmail.com", Client, CancellationToken.None);

        Assert.Equal("PLATFORM_SUSPENDED", result.Error.Code);
    }
}
