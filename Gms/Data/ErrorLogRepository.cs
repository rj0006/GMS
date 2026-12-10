using Dapper;
using Npgsql;

namespace Gms.Data;

// Writes to error_log through log_error().
public class ErrorLogRepository(NpgsqlDataSource dataSource)
{
    public async Task LogAsync(string refCode, long? tenantId, long? userId, string? method, string? path,
        string? message, string? detail, string? ip, string? userAgent)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        await cn.ExecuteAsync(
            """
            SELECT log_error(@RefCode, @TenantId, @UserId, @Method, @Path, @Message, @Detail, @Ip, @UserAgent)
            """,
            new { RefCode = refCode, TenantId = tenantId, UserId = userId, Method = method, Path = path,
                  Message = message, Detail = detail, Ip = ip, UserAgent = userAgent });
    }
}
