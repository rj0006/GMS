using Dapper;
using Npgsql;
using Gms.Infrastructure.Auth;

namespace Gms.Data;

// The only way to reach tenant data.
public interface IDbSession
{
    // Opens the connection and transaction on first use.
    Task<NpgsqlConnection> GetConnectionAsync();

    // The open transaction (after GetConnectionAsync). Pass it to every Dapper call.
    NpgsqlTransaction Transaction { get; }

    // Login and token refresh only: use the tenant found by the auth lookup (call before opening).
    void UseTenant(long tenantId, long userId);

    // Commits, then starts a fresh transaction with the same settings.
    Task CommitAsync();
}

public sealed class DbSession(NpgsqlDataSource dataSource, ICurrentUser currentUser) : IDbSession, IAsyncDisposable
{
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;
    private (long TenantId, long UserId)? _override;

    public NpgsqlTransaction Transaction =>
        _transaction ?? throw new InvalidOperationException("Call GetConnectionAsync() first.");

    public void UseTenant(long tenantId, long userId)
    {
        if (_override == (tenantId, userId))
            return;
        if (_connection != null)
            throw new InvalidOperationException("The session is already open for another tenant/user.");
        _override = (tenantId, userId);
    }

    public async Task<NpgsqlConnection> GetConnectionAsync()
    {
        if (_connection != null)
            return _connection;

        // Resolve the tenant before opening anything: throws if nobody is signed in.
        var ids = _override ?? (currentUser.TenantId, currentUser.UserId);
        _override = ids;

        var connection = await dataSource.OpenConnectionAsync();
        try
        {
            _connection = connection;
            await BeginAsync();
            return connection;
        }
        catch
        {
            _connection = null;
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task CommitAsync()
    {
        if (_transaction == null)
            return;
        await _transaction.CommitAsync();
        await _transaction.DisposeAsync();
        _transaction = null;
        await BeginAsync();
    }

    private async Task BeginAsync()
    {
        _transaction = await _connection!.BeginTransactionAsync();
        await _connection.ExecuteAsync(
            "SELECT set_config('app.tenant_id', @TenantId, true), " +
            "set_config('app.user_id', @UserId, true), " +
            "set_config('app.ip_address', @Ip, true)",
            new
            {
                TenantId = _override!.Value.TenantId.ToString(),
                UserId = _override.Value.UserId.ToString(),
                Ip = currentUser.IpAddress ?? ""
            },
            _transaction);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction != null)
            await _transaction.DisposeAsync(); // rolls back if not committed
        if (_connection != null)
            await _connection.DisposeAsync();
    }
}
