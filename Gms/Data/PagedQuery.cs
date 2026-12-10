using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public static class PagedQuery
{
    // One round trip: total count, filtered count, page rows. orderBy must come from PagedRequest.OrderBy.
    public static async Task<PagedResponse<T>> QueryPagedAsync<T>(
        this IDbSession db, string select, string from, string baseWhere, string searchWhere,
        string orderBy, PagedRequest req, object param)
    {
        var cn = await db.GetConnectionAsync();
        var args = new DynamicParameters(param);
        args.Add("Search", req.SearchPattern);
        args.Add("Limit", req.Limit);
        args.Add("Offset", req.Offset);

        var sql = $"""
            SELECT count(*) FROM {from} WHERE {baseWhere};
            SELECT count(*) FROM {from} WHERE {baseWhere} AND ({searchWhere});
            SELECT {select} FROM {from} WHERE {baseWhere} AND ({searchWhere})
            ORDER BY {orderBy} LIMIT @Limit OFFSET @Offset;
            """;

        using var grid = await cn.QueryMultipleAsync(sql, args, db.Transaction);
        var total = await grid.ReadSingleAsync<long>();
        var filtered = await grid.ReadSingleAsync<long>();
        var rows = await grid.ReadAsync<T>();

        return new PagedResponse<T> { RecordsTotal = total, RecordsFiltered = filtered, Data = rows };
    }
}
