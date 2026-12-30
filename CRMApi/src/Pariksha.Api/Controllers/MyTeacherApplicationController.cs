using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Teaching;

namespace Pariksha.Api.Controllers;

/// <summary>Applying to teach: the person's own side.</summary>
[Route("api/v1/me/teacher-application")]
public sealed class MyTeacherApplicationController : ApiControllerBase
{
    /// <summary>A little more than the file may be, for the fields around it.</summary>
    private const int MaxRequestBytes = DegreeDocument.MaxBytes + (64 * 1024);

    private readonly ITeacherApplicationService _applications;

    public MyTeacherApplicationController(ITeacherApplicationService applications)
    {
        _applications = applications;
    }

    [HttpGet]
    [Authorize(Roles = Roles.Student + "," + Roles.Applicant)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Respond(await _applications.GetMineAsync(cancellationToken));

    /// <summary>
    /// Hands in an application. multipart/form-data with qualification, subjects, experience, phone and the file "document" (PDF, JPG or PNG,
    /// 5 MB at most). 409 APPLICATION_PENDING while an earlier one waits.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Student)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [EnableRateLimiting(RateLimitPolicies.Import)]
    public async Task<IActionResult> Apply([FromForm] ApplyAsTeacherRequest request, IFormFile? document, CancellationToken cancellationToken)
    {
        if (document is null || document.Length == 0)
        {
            return Fail(Errors.ValidationField("document", "Choose the file of your degree."));
        }

        if (document.Length > DegreeDocument.MaxBytes)
        {
            return Fail(Errors.ValidationField("document", $"This file is larger than {DegreeDocument.MaxMegabytes} MB. Choose a smaller one."));
        }

        using var buffer = new MemoryStream((int)document.Length);
        await document.CopyToAsync(buffer, cancellationToken);
        return Respond(await _applications.ApplyAsync(request, document.FileName, buffer.ToArray(), cancellationToken));
    }
}
