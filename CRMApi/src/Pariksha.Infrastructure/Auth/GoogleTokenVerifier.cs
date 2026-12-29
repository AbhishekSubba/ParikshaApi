using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Auth;

/// <summary>Checks a Google ID token: signature, expiry, issuer and that it was issued for our client id.</summary>
public sealed class GoogleTokenVerifier : IGoogleTokenVerifier
{
    private readonly GoogleOptions _options;
    private readonly ILogger<GoogleTokenVerifier> _logger;

    public GoogleTokenVerifier(IOptions<GoogleOptions> options, ILogger<GoogleTokenVerifier> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ClientId))
        {
            _logger.LogError("Google sign-in is not configured. Set Google:ClientId.");
            return null;
        }

        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [_options.ClientId],
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name, payload.Picture);
        }
        catch (InvalidJwtException exception)
        {
            _logger.LogInformation("A Google ID token was refused: {Reason}", exception.Message);
            return null;
        }
    }
}
