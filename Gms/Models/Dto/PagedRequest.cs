namespace Gms.Models.Dto;

// Query-string model for server-side paged lists (bound with [FromQuery]).
public class PagedRequest
{
    public const int MaxPageSize = 100;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }

    public int Limit => Math.Clamp(PageSize, 1, MaxPageSize);
    public int Offset => (Math.Max(Page, 1) - 1) * Limit;

    // Search text wrapped for ILIKE, with LIKE wildcards in the user's text escaped.
    public string? SearchPattern => string.IsNullOrWhiteSpace(Search)
        ? null
        : "%" + Search.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";

    // ORDER BY from a whitelist (client name -> SQL); user text never reaches the SQL.
    public string OrderBy(IReadOnlyDictionary<string, string> allowed, string defaultSort)
    {
        if (SortBy == null || !allowed.TryGetValue(SortBy, out var sql))
            return defaultSort.EndsWith(" DESC", StringComparison.Ordinal) || defaultSort.EndsWith(" ASC", StringComparison.Ordinal)
                ? defaultSort
                : defaultSort + " ASC";

        var dir = string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        return $"{sql} {dir}";
    }
}
