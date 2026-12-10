using Dapper;
using Gms.Models.Entities;

namespace Gms.Data;

public class LookupRepository(IDbSession db)
{
    public async Task<IEnumerable<MenuItem>> ListMenuItemsAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<MenuItem>(
            "SELECT id, parent_id, title, icon, url, module_id, sort_order FROM menu_item WHERE is_active ORDER BY sort_order, id",
            transaction: db.Transaction);
    }

    public async Task<IEnumerable<Module>> ListModulesAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<Module>(
            "SELECT id, code, name, parent_id, sort_order FROM module WHERE is_active ORDER BY sort_order, id",
            transaction: db.Transaction);
    }

    public async Task<CompanyInfo?> GetCompanyAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<CompanyInfo>(
            "SELECT display_name, time_zone, logo_path FROM company_profile WHERE tenant_id = @TenantId",
            new { TenantId = tenantId }, db.Transaction);
    }
}

public class CompanyInfo
{
    public string DisplayName { get; set; } = "";
    public string TimeZone { get; set; } = "Asia/Kolkata";
    public string? LogoPath { get; set; }
}
