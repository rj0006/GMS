using System.Text.Json;
using Dapper;
using Npgsql;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Data;

public class DietPlanRepository(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string MealsJson(IEnumerable<PlanMealSave> meals) => JsonSerializer.Serialize(meals, Json);

    public async Task<long> SaveAsync(long tenantId, long? userId, long? memberId, string name, string? goal, string foodType,
        DietTargets targets, string source, string? notes, IEnumerable<PlanMealSave> meals)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            "SELECT diet_plan_save(@TenantId, @UserId, @MemberId, @Name, @Goal, @FoodType, @Kcal, @Protein, @Carbs, @Fat, @Source, @Notes, @Meals::jsonb)",
            new
            {
                TenantId = tenantId, UserId = userId, MemberId = memberId, Name = name, Goal = goal, FoodType = foodType,
                Kcal = targets.Kcal, Protein = targets.ProteinG, Carbs = targets.CarbsG, Fat = targets.FatG, Source = source, Notes = notes,
                Meals = MealsJson(meals)
            });
    }

    public async Task<bool> ReplaceAsync(long tenantId, long userId, long planId, string name, IEnumerable<PlanMealSave> meals)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>("SELECT diet_plan_replace(@TenantId, @UserId, @PlanId, @Name, @Meals::jsonb)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId, Name = name, Meals = MealsJson(meals) });
    }

    public async Task<bool> ArchiveAsync(long tenantId, long userId, long planId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>("SELECT diet_plan_archive(@TenantId, @UserId, @PlanId)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId });
    }

    public async Task<long> AssignAsync(long tenantId, long userId, long planId, long memberId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<long>("SELECT diet_plan_assign(@TenantId, @UserId, @PlanId, @MemberId)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId, MemberId = memberId });
    }

    public async Task<JsonElement?> GetJsonAsync(long tenantId, long planId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        var json = await cn.ExecuteScalarAsync<string?>("SELECT diet_plan_json(@TenantId, @PlanId)::text", new { TenantId = tenantId, PlanId = planId });
        return json == null ? null : JsonDocument.Parse(json).RootElement.Clone();
    }

    public async Task<IEnumerable<DietPlanListRow>> ListAsync(long tenantId, long? memberId, bool templates)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return (await cn.QueryAsync<DietPlanListRow>("SELECT * FROM diet_plan_list(@TenantId, @MemberId, @Templates)",
            new { TenantId = tenantId, MemberId = memberId, Templates = templates })).ToList();
    }
}

public class ClientDietPlanRepository(IClientDbSession db)
{
    public async Task<IEnumerable<ClientDietPlanRow>> ListAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ClientDietPlanRow>("SELECT * FROM client_diet_plans()", transaction: db.Transaction);
    }

    public async Task<JsonElement?> GetJsonAsync(long planId)
    {
        var cn = await db.GetConnectionAsync();
        var json = await cn.ExecuteScalarAsync<string?>("SELECT client_diet_plan(@PlanId)::text", new { PlanId = planId }, db.Transaction);
        return json == null ? null : JsonDocument.Parse(json).RootElement.Clone();
    }
}
