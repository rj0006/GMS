using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class PlanRepository(IDbSession db)
{
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "p.name", ["durationDays"] = "p.duration_days", ["price"] = "p.price", ["isActive"] = "p.is_active"
    };

    public Task<PagedResponse<PlanRow>> ListAsync(long tenantId, PagedRequest req) =>
        db.QueryPagedAsync<PlanRow>(
            select: "p.id, p.name, p.duration_days, p.price, p.is_active",
            from: "membership_plan p",
            baseWhere: "p.tenant_id = @TenantId",
            searchWhere: "@Search::text IS NULL OR p.name ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "p.price") + ", p.id",
            req, new { TenantId = tenantId });

    public async Task<IEnumerable<PlanRow>> ListActiveAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<PlanRow>(
            "SELECT id, name, duration_days, price, is_active FROM membership_plan WHERE tenant_id = @TenantId AND is_active ORDER BY price, name",
            new { TenantId = tenantId }, db.Transaction);
    }

    public async Task<PlanRow?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<PlanRow>(
            "SELECT id, name, duration_days, price, is_active FROM membership_plan WHERE tenant_id = @TenantId AND id = @Id",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<bool> NameExistsAsync(long tenantId, string name, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM membership_plan WHERE tenant_id = @TenantId AND name = @Name::citext AND id <> coalesce(@ExceptId, 0))",
            new { TenantId = tenantId, Name = name.Trim(), ExceptId = exceptId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, PlanSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO membership_plan (tenant_id, name, duration_days, price, is_active, created_by)
            VALUES (@TenantId, @Name, @DurationDays, @Price, @IsActive, @ByUserId)
            RETURNING id
            """,
            new { TenantId = tenantId, Name = req.Name.Trim(), req.DurationDays, req.Price, req.IsActive, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, PlanSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE membership_plan
               SET name = @Name, duration_days = @DurationDays, price = @Price, is_active = @IsActive,
                   modified_by = @ByUserId, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id, Name = req.Name.Trim(), req.DurationDays, req.Price, req.IsActive, ByUserId = byUserId },
            db.Transaction);
    }
}

public class MemberRepository(IDbSession db)
{
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["memberNo"] = "m.member_no", ["name"] = "m.name", ["endDate"] = "cur.end_date", ["due"] = "bal.due"
    };

    private const string From = """
        member m
        LEFT JOIN LATERAL (
            SELECT ms.id, ms.end_date, p.name AS plan_name
            FROM membership ms JOIN membership_plan p ON p.tenant_id = ms.tenant_id AND p.id = ms.plan_id
            WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'
            ORDER BY ms.end_date DESC, ms.id DESC LIMIT 1) cur ON true
        LEFT JOIN LATERAL (
            SELECT coalesce((SELECT sum(ms.price - ms.discount) FROM membership ms
                             WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'), 0)
                 - coalesce((SELECT sum(pay.amount) FROM payment pay
                             WHERE pay.tenant_id = m.tenant_id AND pay.member_id = m.id AND NOT pay.is_cancelled), 0) AS due) bal ON true
        LEFT JOIN staff tr ON tr.tenant_id = m.tenant_id AND tr.id = m.trainer_id
        """;

    // The filter text is chosen from this list only; user text never reaches the SQL.
    private static string StatusFilter(string? status) => status switch
    {
        "ACTIVE" => "AND cur.end_date >= @Today",
        "EXPIRING" => "AND cur.end_date BETWEEN @Today AND @Soon",
        "EXPIRED" => "AND cur.end_date < @Today",
        "DUE" => "AND bal.due > 0",
        _ => ""
    };

    public Task<PagedResponse<MemberListItem>> ListAsync(long tenantId, PagedRequest req, string? status, long? trainerId, DateOnly today) =>
        db.QueryPagedAsync<MemberListItem>(
            select: """
                m.id, m.member_no, m.name, m.mobile, m.is_active, cur.plan_name, cur.end_date, bal.due, tr.name AS trainer_name,
                CASE WHEN cur.id IS NULL THEN 'NONE' WHEN cur.end_date < @Today THEN 'EXPIRED' ELSE 'ACTIVE' END AS status
                """,
            from: From,
            baseWhere: "m.tenant_id = @TenantId AND (@TrainerId::bigint IS NULL OR m.trainer_id = @TrainerId) " + StatusFilter(status),
            searchWhere: "@Search::text IS NULL OR m.name ILIKE @Search OR m.mobile ILIKE @Search OR m.member_no::text ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "m.member_no DESC") + ", m.id",
            req, new { TenantId = tenantId, TrainerId = trainerId, Today = today, Soon = today.AddDays(7) });

    public async Task<MemberDetail?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<MemberDetail>(
            """
            SELECT id, member_no, name, mobile, gender, birth_date, email, notes, join_date, is_active, trainer_id, goal
            FROM member WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<bool> MobileExistsAsync(long tenantId, string mobile, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM member WHERE tenant_id = @TenantId AND mobile = @Mobile AND id <> coalesce(@ExceptId, 0))",
            new { TenantId = tenantId, Mobile = mobile, ExceptId = exceptId }, db.Transaction);
    }

    public async Task<bool> TrainerExistsAsync(long tenantId, long staffId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM staff WHERE tenant_id = @TenantId AND id = @StaffId AND designation = 'Trainer' AND is_active)",
            new { TenantId = tenantId, StaffId = staffId }, db.Transaction);
    }

    public async Task<IEnumerable<UserOptionRow>> TrainerOptionsAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<UserOptionRow>(
            "SELECT id, name FROM staff WHERE tenant_id = @TenantId AND designation = 'Trainer' AND is_active ORDER BY name",
            new { TenantId = tenantId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, MemberSaveRequest req, DateOnly joinDate, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO member (tenant_id, member_no, name, mobile, gender, birth_date, email, notes, trainer_id, goal, join_date, is_active, created_by)
            VALUES (@TenantId, next_member_no(), @Name, @Mobile, @Gender, @BirthDate, @Email, @Notes, @TrainerId, @Goal, @JoinDate, @IsActive, @ByUserId)
            RETURNING id
            """,
            new
            {
                TenantId = tenantId, Name = req.Name.Trim(), req.Mobile, req.Gender, req.BirthDate,
                Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(), req.Notes, req.TrainerId, req.Goal,
                JoinDate = joinDate, req.IsActive, ByUserId = byUserId
            }, db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, MemberSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE member
               SET name = @Name, mobile = @Mobile, gender = @Gender, birth_date = @BirthDate, email = @Email,
                   notes = @Notes, trainer_id = @TrainerId, goal = @Goal, is_active = @IsActive, modified_by = @ByUserId, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id
            """,
            new
            {
                TenantId = tenantId, Id = id, Name = req.Name.Trim(), req.Mobile, req.Gender, req.BirthDate,
                Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(), req.Notes, req.TrainerId, req.Goal,
                req.IsActive, ByUserId = byUserId
            }, db.Transaction);
    }

    public async Task<DateOnly?> LatestEndDateAsync(long tenantId, long memberId)
    {
        var cn = await db.GetConnectionAsync();
        var end = await cn.ExecuteScalarAsync<DateTime?>(
            "SELECT max(end_date) FROM membership WHERE tenant_id = @TenantId AND member_id = @MemberId AND status = 'ACTIVE'",
            new { TenantId = tenantId, MemberId = memberId }, db.Transaction);
        return end == null ? null : DateOnly.FromDateTime(end.Value);
    }

    public async Task<decimal> GetDueAsync(long tenantId, long memberId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<decimal>(
            """
            SELECT coalesce((SELECT sum(price - discount) FROM membership
                             WHERE tenant_id = @TenantId AND member_id = @MemberId AND status = 'ACTIVE'), 0)
                 - coalesce((SELECT sum(amount) FROM payment
                             WHERE tenant_id = @TenantId AND member_id = @MemberId AND NOT is_cancelled), 0)
            """,
            new { TenantId = tenantId, MemberId = memberId }, db.Transaction);
    }

    public async Task<long> InsertMembershipAsync(long tenantId, long memberId, long planId, DateOnly start, DateOnly end,
        decimal price, decimal discount, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO membership (tenant_id, member_id, plan_id, start_date, end_date, price, discount, created_by)
            VALUES (@TenantId, @MemberId, @PlanId, @Start, @End, @Price, @Discount, @ByUserId)
            RETURNING id
            """,
            new { TenantId = tenantId, MemberId = memberId, PlanId = planId, Start = start, End = end, Price = price, Discount = discount, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task<IEnumerable<MembershipRow>> ListMembershipsAsync(long tenantId, long memberId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<MembershipRow>(
            """
            SELECT ms.id, p.name AS plan_name, ms.start_date, ms.end_date, ms.price, ms.discount
            FROM membership ms JOIN membership_plan p ON p.tenant_id = ms.tenant_id AND p.id = ms.plan_id
            WHERE ms.tenant_id = @TenantId AND ms.member_id = @MemberId AND ms.status = 'ACTIVE'
            ORDER BY ms.end_date DESC, ms.id DESC
            """,
            new { TenantId = tenantId, MemberId = memberId }, db.Transaction);
    }

    public async Task<IEnumerable<SearchItem>> SearchAsync(long tenantId, string? q, int limit)
    {
        var cn = await db.GetConnectionAsync();
        var text = string.IsNullOrWhiteSpace(q) ? null
            : "%" + q.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        return await cn.QueryAsync<SearchItem>(
            """
            SELECT id, name, 'No. ' || member_no || ' · ' || mobile AS meta
            FROM member
            WHERE tenant_id = @TenantId AND is_active
              AND (@Text::text IS NULL OR name ILIKE @Text OR mobile ILIKE @Text OR member_no::text ILIKE @Text)
            ORDER BY name LIMIT @Limit
            """,
            new { TenantId = tenantId, Text = text, Limit = Math.Clamp(limit, 1, 20) }, db.Transaction);
    }
}

public class PaymentRepository(IDbSession db)
{
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["receiptNo"] = "pay.receipt_no", ["paidOn"] = "pay.paid_on", ["memberName"] = "m.name", ["amount"] = "pay.amount"
    };

    public async Task<PagedResponse<PaymentRow>> ListAsync(long tenantId, PagedRequest req)
    {
        var page = await db.QueryPagedAsync<PaymentRow>(
            select: """
                pay.id, pay.receipt_no, pay.paid_on, pay.member_id, m.name AS member_name, m.mobile,
                pay.amount, pay.mode, pay.reference_no, pay.is_cancelled
                """,
            from: "payment pay JOIN member m ON m.tenant_id = pay.tenant_id AND m.id = pay.member_id",
            baseWhere: "pay.tenant_id = @TenantId AND (@FromDate::date IS NULL OR pay.paid_on >= @FromDate) AND (@ToDate::date IS NULL OR pay.paid_on <= @ToDate)",
            searchWhere: "@Search::text IS NULL OR m.name ILIKE @Search OR m.mobile ILIKE @Search OR pay.receipt_no::text ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "pay.receipt_no DESC") + ", pay.id",
            req, new { TenantId = tenantId, req.FromDate, req.ToDate });

        var cn = await db.GetConnectionAsync();
        var total = await cn.ExecuteScalarAsync<decimal>(
            """
            SELECT coalesce(sum(pay.amount), 0)
            FROM payment pay JOIN member m ON m.tenant_id = pay.tenant_id AND m.id = pay.member_id
            WHERE pay.tenant_id = @TenantId AND NOT pay.is_cancelled
              AND (@FromDate::date IS NULL OR pay.paid_on >= @FromDate) AND (@ToDate::date IS NULL OR pay.paid_on <= @ToDate)
              AND (@Search::text IS NULL OR m.name ILIKE @Search OR m.mobile ILIKE @Search OR pay.receipt_no::text ILIKE @Search)
            """,
            new { TenantId = tenantId, req.FromDate, req.ToDate, Search = req.SearchPattern }, db.Transaction);

        return new PagedResponse<PaymentRow>
        {
            RecordsTotal = page.RecordsTotal, RecordsFiltered = page.RecordsFiltered, Data = page.Data, Summary = new { total }
        };
    }

    public async Task<IEnumerable<PaymentRow>> ListForMemberAsync(long tenantId, long memberId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<PaymentRow>(
            """
            SELECT pay.id, pay.receipt_no, pay.paid_on, pay.member_id, m.name AS member_name, m.mobile,
                   pay.amount, pay.mode, pay.reference_no, pay.is_cancelled
            FROM payment pay JOIN member m ON m.tenant_id = pay.tenant_id AND m.id = pay.member_id
            WHERE pay.tenant_id = @TenantId AND pay.member_id = @MemberId
            ORDER BY pay.paid_on DESC, pay.id DESC
            """,
            new { TenantId = tenantId, MemberId = memberId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, long memberId, long? membershipId, DateOnly paidOn, decimal amount,
        string mode, string? referenceNo, string? notes, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO payment (tenant_id, receipt_no, member_id, membership_id, paid_on, amount, mode, reference_no, notes, created_by)
            VALUES (@TenantId, next_receipt_no(), @MemberId, @MembershipId, @PaidOn, @Amount, @Mode, @ReferenceNo, @Notes, @ByUserId)
            RETURNING id
            """,
            new { TenantId = tenantId, MemberId = memberId, MembershipId = membershipId, PaidOn = paidOn, Amount = amount, Mode = mode,
                  ReferenceNo = referenceNo, Notes = notes, ByUserId = byUserId }, db.Transaction);
    }

    public async Task<bool> CancelAsync(long tenantId, long id, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteAsync(
            "UPDATE payment SET is_cancelled = true, modified_by = @ByUserId, modified_at = now() WHERE tenant_id = @TenantId AND id = @Id AND NOT is_cancelled",
            new { TenantId = tenantId, Id = id, ByUserId = byUserId }, db.Transaction) > 0;
    }
}

