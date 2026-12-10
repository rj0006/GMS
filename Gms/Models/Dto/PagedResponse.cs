namespace Gms.Models.Dto;

public class PagedResponse<T>
{
    public long RecordsTotal { get; init; }
    public long RecordsFiltered { get; init; }
    public IEnumerable<T> Data { get; init; } = [];

    // Optional footer / grand totals, only for pages that need it.
    public object? Summary { get; init; }
}
