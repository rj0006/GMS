using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class ClientRepository(IClientDbSession db)
{
    public async Task<ClientProfile?> GetAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<ClientProfile>(
            """
            SELECT id, mobile, name, gender, birth_date, height_cm, food_type, goal, level, days_per_week, dislikes, health_notes, onboarded
            FROM client
            """, transaction: db.Transaction);
    }

    public async Task UpdateAsync(ClientProfileRequest req)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE client SET name = @Name, gender = @Gender, birth_date = @BirthDate, height_cm = @HeightCm, food_type = @FoodType,
                   goal = @Goal, level = @Level, days_per_week = @DaysPerWeek, dislikes = @Dislikes, health_notes = @HealthNotes,
                   onboarded = true, modified_at = now()
            """,
            new { Name = req.Name.Trim(), req.Gender, req.BirthDate, req.HeightCm, req.FoodType, req.Goal, req.Level, req.DaysPerWeek, req.Dislikes, req.HealthNotes },
            db.Transaction);
    }

    public async Task DeleteAsync()
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync("SELECT client_delete_me()", transaction: db.Transaction);
    }
}