public class AttendanceRepository(IDbSession db)
{
    public async Task<PagedResponse<AttendanceRow>> ListAsync(long tenantId, PagedRequest req, string timeZone) =>
        await db.QueryPagedAsync<AttendanceRow>(
            select: "a.id, a.member_id, m.member_no, m.name AS member_name, m.mobile, a.check_in",
            from: "attendance a JOIN member m ON m.tenant_id = a.tenant_id AND m.id = a.member_id",
            baseWhere: """
                a.tenant_id = @TenantId
                AND (@FromDate::date IS NULL OR (a.check_in AT TIME ZONE @Zone)::date >= @FromDate)
                AND (@ToDate::date IS NULL OR (a.check_in AT TIME ZONE @Zone)::date <= @ToDate)
                """,
            searchWhere: "@Search::text IS NULL OR m.name ILIKE @Search OR m.mobile ILIKE @Search OR m.member_no::text ILIKE @Search",
            orderBy: "a.check_in DESC, a.id DESC",
            req, new { TenantId = tenantId, req.FromDate, req.ToDate, Zone = timeZone });

    public async Task<DateTime?> TodayCheckInAsync(long tenantId, long memberId, DateOnly today, string timeZone)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<DateTime?>(
            """
            SELECT max(check_in) FROM attendance
            WHERE tenant_id = @TenantId AND member_id = @MemberId AND (check_in AT TIME ZONE @Zone)::date = @Today
            """,
            new { TenantId = tenantId, MemberId = memberId, Today = today, Zone = timeZone }, db.Transaction);
    }

    public async Task InsertAsync(long tenantId, long memberId, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            "INSERT INTO attendance (tenant_id, member_id, created_by) VALUES (@TenantId, @MemberId, @ByUserId)",
            new { TenantId = tenantId, MemberId = memberId, ByUserId = byUserId }, db.Transaction);
    }
}

