using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class LeadRepository(IDbSession db)
{
    private const string Columns =
        """
        l.id, l.name, l.mobile, l.email, l.source, l.status, l.notes, l.follow_up_on, l.trial_on,
        l.assigned_to, s.name AS assigned_name, l.converted_member_id, l.created_at
        """;

    private const string From = "lead l LEFT JOIN staff s ON s.tenant_id = l.tenant_id AND s.id = l.assigned_to";

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "l.name", ["status"] = "l.status", ["followUpOn"] = "l.follow_up_on", ["createdAt"] = "l.created_at", ["assignedName"] = "s.name"
    };

    // view: OPEN (default), DUE (open and follow-up date reached, any age), WON, LOST, ALL. Other views use the created date range.
    public Task<PagedResponse<LeadRow>> ListAsync(long tenantId, PagedRequest req, string? view, DateOnly today, string timeZone) =>
        db.QueryPagedAsync<LeadRow>(
            select: Columns, from: From,
            baseWhere: """
                l.tenant_id = @TenantId
                AND CASE @View
                      WHEN 'DUE'  THEN l.status IN ('NEW', 'CONTACTED', 'TRIAL') AND l.follow_up_on <= @Today
                      WHEN 'WON'  THEN l.status = 'WON'
                      WHEN 'LOST' THEN l.status = 'LOST'
                      WHEN 'ALL'  THEN true
                      ELSE l.status IN ('NEW', 'CONTACTED', 'TRIAL') END
                AND (@View = 'DUE'
                     OR ((@FromDate::date IS NULL OR (l.created_at AT TIME ZONE @Zone)::date >= @FromDate)
                     AND (@ToDate::date IS NULL OR (l.created_at AT TIME ZONE @Zone)::date <= @ToDate)))
                """,
            searchWhere: "@Search::text IS NULL OR l.name ILIKE @Search OR l.mobile ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "l.follow_up_on") + " NULLS LAST, l.id DESC",
            req, new { TenantId = tenantId, View = (view ?? "OPEN").ToUpperInvariant(), Today = today, Zone = timeZone, req.FromDate, req.ToDate });

    public async Task<LeadRow?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<LeadRow>(
            $"SELECT {Columns} FROM {From} WHERE l.tenant_id = @TenantId AND l.id = @Id",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<IEnumerable<LeadActivityRow>> ActivityAsync(long tenantId, long leadId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<LeadActivityRow>(
            """
            SELECT a.status, a.note, a.follow_up_on, a.created_at, u.display_name AS by_name
            FROM lead_activity a LEFT JOIN app_user u ON u.tenant_id = a.tenant_id AND u.id = a.created_by
            WHERE a.tenant_id = @TenantId AND a.lead_id = @LeadId
            ORDER BY a.id DESC
            """, new { TenantId = tenantId, LeadId = leadId }, db.Transaction);
    }

    public async Task<bool> OpenMobileExistsAsync(long tenantId, string mobile, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS (SELECT 1 FROM lead WHERE tenant_id = @TenantId AND mobile = @Mobile
                           AND status IN ('NEW', 'CONTACTED', 'TRIAL') AND id <> coalesce(@ExceptId, 0))
            """, new { TenantId = tenantId, Mobile = mobile, ExceptId = exceptId }, db.Transaction);
    }

    public async Task<bool> StaffExistsAsync(long tenantId, long staffId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM staff WHERE tenant_id = @TenantId AND id = @StaffId AND is_active)",
            new { TenantId = tenantId, StaffId = staffId }, db.Transaction);
    }

    public async Task<IEnumerable<UserOptionRow>> StaffOptionsAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<UserOptionRow>(
            "SELECT id, name FROM staff WHERE tenant_id = @TenantId AND is_active ORDER BY name", new { TenantId = tenantId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, LeadSaveRequest req, long? assignedTo, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO lead (tenant_id, name, mobile, email, source, notes, follow_up_on, assigned_to, created_by)
            VALUES (@TenantId, @Name, @Mobile, @Email, @Source, @Notes, @FollowUpOn, @AssignedTo, @ByUserId)
            RETURNING id
            """,
            new { TenantId = tenantId, Name = req.Name.Trim(), req.Mobile, Email = Blank(req.Email), req.Source, req.Notes, req.FollowUpOn, AssignedTo = assignedTo, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, LeadSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE lead SET name = @Name, mobile = @Mobile, email = @Email, source = @Source, notes = @Notes,
                   follow_up_on = CASE WHEN status IN ('NEW', 'CONTACTED', 'TRIAL') THEN @FollowUpOn ELSE follow_up_on END,
                   assigned_to = @AssignedTo, modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id, Name = req.Name.Trim(), req.Mobile, Email = Blank(req.Email), req.Source, req.Notes, req.FollowUpOn, req.AssignedTo, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task FollowUpAsync(long tenantId, long id, LeadFollowUpRequest req, DateOnly? followUpOn, DateOnly? trialOn, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE lead SET status = @Status, follow_up_on = @FollowUpOn, trial_on = @TrialOn, modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id;
            INSERT INTO lead_activity (tenant_id, lead_id, status, note, follow_up_on, created_by)
            VALUES (@TenantId, @Id, @Status, @Note, @FollowUpOn, @ByUserId);
            """,
            new { TenantId = tenantId, Id = id, req.Status, req.Note, FollowUpOn = followUpOn, TrialOn = trialOn, ByUserId = byUserId }, db.Transaction);
    }

    public async Task MarkWonAsync(long tenantId, long id, long memberId, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE lead SET status = 'WON', follow_up_on = NULL, converted_member_id = @MemberId, converted_at = now(),
                   modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id;
            INSERT INTO lead_activity (tenant_id, lead_id, status, note, created_by)
            VALUES (@TenantId, @Id, 'WON', 'Joined as a member.', @ByUserId);
            """,
            new { TenantId = tenantId, Id = id, MemberId = memberId, ByUserId = byUserId }, db.Transaction);
    }

    public async Task<IEnumerable<LeadSummaryRow>> SummaryAsync(long tenantId, DateOnly? from, DateOnly? to, string timeZone)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<LeadSummaryRow>(
            """
            SELECT coalesce(s.name, 'Not assigned') AS name, count(*)::int AS total,
                   count(*) FILTER (WHERE l.status = 'WON')::int AS won,
                   count(*) FILTER (WHERE l.status = 'LOST')::int AS lost,
                   count(*) FILTER (WHERE l.status IN ('NEW', 'CONTACTED', 'TRIAL'))::int AS open
            FROM lead l LEFT JOIN staff s ON s.tenant_id = l.tenant_id AND s.id = l.assigned_to
            WHERE l.tenant_id = @TenantId
              AND (@From::date IS NULL OR (l.created_at AT TIME ZONE @Zone)::date >= @From)
              AND (@To::date IS NULL OR (l.created_at AT TIME ZONE @Zone)::date <= @To)
            GROUP BY s.name ORDER BY count(*) DESC, s.name
            """, new { TenantId = tenantId, From = from, To = to, Zone = timeZone }, db.Transaction);
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
