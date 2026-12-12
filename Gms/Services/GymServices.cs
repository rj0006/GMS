using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

public class PlanService(IDbSession db, PlanRepository plans, ICurrentUser me)
{
    public async Task<ApiResponse<long>> SaveAsync(long? id, PlanSaveRequest req)
    {
        if (await plans.NameExistsAsync(me.TenantId, req.Name, id))
            return ApiResponse.Fail<long>("A plan with this name already exists.");

        if (id == null)
            id = await plans.InsertAsync(me.TenantId, req, me.UserId);
        else
        {
            if (await plans.GetAsync(me.TenantId, id.Value) == null)
                return ApiResponse.Fail<long>("Plan not found.");
            await plans.UpdateAsync(me.TenantId, id.Value, req, me.UserId);
        }

        await db.CommitAsync();
        return ApiResponse.Ok(id.Value, "Plan saved.");
    }
}

// Joining, renewing and paying: each action saves everything it needs in one transaction.
public class MemberService(IDbSession db, MemberRepository members, PlanRepository plans, PaymentRepository payments, ICurrentUser me)
{
    private DateOnly Today => TenantClock.Today(me.TimeZone);

    public async Task<ApiResponse<long>> JoinAsync(MemberJoinRequest req)
    {
        var result = await AddWithoutCommitAsync(req);
        if (!result.Success)
            return result;

        await db.CommitAsync();
        return ApiResponse.Ok(result.Data, "Member added.");
    }

    // The caller commits, so a lead can be marked as won in the same transaction.
    public async Task<ApiResponse<long>> AddWithoutCommitAsync(MemberJoinRequest req)
    {
        if (await members.MobileExistsAsync(me.TenantId, req.Mobile, null))
            return ApiResponse.Fail<long>("A member with this mobile number already exists.");
        if (req.PlanId == null && req.AmountPaid > 0)
            return ApiResponse.Fail<long>("Select a plan to take a payment.");
        if (req.TrainerId != null && !await members.TrainerExistsAsync(me.TenantId, req.TrainerId.Value))
            return ApiResponse.Fail<long>("Select a trainer from the list.");

        var start = req.StartDate ?? Today;
        var memberId = await members.InsertAsync(me.TenantId, req, start, me.UserId);

        if (req.PlanId is long planId)
        {
            var error = await AddMembershipAsync(memberId, planId, start, req.Discount, req.AmountPaid, req.Mode, req.ReferenceNo);
            if (error != null)
                return ApiResponse.Fail<long>(error);
        }

        return ApiResponse.Ok(memberId);
    }

    public async Task<ApiResponse<object?>> UpdateAsync(long id, MemberSaveRequest req)
    {
        if (await members.GetAsync(me.TenantId, id) == null)
            return ApiResponse.Fail("Member not found.");
        if (await members.MobileExistsAsync(me.TenantId, req.Mobile, id))
            return ApiResponse.Fail("A member with this mobile number already exists.");
        if (req.TrainerId != null && !await members.TrainerExistsAsync(me.TenantId, req.TrainerId.Value))
            return ApiResponse.Fail("Select a trainer from the list.");

        await members.UpdateAsync(me.TenantId, id, req, me.UserId);
        await db.CommitAsync();
        return ApiResponse.Ok("Member saved.");
    }

    public async Task<ApiResponse<object?>> RenewAsync(long memberId, RenewRequest req)
    {
        var member = await members.GetAsync(me.TenantId, memberId);
        if (member == null)
            return ApiResponse.Fail("Member not found.");
        if (!member.IsActive)
            return ApiResponse.Fail("This member is inactive.");

        var start = req.StartDate;
        if (start == null)
        {
            var latestEnd = await members.LatestEndDateAsync(me.TenantId, memberId);
            start = latestEnd is DateOnly end && end >= Today ? end.AddDays(1) : Today;
        }

        var error = await AddMembershipAsync(memberId, req.PlanId, start.Value, req.Discount, req.AmountPaid, req.Mode, req.ReferenceNo);
        if (error != null)
            return ApiResponse.Fail(error);

        await db.CommitAsync();
        return ApiResponse.Ok("Membership saved.");
    }

    public async Task<ApiResponse<object?>> PayAsync(long memberId, PayRequest req)
    {
        if (await members.GetAsync(me.TenantId, memberId) == null)
            return ApiResponse.Fail("Member not found.");

        var due = await members.GetDueAsync(me.TenantId, memberId);
        if (req.Amount > due)
            return ApiResponse.Fail($"The amount is more than the balance due ({due:0.00}).");

        await payments.InsertAsync(me.TenantId, memberId, null, Today, req.Amount, req.Mode, req.ReferenceNo, req.Notes, me.UserId);
        await db.CommitAsync();
        return ApiResponse.Ok("Payment saved.");
    }

    private async Task<string?> AddMembershipAsync(long memberId, long planId, DateOnly start, decimal discount,
        decimal amountPaid, string mode, string? referenceNo)
    {
        var plan = await plans.GetAsync(me.TenantId, planId);
        if (plan is not { IsActive: true })
            return "Select an active plan.";
        if (discount > plan.Price)
            return "The discount is more than the plan price.";
        var net = plan.Price - discount;
        if (amountPaid > net)
            return $"The amount paid is more than the fee ({net:0.00}).";

        var membershipId = await members.InsertMembershipAsync(
            me.TenantId, memberId, planId, start, start.AddDays(plan.DurationDays - 1), plan.Price, discount, me.UserId);

        if (amountPaid > 0)
            await payments.InsertAsync(me.TenantId, memberId, membershipId, Today, amountPaid, mode, referenceNo, null, me.UserId);
        return null;
    }
}

public class AttendanceService(IDbSession db, AttendanceRepository attendance, MemberRepository members, ICurrentUser me)
{
    public async Task<ApiResponse<object?>> CheckInAsync(long memberId)
    {
        var member = await members.GetAsync(me.TenantId, memberId);
        if (member is not { IsActive: true })
            return ApiResponse.Fail("Member not found or inactive.");

        var today = TenantClock.Today(me.TimeZone);
        var end = await members.LatestEndDateAsync(me.TenantId, memberId);
        if (end == null)
            return ApiResponse.Fail($"{member.Name} has no membership. Add a plan first.");
        if (end < today)
            return ApiResponse.Fail($"{member.Name}'s membership expired on {end:dd MMM yyyy}. Please renew.");

        if (await attendance.TodayCheckInAsync(me.TenantId, memberId, today, me.TimeZone) is DateTime last)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(last, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(me.TimeZone));
            return ApiResponse.Fail($"{member.Name} has already checked in today at {local:hh:mm tt}.");
        }

        await attendance.InsertAsync(me.TenantId, memberId, me.UserId);
        await db.CommitAsync();
        return ApiResponse.Ok($"{member.Name} checked in.");
    }
}
