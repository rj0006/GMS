using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api.Client;

[Authorize(Policy = AppClaims.ClientPolicy)]
public abstract class ClientApiControllerBase : ApiControllerBase;

[Route("api/client/me")]
public class ClientMeController(ClientRepository clients, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var me = await clients.GetAsync();
        return me == null ? NotFoundReply("Account not found.") : Ok(ApiResponse.Ok(me));
    }

    [HttpPut]
    public async Task<IActionResult> Update(ClientProfileRequest req)
    {
        await clients.UpdateAsync(req);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(await clients.GetAsync(), "Profile saved."));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete()
    {
        await clients.DeleteAsync();
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Your account and personal data have been deleted."));
    }
}

[Route("api/client/gyms")]
public class ClientGymsController(ClientGymRepository gyms, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(ApiResponse.Ok(await gyms.ListAsync()));

    [HttpPost("check-in")]
    public async Task<IActionResult> CheckIn(ClientCodeRequest req)
    {
        var result = await gyms.CheckInAsync(req.Code);
        if (result.Status != "OK")
            return BadRequest(ApiResponse.Fail(result.Message ?? "Check-in failed."));
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { gymName = result.GymName }, result.Message));
    }

    [HttpPost("enquire")]
    public async Task<IActionResult> Enquire(ClientCodeRequest req)
    {
        var result = await gyms.EnquireAsync(req.Code);
        switch (result.Status)
        {
            case "INVALID":
                return BadRequest(ApiResponse.Fail("This QR code is not valid."));
            case "MEMBER":
                return BadRequest(ApiResponse.Fail($"You are already a member of {result.GymName}."));
            case "OPEN":
                return Ok(ApiResponse.Ok(new { gymName = result.GymName }, $"{result.GymName} already has your request. They will contact you."));
        }
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { gymName = result.GymName }, $"Your request was sent to {result.GymName}. They will contact you."));
    }

    [HttpPut("{tenantId:long}/consent")]
    public async Task<IActionResult> Consent(long tenantId, ClientConsentRequest req)
    {
        if (!await gyms.SetConsentAsync(tenantId, req.ShareData))
            return NotFoundReply("Gym not found.");
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(req.ShareData ? "This gym can now see your progress." : "This gym can no longer see your progress."));
    }
}

[Route("api/client/measurements")]
public class ClientMeasurementsController(ClientTrackingRepository tracking, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to) =>
        Ok(ApiResponse.Ok(await tracking.ListMeasurementsAsync(from ?? ClientClock.Today().AddDays(-365), to ?? ClientClock.Today())));

    [HttpPut]
    public async Task<IActionResult> Save(MeasurementRequest req)
    {
        var day = req.MeasuredOn ?? ClientClock.Today();
        if (req.IsEmpty)
            return BadRequest(ApiResponse.Fail("Enter at least one value."));
        if (!ClientClock.IsValidDay(day))
            return BadRequest(ApiResponse.Fail("Choose a date from the last year, not in the future."));

        var row = await tracking.SaveMeasurementAsync(day, req);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(row, "Saved."));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!await tracking.DeleteMeasurementAsync(id))
            return NotFoundReply();
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Deleted."));
    }
}

[Route("api/client/water")]
public class ClientWaterController(ClientTrackingRepository tracking, IClientDbSession db) : ClientApiControllerBase
{
    // 35 ml per kg of body weight, in steps of one glass; 2500 ml until a weight is known.
    private async Task<int> TargetAsync() =>
        await tracking.LatestWeightAsync() is decimal kg ? (int)Math.Clamp(Math.Round(kg * 35 / 250) * 250, 1500, 5000) : 2500;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] DateOnly? day)
    {
        var d = day ?? ClientClock.Today();
        return Ok(ApiResponse.Ok(new WaterDay { Day = d, Ml = await tracking.WaterMlAsync(d), TargetMl = await TargetAsync() }));
    }

    // One tap adds a glass (250 ml); a negative value takes one away.
    [HttpPost("add")]
    public async Task<IActionResult> Add(WaterAddRequest req)
    {
        var day = req.Day ?? ClientClock.Today();
        if (!ClientClock.IsValidDay(day))
            return BadRequest(ApiResponse.Fail("Choose today or an earlier date."));

        var ml = await tracking.AddWaterAsync(day, req.Ml);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new WaterDay { Day = day, Ml = ml, TargetMl = await TargetAsync() }));
    }
}

