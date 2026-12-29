namespace Pariksha.Application.Abstractions;

public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name, string? PictureUrl);

public interface IGoogleTokenVerifier
{
    /// <summary>Checks the ID token with Google. Returns null when the token is not valid for this app.</summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken);
}
