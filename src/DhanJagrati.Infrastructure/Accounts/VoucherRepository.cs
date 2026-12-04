using Dapper;
using DhanJagrati.Application.Accounts;

namespace DhanJagrati.Infrastructure.Accounts;

/// <summary>SQL Server implementation of <see cref="IVoucherRepository"/>.</summary>
public sealed class VoucherRepository(DbSession db) : IVoucherRepository
{

    public async Task<IReadOnlyList<VoucherListItem>> SearchAsync(int branchId, DateOnly from, DateOnly to, string? term, bool manualOnly, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<VoucherListItem>(new CommandDefinition("""
            SELECT TOP (500) v.VoucherId AS Id, v.VoucherNo, v.VoucherDate, v.VoucherType, v.PaymentMode, v.Amount, v.Narration,
                   (SELECT STRING_AGG(l.LedgerName, ', ') FROM acc.VoucherLine vl JOIN acc.Ledger l ON l.LedgerId = vl.LedgerId
                     WHERE vl.VoucherId = v.VoucherId AND vl.Debit > 0) AS DebitLedgers,
                   (SELECT STRING_AGG(l.LedgerName, ', ') FROM acc.VoucherLine vl JOIN acc.Ledger l ON l.LedgerId = vl.LedgerId
                     WHERE vl.VoucherId = v.VoucherId AND vl.Credit > 0) AS CreditLedgers,
                   v.SourceModule, v.IsCancelled
            FROM acc.Voucher v
            WHERE v.BranchId = @branchId AND v.VoucherDate BETWEEN @from AND @to
              AND (@manualOnly = 0 OR v.SourceModule IS NULL)
              AND (@term IS NULL OR v.VoucherNo LIKE @like OR v.Narration LIKE @like OR v.PayeeName LIKE @like OR v.ChequeNo LIKE @like)
            ORDER BY v.VoucherDate DESC, v.VoucherId DESC
            """, new { branchId, from, to, manualOnly, term, like = $"%{term}%" }, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<VoucherDetail?> GetAsync(int branchId, long id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("""
            SELECT v.VoucherId AS Id, v.VoucherNo, v.VoucherDate, b.BranchName, v.VoucherType, v.PaymentMode, v.ChequeNo, v.ChequeDate,
                   v.PayeeName, v.Narration, v.Amount, tb.BranchName AS TransferToBranchName, v.SanctionNo, v.SourceModule,
                   v.IsCancelled, v.CancelledAt, u.DisplayName AS CreatedByName, v.CreatedAt
            FROM acc.Voucher v
            JOIN sec.Branch b ON b.BranchId = v.BranchId
            LEFT JOIN sec.Branch tb ON tb.BranchId = v.TransferToBranchId
            LEFT JOIN sec.AppUser u ON u.UserId = v.CreatedBy
            WHERE v.VoucherId = @id AND (v.BranchId = @branchId OR v.TransferToBranchId = @branchId);

            SELECT vl.LineNumber, b.BranchName, l.LedgerName, vl.Debit, vl.Credit, vl.Narration
            FROM acc.VoucherLine vl JOIN acc.Ledger l ON l.LedgerId = vl.LedgerId JOIN sec.Branch b ON b.BranchId = vl.BranchId
            WHERE vl.VoucherId = @id ORDER BY vl.LineNumber;
            """, new { id, branchId }, transaction: tx, cancellationToken: ct));
        var voucher = await multi.ReadSingleOrDefaultAsync<VoucherDetail>();
        if (voucher is null) return null;
        voucher.Lines = (await multi.ReadAsync<VoucherLineRow>()).AsList();
        return voucher;
    }

    public async Task<long?> NavigateAsync(int branchId, Navigate direction, string? fromNo, CancellationToken ct)
    {
        var sql = direction switch
        {
            Navigate.First => "SELECT TOP (1) VoucherId FROM acc.Voucher WHERE BranchId = @branchId ORDER BY VoucherId",
            Navigate.Last => "SELECT TOP (1) VoucherId FROM acc.Voucher WHERE BranchId = @branchId ORDER BY VoucherId DESC",
            Navigate.Next => "SELECT TOP (1) VoucherId FROM acc.Voucher WHERE BranchId = @branchId AND VoucherId > (SELECT VoucherId FROM acc.Voucher WHERE VoucherNo = @from) ORDER BY VoucherId",
            _ => "SELECT TOP (1) VoucherId FROM acc.Voucher WHERE BranchId = @branchId AND VoucherId < (SELECT VoucherId FROM acc.Voucher WHERE VoucherNo = @from) ORDER BY VoucherId DESC"
        };
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteScalarAsync<long?>(new CommandDefinition(sql, new { branchId, from = fromNo ?? "" }, transaction: tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<VoucherLedger>> GetLedgersAsync(int debitLedgerId, int creditLedgerId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<VoucherLedger>(new CommandDefinition(
            "SELECT LedgerId, LedgerName, IsGroup, IsActive, CashBankType, ApplySanction FROM acc.Ledger WHERE LedgerId IN (@debitLedgerId, @creditLedgerId)",
            new { debitLedgerId, creditLedgerId }, tx, cancellationToken: ct))).AsList();
    }

    public async Task<bool> IsActiveBranchAsync(int branchId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sec.Branch WHERE BranchId = @branchId AND IsActive = 1", new { branchId }, tx, cancellationToken: ct)) > 0;
    }

    public async Task SetTransferInfoAsync(long voucherId, int? transferToBranchId, string? sanctionNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "UPDATE acc.Voucher SET TransferToBranchId = @transferToBranchId, SanctionNo = @sanctionNo WHERE VoucherId = @voucherId",
            new { transferToBranchId, sanctionNo, voucherId }, tx, cancellationToken: ct));
    }

    public async Task<VoucherCancelInfo?> LockForCancelAsync(int branchId, long id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<VoucherCancelInfo>(new CommandDefinition(
            "SELECT SourceModule, IsCancelled, TransferToBranchId, VoucherDate FROM acc.Voucher WITH (UPDLOCK) WHERE VoucherId = @id AND BranchId = @branchId",
            new { id, branchId }, tx, cancellationToken: ct));
    }
}
