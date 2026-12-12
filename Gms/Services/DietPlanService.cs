using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

public class DietPlanService(DietPlanRepository plans, FoodRepository foods, MemberRepository members, ICurrentUser me)
{
    public record Inputs(string Gender, int Age, decimal WeightKg, decimal HeightCm, string Goal);

    // Body details come from the request; gender, age and goal fall back to what the gym holds for the member.
    public async Task<(Inputs? Inputs, string? Error)> ResolveAsync(DietGenerateRequest req)
    {
        string? gender = req.Gender, goal = req.Goal;
        int? age = req.Age;
        if (req.MemberId != null)
        {
            var member = await members.GetAsync(me.TenantId, req.MemberId.Value);
            if (member == null)
                return (null, "Member not found.");
            gender ??= member.Gender;
            goal ??= member.Goal;
            age ??= member.BirthDate is DateOnly b ? DietCalculator.AgeOn(b, TenantClock.Today(me.TimeZone)) : null;
        }

        if (goal == null)
            return (null, "Choose a goal.");
        if (req.WeightKg == null || req.HeightCm == null)
            return (null, "Enter the weight and height.");
        if (age == null)
            return (null, "Enter the age.");
        return (new Inputs(gender ?? "M", age.Value, req.WeightKg.Value, req.HeightCm.Value, goal), null);
    }

    public async Task<ApiResponse<DietTargets>> TargetsAsync(DietGenerateRequest req)
    {
        var (inputs, error) = await ResolveAsync(req);
        return inputs == null
            ? ApiResponse.Fail<DietTargets>(error!)
            : ApiResponse.Ok(DietCalculator.Calculate(inputs.Gender, inputs.Age, inputs.WeightKg, inputs.HeightCm, inputs.Goal, req.DaysPerWeek));
    }

    // A template when no member is given, otherwise the member's active plan (the earlier one is archived).
    public async Task<ApiResponse<long>> GenerateAsync(DietGenerateRequest req)
    {
        var (inputs, error) = await ResolveAsync(req);
        if (inputs == null)
            return ApiResponse.Fail<long>(error!);

        var targets = DietCalculator.Calculate(inputs.Gender, inputs.Age, inputs.WeightKg, inputs.HeightCm, inputs.Goal, req.DaysPerWeek);
        var meals = DietPlanGenerator.Generate(targets, req.FoodType, inputs.Goal, req.Dislikes, await foods.ListAsync(null, null, null));
        if (meals.Count == 0)
            return ApiResponse.Fail<long>("No foods match the food type and dislikes.");

        var name = string.IsNullOrWhiteSpace(req.Name) ? $"{WorkoutPlanGenerator.GoalLabel(inputs.Goal)} diet - {targets.Kcal} kcal" : req.Name.Trim();
        var id = await plans.SaveAsync(me.TenantId, me.UserId, req.MemberId, name, inputs.Goal, req.FoodType, targets, "TRAINER", DietCalculator.Note, meals);
        return ApiResponse.Ok(id, req.MemberId == null ? "Template saved." : "Diet plan saved for the member.");
    }
}

public class ClientDietPlanService(
    DietPlanRepository plans, FoodRepository foods, ClientRepository clients, ClientGymRepository gyms, ClientTrackingRepository tracking)
{
    public async Task<ApiResponse<long>> GenerateAsync(long tenantId)
    {
        var profile = await clients.GetAsync();
        if (profile is not { Onboarded: true, Gender: not null, BirthDate: not null, HeightCm: not null, Goal: not null, FoodType: not null, DaysPerWeek: not null })
            return ApiResponse.Fail<long>("Please complete your profile first.");
        if (await tracking.LatestWeightAsync() is not decimal weight)
            return ApiResponse.Fail<long>("Please add your weight first.");

        var gym = (await gyms.ListAsync()).FirstOrDefault(g => g.TenantId == tenantId && g.IsActive);
        if (gym == null)
            return ApiResponse.Fail<long>("You are not a member of this gym.");

        var age = DietCalculator.AgeOn(profile.BirthDate.Value, ClientClock.Today());
        var targets = DietCalculator.Calculate(profile.Gender, age, weight, profile.HeightCm.Value, profile.Goal, profile.DaysPerWeek.Value);
        var meals = DietPlanGenerator.Generate(targets, profile.FoodType, profile.Goal, profile.Dislikes, await foods.ListAsync(null, null, null));
        if (meals.Count == 0)
            return ApiResponse.Fail<long>("No foods match your food type and dislikes.");

        var name = $"{WorkoutPlanGenerator.GoalLabel(profile.Goal)} diet - {targets.Kcal} kcal";
        var id = await plans.SaveAsync(tenantId, null, gym.MemberId, name, profile.Goal, profile.FoodType, targets, "CLIENT", DietCalculator.Note, meals);
        return ApiResponse.Ok(id, "Your diet plan is ready.");
    }
}
