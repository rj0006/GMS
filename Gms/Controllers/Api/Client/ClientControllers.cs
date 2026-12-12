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
public class ClientDietController(ClientRepository clients, ClientTrackingRepository tracking) : ClientApiControllerBase
{
    [HttpGet("targets")]
    public async Task<IActionResult> Targets()
    {
        var profile = await clients.GetAsync();
        if (profile is not { Onboarded: true, Gender: not null, BirthDate: not null, HeightCm: not null, Goal: not null, DaysPerWeek: not null })
            return BadRequest(ApiResponse.Fail("Please complete your profile first."));
        if (await tracking.LatestWeightAsync() is not decimal weight)
            return BadRequest(ApiResponse.Fail("Please add your weight first."));

        var age = DietCalculator.AgeOn(profile.BirthDate.Value, ClientClock.Today());
        var t = DietCalculator.Calculate(profile.Gender, age, weight, profile.HeightCm.Value, profile.Goal, profile.DaysPerWeek.Value);
        return Ok(ApiResponse.Ok(new DietTargetsResponse
        {
            Bmr = t.Bmr, Tdee = t.Tdee, Kcal = t.Kcal, ProteinG = t.ProteinG, CarbsG = t.CarbsG, FatG = t.FatG,
            WeightKg = weight, Note = DietCalculator.Note
        }));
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
