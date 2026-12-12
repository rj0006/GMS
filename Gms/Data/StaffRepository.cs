using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class StaffRepository(IDbSession db)
{
    private const string Columns =
        """
        s.id, s.name, s.mobile, s.designation, s.salary_type, s.salary_amount,
        to_char(s.shift_start, 'HH24:MI') AS shift_start, to_char(s.shift_end, 'HH24:MI') AS shift_end,
        s.join_date, s.user_id, u.login AS user_login, s.is_active
        """;

    private const string From = "staff s LEFT JOIN app_user u ON u.tenant_id = s.tenant_id AND u.id = s.user_id";

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "s.name", ["designation"] = "s.designation", ["joinDate"] = "s.join_date", ["isActive"] = "s.is_active"
    };

    public Task<PagedResponse<StaffRow>> ListAsync(long tenantId, PagedRequest req) =>
        db.QueryPagedAsync<StaffRow>(
            select: Columns, from: From,
            baseWhere: "s.tenant_id = @TenantId",
            searchWhere: "@Search::text IS NULL OR s.name ILIKE @Search OR s.mobile ILIKE @Search OR s.designation ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "s.name") + ", s.id",
            req, new { TenantId = tenantId });

    public async Task<StaffRow?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<StaffRow>(
            $"SELECT {Columns} FROM {From} WHERE s.tenant_id = @TenantId AND s.id = @Id",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<StaffRow?> GetByUserAsync(long tenantId, long userId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<StaffRow>(
            $"SELECT {Columns} FROM {From} WHERE s.tenant_id = @TenantId AND s.user_id = @UserId AND s.is_active",
            new { TenantId = tenantId, UserId = userId }, db.Transaction);
    }

    public async Task<bool> MobileExistsAsync(long tenantId, string mobile, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM staff WHERE tenant_id = @TenantId AND mobile = @Mobile AND id <> coalesce(@ExceptId, 0))",
            new { TenantId = tenantId, Mobile = mobile, ExceptId = exceptId }, db.Transaction);
    }

    public async Task<bool> UserLinkedAsync(long tenantId, long userId, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM staff WHERE tenant_id = @TenantId AND user_id = @UserId AND id <> coalesce(@ExceptId, 0))",
            new { TenantId = tenantId, UserId = userId, ExceptId = exceptId }, db.Transaction);
    }

    public async Task<bool> UserExistsAsync(long tenantId, long userId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM app_user WHERE tenant_id = @TenantId AND id = @UserId)",
            new { TenantId = tenantId, UserId = userId }, db.Transaction);
    }

    public async Task<IEnumerable<UserOptionRow>> UserOptionsAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<UserOptionRow>(
            """
            SELECT u.id, u.display_name || ' (' || u.login || ')' AS name
            FROM app_user u
            WHERE u.tenant_id = @TenantId AND u.is_active
            ORDER BY u.display_name
            """, new { TenantId = tenantId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, StaffSaveRequest req, DateOnly joinDate, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO staff (tenant_id, name, mobile, designation, salary_type, salary_amount, shift_start, shift_end, join_date, user_id, is_active, created_by)
            VALUES (@TenantId, @Name, @Mobile, @Designation, @SalaryType, @SalaryAmount, @ShiftStart::time, @ShiftEnd::time, @JoinDate, @UserId, @IsActive, @ByUserId)
            RETURNING id
            """, Params(tenantId, req, joinDate, byUserId, null), db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, StaffSaveRequest req, DateOnly joinDate, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE staff SET name = @Name, mobile = @Mobile, designation = @Designation, salary_type = @SalaryType,
                   salary_amount = @SalaryAmount, shift_start = @ShiftStart::time, shift_end = @ShiftEnd::time,
                   join_date = @JoinDate, user_id = @UserId, is_active = @IsActive, modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id
            """, Params(tenantId, req, joinDate, byUserId, id), db.Transaction);
    }

    private static object Params(long tenantId, StaffSaveRequest req, DateOnly joinDate, long byUserId, long? id) => new
    {
        TenantId = tenantId, Id = id, Name = req.Name.Trim(), req.Mobile, Designation = req.Designation.Trim(), req.SalaryType,
        SalaryAmount = req.SalaryType == null ? null : req.SalaryAmount, req.ShiftStart, req.ShiftEnd, JoinDate = joinDate,
        req.UserId, req.IsActive, ByUserId = byUserId
    };
}

