using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class ClientWorkoutLogRepository(IClientDbSession db)
{
    // Returns the id and whether the workout was new (a repeated clientRef returns the first copy).
    public async Task<(long Id, bool Created)> InsertAsync(DateOnly day, WorkoutLogRequest r)
    {
        var cn = await db.GetConnectionAsync();
        var id = await cn.ExecuteScalarAsync<long?>(
            """
            INSERT INTO client_workout_log (client_id, client_ref, logged_on, day_name, plan_id, duration_min, notes)
            VALUES (current_client_id(), @ClientRef, @Day, @DayName, @PlanId, @DurationMin, @Notes)
            ON CONFLICT (client_id, client_ref) DO NOTHING RETURNING id
            """, new { r.ClientRef, Day = day, r.DayName, r.PlanId, r.DurationMin, r.Notes }, db.Transaction);
        if (id == null)
            return (await cn.ExecuteScalarAsync<long>("SELECT id FROM client_workout_log WHERE client_ref = @ClientRef", new { r.ClientRef }, db.Transaction), false);

        await cn.ExecuteAsync(
            """
            INSERT INTO client_set_log (client_id, workout_id, exercise_id, set_no, reps, weight_kg, duration_sec)
            VALUES (current_client_id(), @WorkoutId, @ExerciseId, @SetNo, @Reps, @WeightKg, @DurationSec)
            """,
            r.Sets.Select(s => new { WorkoutId = id.Value, s.ExerciseId, s.SetNo, s.Reps, s.WeightKg, s.DurationSec }), db.Transaction);
        return (id.Value, true);
    }

    public async Task<IEnumerable<WorkoutLogRow>> ListAsync(DateOnly from, DateOnly to)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<WorkoutLogRow>(
            """
            SELECT w.id, w.logged_on, w.day_name, w.duration_min, count(s.id)::int AS set_count,
                   coalesce(sum(s.reps * s.weight_kg), 0) AS volume_kg
            FROM client_workout_log w LEFT JOIN client_set_log s ON s.client_id = w.client_id AND s.workout_id = w.id
            WHERE w.logged_on BETWEEN @From AND @To
            GROUP BY w.id ORDER BY w.logged_on DESC, w.id DESC LIMIT 200
            """, new { From = from, To = to }, db.Transaction);
    }

    public async Task<WorkoutLogDetail?> GetAsync(long id)
    {
        var cn = await db.GetConnectionAsync();
        var header = await cn.QuerySingleOrDefaultAsync<WorkoutLogDetail>(
            "SELECT id, logged_on, day_name, duration_min, notes FROM client_workout_log WHERE id = @Id", new { Id = id }, db.Transaction);
        if (header == null)
            return null;
        header.Sets = (await cn.QueryAsync<WorkoutSetRow>(
            """
            SELECT s.exercise_id, e.name AS exercise_name, s.set_no, s.reps, s.weight_kg, s.duration_sec
            FROM client_set_log s JOIN exercise e ON e.id = s.exercise_id
            WHERE s.workout_id = @Id ORDER BY s.id
            """, new { Id = id }, db.Transaction)).ToList();
        return header;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync("DELETE FROM client_workout_log WHERE id = @Id", new { Id = id }, db.Transaction) > 0;
    }

    public async Task<bool> ExercisesExistAsync(IEnumerable<long> ids)
    {
        var distinct = ids.Distinct().ToArray();
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<int>("SELECT count(*)::int FROM exercise WHERE id = ANY(@Ids)", new { Ids = distinct }, db.Transaction) == distinct.Length;
    }

    // The last five workouts that included this exercise, for "last time" in the app.
    public async Task<IEnumerable<ExerciseHistoryRow>> ExerciseHistoryAsync(long exerciseId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ExerciseHistoryRow>(
            """
            SELECT w.id AS workout_id, w.logged_on, s.set_no, s.reps, s.weight_kg, s.duration_sec
            FROM client_workout_log w JOIN client_set_log s ON s.client_id = w.client_id AND s.workout_id = w.id
            WHERE s.exercise_id = @ExerciseId
              AND w.id IN (SELECT w2.id FROM client_workout_log w2 JOIN client_set_log s2 ON s2.client_id = w2.client_id AND s2.workout_id = w2.id
                           WHERE s2.exercise_id = @ExerciseId GROUP BY w2.id, w2.logged_on ORDER BY w2.logged_on DESC, w2.id DESC LIMIT 5)
            ORDER BY w.logged_on DESC, w.id DESC, s.set_no
            """, new { ExerciseId = exerciseId }, db.Transaction);
    }

    // Best weight and best estimated one-rep max (Epley) for each exercise with weights.
    public async Task<IEnumerable<PersonalRecordRow>> PersonalRecordsAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<PersonalRecordRow>(
            """
            WITH s AS (
                SELECT s.exercise_id, s.reps, s.weight_kg, w.logged_on, s.weight_kg * (1 + s.reps / 30.0) AS e1rm
                FROM client_set_log s JOIN client_workout_log w ON w.client_id = s.client_id AND w.id = s.workout_id
                WHERE s.weight_kg > 0 AND s.reps IS NOT NULL)
            SELECT DISTINCT ON (s.exercise_id) s.exercise_id, e.name AS exercise_name, s.weight_kg AS best_weight_kg, s.reps AS best_weight_reps,
                   round(m.best_e1rm, 1) AS best_estimated_one_rep_max, s.logged_on AS achieved_on
            FROM s JOIN exercise e ON e.id = s.exercise_id
            JOIN (SELECT exercise_id, max(e1rm) AS best_e1rm FROM s GROUP BY exercise_id) m ON m.exercise_id = s.exercise_id
            ORDER BY s.exercise_id, s.weight_kg DESC, s.reps DESC, s.logged_on DESC
            """, transaction: db.Transaction);
    }

    public async Task<IEnumerable<WeeklyVolumeRow>> WeeklyVolumeAsync(int weeks)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<WeeklyVolumeRow>(
            """
            SELECT date_trunc('week', w.logged_on)::date AS week_start, count(DISTINCT w.id)::int AS workouts, count(s.id)::int AS sets,
                   coalesce(sum(s.reps * s.weight_kg), 0) AS volume_kg
            FROM client_workout_log w LEFT JOIN client_set_log s ON s.client_id = w.client_id AND s.workout_id = w.id
            WHERE w.logged_on >= date_trunc('week', @Today::date) - make_interval(weeks => @Weeks - 1)
            GROUP BY 1 ORDER BY 1
            """, new { Today = ClientToday(), Weeks = weeks }, db.Transaction);
    }

    private static DateOnly ClientToday() => Gms.Infrastructure.ClientClock.Today();
}
