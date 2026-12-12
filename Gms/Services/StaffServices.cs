using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

public class StaffService(IDbSession db, StaffRepository staff, ICurrentUser me)
{
    public async Task<ApiResponse<long>> SaveAsync(long? id, StaffSaveRequest req)
    {
        if (await staff.MobileExistsAsync(me.TenantId, req.Mobile, id))
            return ApiResponse.Fail<long>("A staff member with this mobile number already exists.");
        if (req.UserId != null)
        {
            if (!await staff.UserExistsAsync(me.TenantId, req.UserId.Value))
                return ApiResponse.Fail<long>("The selected user was not found.");
            if (await staff.UserLinkedAsync(me.TenantId, req.UserId.Value, id))
                return ApiResponse.Fail<long>("This user is already linked to another staff member.");
        }

        if (id == null)
            id = await staff.InsertAsync(me.TenantId, req, req.JoinDate ?? TenantClock.Today(me.TimeZone), me.UserId);
        else
        {
            var existing = await staff.GetAsync(me.TenantId, id.Value);
            if (existing == null)
                return ApiResponse.Fail<long>("Staff member not found.");
            await staff.UpdateAsync(me.TenantId, id.Value, req, req.JoinDate ?? existing.JoinDate, me.UserId);
        }

        await db.CommitAsync();
        return ApiResponse.Ok(id.Value, "Staff saved.");
    }
}

public class StaffAttendanceService(IDbSession db, StaffAttendanceRepository attendance, StaffRepository staff, ICurrentUser me)
{
    private const int GraceMinutes = 10;
    private const int MinMinutesBeforeCheckOut = 5;

    private TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(me.TimeZone);

    private DateTime ToUtc(DateOnly day, string time) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.ToDateTime(TimeOnly.Parse(time)), DateTimeKind.Unspecified), Zone);

    private int LateMinutes(DateTime checkInUtc, string? shiftStart)
    {
        if (shiftStart == null)
            return 0;
        var local = TimeZoneInfo.ConvertTimeFromUtc(checkInUtc, Zone);
        var minutes = (int)(local.TimeOfDay - TimeOnly.Parse(shiftStart).ToTimeSpan()).TotalMinutes;
        return minutes > GraceMinutes ? minutes : 0;
    }

    public async Task<ApiResponse<StaffScanResult>> CheckInAsync(long staffId, string method)
    {
        var today = TenantClock.Today(me.TimeZone);
        var row = await attendance.GetAsync(me.TenantId, staffId, today);
        if (row == null)
            return ApiResponse.Fail<StaffScanResult>("Staff member not found.");
        if (row.AttendanceId != null)
            return ApiResponse.Fail<StaffScanResult>("Already checked in today.");

        var now = DateTime.UtcNow;
        await attendance.InsertAsync(me.TenantId, staffId, today, now, null, LateMinutes(now, row.ShiftStart), method, null, me.UserId);
        await db.CommitAsync();
        return ApiResponse.Ok(new StaffScanResult { Name = row.Name, Action = "IN", At = now }, "Checked in.");
    }

    public async Task<ApiResponse<StaffScanResult>> CheckOutAsync(long staffId)
    {
        var today = TenantClock.Today(me.TimeZone);
        var row = await attendance.GetAsync(me.TenantId, staffId, today);
        if (row?.AttendanceId == null)
            return ApiResponse.Fail<StaffScanResult>("Not checked in today.");
        if (row.CheckOut != null)
            return ApiResponse.Fail<StaffScanResult>("Already checked out today.");

        var now = DateTime.UtcNow;
        await attendance.CheckOutAsync(me.TenantId, row.AttendanceId.Value, now, me.UserId);
        await db.CommitAsync();
        return ApiResponse.Ok(new StaffScanResult { Name = row.Name, Action = "OUT", At = now }, "Checked out.");
    }

    // The first scan of the day checks in, the next one checks out.
    public async Task<ApiResponse<StaffScanResult>> ScanAsync(string code)
    {
        if (!string.Equals(code, await attendance.GetTokenAsync(me.TenantId), StringComparison.Ordinal))
            return ApiResponse.Fail<StaffScanResult>("This QR code is not valid. Ask your manager for the current code.");

        var mine = await staff.GetByUserAsync(me.TenantId, me.UserId);
        if (mine == null)
            return ApiResponse.Fail<StaffScanResult>("Your login is not linked to a staff member. Ask your manager to link it.");

        var today = TenantClock.Today(me.TimeZone);
        var row = await attendance.GetAsync(me.TenantId, mine.Id, today);
        if (row?.AttendanceId == null)
            return await CheckInAsync(mine.Id, "QR");
        if (row.CheckOut != null)
            return ApiResponse.Fail<StaffScanResult>($"You already checked out today at {TimeZoneInfo.ConvertTimeFromUtc(row.CheckOut.Value, Zone):hh:mm tt}.");
        if (DateTime.UtcNow - row.CheckIn < TimeSpan.FromMinutes(MinMinutesBeforeCheckOut))
            return ApiResponse.Fail<StaffScanResult>($"You checked in at {TimeZoneInfo.ConvertTimeFromUtc(row.CheckIn!.Value, Zone):hh:mm tt}.");
        return await CheckOutAsync(mine.Id);
    }

    public async Task<ApiResponse<long>> SaveManualAsync(StaffAttendanceEditRequest req)
    {
        var staffId = req.StaffId!.Value;
        var day = req.WorkDate!.Value;
        if (day > TenantClock.Today(me.TimeZone))
            return ApiResponse.Fail<long>("The date cannot be in the future.");

        var row = await attendance.GetAsync(me.TenantId, staffId, day);
        if (row == null)
            return ApiResponse.Fail<long>("Staff member not found.");

        var checkIn = ToUtc(day, req.CheckIn);
        DateTime? checkOut = req.CheckOut == null ? null : ToUtc(day, req.CheckOut);
        if (checkOut != null && checkOut <= checkIn)
            return ApiResponse.Fail<long>("Check-out must be after check-in.");

        var late = LateMinutes(checkIn, row.ShiftStart);
        if (row.AttendanceId == null)
            await attendance.InsertAsync(me.TenantId, staffId, day, checkIn, checkOut, late, "MANUAL", req.Note, me.UserId);
        else
            await attendance.UpdateAsync(me.TenantId, row.AttendanceId.Value, checkIn, checkOut, late, req.Note, me.UserId);

        await db.CommitAsync();
        return ApiResponse.Ok(staffId, "Attendance saved.");
    }
}

public class EquipmentService(IDbSession db, EquipmentRepository equipment, ICurrentUser me)
{
    public async Task<ApiResponse<long>> SaveAsync(long? id, EquipmentSaveRequest req)
    {
        var typeId = req.EquipmentTypeId!.Value;
        if (!await equipment.TypeExistsAsync(typeId))
            return ApiResponse.Fail<long>("Choose equipment from the list.");
        if (req.UnderRepair > req.Quantity)
            return ApiResponse.Fail<long>("Under repair cannot be more than the total count.");
        if (await equipment.TypeUsedAsync(me.TenantId, typeId, id))
            return ApiResponse.Fail<long>("This equipment is already in your list. Edit its count instead.");

        if (id == null)
            id = await equipment.InsertAsync(me.TenantId, req, me.UserId);
        else
        {
            if (await equipment.GetAsync(me.TenantId, id.Value) == null)
                return ApiResponse.Fail<long>("Equipment not found.");
            await equipment.UpdateAsync(me.TenantId, id.Value, req, me.UserId);
        }

        await db.CommitAsync();
        return ApiResponse.Ok(id.Value, "Equipment saved.");
    }
}