public class StaffAttendanceRepository(IDbSession db)
{
    public async Task<IEnumerable<StaffDayRow>> ListDayAsync(long tenantId, DateOnly day)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<StaffDayRow>(
            """
            SELECT s.id AS staff_id, s.name, s.designation, to_char(s.shift_start, 'HH24:MI') AS shift_start,
                   a.id AS attendance_id, a.check_in, a.check_out, coalesce(a.late_minutes, 0) AS late_minutes, a.method, a.note
            FROM staff s
            LEFT JOIN staff_attendance a ON a.tenant_id = s.tenant_id AND a.staff_id = s.id AND a.work_date = @Day
            WHERE s.tenant_id = @TenantId AND (s.is_active AND s.join_date <= @Day OR a.id IS NOT NULL)
            ORDER BY s.name, s.id
            """, new { TenantId = tenantId, Day = day }, db.Transaction);
    }

    public async Task<StaffDayRow?> GetAsync(long tenantId, long staffId, DateOnly day)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<StaffDayRow>(
            """
            SELECT s.id AS staff_id, s.name, s.designation, to_char(s.shift_start, 'HH24:MI') AS shift_start,
                   a.id AS attendance_id, a.check_in, a.check_out, coalesce(a.late_minutes, 0) AS late_minutes, a.method, a.note
            FROM staff s
            LEFT JOIN staff_attendance a ON a.tenant_id = s.tenant_id AND a.staff_id = s.id AND a.work_date = @Day
            WHERE s.tenant_id = @TenantId AND s.id = @StaffId
            """, new { TenantId = tenantId, StaffId = staffId, Day = day }, db.Transaction);
    }

    public async Task InsertAsync(long tenantId, long staffId, DateOnly day, DateTime checkIn, DateTime? checkOut, int late, string method, string? note, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            INSERT INTO staff_attendance (tenant_id, staff_id, work_date, check_in, check_out, late_minutes, method, note, created_by)
            VALUES (@TenantId, @StaffId, @Day, @CheckIn, @CheckOut, @Late, @Method, @Note, @ByUserId)
            """,
            new { TenantId = tenantId, StaffId = staffId, Day = day, CheckIn = checkIn, CheckOut = checkOut, Late = late, Method = method, Note = note, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, DateTime checkIn, DateTime? checkOut, int late, string? note, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE staff_attendance SET check_in = @CheckIn, check_out = @CheckOut, late_minutes = @Late, note = @Note,
                   modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id, CheckIn = checkIn, CheckOut = checkOut, Late = late, Note = note, ByUserId = byUserId }, db.Transaction);
    }

    public async Task CheckOutAsync(long tenantId, long id, DateTime checkOut, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            "UPDATE staff_attendance SET check_out = @CheckOut, modified_by = @ByUserId, modified_at = now() WHERE tenant_id = @TenantId AND id = @Id",
            new { TenantId = tenantId, Id = id, CheckOut = checkOut, ByUserId = byUserId }, db.Transaction);
    }

    public async Task<(IEnumerable<StaffMonthStaff> Staff, IEnumerable<StaffMonthRow> Rows)> MonthAsync(long tenantId, DateOnly first, DateOnly last)
    {
        var cn = await db.GetConnectionAsync();
        var staff = await cn.QueryAsync<StaffMonthStaff>(
            """
            SELECT s.id, s.name, s.designation, s.join_date FROM staff s
            WHERE s.tenant_id = @TenantId AND s.join_date <= @Last
              AND (s.is_active OR EXISTS (SELECT 1 FROM staff_attendance a WHERE a.tenant_id = s.tenant_id AND a.staff_id = s.id AND a.work_date BETWEEN @First AND @Last))
            ORDER BY s.name, s.id
            """, new { TenantId = tenantId, First = first, Last = last }, db.Transaction);
        var rows = await cn.QueryAsync<StaffMonthRow>(
            """
            SELECT staff_id, work_date, check_in, check_out, late_minutes FROM staff_attendance
            WHERE tenant_id = @TenantId AND work_date BETWEEN @First AND @Last
            """, new { TenantId = tenantId, First = first, Last = last }, db.Transaction);
        return (staff, rows);
    }

    public async Task<string> GetTokenAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<string>(
            "SELECT staff_qr_token FROM company_profile WHERE tenant_id = @TenantId", new { TenantId = tenantId }, db.Transaction) ?? "";
    }

    public async Task<string> NewTokenAsync(long tenantId, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<string>(
            """
            UPDATE company_profile SET staff_qr_token = replace(gen_random_uuid()::text, '-', ''), modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId RETURNING staff_qr_token
            """, new { TenantId = tenantId, ByUserId = byUserId }, db.Transaction) ?? "";
    }
}
