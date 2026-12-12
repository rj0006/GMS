using System.Text.Json;
using Dapper;
using Npgsql;
using Gms.Models.Dto;

namespace Gms.Data;

// The plan functions take the gym from the caller, who always passes the signed-in user's gym.
public class WorkoutPlanRepository(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string DaysJson(IEnumerable<PlanDaySave> days) => JsonSerializer.Serialize(days, Json);

    public async Task<long> SaveAsync(long tenantId, long? userId, long? memberId, string name, string? goal, string level,
        int daysPerWeek, string source, string? notes, IEnumerable<PlanDaySave> days)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            "SELECT workout_plan_save(@TenantId, @UserId, @MemberId, @Name, @Goal, @Level, @DaysPerWeek, @Source, @Notes, @Days::jsonb)",
            new { TenantId = tenantId, UserId = userId, MemberId = memberId, Name = name, Goal = goal, Level = level, DaysPerWeek = daysPerWeek, Source = source, Notes = notes, Days = DaysJson(days) });
    }

    public async Task<bool> ReplaceAsync(long tenantId, long userId, long planId, string name, IEnumerable<PlanDaySave> days)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>("SELECT workout_plan_replace(@TenantId, @UserId, @PlanId, @Name, @Days::jsonb)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId, Name = name, Days = DaysJson(days) });
    }

    public async Task<bool> ArchiveAsync(long tenantId, long userId, long planId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>("SELECT workout_plan_archive(@TenantId, @UserId, @PlanId)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId });
    }

    public async Task<long> AssignAsync(long tenantId, long userId, long planId, long memberId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<long>("SELECT workout_plan_assign(@TenantId, @UserId, @PlanId, @MemberId)",
            new { TenantId = tenantId, UserId = userId, PlanId = planId, MemberId = memberId });
    }

    public async Task<JsonElement?> GetJsonAsync(long tenantId, long planId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        var json = await cn.ExecuteScalarAsync<string?>("SELECT workout_plan_json(@TenantId, @PlanId)::text", new { TenantId = tenantId, PlanId = planId });
        return json == null ? null : JsonDocument.Parse(json).RootElement.Clone();
    }

    public async Task<IEnumerable<WorkoutPlanListRow>> ListAsync(long tenantId, long? memberId, bool templates)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return (await cn.QueryAsync<WorkoutPlanListRow>("SELECT * FROM workout_plan_list(@TenantId, @MemberId, @Templates)",
            new { TenantId = tenantId, MemberId = memberId, Templates = templates })).ToList();
    }
}

public class ClientWorkoutRepository(IClientDbSession db)
{
    public async Task<IEnumerable<ClientWorkoutPlanRow>> ListAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ClientWorkoutPlanRow>("SELECT * FROM client_workout_plans()", transaction: db.Transaction);
    }

    public async Task<JsonElement?> GetJsonAsync(long planId)
    {
        var cn = await db.GetConnectionAsync();
        var json = await cn.ExecuteScalarAsync<string?>("SELECT client_workout_plan(@PlanId)::text", new { PlanId = planId }, db.Transaction);
        return json == null ? null : JsonDocument.Parse(json).RootElement.Clone();
    }
}

public class MemberProgressRepository(NpgsqlDataSource dataSource)
{
    public async Task<JsonElement> GetAsync(long tenantId, long memberId)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        var json = await cn.ExecuteScalarAsync<string>("SELECT gym_member_progress(@TenantId, @MemberId)::text", new { TenantId = tenantId, MemberId = memberId });
        return JsonDocument.Parse(json!).RootElement.Clone();
    }
}
