using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/staff")]
public class StaffApiController(StaffRepository staff, StaffService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Staff, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await staff.ListAsync(me.TenantId, req)));

    [HttpGet("user-options")]
    [CheckPermission(Modules.Staff, PermissionAction.View)]
    public async Task<IActionResult> UserOptions() => Ok(ApiResponse.Ok(await staff.UserOptionsAsync(me.TenantId)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Staff, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var row = await staff.GetAsync(me.TenantId, id);
        return row == null ? NotFoundReply("Staff member not found.") : Ok(ApiResponse.Ok(row));
    }

    [HttpPost]
    [CheckPermission(Modules.Staff, PermissionAction.Add)]
    public async Task<IActionResult> Add(StaffSaveRequest req) => Reply(await service.SaveAsync(null, req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Staff, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, StaffSaveRequest req) => Reply(await service.SaveAsync(id, req));
}

[Route("api/staff-attendance")]
public class StaffAttendanceApiController(StaffAttendanceRepository attendance, StaffAttendanceService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet("day")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.View)]
    public async Task<IActionResult> Day([FromQuery] DateOnly? date) =>
        Ok(ApiResponse.Ok(await attendance.ListDayAsync(me.TenantId, date ?? TenantClock.Today(me.TimeZone))));

    [HttpGet("month")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.View)]
    public async Task<IActionResult> Month([FromQuery] int year, [FromQuery] int month)
    {
        if (year < 2000 || year > 2100 || month < 1 || month > 12)
            return BadRequest(ApiResponse.Fail("Choose a valid month."));
        var first = new DateOnly(year, month, 1);
        var (staff, rows) = await attendance.MonthAsync(me.TenantId, first, first.AddMonths(1).AddDays(-1));
        return Ok(ApiResponse.Ok(new { staff, rows }));
    }

    [HttpPost("check-in")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.Add)]
    public async Task<IActionResult> CheckIn(StaffActionRequest req) => Reply(await service.CheckInAsync(req.StaffId!.Value, "MANUAL"));

    [HttpPost("check-out")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.Add)]
    public async Task<IActionResult> CheckOut(StaffActionRequest req) => Reply(await service.CheckOutAsync(req.StaffId!.Value));

    [HttpPut]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.Edit)]
    public async Task<IActionResult> Save(StaffAttendanceEditRequest req) => Reply(await service.SaveManualAsync(req));

    [HttpGet("qr")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.View)]
    public async Task<IActionResult> Qr() => Ok(ApiResponse.Ok(new { url = ScanUrl(await attendance.GetTokenAsync(me.TenantId)) }));

    [HttpPost("qr/new")]
    [CheckPermission(Modules.StaffAttendance, PermissionAction.Edit)]
    public async Task<IActionResult> NewQr([FromServices] IDbSession db)
    {
        var token = await attendance.NewTokenAsync(me.TenantId, me.UserId);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { url = ScanUrl(token) }, "A new QR code is ready. Print it again."));
    }

    [HttpPost("scan")]
    public async Task<IActionResult> Scan(StaffScanRequest req) => Reply(await service.ScanAsync(req.Code));

    private string ScanUrl(string token) => $"{Request.Scheme}://{Request.Host}/StaffCheckIn?code={token}";
}

[Route("api/equipment")]
public class EquipmentApiController(EquipmentRepository equipment, EquipmentService service, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Equipment, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await equipment.ListAsync(me.TenantId, req)));

    [HttpGet("types")]
    [CheckPermission(Modules.Equipment, PermissionAction.View)]
    public async Task<IActionResult> Types() => Ok(ApiResponse.Ok(await equipment.TypesAsync()));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Equipment, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var row = await equipment.GetAsync(me.TenantId, id);
        return row == null ? NotFoundReply("Equipment not found.") : Ok(ApiResponse.Ok(row));
    }

    [HttpPost]
    [CheckPermission(Modules.Equipment, PermissionAction.Add)]
    public async Task<IActionResult> Add(EquipmentSaveRequest req) => Reply(await service.SaveAsync(null, req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Equipment, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, EquipmentSaveRequest req) => Reply(await service.SaveAsync(id, req));
}

