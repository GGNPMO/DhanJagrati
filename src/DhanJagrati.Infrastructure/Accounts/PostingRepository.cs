using Dapper;
using DhanJagrati.Application.Accounts;
using DhanJagrati.Domain.Accounts;

namespace DhanJagrati.Infrastructure.Accounts;

public sealed class PostingRepository(DbSession db) : IPostingRepository
{
    public async Task<IReadOnlyDictionary<string, int>> LedgerMappingsAsync(CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var rows = await c.QueryAsync<(string Key, int LedgerId)>(new CommandDefinition(
            "SELECT MappingKey, LedgerId FROM acc.LedgerMapping", transaction: tx, cancellationToken: ct));
        return rows.ToDictionary(r => r.Key, r => r.LedgerId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<bool> IsDayClosedAsync(int branchId, DateOnly date, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sec.DayClosing WHERE BranchId = @branchId AND BusinessDate = @date",
            new { branchId, date }, tx, cancellationToken: ct)) > 0;
    }

    public async Task<long> InsertVoucherAsync(string voucherNo, VoucherHeader header, decimal amount, IReadOnlyList<PostingLine> lines, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var voucherId = await c.ExecuteScalarAsync<long>(new CommandDefinition("""
            INSERT acc.Voucher (VoucherNo, VoucherDate, BranchId, VoucherType, PaymentMode, ChequeNo, ChequeDate, PayeeName,
                                Narration, Amount, SourceModule, SourceId, CreatedBy)
            OUTPUT INSERTED.VoucherId
            VALUES (@voucherNo, @Date, @BranchId, @VoucherType, @PaymentMode, @ChequeNo, @ChequeDate, @PayeeName,
                    @Narration, @amount, @SourceModule, @SourceId, @UserId)
            """, new
        {
            voucherNo, header.Date, header.BranchId, header.VoucherType, header.PaymentMode, header.ChequeNo, header.ChequeDate,
            header.PayeeName, header.Narration, amount, header.SourceModule, header.SourceId, header.UserId
        }, tx, cancellationToken: ct));

        await c.ExecuteAsync(new CommandDefinition("""
            INSERT acc.VoucherLine (VoucherId, LineNumber, BranchId, LedgerId, Debit, Credit, Narration)
            VALUES (@voucherId, @LineNumber, @BranchId, @LedgerId, @Debit, @Credit, @Narration)
            """, lines.Select((l, i) => new { voucherId, LineNumber = (short)(i + 1), l.BranchId, l.LedgerId, l.Debit, l.Credit, l.Narration }),
            tx, cancellationToken: ct));
        return voucherId;
    }

    public async Task<OpenVoucher?> FindOpenVoucherAsync(long voucherId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var row = await c.QuerySingleOrDefaultAsync<VoucherRow>(new CommandDefinition(
            "SELECT BranchId, VoucherDate FROM acc.Voucher WHERE VoucherId = @voucherId AND IsCancelled = 0",
            new { voucherId }, tx, cancellationToken: ct));
        return row is null ? null : new OpenVoucher(row.BranchId, row.VoucherDate);
    }

    public async Task MarkCancelledAsync(long voucherId, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "UPDATE acc.Voucher SET IsCancelled = 1, CancelledAt = SYSUTCDATETIME(), CancelledBy = @userId WHERE VoucherId = @voucherId",
            new { voucherId, userId }, tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<CashBankLedger>> CashBankLedgersAsync(CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<CashBankLedger>(new CommandDefinition("""
            SELECT LedgerId, LedgerName, CashBankType FROM acc.Ledger
            WHERE IsGroup = 0 AND IsActive = 1 AND CashBankType IN ('C', 'B')
            ORDER BY CashBankType DESC, LedgerName
            """, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<bool> IsActiveCashBankLedgerAsync(int ledgerId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM acc.Ledger WHERE LedgerId = @ledgerId AND IsGroup = 0 AND IsActive = 1 AND CashBankType IN ('C','B')",
            new { ledgerId }, tx, cancellationToken: ct)) > 0;
    }

    private sealed class VoucherRow
    {
        public int BranchId { get; init; }
        public DateOnly VoucherDate { get; init; }
    }
}
