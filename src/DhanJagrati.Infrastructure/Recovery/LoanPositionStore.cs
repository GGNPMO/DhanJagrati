using Dapper;
using DhanJagrati.Application.Recovery;

namespace DhanJagrati.Infrastructure.Recovery;

/// <summary>SQL Server implementation of <see cref="ILoanPositionStore"/>.</summary>
public sealed class LoanPositionStore(DbSession db) : ILoanPositionStore
{
    private const string HeaderSql = """
        SELECT l.LoanId, l.LoanNo, l.BranchId, b.BranchName, l.Status, l.ApplicationDate, l.ApprovedOn, l.DisbursedOn, l.ClosedOn,
               m.MemberNo, m.MemberName, m.GuardianName, p.PlanCode, l.LoanAmount, l.InterestRate, l.NoOfInstallments, l.EmiAmount,
               l.EmiMode, l.EmployeeId, e.EmployeeCode, e.EmployeeName, p.LateFeePerInstallment, p.PreCloseChargesPct,
               l.SavingAccountId, sa.AccountNo AS SavingAccountNo
        FROM loan.LoanApplication l {0}
        JOIN sec.Branch b ON b.BranchId = l.BranchId
        JOIN loan.Member m ON m.MemberId = l.MemberId
        JOIN mst.LoanPlan p ON p.PlanId = l.PlanId
        JOIN emp.Employee e ON e.EmployeeId = l.EmployeeId
        LEFT JOIN sav.SavingAccount sa ON sa.AccountId = l.SavingAccountId
        WHERE l.BranchId = @branchId AND (l.LoanId = @loanId OR l.LoanNo = @loanNo)
        """;

    public async Task<LoanPosition?> LoadAsync(int branchId, int? loanId, string? loanNo, bool forUpdate, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var loan = await c.QuerySingleOrDefaultAsync<LoanHeader>(new CommandDefinition(
            string.Format(HeaderSql, forUpdate ? "WITH (UPDLOCK, ROWLOCK)" : ""),
            new { branchId, loanId, loanNo }, tx, cancellationToken: ct));
        if (loan is null) return null;
        var schedule = (await c.QueryAsync<ScheduleState>(new CommandDefinition($"""
            SELECT InstallmentNo, DueDate, EmiAmount, PrincipalAmount, InterestAmount, PrincipalPaid, InterestPaid, LateFeePaid, Status
            FROM loan.EmiSchedule {(forUpdate ? "WITH (UPDLOCK, ROWLOCK)" : "")}
            WHERE LoanId = @LoanId ORDER BY InstallmentNo
            """, new { loan.LoanId }, tx, cancellationToken: ct))).AsList();
        return new LoanPosition(loan, schedule);
    }

    public async Task<LateFeeSettings> LateFeeSettingsAsync(CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var rows = (await c.QueryAsync<(string Key, string Value)>(new CommandDefinition(
            "SELECT SettingKey, SettingValue FROM sec.AppSetting WHERE SettingKey IN ('LOAN.LATEFEE.MODE', 'LOAN.LATEFEE.GRACE_DAYS')",
            transaction: tx, cancellationToken: ct))).ToDictionary(r => r.Key, r => r.Value);
        var enabled = !rows.TryGetValue("LOAN.LATEFEE.MODE", out var mode) || mode != "NONE";
        var grace = rows.TryGetValue("LOAN.LATEFEE.GRACE_DAYS", out var g) && int.TryParse(g, out var days) ? Math.Max(0, days) : 0;
        return new LateFeeSettings(enabled, grace);
    }

    public async Task ApplyToScheduleAsync(int loanId, IEnumerable<SchedulePayment> parts, DateOnly? paidDate, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.EmiSchedule
            SET PrincipalPaid = PrincipalPaid + @Principal,
                InterestPaid = InterestPaid + @Interest,
                LateFeePaid = CASE WHEN LateFeePaid + @LateFee < 0 THEN 0 ELSE LateFeePaid + @LateFee END,
                LastPaidDate = COALESCE(@paidDate, LastPaidDate),
                Status = CASE WHEN PrincipalPaid + @Principal >= PrincipalAmount AND InterestPaid + @Interest >= InterestAmount THEN 'PAID'
                              WHEN PrincipalPaid + @Principal + InterestPaid + @Interest > 0 THEN 'PARTIAL'
                              ELSE 'DUE' END
            WHERE LoanId = @loanId AND InstallmentNo = @InstallmentNo
            """, parts.Select(p => new { loanId, InstallmentNo = (short)p.InstallmentNo, p.Principal, p.Interest, p.LateFee, paidDate }), tx, cancellationToken: ct));
    }

    public async Task<int> CountOpenInstallmentsAsync(int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM loan.EmiSchedule WHERE LoanId = @loanId AND Status IN ('DUE','PARTIAL')", new { loanId }, tx, cancellationToken: ct));
    }

    public async Task ChangeStatusAsync(int loanId, string action, string fromStatus, string toStatus, DateOnly date, string? remarks, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.LoanApplication
            SET Status = @toStatus, ClosedOn = CASE WHEN @toStatus = 'CLOSED' THEN @date ELSE NULL END,
                ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE LoanId = @loanId;
            INSERT loan.LoanStatusHistory (LoanId, ActionType, FromStatus, ToStatus, ActionDate, Remarks, ActionBy)
            VALUES (@loanId, @action, @fromStatus, @toStatus, @date, @remarks, @userId);
            """, new { loanId, action, fromStatus, toStatus, date, remarks, userId }, tx, cancellationToken: ct));
    }

    public async Task<int?> FindEmployeeIdAsync(string employeeCode, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT EmployeeId FROM emp.Employee WHERE EmployeeCode = @employeeCode", new { employeeCode }, tx, cancellationToken: ct));
    }
}
