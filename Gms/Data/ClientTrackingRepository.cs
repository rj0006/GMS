using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class ClientTrackingRepository(IClientDbSession db)
{
    private const string MeasurementColumns = "id, measured_on, weight_kg, waist_cm, chest_cm, hip_cm, arm_cm, thigh_cm, body_fat_pct";

    public async Task<IEnumerable<MeasurementRow>> ListMeasurementsAsync(DateOnly from, DateOnly to)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<MeasurementRow>(
            $"SELECT {MeasurementColumns} FROM client_measurement WHERE measured_on BETWEEN @From AND @To ORDER BY measured_on DESC LIMIT 400",
            new { From = from, To = to }, db.Transaction);
    }

    // One row per day: a second entry on the same day replaces only the values that were sent.
    public async Task<MeasurementRow> SaveMeasurementAsync(DateOnly day, MeasurementRequest r)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<MeasurementRow>(
            $"""
            INSERT INTO client_measurement (client_id, measured_on, weight_kg, waist_cm, chest_cm, hip_cm, arm_cm, thigh_cm, body_fat_pct)
            VALUES (current_client_id(), @Day, @WeightKg, @WaistCm, @ChestCm, @HipCm, @ArmCm, @ThighCm, @BodyFatPct)
            ON CONFLICT (client_id, measured_on) DO UPDATE SET
                weight_kg = coalesce(EXCLUDED.weight_kg, client_measurement.weight_kg),
                waist_cm = coalesce(EXCLUDED.waist_cm, client_measurement.waist_cm),
                chest_cm = coalesce(EXCLUDED.chest_cm, client_measurement.chest_cm),
                hip_cm = coalesce(EXCLUDED.hip_cm, client_measurement.hip_cm),
                arm_cm = coalesce(EXCLUDED.arm_cm, client_measurement.arm_cm),
                thigh_cm = coalesce(EXCLUDED.thigh_cm, client_measurement.thigh_cm),
                body_fat_pct = coalesce(EXCLUDED.body_fat_pct, client_measurement.body_fat_pct),
                modified_at = now()
            RETURNING {MeasurementColumns}
            """, new { Day = day, r.WeightKg, r.WaistCm, r.ChestCm, r.HipCm, r.ArmCm, r.ThighCm, r.BodyFatPct }, db.Transaction);
    }

    public async Task<bool> DeleteMeasurementAsync(long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync("DELETE FROM client_measurement WHERE id = @Id", new { Id = id }, db.Transaction) > 0;
    }

    public async Task<decimal?> LatestWeightAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<decimal?>(
            "SELECT weight_kg FROM client_measurement WHERE weight_kg IS NOT NULL ORDER BY measured_on DESC LIMIT 1", transaction: db.Transaction);
    }

    public async Task<int> WaterMlAsync(DateOnly day)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<int?>("SELECT ml FROM client_water_day WHERE day = @Day", new { Day = day }, db.Transaction) ?? 0;
    }

    public async Task<int> AddWaterAsync(DateOnly day, int ml)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<int>(
            """
            INSERT INTO client_water_day (client_id, day, ml) VALUES (current_client_id(), @Day, greatest(@Ml, 0))
            ON CONFLICT (client_id, day) DO UPDATE SET ml = least(greatest(client_water_day.ml + @Ml, 0), 10000)
            RETURNING ml
            """, new { Day = day, Ml = ml }, db.Transaction);
    }

    public async Task<IEnumerable<ClientReminderRow>> ListRemindersAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ClientReminderRow>(
            "SELECT id, kind, label, to_char(time_of_day, 'HH24:MI') AS time_of_day, days_mask, enabled FROM client_reminder ORDER BY time_of_day, id",
            transaction: db.Transaction);
    }

    public async Task<long> InsertReminderAsync(ReminderRequest r)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO client_reminder (client_id, kind, label, time_of_day, days_mask, enabled)
            VALUES (current_client_id(), @Kind, @Label, @TimeOfDay::time, @DaysMask, @Enabled) RETURNING id
            """, new { r.Kind, r.Label, r.TimeOfDay, r.DaysMask, r.Enabled }, db.Transaction);
    }

    public async Task<bool> UpdateReminderAsync(long id, ReminderRequest r)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync(
            """
            UPDATE client_reminder SET kind = @Kind, label = @Label, time_of_day = @TimeOfDay::time, days_mask = @DaysMask,
                   enabled = @Enabled, modified_at = now() WHERE id = @Id
            """, new { Id = id, r.Kind, r.Label, r.TimeOfDay, r.DaysMask, r.Enabled }, db.Transaction) > 0;
    }

    public async Task<bool> DeleteReminderAsync(long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync("DELETE FROM client_reminder WHERE id = @Id", new { Id = id }, db.Transaction) > 0;
    }
}
