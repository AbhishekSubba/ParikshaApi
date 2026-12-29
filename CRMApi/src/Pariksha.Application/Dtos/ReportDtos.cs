namespace Pariksha.Application.Dtos;

/// <summary>GET /admin/reports/{type}. Each report uses only the filters it lists.</summary>
public sealed class ReportQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? BatchId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
}

/// <summary>A report the person may download.</summary>
public sealed record ReportInfoDto
{
    /// <summary>The name used in the address: GET /admin/reports/{type}.</summary>
    public string Type { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;

    /// <summary>The query string fields the report uses, for example ["from", "to"].</summary>
    public IReadOnlyList<string> Filters { get; init; } = [];
}
