namespace Pariksha.Application.Common;

/// <summary>The page and page size a list is asked for, kept inside sensible limits.</summary>
public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize, int Offset) Normalize(int? page, int? pageSize)
    {
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        return (number, size, (number - 1) * size);
    }
}
