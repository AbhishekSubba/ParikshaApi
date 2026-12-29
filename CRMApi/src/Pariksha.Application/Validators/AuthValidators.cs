using FluentValidation;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Validators;

public sealed class GoogleSignInRequestValidator : AbstractValidator<GoogleSignInRequest>
{
    public GoogleSignInRequestValidator()
    {
        RuleFor(request => request.IdToken)
            .NotEmpty().WithMessage("Sign in with Google to continue.")
            .MaximumLength(4096).WithMessage("The Google sign-in token is too long.");
    }
}

public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(request => request.RefreshToken)
            .NotEmpty().WithMessage("The refresh token is required.")
            .MaximumLength(200).WithMessage("The refresh token is not valid.");
    }
}
