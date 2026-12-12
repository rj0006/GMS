using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/plans")]
public class PlansApiController(PlanRepository plans, PlanService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Plans, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await plans.ListAsync(me.TenantId, req)));

    // Active plans for the member forms.
    [HttpGet("options")]
    public async Task<IActionResult> Options() => Ok(ApiResponse.Ok(await plans.ListActiveAsync(me.TenantId)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Plans, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var plan = await plans.GetAsync(me.TenantId, id);
        return plan == null ? NotFoundReply("Plan not found.") : Ok(ApiResponse.Ok(plan));
    }

    [HttpPost]
    [CheckPermission(Modules.Plans, PermissionAction.Add)]
    public async Task<IActionResult> Add(PlanSaveRequest req) => Reply(await service.SaveAsync(null, req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Plans, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, PlanSaveRequest req) => Reply(await service.SaveAsync(id, req));
}

[Route("api/members")]
public class MembersApiController(
    MemberRepository members, PaymentRepository payments, MemberService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req, [FromQuery] string? status, [FromQuery] long? trainerId) =>
        Ok(ApiResponse.Ok(await members.ListAsync(me.TenantId, req, status, trainerId, TenantClock.Today(me.TimeZone))));

    [HttpGet("trainer-options")]
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public async Task<IActionResult> TrainerOptions() => Ok(ApiResponse.Ok(await members.TrainerOptionsAsync(me.TenantId)));

    // Search-as-you-type for TG.autoComplete.
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string? q) =>
        Ok(ApiResponse.Ok(await members.SearchAsync(me.TenantId, q, 20)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var member = await members.GetAsync(me.TenantId, id);
        return member == null ? NotFoundReply("Member not found.") : Ok(ApiResponse.Ok(member));
    }

    [HttpGet("{id:long}/history")]
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public async Task<IActionResult> History(long id)
    {
        var member = await members.GetAsync(me.TenantId, id);
        if (member == null)
            return NotFoundReply("Member not found.");
        return Ok(ApiResponse.Ok(new
        {
            member,
            due = await members.GetDueAsync(me.TenantId, id),
            memberships = await members.ListMembershipsAsync(me.TenantId, id),
            payments = await payments.ListForMemberAsync(me.TenantId, id)
        }));
    }

    [HttpPost]
    [CheckPermission(Modules.Members, PermissionAction.Add)]
    public async Task<IActionResult> Add(MemberJoinRequest req) => Reply(await service.JoinAsync(req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Members, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, MemberSaveRequest req) => Reply(await service.UpdateAsync(id, req));

    [HttpPost("{id:long}/renew")]
    [CheckPermission(Modules.Members, PermissionAction.Edit)]
    public async Task<IActionResult> Renew(long id, RenewRequest req) => Reply(await service.RenewAsync(id, req));

    [HttpPost("{id:long}/pay")]
    [CheckPermission(Modules.Payments, PermissionAction.Add)]
    public async Task<IActionResult> Pay(long id, PayRequest req) => Reply(await service.PayAsync(id, req));
}

[Route("api/payments")]
public class PaymentsApiController(PaymentRepository payments, IDbSession db, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Payments, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await payments.ListAsync(me.TenantId, req)));

    [HttpPost("{id:long}/cancel")]
    [CheckPermission(Modules.Payments, PermissionAction.Delete)]
    public async Task<IActionResult> Cancel(long id)
    {
        if (!await payments.CancelAsync(me.TenantId, id, me.UserId))
            return NotFoundReply("Payment not found or already cancelled.");
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Payment cancelled."));
    }
}

[Route("api/attendance")]
public class AttendanceApiController(AttendanceRepository attendance, AttendanceService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Attendance, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await attendance.ListAsync(me.TenantId, req, me.TimeZone)));

    [HttpPost("check-in")]
    [CheckPermission(Modules.Attendance, PermissionAction.Add)]
    public async Task<IActionResult> CheckIn(CheckInRequest req) => Reply(await service.CheckInAsync(req.MemberId));
}

// One endpoint per widget, so each card loads and fails on its own.
[Route("api/dashboard")]
[CheckPermission(Modules.Dashboard, PermissionAction.View)]
public class DashboardApiController(DashboardRepository dashboard, ICurrentUser me) : ApiControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary() =>
        Ok(ApiResponse.Ok(await dashboard.GetSummaryAsync(me.TenantId, TenantClock.Today(me.TimeZone), me.TimeZone)));

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring() =>
        Ok(ApiResponse.Ok(await dashboard.ListExpiringAsync(me.TenantId, TenantClock.Today(me.TimeZone))));

    [HttpGet("dues")]
    public async Task<IActionResult> Dues() => Ok(ApiResponse.Ok(await dashboard.ListDuesAsync(me.TenantId)));

    [HttpGet("staff-today")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.View)]
    public async Task<IActionResult> StaffToday() =>
        Ok(ApiResponse.Ok(await dashboard.GetStaffTodayAsync(me.TenantId, TenantClock.Today(me.TimeZone))));

    [HttpGet("leads-due")]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> LeadsDue() =>
        Ok(ApiResponse.Ok(await dashboard.GetLeadsDueAsync(me.TenantId, TenantClock.Today(me.TimeZone))));

    [HttpGet("absent")]
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public async Task<IActionResult> Absent() =>
        Ok(ApiResponse.Ok(await dashboard.ListAbsentAsync(me.TenantId, TenantClock.Today(me.TimeZone), me.TimeZone)));
}
