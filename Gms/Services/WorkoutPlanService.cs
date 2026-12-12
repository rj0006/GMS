using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

public class WorkoutPlanService(
    WorkoutPlanRepository plans, ExerciseRepository exercises, MemberRepository members, ICurrentUser me)
{
    // A template when no member is given, otherwise the member's active plan (the earlier one is archived).
    public async Task<ApiResponse<long>> GenerateAsync(PlanGenerateRequest req)
    {
        string? memberGoal = null;
        if (req.MemberId != null)
        {
            var member = await members.GetAsync(me.TenantId, req.MemberId.Value);
            if (member == null)
                return ApiResponse.Fail<long>("Member not found.");
            memberGoal = member.Goal;
        }

        var goal = req.Goal ?? memberGoal;
        if (goal == null)
            return ApiResponse.Fail<long>("Choose a goal.");

        var days = WorkoutPlanGenerator.Generate(goal, req.Level, req.DaysPerWeek, await exercises.ListAsync(me.TenantId, null, null, null));
        if (days.Count == 0)
            return ApiResponse.Fail<long>("Not enough equipment to build a plan. Add the gym's equipment first.");

        var name = string.IsNullOrWhiteSpace(req.Name) ? $"{WorkoutPlanGenerator.GoalLabel(goal)} - {days.Count} days a week" : req.Name.Trim();
        var id = await plans.SaveAsync(me.TenantId, me.UserId, req.MemberId, name, goal, req.Level, days.Count, "TRAINER", null, days);
        return ApiResponse.Ok(id, req.MemberId == null ? "Template saved." : "Plan saved for the member.");
    }
}

public class ClientWorkoutPlanService(
    WorkoutPlanRepository plans, ExerciseRepository exercises, ClientRepository clients, ClientGymRepository gyms)
{
    // The client's own plan for one gym, built from the client's profile and that gym's equipment.
    public async Task<ApiResponse<long>> GenerateAsync(long tenantId)
    {
        var profile = await clients.GetAsync();
        if (profile is not { Onboarded: true, Goal: not null, Level: not null, DaysPerWeek: not null })
            return ApiResponse.Fail<long>("Please complete your profile first.");

        var gym = (await gyms.ListAsync()).FirstOrDefault(g => g.TenantId == tenantId && g.IsActive);
        if (gym == null)
            return ApiResponse.Fail<long>("You are not a member of this gym.");

        var days = WorkoutPlanGenerator.Generate(profile.Goal, profile.Level, profile.DaysPerWeek.Value, await exercises.ListAsync(tenantId, null, null, null));
        if (days.Count == 0)
            return ApiResponse.Fail<long>("This gym has not listed enough equipment for a plan yet.");

        var name = $"{WorkoutPlanGenerator.GoalLabel(profile.Goal)} - {days.Count} days a week";
        var id = await plans.SaveAsync(tenantId, null, gym.MemberId, name, profile.Goal, profile.Level, days.Count, "CLIENT", null, days);
        return ApiResponse.Ok(id, "Your plan is ready.");
    }
}