[Route("api/leads")]
public class LeadsApiController(LeadRepository leads, LeadService service, PermissionService permissions, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req, [FromQuery] string? view) =>
        Ok(ApiResponse.Ok(await leads.ListAsync(me.TenantId, req, view, TenantClock.Today(me.TimeZone), me.TimeZone)));

    [HttpGet("summary")]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> Summary([FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate) =>
        Ok(ApiResponse.Ok(await leads.SummaryAsync(me.TenantId, fromDate, toDate, me.TimeZone)));

    [HttpGet("staff-options")]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> StaffOptions() => Ok(ApiResponse.Ok(await leads.StaffOptionsAsync(me.TenantId)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var lead = await leads.GetAsync(me.TenantId, id);
        return lead == null ? NotFoundReply("Lead not found.") : Ok(ApiResponse.Ok(lead));
    }

    [HttpGet("{id:long}/activity")]
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public async Task<IActionResult> Activity(long id) => Ok(ApiResponse.Ok(await leads.ActivityAsync(me.TenantId, id)));

    [HttpPost]
    [CheckPermission(Modules.Leads, PermissionAction.Add)]
    public async Task<IActionResult> Add(LeadSaveRequest req) => Reply(await service.SaveAsync(null, req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Leads, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, LeadSaveRequest req) => Reply(await service.SaveAsync(id, req));

    [HttpPost("{id:long}/follow-up")]
    [CheckPermission(Modules.Leads, PermissionAction.Edit)]
    public async Task<IActionResult> FollowUp(long id, LeadFollowUpRequest req) => Reply(await service.FollowUpAsync(id, req));

    [HttpPost("{id:long}/convert")]
    [CheckPermission(Modules.Leads, PermissionAction.Edit)]
    public async Task<IActionResult> Convert(long id, LeadConvertRequest req)
    {
        if (!await permissions.HasAsync(Modules.Members, PermissionAction.Add))
            return StatusCode(403, ApiResponse.Fail("You do not have permission to add members."));
        return await WithSqlRules(async () => Reply(await service.ConvertAsync(id, req)));
    }
}

[Route("api/attendance/qr")]
public class AttendanceQrController(CompanyRepository company, IDbSession db, ICurrentUser me) : ApiControllerBase
{
    private string Url(string token) => $"{Request.Scheme}://{Request.Host}/join?code={token}";

    [HttpGet]
    [CheckPermission(Modules.Attendance, PermissionAction.View)]
    public async Task<IActionResult> Get() => Ok(ApiResponse.Ok(new { url = Url(await company.GetMemberQrTokenAsync(me.TenantId)) }));

    [HttpPost("new")]
    [CheckPermission(Modules.Attendance, PermissionAction.Edit)]
    public async Task<IActionResult> New()
    {
        var token = await company.NewMemberQrTokenAsync(me.TenantId, me.UserId);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { url = Url(token) }, "A new QR code is ready. Print it again."));
    }
}

[Route("api/workout-plans")]
public class WorkoutPlansApiController(
    WorkoutPlanRepository plans, WorkoutPlanService service, ExerciseRepository exercises, ICurrentUser me) : ApiControllerBase
{
    private IActionResult NoPlan() => NotFoundReply("Plan not found.");

    [HttpGet("templates")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.View)]
    public async Task<IActionResult> Templates() => Ok(ApiResponse.Ok(await plans.ListAsync(me.TenantId, null, true)));

    [HttpGet("member/{memberId:long}")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.View)]
    public async Task<IActionResult> ForMember(long memberId)
    {
        var active = (await plans.ListAsync(me.TenantId, memberId, false)).FirstOrDefault();
        return Ok(ApiResponse.Ok(active == null ? null : await plans.GetJsonAsync(me.TenantId, active.Id)));
    }

    [HttpGet("exercises")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.View)]
    public async Task<IActionResult> Exercises([FromQuery] string? search, [FromQuery] string? muscle, [FromQuery] string? slot) =>
        Ok(ApiResponse.Ok(await exercises.ListAsync(me.TenantId, search, muscle, slot)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var plan = await plans.GetJsonAsync(me.TenantId, id);
        return plan == null ? NoPlan() : Ok(ApiResponse.Ok(plan));
    }

    [HttpPost("generate")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.Add)]
    public async Task<IActionResult> Generate(PlanGenerateRequest req) => await WithSqlRules(async () => Reply(await service.GenerateAsync(req)));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.Edit)]
    public async Task<IActionResult> UpdatePlan(long id, WorkoutPlanSaveRequest req) => await WithSqlRules(async () =>
        await plans.ReplaceAsync(me.TenantId, me.UserId, id, req.Name, req.Days)
            ? Ok(ApiResponse.Ok(id, "Plan saved."))
            : NoPlan());

    [HttpPost("{id:long}/assign")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.Add)]
    public async Task<IActionResult> Assign(long id, PlanAssignRequest req) => await WithSqlRules(async () =>
        Ok(ApiResponse.Ok(await plans.AssignAsync(me.TenantId, me.UserId, id, req.MemberId), "Plan given to the member.")));

    [HttpPost("{id:long}/archive")]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.Edit)]
    public async Task<IActionResult> Archive(long id) =>
        await plans.ArchiveAsync(me.TenantId, me.UserId, id) ? Ok(ApiResponse.Ok("Plan removed.")) : NoPlan();
}

