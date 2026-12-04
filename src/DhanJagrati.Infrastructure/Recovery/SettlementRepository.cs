using Dapper;
using DhanJagrati.Application.Recovery;

namespace DhanJagrati.Infrastructure.Recovery;

/// <summary>SQL Server implementation of <see cref="ISettlementRepository"/>.</summary>
public sealed class SettlementRepository(DbSession db) : ISettlementRepository
{
    public async Task<LastSettlement?> LastAsync(int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<LastSettlement>(new CommandDefinition("""
            SELECT TOP (1) s.SettlementId, s.ActionType, s.ActionDate, s.NetCloseAmount, v.VoucherNo, s.Remarks
            FROM loan.LoanSettlement s LEFT JOIN acc.Voucher v ON v.VoucherId = s.VoucherId
            WHERE s.LoanId = @loanId ORDER BY s.SettlementId DESC
            """, new { loanId }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertCloseAsync(SettlementCloseRecord s, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var q = s.Quote;
        return await c.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT loan.LoanSettlement (LoanId, ActionType, ActionDate, TotalPrincipalReceived, TotalInterestReceived, BalancePrincipal,
                BalanceInterest, LateFeeBalance, BalanceInstallmentAmt, AmountToBeReceived, LateFeeReceived, PreCloseCharges, NetCloseAmount,
                PaymentMode, Remarks, CreatedBy)
            OUTPUT INSERTED.SettlementId
            VALUES (@LoanId, 'CLOSE', @Date, @PrincipalReceived, @InterestReceived, @BalancePrincipal, @InterestDueTillDate, @LateFee,
                @BalanceInstallmentAmount, @AmountToBeReceived, @LateFee, @Charges, @Net, @PaymentMode, @Remarks, @UserId)
            """, new
        {
            s.LoanId, s.Date, q.PrincipalReceived, q.InterestReceived, q.BalancePrincipal, q.InterestDueTillDate, s.LateFee,
            q.BalanceInstallmentAmount, q.AmountToBeReceived, s.Charges, s.Net, s.PaymentMode, s.Remarks, s.UserId
        }, tx, cancellationToken: ct));
    }

    public async Task ApplyCloseLinesAsync(int settlementId, int loanId, DateOnly date, IReadOnlyList<SettlementLineRecord> lines, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            INSERT loan.LoanSettlementLine (SettlementId, InstallmentNo, PrincipalPaid, InterestPaid, PreviousStatus)
            VALUES (@settlementId, @InstallmentNo, @PrincipalPaid, @InterestPaid, @PreviousStatus)
            """, lines.Select(l => new { settlementId, InstallmentNo = (short)l.InstallmentNo, l.PrincipalPaid, l.InterestPaid, l.PreviousStatus }),
            tx, cancellationToken: ct));
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.EmiSchedule
            SET PrincipalPaid = PrincipalPaid + @PrincipalPaid, InterestPaid = InterestPaid + @InterestPaid, LastPaidDate = @date,
                Status = CASE WHEN InterestPaid + @InterestPaid >= InterestAmount THEN 'PAID' ELSE 'WAIVED' END
            WHERE LoanId = @loanId AND InstallmentNo = @InstallmentNo
            """, lines.Select(l => new { loanId, InstallmentNo = (short)l.InstallmentNo, l.PrincipalPaid, l.InterestPaid, date }), tx, cancellationToken: ct));
    }

    public async Task SetPostingRefsAsync(int settlementId, long voucherId, long? savingTxnId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "UPDATE loan.LoanSettlement SET VoucherId = @voucherId, SavingTxnId = @savingTxnId WHERE SettlementId = @settlementId",
            new { voucherId, savingTxnId, settlementId }, tx, cancellationToken: ct));
    }

    public async Task<SettlementState?> LockLastAsync(int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<SettlementState>(new CommandDefinition("""
            SELECT TOP (1) SettlementId, ActionType, VoucherId, SavingTxnId, NetCloseAmount
            FROM loan.LoanSettlement WITH (UPDLOCK) WHERE LoanId = @loanId ORDER BY SettlementId DESC
            """, new { loanId }, tx, cancellationToken: ct));
    }

    public async Task RevertScheduleAsync(int loanId, int settlementId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE s SET PrincipalPaid = s.PrincipalPaid - l.PrincipalPaid, InterestPaid = s.InterestPaid - l.InterestPaid, Status = l.PreviousStatus
            FROM loan.EmiSchedule s JOIN loan.LoanSettlementLine l ON l.InstallmentNo = s.InstallmentNo
            WHERE s.LoanId = @loanId AND l.SettlementId = @settlementId
            """, new { loanId, settlementId }, tx, cancellationToken: ct));
    }

    public async Task InsertReopenAsync(int loanId, DateOnly date, string remarks, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "INSERT loan.LoanSettlement (LoanId, ActionType, ActionDate, Remarks, CreatedBy) VALUES (@loanId, 'REOPEN', @date, @remarks, @userId)",
            new { loanId, date, remarks, userId }, tx, cancellationToken: ct));
    }
}
