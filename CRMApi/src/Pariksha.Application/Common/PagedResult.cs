namespace Pariksha.Application.Common;

/// <summary>One page of a list. The same shape as the React app's Paged&lt;T&gt;.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, long Total, int Page, int PageSize);