[Route("api/client/reminders")]
public class ClientRemindersController(ClientTrackingRepository tracking, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(ApiResponse.Ok(await tracking.ListRemindersAsync()));

    [HttpPost]
    public async Task<IActionResult> Add(ReminderRequest req)
    {
        var id = await tracking.InsertReminderAsync(req);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(id, "Reminder saved."));
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, ReminderRequest req)
    {
        if (!await tracking.UpdateReminderAsync(id, req))
            return NotFoundReply();
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(id, "Reminder saved."));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!await tracking.DeleteReminderAsync(id))
            return NotFoundReply();
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Deleted."));
    }
}

[Route("api/client/exercises")]
public class ClientExercisesController(ExerciseRepository exercises, ClientGymRepository gyms) : ClientApiControllerBase
{
    // With tenantId, "available" tells whether that gym has the equipment (the client must belong to the gym).
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? muscle, [FromQuery] string? slot, [FromQuery] long? tenantId)
    {
        if (tenantId != null && !(await gyms.ListAsync()).Any(g => g.TenantId == tenantId))
            return NotFoundReply("Gym not found.");
        return Ok(ApiResponse.Ok(await exercises.ListAsync(tenantId, search, muscle, slot)));
    }
}

[Route("api/client/workout-plans")]
public class ClientWorkoutPlansController(ClientWorkoutRepository plans, ClientWorkoutPlanService service) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(ApiResponse.Ok(await plans.ListAsync()));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id)
    {
        var plan = await plans.GetJsonAsync(id);
        return plan == null ? NotFoundReply("Plan not found.") : Ok(ApiResponse.Ok(plan));
    }

    [HttpPost("generate")]
    public async Task<IActionResult> Generate(ClientPlanGenerateRequest req) =>
        await WithSqlRules(async () => Reply(await service.GenerateAsync(req.TenantId)));
}

[Route("api/client/workouts")]
public class ClientWorkoutsController(ClientWorkoutLogRepository logs, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to) =>
        Ok(ApiResponse.Ok(await logs.ListAsync(from ?? ClientClock.Today().AddDays(-90), to ?? ClientClock.Today())));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id)
    {
        var workout = await logs.GetAsync(id);
        return workout == null ? NotFoundReply("Workout not found.") : Ok(ApiResponse.Ok(workout));
    }

    [HttpPost]
    public async Task<IActionResult> Save(WorkoutLogRequest req)
    {
        var day = req.LoggedOn ?? ClientClock.Today();
        if (!ClientClock.IsValidDay(day))
            return BadRequest(ApiResponse.Fail("Choose a date from the last year, not in the future."));
        if (req.Sets.Any(s => s.Reps == null && s.DurationSec == null))
            return BadRequest(ApiResponse.Fail("Each set needs reps or a time."));
        if (!await logs.ExercisesExistAsync(req.Sets.Select(s => s.ExerciseId)))
            return BadRequest(ApiResponse.Fail("A set has an exercise that does not exist."));

        var (id, created) = await logs.InsertAsync(day, req);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(id, created ? "Workout saved." : "Workout was already saved."));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!await logs.DeleteAsync(id))
            return NotFoundReply("Workout not found.");
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Deleted."));
    }
}

[Route("api/client/progress")]
public class ClientProgressController(ClientWorkoutLogRepository logs) : ClientApiControllerBase
{
    [HttpGet("exercise/{exerciseId:long}")]
    public async Task<IActionResult> ExerciseHistory(long exerciseId) => Ok(ApiResponse.Ok(await logs.ExerciseHistoryAsync(exerciseId)));

    [HttpGet("records")]
    public async Task<IActionResult> Records() => Ok(ApiResponse.Ok(await logs.PersonalRecordsAsync()));

    [HttpGet("week")]
    public async Task<IActionResult> Week([FromServices] ClientRepository clients, [FromServices] ClientSummaryRepository summary) =>
        Ok(ApiResponse.Ok(await summary.WeekAsync((await clients.GetAsync())?.DaysPerWeek)));

    [HttpGet("volume")]
    public async Task<IActionResult> Volume([FromQuery] int weeks = 12) => Ok(ApiResponse.Ok(await logs.WeeklyVolumeAsync(Math.Clamp(weeks, 1, 52))));
}

[Route("api/client/foods")]
public class ClientFoodsController(FoodRepository foods) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? diet) =>
        Ok(ApiResponse.Ok(await foods.ListAsync(search, category, diet)));
}

[Route("api/client/diet")]
public class ClientDietController(ClientTargetsService targets) : ClientApiControllerBase
{
    [HttpGet("targets")]
    public async Task<IActionResult> Targets()
    {
        var (result, error) = await targets.GetAsync();
        return result == null ? BadRequest(ApiResponse.Fail(error!)) : Ok(ApiResponse.Ok(result));
    }
}

