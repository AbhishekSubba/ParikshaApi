using Microsoft.AspNetCore.Mvc;
using Pariksha.Api.Http;
using Pariksha.Application.Common;

namespace Pariksha.Api.Controllers;

/// <summary>
/// Controllers only translate HTTP into a service call and the service's Result into HTTP. Every
/// decision lives in Pariksha.Application.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult Fail(Error error) =>
        StatusCode(ApiErrors.StatusCode(error.Type), ApiErrors.From(error, HttpContext.TraceIdentifier));

    /// <summary>200 with the value, or the error.</summary>
    protected IActionResult Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : Fail(result.Error);

    /// <summary>204, or the error.</summary>
    protected IActionResult RespondNoContent(Result result) => result.IsSuccess ? NoContent() : Fail(result.Error);

    /// <summary>The text as a CSV file the browser can save, or the error. A byte order mark makes Excel read the rupee sign and the accents right.</summary>
    protected IActionResult RespondCsv(Result<string> result, string fileName) =>
        result.IsSuccess
            ? File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(result.Value)).ToArray(), "text/csv; charset=utf-8", fileName)
            : Fail(result.Error);

    /// <summary>A file for the browser to save (a PDF or an Excel report), or the error.</summary>
    protected IActionResult RespondFile(Result<GeneratedFile> result) =>
        result.IsSuccess ? File(result.Value.Bytes, result.Value.ContentType, result.Value.FileName) : Fail(result.Error);

    /// <summary>201 with the value and its address, or the error.</summary>
    protected IActionResult RespondCreated<T>(Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Created(location(result.Value), result.Value) : Fail(result.Error);
}
