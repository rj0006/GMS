using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class ClientGymRepository(IClientDbSession db)
{
    public async Task<IEnumerable<ClientGymRow>> ListAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<ClientGymRow>("SELECT * FROM client_gyms()", transaction: db.Transaction);
    }

    public async Task<ClientActionRow> CheckInAsync(string code)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<ClientActionRow>("SELECT * FROM client_check_in(@Code)", new { Code = code }, db.Transaction);
    }

    public async Task<ClientActionRow> EnquireAsync(string code)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleAsync<ClientActionRow>("SELECT * FROM client_enquire(@Code)", new { Code = code }, db.Transaction);
    }

    public async Task<bool> SetConsentAsync(long tenantId, bool share)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>("SELECT client_set_consent(@TenantId, @Share)", new { TenantId = tenantId, Share = share }, db.Transaction);
    }
}
