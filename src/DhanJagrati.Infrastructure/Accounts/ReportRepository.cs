using System.Data;
using Dapper;
using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Security;

namespace DhanJagrati.Infrastructure.Accounts;

public sealed class ReportRepository(DbSession db) : IAccountReports, IBranchAccess
{
    public async Task<CashBook> CashBookAsync(int branchId, DateOnly from, DateOnly to, int? cashLedgerId, int? groupLedgerId, string mode, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("acc.usp_CashBook",
            new { BranchId = branchId, FromDate = from, ToDate = to, CashLedgerId = cashLedgerId, GroupLedgerId = groupLedgerId, Mode = mode },
            commandType: CommandType.StoredProcedure, transaction: tx, cancellationToken: ct));
        var totals = await multi.ReadSingleAsync<CashBookTotals>();
        if (mode == "SUMMARY")
            return new CashBook(totals, (await multi.ReadAsync<CashBookSummaryRow>()).AsList(), []);
        return new CashBook(totals, [], (await multi.ReadAsync<CashBookDetailRow>()).AsList());
    }

    public async Task<IReadOnlyList<TrialBalanceRow>> TrialBalanceAsync(int? branchId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var rows = (await c.QueryAsync<TrialBalanceRow>(new CommandDefinition("acc.usp_TrialBalance",
            new { BranchId = branchId, FromDate = from, ToDate = to }, commandType: CommandType.StoredProcedure, transaction: tx, cancellationToken: ct))).AsList();
        var groups = await GroupNamesAsync(c, tx, ct);
        foreach (var r in rows) r.GroupName = groups.GetValueOrDefault(r.LedgerId);
        return rows;
    }

    public async Task<ProfitLoss> ProfitLossAsync(int? branchId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("acc.usp_ProfitAndLoss",
            new { BranchId = branchId, FromDate = from, ToDate = to }, commandType: CommandType.StoredProcedure, transaction: tx, cancellationToken: ct));
        var rows = (await multi.ReadAsync<StatementRow>()).AsList();
        var totals = await multi.ReadSingleAsync<ProfitLossTotals>();
        var groups = await GroupNamesAsync(c, tx, ct);
        foreach (var r in rows) r.GroupName = r.LedgerId is { } id ? groups.GetValueOrDefault(id) : null;
        return new ProfitLoss(rows, totals);
    }

    public async Task<IReadOnlyList<StatementRow>> BalanceSheetAsync(int? branchId, DateOnly asOn, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var rows = (await c.QueryAsync<StatementRow>(new CommandDefinition("acc.usp_BalanceSheet",
            new { BranchId = branchId, ToDate = asOn }, commandType: CommandType.StoredProcedure, transaction: tx, cancellationToken: ct))).AsList();
        var groups = await GroupNamesAsync(c, tx, ct);
        foreach (var r in rows) r.GroupName = r.LedgerId is { } id ? groups.GetValueOrDefault(id) : "PROFIT & LOSS";
        return rows;
    }

    public async Task<LedgerStatement> LedgerStatementAsync(int? branchId, int ledgerId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("acc.usp_LedgerStatement",
            new { BranchId = branchId, LedgerId = ledgerId, FromDate = from, ToDate = to }, commandType: CommandType.StoredProcedure, transaction: tx, cancellationToken: ct));
        var opening = await multi.ReadSingleAsync<decimal>();
        return new LedgerStatement(opening, (await multi.ReadAsync<LedgerStatementLine>()).AsList());
    }

    /// <summary>Ledger -> immediate group name (used to group report lines).</summary>
    private static async Task<Dictionary<int, string>> GroupNamesAsync(Microsoft.Data.SqlClient.SqlConnection c, System.Data.IDbTransaction? tx, CancellationToken ct) =>
        (await c.QueryAsync<(int LedgerId, string GroupName)>(new CommandDefinition("""
            SELECT l.LedgerId, g.LedgerName FROM acc.Ledger l JOIN acc.Ledger g ON g.LedgerId = l.ParentLedgerId
            """, transaction: tx, cancellationToken: ct))).ToDictionary(x => x.LedgerId, x => x.GroupName);

    public async Task<bool> CanAccessAsync(int userId, int branchId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sec.UserBranch WHERE UserId = @userId AND BranchId = @branchId", new { userId, branchId }, tx, cancellationToken: ct)) > 0;
    }
}
