using Dapper;
using DhanJagrati.Application.Recovery;

namespace DhanJagrati.Infrastructure.Recovery;

/// <summary>SQL Server implementation of <see cref="IRecoveryRepository"/>.</summary>
public sealed class RecoveryRepository(DbSession db) : IRecoveryRepository
{
    public async Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(int branchId, int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<ReceiptHistoryItem>(new CommandDefinition("""
            SELECT r.ReceiptNo, MIN(r.TransDate) AS TransDate, MIN(r.PaymentMode) AS PaymentMode,
                   STRING_AGG(CAST(r.InstallmentNo AS VARCHAR(10)), ', ') WITHIN GROUP (ORDER BY r.InstallmentNo) AS Installments,
                   SUM(r.PrincipalAmount) AS Principal, SUM(r.InterestAmount) AS Interest, SUM(r.LateFeePaid) AS LateFee,
                   SUM(r.ChequeBounceCharges) AS BounceCharges, SUM(r.NetAmount) AS Total,
                   CAST(MAX(CAST(r.IsReversed AS INT)) AS BIT) AS IsReversed, MIN(v.VoucherNo) AS VoucherNo,
                   CAST(MAX(CASE WHEN r.BulkBatchId IS NULL THEN 0 ELSE 1 END) AS BIT) AS IsBulk
            FROM loan.LoanRecovery r
            JOIN loan.LoanApplication l ON l.LoanId = r.LoanId
            LEFT JOIN acc.Voucher v ON v.VoucherId = r.VoucherId
            WHERE r.LoanId = @loanId AND l.BranchId = @branchId
            GROUP BY r.ReceiptNo
            ORDER BY MIN(r.RecoveryId) DESC
            """, new { loanId, branchId }, tx, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<BulkDueItem>> BulkDueAsync(int branchId, string? employeeCode, int? groupId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<BulkDueItem>(new CommandDefinition("""
            SELECT l.LoanId, l.LoanNo, m.MemberNo, m.MemberName, sa.AccountNo AS SavingAccountNo, e.EmployeeCode, e.EmployeeName, g.GroupName,
                   l.EmiAmount, MIN(s.InstallmentNo) AS FirstInstallmentNo, MIN(s.DueDate) AS FirstDueDate, COUNT(*) AS DueCount,
                   SUM(s.EmiAmount - s.PrincipalPaid - s.InterestPaid) AS DueAmount
            FROM loan.EmiSchedule s
            JOIN loan.LoanApplication l ON l.LoanId = s.LoanId
            JOIN loan.Member m ON m.MemberId = l.MemberId
            JOIN emp.Employee e ON e.EmployeeId = l.EmployeeId
            LEFT JOIN mst.MemberGroup g ON g.GroupId = l.GroupId
            LEFT JOIN sav.SavingAccount sa ON sa.AccountId = l.SavingAccountId
            WHERE l.BranchId = @branchId AND l.Status = 'APPROVED' AND s.Status IN ('DUE','PARTIAL')
              AND s.DueDate BETWEEN @from AND @to
              AND (@employeeCode IS NULL OR e.EmployeeCode = @employeeCode)
              AND (@groupId IS NULL OR l.GroupId = @groupId)
            GROUP BY l.LoanId, l.LoanNo, m.MemberNo, m.MemberName, sa.AccountNo, e.EmployeeCode, e.EmployeeName, g.GroupName, l.EmiAmount
            ORDER BY MIN(s.DueDate), l.LoanNo
            """, new { branchId, employeeCode, groupId, from, to }, tx, cancellationToken: ct))).AsList();
    }

    public async Task InsertLineAsync(RecoveryLineRecord r, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            INSERT loan.LoanRecovery (TransNo, TransDate, BranchId, LoanId, InstallmentNo, EmiAmount, PrincipalAmount, InterestAmount,
                PreviousLateFee, CurrentLateFee, LateFeePaid, ChequeBounceCharges, NetAmount, PaymentMode, RefTransNo, ChequeNo, ChequeDate,
                BankName, ReceiptNo, Remarks, EmployeeId, BulkBatchId, VoucherId, SavingTxnId, CreatedBy)
            VALUES (@TransNo, @Date, @BranchId, @LoanId, @InstallmentNo, @EmiAmount, @Principal, @Interest,
                0, @CurrentLateFee, @LateFee, @BounceCharges, @NetAmount, @PaymentMode, @RefTransNo, @ChequeNo, @ChequeDate,
                @BankName, @ReceiptNo, @Remarks, @EmployeeId, @BatchId, @VoucherId, @SavingTxnId, @UserId)
            """, new
        {
            r.TransNo, r.Date, r.BranchId, r.LoanId, InstallmentNo = (short)r.InstallmentNo, r.EmiAmount, r.Principal, r.Interest,
            r.CurrentLateFee, r.LateFee, r.BounceCharges, r.NetAmount, r.PaymentMode, r.RefTransNo, r.ChequeNo, r.ChequeDate,
            r.BankName, r.ReceiptNo, r.Remarks, r.EmployeeId, r.BatchId, r.VoucherId, r.SavingTxnId, r.UserId
        }, tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<ReceiptLineForReversal>> LockReceiptAsync(int branchId, string receiptNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<ReceiptLineForReversal>(new CommandDefinition("""
            SELECT r.RecoveryId, r.LoanId, r.InstallmentNo, r.PrincipalAmount, r.InterestAmount, r.LateFeePaid, r.NetAmount,
                   r.VoucherId, r.SavingTxnId, l.Status AS LoanStatus, l.LoanNo
            FROM loan.LoanRecovery r WITH (UPDLOCK, ROWLOCK)
            JOIN loan.LoanApplication l ON l.LoanId = r.LoanId
            WHERE r.ReceiptNo = @receiptNo AND r.IsReversed = 0 AND l.BranchId = @branchId
            """, new { receiptNo, branchId }, tx, cancellationToken: ct))).AsList();
    }

    public async Task MarkReceiptReversedAsync(string receiptNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("UPDATE loan.LoanRecovery SET IsReversed = 1 WHERE ReceiptNo = @receiptNo",
            new { receiptNo }, tx, cancellationToken: ct));
    }

    public async Task<bool> IsClosedBySettlementAsync(int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM loan.LoanSettlement s
            WHERE s.LoanId = @loanId AND s.ActionType = 'CLOSE'
              AND NOT EXISTS (SELECT 1 FROM loan.LoanSettlement r WHERE r.LoanId = s.LoanId AND r.ActionType = 'REOPEN' AND r.SettlementId > s.SettlementId)
            """, new { loanId }, tx, cancellationToken: ct)) > 0;
    }

    public async Task<int> CreateBulkBatchAsync(BulkBatchRecord b, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT loan.BulkRecoveryBatch (BranchId, PaidBranchId, EmployeeId, GroupId, DueFrom, DueTo, PaidDate, PaymentMode, SelectionMode, CreatedBy)
            OUTPUT INSERTED.BatchId
            VALUES (@BranchId, @BranchId, @EmployeeId, @GroupId, @DueFrom, @DueTo, @PaidDate, @PaymentMode, @SelectionMode, @UserId)
            """, b, tx, cancellationToken: ct));
    }

    public async Task SetBulkBatchTotalAsync(int batchId, decimal total, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("UPDATE loan.BulkRecoveryBatch SET TotalAmount = @total WHERE BatchId = @batchId",
            new { total, batchId }, tx, cancellationToken: ct));
    }
}
