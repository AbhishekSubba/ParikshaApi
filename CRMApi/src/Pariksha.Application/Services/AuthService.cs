using FluentValidation;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Services;

public sealed class AuthService : IAuthService
{
    /// <summary>Two tabs that refresh together should not log each other out.</summary>
    internal const int RefreshReuseGraceSeconds = 10;

    private readonly IGoogleTokenVerifier _google;
    private readonly IAccountRepository _accounts;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<GoogleSignInRequest> _signInValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshValidator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IGoogleTokenVerifier google,
        IAccountRepository accounts,
        IRefreshTokenRepository refreshTokens,
        ITokenService tokens,
        IClock clock,
        ICurrentUser currentUser,
        IValidator<GoogleSignInRequest> signInValidator,
        IValidator<RefreshTokenRequest> refreshValidator,
        ILogger<AuthService> logger)
    {
        _google = google;
        _accounts = accounts;
        _refreshTokens = refreshTokens;
        _tokens = tokens;
        _clock = clock;
        _currentUser = currentUser;
        _signInValidator = signInValidator;
        _refreshValidator = refreshValidator;
        _logger = logger;
    }

    public async Task<Result<SessionDto>> SignInWithGoogleAsync(
        GoogleSignInRequest request,
        string? requestedTenantSlug,
        ClientInfo client,
        CancellationToken cancellationToken)
    {
        var invalid = await _signInValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var identity = await _google.VerifyAsync(request.IdToken, cancellationToken);
        if (identity is null)
        {
            return Errors.InvalidGoogleToken;
        }

        if (!identity.EmailVerified)
        {
            return Errors.EmailNotVerified;
        }

        if (!EmailNormalizer.TryNormalize(identity.Email, out _, out var emailKey))
        {
            return Errors.InvalidGoogleToken;
        }

        var account = await _accounts.FindForLoginAsync(emailKey, identity.Subject, cancellationToken);
        if (account is null)
        {
            _logger.LogInformation("Sign-in refused: no account for the Google email.");
            return Errors.AccountNotFound;
        }

        // An email address can be handed to a different person later. If this user already signed in
        // with one Google account, only that account may keep signing in.
        if (account.GoogleSubject is not null && account.GoogleSubject != identity.Subject)
        {
            _logger.LogWarning("Sign-in refused: Google subject does not match for user {UserId}.", account.Id);
            return Errors.GoogleAccountMismatch;
        }

        var allowed = CheckCanSignIn(account);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        if (!account.IsSuperAdmin
            && !string.IsNullOrWhiteSpace(requestedTenantSlug)
            && !string.Equals(requestedTenantSlug, account.TenantSlug, StringComparison.OrdinalIgnoreCase))
        {
            return Errors.WrongInstitute;
        }

        var recorded = await _accounts.RecordLoginAsync(account.Id, identity.Subject, identity.PictureUrl, cancellationToken);
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        var refresh = _tokens.CreateRefreshToken();
        await _refreshTokens.InsertAsync(
            new NewRefreshToken(
                Guid.CreateVersion7(),
                account.Id,
                account.TenantId,
                refresh.Hash,
                Guid.CreateVersion7(),
                refresh.ExpiresAt,
                client.IpAddress,
                client.UserAgent),
            cancellationToken);

        // Show what the person will see from now on: active, with the picture Google sent.
        var signedIn = await _accounts.GetAsync(account.Id, cancellationToken) ?? account;
        return BuildSession(signedIn, refresh);
    }

    public async Task<Result<SessionDto>> SignInForDevelopmentAsync(string email, ClientInfo client, CancellationToken cancellationToken)
    {
        if (!EmailNormalizer.TryNormalize(email, out _, out var emailKey))
        {
            return Errors.ValidationField("email", "Enter a valid email.");
        }

        var account = await _accounts.FindForLoginAsync(emailKey, null, cancellationToken);
        if (account is null)
        {
            return Errors.AccountNotFound;
        }

        var allowed = CheckCanSignIn(account);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var refresh = _tokens.CreateRefreshToken();
        await _refreshTokens.InsertAsync(
            new NewRefreshToken(
                Guid.CreateVersion7(),
                account.Id,
                account.TenantId,
                refresh.Hash,
                Guid.CreateVersion7(),
                refresh.ExpiresAt,
                client.IpAddress,
                client.UserAgent),
            cancellationToken);

        return BuildSession(account, refresh);
    }

    public async Task<Result<SessionDto>> RefreshAsync(RefreshTokenRequest request, ClientInfo client, CancellationToken cancellationToken)
    {
        var invalid = await _refreshValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var oldHash = _tokens.HashRefreshToken(request.RefreshToken);
        var next = _tokens.CreateRefreshToken();

        var rotation = await _refreshTokens.RotateAsync(
            oldHash,
            Guid.CreateVersion7(),
            next,
            client,
            RefreshReuseGraceSeconds,
            cancellationToken);

        switch (rotation.Outcome)
        {
            case RotationOutcome.Ok:
                break;
            case RotationOutcome.Reused:
                _logger.LogWarning("Refresh token reuse detected for user {UserId}. The token family was revoked.", rotation.UserId);
                return Errors.RefreshTokenReused;
            default:
                return Errors.InvalidRefreshToken;
        }

        var account = rotation.UserId is { } userId ? await _accounts.GetAsync(userId, cancellationToken) : null;
        if (account is null)
        {
            return Errors.InvalidRefreshToken;
        }

        var allowed = CheckCanSignIn(account);
        if (allowed.IsFailure)
        {
            await _refreshTokens.RevokeUserTokensAsync(account.Id, "account_disabled", cancellationToken);
            return allowed.Error;
        }

        return BuildSession(account, next);
    }

    public async Task<Result> LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var invalid = await _refreshValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        await _refreshTokens.RevokeFamilyAsync(_tokens.HashRefreshToken(request.RefreshToken), "logout", cancellationToken);
        return Result.Success();
    }

    public async Task<Result<UserDto>> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Errors.Unauthenticated;
        }

        var account = await _accounts.GetAsync(userId, cancellationToken);
        if (account is null || account.Status == UserStatuses.Disabled)
        {
            return Errors.Unauthenticated;
        }

        return account.ToDto();
    }

    private static Result CheckCanSignIn(UserAccount account)
    {
        if (account.Status == UserStatuses.Disabled)
        {
            return Errors.AccountDisabled;
        }

        if (account.IsSuperAdmin)
        {
            return Result.Success();
        }

        // A user whose institute is missing or deleted is treated like an unknown account.
        if (account.TenantStatus is null)
        {
            return Errors.AccountNotFound;
        }

        return TenantStatuses.CanSignIn(account.TenantStatus) ? Result.Success() : Errors.InstituteSuspended;
    }

    private SessionDto BuildSession(UserAccount account, RefreshTokenIssue refresh)
    {
        var access = _tokens.CreateAccessToken(account);
        return new SessionDto
        {
            User = account.ToDto(),
            IssuedAt = _clock.UtcNow,
            AccessToken = access.Token,
            AccessTokenExpiresAt = access.ExpiresAt,
            RefreshToken = refresh.Token,
            RefreshTokenExpiresAt = refresh.ExpiresAt,
        };
    }
}
