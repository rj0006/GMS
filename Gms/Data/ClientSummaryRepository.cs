using Dapper;
using Gms.Infrastructure;
using Gms.Models.Dto;

namespace Gms.Data;

public class ClientSummaryRepository(IClientDbSession db)
{
    public async Task<WeeklySummary> WeekAsync(int? plannedDays)
    {
        var cn = await db.GetConnectionAsync();
        var today = ClientClock.Today();
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var p = new { Today = today, WeekStart = weekStart, From = today.AddDays(-6) };

        var summary = new WeeklySummary { WeekStart = weekStart, WorkoutsPlanned = plannedDays };
        summary.WorkoutsDone = await cn.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM client_workout_log WHERE logged_on BETWEEN @WeekStart AND @Today", p, db.Transaction);

        var food = await cn.QuerySingleAsync<(int Days, decimal Kcal, decimal Protein)>(
            """
            SELECT count(*)::int, coalesce(avg(kcal), 0), coalesce(avg(p), 0)
            FROM (SELECT l.logged_on, sum(i.kcal) AS kcal, sum(i.protein_g) AS p
                  FROM client_meal_log l JOIN client_meal_item i ON i.client_id = l.client_id AND i.meal_id = l.id
                  WHERE l.logged_on BETWEEN @From AND @Today GROUP BY l.logged_on) d
            """, p, db.Transaction);
        (summary.DaysLogged, summary.AvgKcal, summary.AvgProteinG) = (food.Days, Math.Round(food.Kcal), Math.Round(food.Protein, 1));

        summary.AvgWaterMl = Math.Round(await cn.ExecuteScalarAsync<decimal>(
            "SELECT coalesce(avg(ml), 0) FROM client_water_day WHERE day BETWEEN @From AND @Today AND ml > 0", p, db.Transaction));

        summary.Weight = await TrendAsync(cn, "weight_kg", today);
        summary.Waist = await TrendAsync(cn, "waist_cm", today);
        return summary;
    }

    // Column names come from the two literals above, never from the request.
    private async Task<TrendValue> TrendAsync(Npgsql.NpgsqlConnection cn, string column, DateOnly today)
    {
        var latest = await cn.QuerySingleOrDefaultAsync<(decimal Value, DateOnly On)?>(
            $"SELECT {column} AS value, measured_on AS on FROM client_measurement WHERE {column} IS NOT NULL ORDER BY measured_on DESC LIMIT 1", transaction: db.Transaction);
        var trend = new TrendValue { Latest = latest?.Value, LatestOn = latest?.On };
        if (latest == null)
            return trend;

        async Task<decimal?> At(int daysBack) => await cn.ExecuteScalarAsync<decimal?>(
            $"SELECT {column} FROM client_measurement WHERE {column} IS NOT NULL AND measured_on <= @Day ORDER BY measured_on DESC LIMIT 1",
            new { Day = today.AddDays(-daysBack) }, db.Transaction);
        trend.WeekAgo = await At(7);
        trend.MonthAgo = await At(30);
        return trend;
    }
}
