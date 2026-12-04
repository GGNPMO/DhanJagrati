using System.Data;
using Microsoft.Data.SqlClient;

namespace DhanJagrati.Infrastructure.Persistence;

/// <summary>
/// One connection per request (scope) shared by all repositories, plus the transaction opened by an
/// Application service through <see cref="IUnitOfWork"/>. Repositories pass <see cref="Transaction"/> on
/// every command, so the same method works inside or outside a unit of work.
/// </summary>
public sealed class DbSession(IDbConnectionFactory factory) : IUnitOfWork, INumberSeries, IAsyncDisposable, IDisposable
{
    private SqlConnection? _connection;
    private SqlTransaction? _transaction;

    public IDbTransaction? Transaction => _transaction;

    public async Task<SqlConnection> OpenAsync(CancellationToken ct) => _connection ??= await factory.OpenAsync(ct);

    public async Task<(SqlConnection Connection, IDbTransaction? Transaction)> CurrentAsync(CancellationToken ct) =>
        (await OpenAsync(ct), _transaction);

    public async Task<ITransactionScope> BeginAsync(CancellationToken ct)
    {
        if (_transaction is not null) throw new InvalidOperationException("A transaction is already open in this unit of work.");
        var connection = await OpenAsync(ct);
        _transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        return new Scope(this);
    }

    public async Task<string> NextAsync(string seriesKey, int branchId, CancellationToken ct) =>
        await SqlGuard.NextNumberAsync(await OpenAsync(ct), _transaction, seriesKey, branchId, ct);

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null) await _transaction.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _transaction = null;
        _connection = null;
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _connection?.Dispose();
        _transaction = null;
        _connection = null;
    }

    private sealed class Scope(DbSession session) : ITransactionScope
    {
        private bool _done;

        public async Task CommitAsync(CancellationToken ct)
        {
            await session._transaction!.CommitAsync(ct);
            await EndAsync();
        }

        public async Task RollbackAsync(CancellationToken ct)
        {
            if (_done) return;
            await session._transaction!.RollbackAsync(ct);
            await EndAsync();
        }

        public async ValueTask DisposeAsync()
        {
            if (_done) return;
            try { await session._transaction!.RollbackAsync(); }
            catch (InvalidOperationException) { /* connection already broken: nothing to roll back */ }
            await EndAsync();
        }

        private async Task EndAsync()
        {
            _done = true;
            if (session._transaction is not null) await session._transaction.DisposeAsync();
            session._transaction = null;
        }
    }
}
