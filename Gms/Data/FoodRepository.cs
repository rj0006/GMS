using Dapper;
using Npgsql;
using Gms.Models.Dto;

namespace Gms.Data;

public class FoodRepository(NpgsqlDataSource dataSource)
{
    // diet: VEG shows vegetarian food only, EGG adds egg dishes, NONVEG (or empty) shows everything.
    public async Task<IEnumerable<FoodRow>> ListAsync(string? search, string? category, string? diet)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return (await cn.QueryAsync<FoodRow>(
            """
            SELECT id, code, name, category, diet, serving, serving_g, kcal, protein_g, carbs_g, fat_g FROM food
            WHERE is_active
              AND (@Search::text IS NULL OR name ILIKE '%' || @Search || '%')
              AND (@Category::text IS NULL OR category = @Category)
              AND (@Diet::text IS NULL OR @Diet = 'NONVEG' OR diet = 'VEG' OR (@Diet = 'EGG' AND diet = 'EGG'))
            ORDER BY category, name
            """,
            new { Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(), Category = category, Diet = diet })).ToList();
    }
}