[Route("api/members/{memberId:long}/progress")]
public class MemberProgressApiController(MemberProgressRepository progress, ICurrentUser me) : ApiControllerBase
{
    // Only what the member agreed to share in the app; the answer says when nothing is shared.
    [HttpGet]
    [CheckPermission(Modules.WorkoutPlans, PermissionAction.View)]
    public async Task<IActionResult> Get(long memberId) => Ok(ApiResponse.Ok(await progress.GetAsync(me.TenantId, memberId)));
}

[Route("api/diet-plans")]
public class DietPlansApiController(
    DietPlanRepository plans, DietPlanService service, FoodRepository foods, ICurrentUser me) : ApiControllerBase
{
    [HttpGet("templates")]
    [CheckPermission(Modules.DietPlans, PermissionAction.View)]
    public async Task<IActionResult> Templates() => Ok(ApiResponse.Ok(await plans.ListAsync(me.TenantId, null, true)));

    [HttpGet("member/{memberId:long}")]
    [CheckPermission(Modules.DietPlans, PermissionAction.View)]
    public async Task<IActionResult> ForMember(long memberId)
    {
        var active = (await plans.ListAsync(me.TenantId, memberId, false)).FirstOrDefault();
        return Ok(ApiResponse.Ok(active == null ? null : await plans.GetJsonAsync(me.TenantId, active.Id)));
    }

    [HttpGet("foods")]
    [CheckPermission(Modules.DietPlans, PermissionAction.View)]
    public async Task<IActionResult> Foods([FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? diet) =>
        Ok(ApiResponse.Ok(await foods.ListAsync(search, category, diet)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.DietPlans, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var plan = await plans.GetJsonAsync(me.TenantId, id);
        return plan == null ? NotFoundReply("Plan not found.") : Ok(ApiResponse.Ok(plan));
    }

    [HttpPost("targets")]
    [CheckPermission(Modules.DietPlans, PermissionAction.View)]
    public async Task<IActionResult> Targets(DietGenerateRequest req) => Reply(await service.TargetsAsync(req));

    [HttpPost("generate")]
    [CheckPermission(Modules.DietPlans, PermissionAction.Add)]
    public async Task<IActionResult> Generate(DietGenerateRequest req) => await WithSqlRules(async () => Reply(await service.GenerateAsync(req)));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.DietPlans, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, DietPlanSaveRequest req) => await WithSqlRules(async () =>
        await plans.ReplaceAsync(me.TenantId, me.UserId, id, req.Name, req.Meals)
            ? Ok(ApiResponse.Ok(id, "Plan saved."))
            : NotFoundReply("Plan not found."));

    [HttpPost("{id:long}/assign")]
    [CheckPermission(Modules.DietPlans, PermissionAction.Add)]
    public async Task<IActionResult> Assign(long id, PlanAssignRequest req) => await WithSqlRules(async () =>
        Ok(ApiResponse.Ok(await plans.AssignAsync(me.TenantId, me.UserId, id, req.MemberId), "Plan given to the member.")));

    [HttpPost("{id:long}/archive")]
    [CheckPermission(Modules.DietPlans, PermissionAction.Edit)]
    public async Task<IActionResult> Archive(long id) =>
        await plans.ArchiveAsync(me.TenantId, me.UserId, id) ? Ok(ApiResponse.Ok("Plan removed.")) : NotFoundReply("Plan not found.");
}
