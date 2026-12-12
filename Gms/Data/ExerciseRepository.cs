using Dapper;
using Npgsql;
using Gms.Models.Dto;

namespace Gms.Data;

// Shared reference data: no tenant or client context is needed. The tenant id only selects whose equipment is checked.
public class ExerciseRepository(NpgsqlDataSource dataSource)
{
    public async Task<IEnumerable<ExerciseRow>> ListAsync(long? tenantId, string? search, string? muscle, string? slot)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.QueryAsync<ExerciseRow>(
            "SELECT * FROM exercise_list(@TenantId, @Search, @Muscle, @Slot)",
            new { TenantId = tenantId, Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(), Muscle = muscle, Slot = slot });
    }
}
