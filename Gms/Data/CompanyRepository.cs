using System.ComponentModel.DataAnnotations;
using Dapper;

namespace Gms.Data;

public class GymProfile
{
    public string DisplayName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? LogoPath { get; set; }
    public bool EmailReminders { get; set; }
}

public class GymProfileRequest
{
    [Required, StringLength(150)]
    public string DisplayName { get; set; } = "";
    [RegularExpression("^[0-9]{10}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string? Phone { get; set; }
    [EmailAddress, StringLength(200)]
    public string? Email { get; set; }
    [StringLength(500)]
    public string? Address { get; set; }
    [StringLength(100)]
    public string? City { get; set; }
    public bool EmailReminders { get; set; }
}

public class CompanyRepository(IDbSession db)
{
    public async Task<GymProfile?> GetAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<GymProfile>(
            "SELECT display_name, phone, email, address, city, logo_path, email_reminders FROM company_profile WHERE tenant_id = @TenantId",
            new { TenantId = tenantId }, db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, GymProfileRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            @"UPDATE company_profile SET display_name = @DisplayName, phone = @Phone, email = @Email,
                     address = @Address, city = @City, email_reminders = @EmailReminders, modified_by = @ByUserId, modified_at = now()
              WHERE tenant_id = @TenantId",
            new { TenantId = tenantId, req.DisplayName, req.Phone, req.Email, req.Address, req.City, req.EmailReminders, ByUserId = byUserId }, db.Transaction);
    }

    public async Task<string> GetMemberQrTokenAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<string>(
            "SELECT member_qr_token FROM company_profile WHERE tenant_id = @TenantId", new { TenantId = tenantId }, db.Transaction) ?? "";
    }

    public async Task<string> NewMemberQrTokenAsync(long tenantId, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<string>(
            """
            UPDATE company_profile SET member_qr_token = replace(gen_random_uuid()::text, '-', ''), modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId RETURNING member_qr_token
            """, new { TenantId = tenantId, ByUserId = byUserId }, db.Transaction) ?? "";
    }

    // Returns the previous logo path so the caller can delete the old file.
    public async Task<string?> UpdateLogoAsync(long tenantId, string? logoPath, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        var old = await cn.QuerySingleOrDefaultAsync<string?>(
            "SELECT logo_path FROM company_profile WHERE tenant_id = @TenantId", new { TenantId = tenantId }, db.Transaction);
        await cn.ExecuteAsync(
            "UPDATE company_profile SET logo_path = @LogoPath, modified_by = @ByUserId, modified_at = now() WHERE tenant_id = @TenantId",
            new { TenantId = tenantId, LogoPath = logoPath, ByUserId = byUserId }, db.Transaction);
        return old;
    }
}