public class DashboardRepository(IDbSession db)
{
    public async Task<StaffTodaySummary> GetStaffTodayAsync(long tenantId, DateOnly today)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<StaffTodaySummary>(
            """
            SELECT (SELECT count(*) FROM staff WHERE tenant_id = @TenantId AND is_active AND join_date <= @Today)::int AS total,
                   (SELECT count(*) FROM staff_attendance WHERE tenant_id = @TenantId AND work_date = @Today)::int AS present,
                   (SELECT count(*) FROM staff_attendance WHERE tenant_id = @TenantId AND work_date = @Today AND late_minutes > 0)::int AS late
            """, new { TenantId = tenantId, Today = today }, db.Transaction);
    }

    public async Task<LeadsDueSummary> GetLeadsDueAsync(long tenantId, DateOnly today)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<LeadsDueSummary>(
            """
            SELECT count(*) FILTER (WHERE follow_up_on <= @Today)::int AS due, count(*)::int AS open
            FROM lead WHERE tenant_id = @TenantId AND status IN ('NEW', 'CONTACTED', 'TRIAL')
            """, new { TenantId = tenantId, Today = today }, db.Transaction);
    }

    // Active members with a running plan who have not come for 7 days or more (or never, since joining 7 days ago).
    public async Task<IEnumerable<AbsentRow>> ListAbsentAsync(long tenantId, DateOnly today, string timeZone)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<AbsentRow>(
            """
            SELECT m.id, m.name, m.mobile, la.last_visit, count(*) OVER ()::int AS total
            FROM member m
            JOIN LATERAL (SELECT max(ms.end_date) AS end_date FROM membership ms
                          WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE') cur ON true
            LEFT JOIN LATERAL (SELECT max((a.check_in AT TIME ZONE @Zone)::date) AS last_visit FROM attendance a
                               WHERE a.tenant_id = m.tenant_id AND a.member_id = m.id) la ON true
            WHERE m.tenant_id = @TenantId AND m.is_active AND cur.end_date >= @Today
              AND m.join_date <= @Cutoff AND (la.last_visit IS NULL OR la.last_visit <= @Cutoff)
            ORDER BY coalesce(la.last_visit, m.join_date), m.id LIMIT 10
            """, new { TenantId = tenantId, Today = today, Cutoff = today.AddDays(-7), Zone = timeZone }, db.Transaction);
    }

    public async Task<DashboardSummary> GetSummaryAsync(long tenantId, DateOnly today, string timeZone)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<DashboardSummary>(
            """
            WITH cur AS (
                SELECT m.id, max(ms.end_date) AS end_date
                FROM member m LEFT JOIN membership ms
                  ON ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'
                WHERE m.tenant_id = @TenantId AND m.is_active GROUP BY m.id)
            SELECT
                (SELECT count(*) FROM cur)::int AS total_members,
                (SELECT count(*) FROM cur WHERE end_date >= @Today)::int AS active_members,
                (SELECT count(*) FROM cur WHERE end_date BETWEEN @Today AND @Soon)::int AS expiring_soon,
                (SELECT count(*) FROM cur WHERE end_date < @Today)::int AS expired,
                (SELECT count(*) FROM attendance WHERE tenant_id = @TenantId AND (check_in AT TIME ZONE @Zone)::date = @Today)::int AS today_check_ins,
                (SELECT coalesce(sum(amount), 0) FROM payment WHERE tenant_id = @TenantId AND NOT is_cancelled AND paid_on = @Today) AS today_collection,
                (SELECT coalesce(sum(amount), 0) FROM payment WHERE tenant_id = @TenantId AND NOT is_cancelled AND paid_on >= @MonthStart AND paid_on <= @Today) AS month_collection
            """,
            new { TenantId = tenantId, Today = today, Soon = today.AddDays(7), MonthStart = new DateOnly(today.Year, today.Month, 1), Zone = timeZone },
            db.Transaction);
    }

    public async Task<IEnumerable<ExpiringRow>> ListExpiringAsync(long tenantId, DateOnly today)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ExpiringRow>(
            """
            SELECT m.id, m.name, m.mobile, x.end_date, (x.end_date - @Today)::int AS days_left
            FROM member m
            JOIN LATERAL (SELECT max(ms.end_date) AS end_date FROM membership ms
                          WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE') x ON true
            WHERE m.tenant_id = @TenantId AND m.is_active AND x.end_date BETWEEN @From AND @Soon
            ORDER BY x.end_date, m.name LIMIT 10
            """,
            new { TenantId = tenantId, Today = today, From = today.AddDays(-7), Soon = today.AddDays(7) }, db.Transaction);
    }

    public async Task<IEnumerable<DueRow>> ListDuesAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<DueRow>(
            """
            SELECT m.id, m.name, m.mobile, bal.due
            FROM member m
            JOIN LATERAL (
                SELECT coalesce((SELECT sum(ms.price - ms.discount) FROM membership ms
                                 WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'), 0)
                     - coalesce((SELECT sum(pay.amount) FROM payment pay
                                 WHERE pay.tenant_id = m.tenant_id AND pay.member_id = m.id AND NOT pay.is_cancelled), 0) AS due) bal ON true
            WHERE m.tenant_id = @TenantId AND bal.due > 0
            ORDER BY bal.due DESC LIMIT 10
            """,
            new { TenantId = tenantId }, db.Transaction);
    }
}

public class DashboardSummary
{
    public int TotalMembers { get; init; }
    public int ActiveMembers { get; init; }
    public int ExpiringSoon { get; init; }
    public int Expired { get; init; }
    public int TodayCheckIns { get; init; }
    public decimal TodayCollection { get; init; }
    public decimal MonthCollection { get; init; }
}

public class ExpiringRow
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string Mobile { get; init; } = "";
    public DateOnly EndDate { get; init; }
    public int DaysLeft { get; init; }
}

public class DueRow
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string Mobile { get; init; } = "";
    public decimal Due { get; init; }
}
