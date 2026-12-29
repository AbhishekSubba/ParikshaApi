using FluentValidation;
using FluentValidation.Results;
using Pariksha.Application.Common;

namespace Pariksha.Application.Validators;

public static class ValidationExtensions
{
    /// <summary>Field names go out in camelCase, like the React form fields.</summary>
    public static Error? ToError(this ValidationResult result)
    {
        if (result.IsValid)
        {
            return null;
        }

        var details = result.Errors
            .GroupBy(failure => ToCamelCase(failure.PropertyName))
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        return Errors.Validation(details);
    }

    /// <summary>Validates and returns the error to send, or null when the request is fine.</summary>
    public static async Task<Error?> CheckAsync<T>(this IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        return result.ToError();
    }

    private static string ToCamelCase(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "request";
        }

        // Nested names such as "Options[0].Text.Html" keep their path: the first letter of each part changes.
        return string.Join('.', name.Split('.').Select(part => part.Length == 0 ? part : char.ToLowerInvariant(part[0]) + part[1..]));
    }
}
