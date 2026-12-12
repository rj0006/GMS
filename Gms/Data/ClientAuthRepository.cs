using Dapper;
using Npgsql;

namespace Gms.Data;

public class ClientAuthRepository(NpgsqlDataSource dataSource)
{
    public async Task<string> CreateOtpAsync(string mobile, byte[] codeHash)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<string>("SELECT client_otp_create(@Mobile, @CodeHash)", new { Mobile = mobile, CodeHash = codeHash }) ?? "LIMIT";
    }

    public async Task<ClientVerifyRow> VerifyOtpAsync(string mobile, byte[] codeHash)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.QuerySingleAsync<ClientVerifyRow>("SELECT * FROM client_otp_verify(@Mobile, @CodeHash)", new { Mobile = mobile, CodeHash = codeHash });
    }

    public async Task<string?> ContactEmailAsync(string mobile)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<string?>("SELECT client_contact_email(@Mobile)", new { Mobile = mobile });
    }

    public async Task CreateRefreshAsync(long clientId, byte[] hash, DateTime expires, string? ip, string? agent)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        await cn.ExecuteAsync("SELECT client_refresh_create(@ClientId, @Hash, @Expires, @Ip::inet, @Agent)",
            new { ClientId = clientId, Hash = hash, Expires = expires, Ip = ip, Agent = agent });
    }

    public async Task<long?> RotateRefreshAsync(byte[] oldHash, byte[] newHash, DateTime expires, string? ip, string? agent)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<long?>("SELECT client_refresh_rotate(@Old, @New, @Expires, @Ip::inet, @Agent)",
            new { Old = oldHash, New = newHash, Expires = expires, Ip = ip, Agent = agent });
    }

    public async Task RevokeRefreshAsync(byte[] hash)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        await cn.ExecuteAsync("SELECT client_refresh_revoke(@Hash)", new { Hash = hash });
    }
}

public class ClientVerifyRow
{
    public string Status { get; set; } = "";
    public long? ClientId { get; set; }
    public bool IsNew { get; set; }
}
