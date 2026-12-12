using Dapper;
using Npgsql;
using Gms.Infrastructure.Auth;

namespace Gms.Data;

public interface IClientDbSession
{
    Task<NpgsqlConnection> GetConnectionAsync();
    NpgsqlTransaction Transaction { get; }
    Task CommitAsync();
}

// The client's own data: the connection knows only app.client_id, never a gym.
public sealed class ClientDbSession(NpgsqlDataSource dataSource, ICurrentClient currentClient) : IClientDbSession, IAsyncDisposable
{
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;

    public NpgsqlTransaction Transaction =>
        _transaction ?? throw new InvalidOperationException("Call GetConnectionAsync() first.");

    public async Task<NpgsqlConnection> GetConnectionAsync()
    {
        if (_connection != null)
            return _connection;

        var clientId = currentClient.ClientId;
        var connection = await dataSource.OpenConnectionAsync();
        try
        {
            _connection = connection;
            await BeginAsync(clientId);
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
        await BeginAsync(currentClient.ClientId);
    }

    private async Task BeginAsync(long clientId)
    {
        _transaction = await _connection!.BeginTransactionAsync();
        await _connection.ExecuteAsync("SELECT set_config('app.client_id', @ClientId, true)", new { ClientId = clientId.ToString() }, _transaction);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction != null)
            await _transaction.DisposeAsync();
        if (_connection != null)
            await _connection.DisposeAsync();
    }
}
