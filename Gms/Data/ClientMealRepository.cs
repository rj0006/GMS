using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public record MealItemSnapshot(long? FoodId, string Name, decimal Servings, decimal Kcal, decimal ProteinG, decimal CarbsG, decimal FatG);

public class ClientMealRepository(IClientDbSession db)
{
    public async Task<Dictionary<long, FoodRow>> FoodsAsync(IEnumerable<long> ids)
    {
        var cn = await db.GetConnectionAsync();
        var rows = await cn.QueryAsync<FoodRow>(
            "SELECT id, code, name, category, diet, serving, serving_g, kcal, protein_g, carbs_g, fat_g FROM food WHERE is_active AND id = ANY(@Ids)",
            new { Ids = ids.Distinct().ToArray() }, db.Transaction);
        return rows.ToDictionary(f => f.Id);
    }

    public async Task<(long Id, bool Created)> InsertAsync(DateOnly day, MealLogRequest r, IEnumerable<MealItemSnapshot> items)
    {
        var cn = await db.GetConnectionAsync();
        var id = await cn.ExecuteScalarAsync<long?>(
            """
            INSERT INTO client_meal_log (client_id, client_ref, logged_on, meal_name, plan_id)
            VALUES (current_client_id(), @ClientRef, @Day, @MealName, @PlanId)
            ON CONFLICT (client_id, client_ref) DO NOTHING RETURNING id
            """, new { r.ClientRef, Day = day, MealName = r.MealName.Trim(), r.PlanId }, db.Transaction);
        if (id == null)
            return (await cn.ExecuteScalarAsync<long>("SELECT id FROM client_meal_log WHERE client_ref = @ClientRef", new { r.ClientRef }, db.Transaction), false);

        await cn.ExecuteAsync(
            """
            INSERT INTO client_meal_item (client_id, meal_id, food_id, name, servings, kcal, protein_g, carbs_g, fat_g)
            VALUES (current_client_id(), @MealId, @FoodId, @Name, @Servings, @Kcal, @ProteinG, @CarbsG, @FatG)
            """, items.Select(i => new { MealId = id.Value, i.FoodId, i.Name, i.Servings, i.Kcal, i.ProteinG, i.CarbsG, i.FatG }), db.Transaction);
        return (id.Value, true);
    }

    public async Task<List<MealLogRow>> ListDayAsync(DateOnly day)
    {
        var cn = await db.GetConnectionAsync();
        var meals = (await cn.QueryAsync<MealLogRow>(
            "SELECT id, meal_name FROM client_meal_log WHERE logged_on = @Day ORDER BY id", new { Day = day }, db.Transaction)).ToList();
        if (meals.Count == 0)
            return meals;

        var items = await cn.QueryAsync<(long MealId, string Name, decimal Servings, decimal Kcal, decimal ProteinG, decimal CarbsG, decimal FatG)>(
            "SELECT meal_id, name, servings, kcal, protein_g, carbs_g, fat_g FROM client_meal_item WHERE meal_id = ANY(@Ids) ORDER BY id",
            new { Ids = meals.Select(m => m.Id).ToArray() }, db.Transaction);
        foreach (var i in items)
            meals.First(m => m.Id == i.MealId).Items.Add(new MealItemRow { Name = i.Name, Servings = i.Servings, Kcal = i.Kcal, ProteinG = i.ProteinG, CarbsG = i.CarbsG, FatG = i.FatG });
        return meals;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync("DELETE FROM client_meal_log WHERE id = @Id", new { Id = id }, db.Transaction) > 0;
    }

    public async Task<IEnumerable<DailyNutritionRow>> DailyAsync(DateOnly from, DateOnly to)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<DailyNutritionRow>(
            """
            SELECT l.logged_on AS day, sum(i.kcal) AS kcal, sum(i.protein_g) AS protein_g, sum(i.carbs_g) AS carbs_g, sum(i.fat_g) AS fat_g
            FROM client_meal_log l JOIN client_meal_item i ON i.client_id = l.client_id AND i.meal_id = l.id
            WHERE l.logged_on BETWEEN @From AND @To GROUP BY l.logged_on ORDER BY l.logged_on
            """, new { From = from, To = to }, db.Transaction);
    }
}