[Route("api/client/diet-plans")]
public class ClientDietPlansController(ClientDietPlanRepository plans, ClientDietPlanService service) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(ApiResponse.Ok(await plans.ListAsync()));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id)
    {
        var plan = await plans.GetJsonAsync(id);
        return plan == null ? NotFoundReply("Plan not found.") : Ok(ApiResponse.Ok(plan));
    }

    [HttpPost("generate")]
    public async Task<IActionResult> Generate(ClientPlanGenerateRequest req) =>
        await WithSqlRules(async () => Reply(await service.GenerateAsync(req.TenantId)));
}

[Route("api/client/meals")]
public class ClientMealsController(
    ClientMealRepository meals, ClientDietPlanRepository plans, ClientTargetsService dietTargets, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Day([FromQuery] DateOnly? day)
    {
        var d = day ?? ClientClock.Today();
        var list = await meals.ListDayAsync(d);
        return Ok(ApiResponse.Ok(new MealDayResponse
        {
            Day = d, Meals = list,
            Totals = new NutrientTotals
            {
                Kcal = list.Sum(m => m.Items.Sum(i => i.Kcal)), ProteinG = list.Sum(m => m.Items.Sum(i => i.ProteinG)),
                CarbsG = list.Sum(m => m.Items.Sum(i => i.CarbsG)), FatG = list.Sum(m => m.Items.Sum(i => i.FatG))
            },
            Targets = (await dietTargets.GetAsync()).Targets
        }));
    }

    [HttpGet("daily")]
    public async Task<IActionResult> Daily([FromQuery] int days = 7) =>
        Ok(ApiResponse.Ok(await meals.DailyAsync(ClientClock.Today().AddDays(-(Math.Clamp(days, 1, 90) - 1)), ClientClock.Today())));

    [HttpPost]
    public async Task<IActionResult> Save(MealLogRequest req)
    {
        var day = req.LoggedOn ?? ClientClock.Today();
        if (!ClientClock.IsValidDay(day))
            return BadRequest(ApiResponse.Fail("Choose a date from the last year, not in the future."));

        var items = new List<MealItemSnapshot>();
        if (req.PlanId != null && req.PlannedMealId != null)
        {
            var plan = await plans.GetJsonAsync(req.PlanId.Value);
            var meal = plan?.GetProperty("meals").EnumerateArray().FirstOrDefault(m => m.GetProperty("id").GetInt64() == req.PlannedMealId);
            if (meal is not { ValueKind: System.Text.Json.JsonValueKind.Object })
                return NotFoundReply("Planned meal not found.");
            items.AddRange(meal.Value.GetProperty("items").EnumerateArray().Select(i => new MealItemSnapshot(
                i.GetProperty("foodId").GetInt64(), i.GetProperty("name").GetString() ?? "", i.GetProperty("servings").GetDecimal(),
                i.GetProperty("kcal").GetDecimal(), i.GetProperty("proteinG").GetDecimal(), i.GetProperty("carbsG").GetDecimal(), i.GetProperty("fatG").GetDecimal())));
        }
        else
        {
            if (req.Items.Count == 0)
                return BadRequest(ApiResponse.Fail("Add at least one food."));
            var foods = await meals.FoodsAsync(req.Items.Where(i => i.FoodId != null).Select(i => i.FoodId!.Value));
            foreach (var i in req.Items)
            {
                if (i.FoodId != null)
                {
                    if (!foods.TryGetValue(i.FoodId.Value, out var f))
                        return BadRequest(ApiResponse.Fail("A food in the list does not exist."));
                    items.Add(new MealItemSnapshot(f.Id, f.Name, i.Servings, Math.Round(f.Kcal * i.Servings, 1), Math.Round(f.ProteinG * i.Servings, 1),
                        Math.Round(f.CarbsG * i.Servings, 1), Math.Round(f.FatG * i.Servings, 1)));
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(i.Name) || i.Kcal == null)
                        return BadRequest(ApiResponse.Fail("A food that is not in the list needs a name and calories."));
                    items.Add(new MealItemSnapshot(null, i.Name.Trim(), i.Servings, i.Kcal.Value, i.ProteinG ?? 0, i.CarbsG ?? 0, i.FatG ?? 0));
                }
            }
        }

        var (id, created) = await meals.InsertAsync(day, req, items);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(id, created ? "Meal saved." : "Meal was already saved."));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!await meals.DeleteAsync(id))
            return NotFoundReply("Meal not found.");
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Deleted."));
    }
}
