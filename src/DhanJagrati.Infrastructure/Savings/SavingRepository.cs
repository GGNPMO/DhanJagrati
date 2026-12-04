using System.Data;
using Dapper;
using DhanJagrati.Application.Savings;

namespace DhanJagrati.Infrastructure.Savings;

/// <summary>SQL Server implementation of <see cref="ISavingRepository"/>.</summary>
public sealed class SavingRepository(DbSession db) : ISavingRepository
{
    public async Task<IReadOnlyList<SavingProductRow>> ProductsAsync(CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<SavingProductRow>(new CommandDefinition(
            "SELECT ProductId, ProductCode, ProductName, InterestRate, MinOpeningDeposit, MinBalance, AllowWithdrawal FROM sav.SavingProduct WHERE IsActive = 1 ORDER BY ProductCode",
            transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<SavingListItem>> SearchAsync(int branchId, string? term, string? memberNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<SavingListItem>(new CommandDefinition("""
            SELECT TOP (200) a.AccountId AS Id, a.AccountNo, m.MemberNo, m.MemberName, p.ProductCode, a.CurrentBalance, a.Status, a.OpenDate
            FROM sav.SavingAccount a JOIN loan.Member m ON m.MemberId = a.MemberId JOIN sav.SavingProduct p ON p.ProductId = a.ProductId
            WHERE a.BranchId = @branchId
              AND (@memberNo IS NULL OR m.MemberNo = @memberNo)
              AND (@term IS NULL OR a.AccountNo LIKE @like OR m.MemberNo LIKE @like OR m.MemberName LIKE @like)
            ORDER BY a.AccountId DESC
            """, new { branchId, term, like = $"%{term}%", memberNo }, tx, cancellationToken: ct))).AsList();
    }

    public Task<SavingAccountDetail?> GetAsync(int branchId, int id, CancellationToken ct) => FindAsync(branchId, id, null, ct);

    public Task<SavingAccountDetail?> FindByNumberAsync(int branchId, string accountNo, CancellationToken ct) => FindAsync(branchId, null, accountNo, ct);

    private async Task<SavingAccountDetail?> FindAsync(int branchId, int? id, string? accountNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<SavingAccountDetail>(new CommandDefinition("""
            SELECT a.AccountId AS Id, a.AccountNo, a.BranchId, b.BranchName, m.MemberNo, m.MemberName, m.GuardianName, m.MobileNo,
                   jm.MemberNo AS JointMemberNo, jm.MemberName AS JointMemberName, a.ProductId, p.ProductCode, p.ProductName, a.OpenDate,
                   e.EmployeeCode, e.EmployeeName, a.NomineeName, a.NomineeRelationId, a.CurrentBalance, p.MinBalance, p.AllowWithdrawal,
                   a.Status, a.ClosedOn
            FROM sav.SavingAccount a
            JOIN sec.Branch b ON b.BranchId = a.BranchId
            JOIN loan.Member m ON m.MemberId = a.MemberId
            JOIN sav.SavingProduct p ON p.ProductId = a.ProductId
            LEFT JOIN loan.Member jm ON jm.MemberId = a.JointMemberId
            LEFT JOIN emp.Employee e ON e.EmployeeId = a.EmployeeId
            WHERE a.BranchId = @branchId AND (a.AccountId = @id OR a.AccountNo = @accountNo)
            """, new { branchId, id, accountNo }, tx, cancellationToken: ct));
    }

    public async Task<SavingOpenRefs> ResolveOpenRefsAsync(int branchId, SavingAccountInput input, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleAsync<SavingOpenRefs>(new CommandDefinition("""
            SELECT (SELECT MemberId FROM loan.Member WHERE MemberNo = @MemberNo AND BranchId = @branchId AND IsActive = 1) AS MemberId,
                   (SELECT MemberId FROM loan.Member WHERE MemberNo = @JointMemberNo) AS JointMemberId,
                   (SELECT EmployeeId FROM emp.Employee WHERE EmployeeCode = @EmployeeCode AND IsActive = 1) AS EmployeeId,
                   p.MinOpeningDeposit, p.DepositLedgerId, p.IsActive AS ProductActive
            FROM (SELECT 1 AS x) d LEFT JOIN sav.SavingProduct p ON p.ProductId = @ProductId
            """, new { input.MemberNo, input.JointMemberNo, input.EmployeeCode, input.ProductId, branchId }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertAccountAsync(string accountNo, int branchId, SavingOpenRefs refs, SavingAccountInput input, DateOnly openDate, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT sav.SavingAccount (AccountNo, BranchId, MemberId, JointMemberId, ProductId, OpenDate, EmployeeId, NomineeName, NomineeRelationId, CreatedBy)
            OUTPUT INSERTED.AccountId
            VALUES (@accountNo, @branchId, @MemberId, @JointMemberId, @ProductId, @openDate, @EmployeeId, @NomineeName, @NomineeRelationId, @userId)
            """, new { accountNo, branchId, refs.MemberId, refs.JointMemberId, input.ProductId, openDate, refs.EmployeeId, input.NomineeName, input.NomineeRelationId, userId },
            tx, cancellationToken: ct));
    }

    public async Task<int> DepositLedgerOfProductAsync(int productId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT DepositLedgerId FROM sav.SavingProduct WHERE ProductId = @productId", new { productId }, tx, cancellationToken: ct));
    }

    public async Task<bool> CloseAsync(int branchId, int accountId, DateOnly date, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteAsync(new CommandDefinition("""
            UPDATE sav.SavingAccount SET Status = 'CLOSED', ClosedOn = @date, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE AccountId = @accountId AND BranchId = @branchId AND Status <> 'CLOSED' AND CurrentBalance = 0
            """, new { accountId, branchId, date, userId }, tx, cancellationToken: ct)) > 0;
    }

    public async Task<bool> ExistsInBranchAsync(int branchId, int accountId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sav.SavingAccount WHERE AccountId = @accountId AND BranchId = @branchId",
            new { accountId, branchId }, tx, cancellationToken: ct)) > 0;
    }

    public async Task<SavingStatement> StatementAsync(int accountId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("sav.usp_SavingStatement",
            new { AccountId = accountId, FromDate = from, ToDate = to }, tx, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        var opening = await multi.ReadSingleAsync<decimal>();
        var lines = (await multi.ReadAsync<StatementLine>()).AsList();
        return new SavingStatement(opening, lines);
    }

    public async Task<decimal?> TryMoveBalanceAsync(int accountId, decimal delta, string txnType, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<decimal?>(new CommandDefinition("""
            UPDATE a SET CurrentBalance = a.CurrentBalance + @delta, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            OUTPUT INSERTED.CurrentBalance
            FROM sav.SavingAccount a JOIN sav.SavingProduct p ON p.ProductId = a.ProductId
            WHERE a.AccountId = @accountId AND a.Status = 'ACTIVE'
              AND (@delta >= 0 OR a.CurrentBalance + @delta >= CASE WHEN @txnType = 'REVERSAL' THEN 0 ELSE p.MinBalance END)
            """, new { accountId, delta, userId, txnType }, tx, cancellationToken: ct));
    }

    public async Task<SavingAccountState?> GetStateAsync(int accountId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<SavingAccountState>(new CommandDefinition("""
            SELECT a.Status, a.CurrentBalance, p.MinBalance FROM sav.SavingAccount a JOIN sav.SavingProduct p ON p.ProductId = a.ProductId
            WHERE a.AccountId = @accountId
            """, new { accountId }, tx, cancellationToken: ct));
    }

    public async Task<long> InsertTxnAsync(SavingTxnRecord t, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<long>(new CommandDefinition("""
            INSERT sav.SavingTransaction (TxnNo, AccountId, TxnDate, BranchId, TxnType, Direction, Amount, BalanceAfter, PaymentMode,
                                          ChequeNo, ChequeDate, Narration, SourceModule, SourceId, VoucherId, CreatedBy)
            OUTPUT INSERTED.TxnId
            VALUES (@TxnNo, @AccountId, @Date, @BranchId, @TxnType, @direction, @Amount, @BalanceAfter, @PaymentMode,
                    @ChequeNo, @chequeDate, @Narration, @SourceModule, @SourceId, @VoucherId, @UserId)
            """, new
        {
            t.TxnNo, t.AccountId, t.Date, t.BranchId, t.TxnType, direction = t.Direction.ToString(), t.Amount, t.BalanceAfter, t.PaymentMode,
            t.ChequeNo, chequeDate = t.ChequeNo is null ? (DateOnly?)null : t.Date, t.Narration, t.SourceModule, t.SourceId, t.VoucherId, t.UserId
        }, tx, cancellationToken: ct));
    }

    public async Task<int> AccountOfTxnAsync(long txnId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT AccountId FROM sav.SavingTransaction WHERE TxnId = @txnId", new { txnId }, tx, cancellationToken: ct));
    }

    public async Task MarkTxnReversedAsync(long txnId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("UPDATE sav.SavingTransaction SET IsReversed = 1 WHERE TxnId = @txnId",
            new { txnId }, tx, cancellationToken: ct));
    }

    public async Task<SavingDebitAccount?> FindBorrowerAccountAsync(string accountNo, int branchId, int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<SavingDebitAccount>(new CommandDefinition("""
            SELECT a.AccountId, p.DepositLedgerId FROM sav.SavingAccount a JOIN sav.SavingProduct p ON p.ProductId = a.ProductId
            JOIN loan.LoanApplication l ON l.MemberId = a.MemberId
            WHERE a.AccountNo = @accountNo AND a.BranchId = @branchId AND l.LoanId = @loanId
            """, new { accountNo, branchId, loanId }, tx, cancellationToken: ct));
    }
}
