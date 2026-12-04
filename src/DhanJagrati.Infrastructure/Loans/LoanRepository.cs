using Dapper;
using DhanJagrati.Application.Loans;

namespace DhanJagrati.Infrastructure.Loans;

/// <summary>SQL Server implementation of <see cref="ILoanRepository"/>.</summary>
public sealed class LoanRepository(DbSession db) : ILoanRepository
{

    public async Task<IReadOnlyList<LoanListItem>> SearchAsync(int branchId, string? term, string? status, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<LoanListItem>(new CommandDefinition("""
            SELECT TOP (200) l.LoanId AS Id, l.LoanNo, l.ApplicationDate, m.MemberNo, m.MemberName, p.PlanCode,
                   l.LoanAmount, l.EmiAmount, e.EmployeeCode, l.Status
            FROM loan.LoanApplication l
            JOIN loan.Member m ON m.MemberId = l.MemberId
            JOIN mst.LoanPlan p ON p.PlanId = l.PlanId
            JOIN emp.Employee e ON e.EmployeeId = l.EmployeeId
            WHERE l.BranchId = @branchId
              AND (@status IS NULL OR l.Status = @status)
              AND (@term IS NULL OR l.LoanNo LIKE @like OR m.MemberNo LIKE @like OR m.MemberName LIKE @like OR m.FileNo LIKE @like)
            ORDER BY l.LoanId DESC
            """, new { branchId, status, term, like = $"%{term}%" }, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<LoanDetail?> GetAsync(int branchId, int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        using var multi = await c.QueryMultipleAsync(new CommandDefinition("""
            SELECT l.LoanId AS Id, l.LoanNo, l.ApplicationDate, l.BranchId, b.BranchName, l.Status,
                   m.MemberId, m.MemberNo, m.MemberName,
                   CAST(CASE WHEN m.PhotoPath IS NULL THEN 0 ELSE 1 END AS BIT) AS MemberHasPhoto,
                   CAST(CASE WHEN m.SignaturePath IS NULL THEN 0 ELSE 1 END AS BIT) AS MemberHasSignature, m.GuardianName, m.FileNo, m.Gender, m.AddressLine AS MemberAddress,
                   m.MobileNo AS MemberMobile, m.Email AS MemberEmail, m.PinCode, ci.CityName, st.StateName,
                   l.PlanId, p.PlanCode, l.EmiMode, l.LoanAmount, l.InterestRate, l.TenureYears, l.TenureMonths,
                   l.NoOfInstallments, l.EmiAmount, l.EmiCalcMethod, l.IsEmiOverridden, l.NoOfUnits, l.EmiStartDate,
                   l.DisbursementMode, l.DisbursementLedgerId, lg.LedgerName AS DisbursementLedgerName, l.ChequeNo, l.ChequeAmount, l.Remark,
                   e.EmployeeCode, e.EmployeeName, l.GroupId,
                   l.ProcessingFeePct, l.ProcessingFee, l.GstAmount, l.ShareAmount, l.InsuranceAmount, l.NetDisbursedAmount, l.SavingAccountNo,
                   l.ApprovedOn, l.DisbursedOn, v.VoucherNo AS DisbursementVoucherNo, l.ClosedOn
            FROM loan.LoanApplication l
            JOIN sec.Branch b ON b.BranchId = l.BranchId
            JOIN loan.Member m ON m.MemberId = l.MemberId
            JOIN mst.LoanPlan p ON p.PlanId = l.PlanId
            JOIN emp.Employee e ON e.EmployeeId = l.EmployeeId
            LEFT JOIN mst.City ci ON ci.CityId = m.CityId
            LEFT JOIN mst.State st ON st.StateId = m.StateId
            LEFT JOIN acc.Ledger lg ON lg.LedgerId = l.DisbursementLedgerId
            LEFT JOIN acc.Voucher v ON v.VoucherId = l.DisbursementVoucherId
            WHERE l.LoanId = @id AND l.BranchId = @branchId;

            SELECT gm.MemberNo, g.GuarantorName, g.GuardianName, g.AddressLine, g.MobileNo, g.RelationId, g.IdProofNo, g.PhotoPath, g.SignaturePath
            FROM loan.LoanGuarantor g LEFT JOIN loan.Member gm ON gm.MemberId = g.MemberId
            WHERE g.LoanId = @id ORDER BY g.GuarantorId;

            SELECT DepositAccountNo, DepositAmount, MaturityDate, LienAmount
            FROM loan.LoanCollateralDeposit WHERE LoanId = @id ORDER BY CollateralId;
            """, new { id, branchId }, transaction: tx, cancellationToken: ct));

        var loan = await multi.ReadSingleOrDefaultAsync<LoanDetail>();
        if (loan is null) return null;
        loan.Guarantors = (await multi.ReadAsync<GuarantorRow>()).AsList();
        loan.Collaterals = (await multi.ReadAsync<CollateralRow>()).AsList();
        return loan;
    }

    public async Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromLoanNo, CancellationToken ct)
    {
        var sql = direction switch
        {
            Navigate.First => "SELECT TOP (1) LoanId FROM loan.LoanApplication WHERE BranchId = @branchId ORDER BY LoanNo",
            Navigate.Last => "SELECT TOP (1) LoanId FROM loan.LoanApplication WHERE BranchId = @branchId ORDER BY LoanNo DESC",
            Navigate.Next => "SELECT TOP (1) LoanId FROM loan.LoanApplication WHERE BranchId = @branchId AND LoanNo > @from ORDER BY LoanNo",
            _ => "SELECT TOP (1) LoanId FROM loan.LoanApplication WHERE BranchId = @branchId AND LoanNo < @from ORDER BY LoanNo DESC"
        };
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteScalarAsync<int?>(new CommandDefinition(sql, new { branchId, from = fromLoanNo ?? "" }, transaction: tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<ScheduleRow>> ScheduleAsync(int branchId, int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<ScheduleRow>(new CommandDefinition("""
            SELECT s.InstallmentNo, s.DueDate, s.EmiAmount, s.PrincipalAmount, s.InterestAmount, s.PrincipalPaid, s.InterestPaid, s.Status
            FROM loan.EmiSchedule s JOIN loan.LoanApplication l ON l.LoanId = s.LoanId
            WHERE s.LoanId = @id AND l.BranchId = @branchId
            ORDER BY s.InstallmentNo
            """, new { id, branchId }, transaction: tx, cancellationToken: ct))).AsList();
    }

    private const string Columns =
        "ApplicationDate, MemberId, PlanId, EmiMode, LoanAmount, InterestRate, TenureYears, TenureMonths, NoOfInstallments, " +
        "EmiAmount, NoOfUnits, EmiStartDate, DisbursementMode, ChequeNo, ChequeAmount, DisbursementLedgerId, Remark, " +
        "EmployeeId, GroupId, ProcessingFeePct, ProcessingFee, GstAmount, ShareAmount, InsuranceAmount, SavingAccountNo, " +
        "IsSavingTransfer, EmiCalcMethod, EmiFactor, IsEmiOverridden";

    public async Task<LoanReferences> ResolveReferencesAsync(int branchId, LoanInput i, IReadOnlyList<string> guarantorMemberNos, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleAsync<LoanReferences>(new CommandDefinition("""
            SELECT m.MemberId, ISNULL(m.Gender, 'M') AS Gender, ISNULL(m.IsActive, 0) AS MemberActive,
                   e.EmployeeId, ISNULL(e.IsActive, 0) AS EmployeeActive,
                   ISNULL((SELECT IsActive FROM mst.LoanPlan WHERE PlanId = @PlanId), 0) AS PlanActive,
                   CASE WHEN @GroupId IS NULL OR EXISTS (SELECT 1 FROM mst.MemberGroup WHERE GroupId = @GroupId AND BranchId = @branchId) THEN 1 ELSE 0 END AS GroupOk,
                   CASE WHEN @DisbursementLedgerId IS NULL OR EXISTS (SELECT 1 FROM acc.Ledger WHERE LedgerId = @DisbursementLedgerId
                        AND IsGroup = 0 AND IsActive = 1 AND CashBankType IN ('C','B')) THEN 1 ELSE 0 END AS LedgerOk,
                   ISNULL(STUFF((SELECT ',' + gm.MemberNo FROM loan.Member gm WHERE gm.MemberNo IN @guarantorNos FOR XML PATH('')), 1, 1, ''), '') AS GuarantorMemberNos
            FROM (SELECT 1 AS x) d
            LEFT JOIN loan.Member m ON m.MemberNo = @MemberNo AND m.BranchId = @branchId
            LEFT JOIN emp.Employee e ON e.EmployeeCode = @EmployeeCode
            """, new { i.MemberNo, i.EmployeeCode, i.PlanId, i.GroupId, i.DisbursementLedgerId, branchId, guarantorNos = guarantorMemberNos.ToArray() },
            tx, cancellationToken: ct));
    }

    public async Task<string?> GetStatusAsync(int branchId, int id, bool forUpdate, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            $"SELECT Status FROM loan.LoanApplication {(forUpdate ? "WITH (UPDLOCK)" : "")} WHERE LoanId = @id AND BranchId = @branchId",
            new { id, branchId }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertAsync(string loanNo, int branchId, int userId, LoanRecord record, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var p = new DynamicParameters(record);
        p.AddDynamicParams(new { LoanNo = loanNo, BranchId = branchId, CreatedBy = userId });
        return await c.ExecuteScalarAsync<int>(new CommandDefinition($"""
            INSERT loan.LoanApplication ({Columns}, LoanNo, BranchId, CreatedBy)
            OUTPUT INSERTED.LoanId
            VALUES ({string.Join(", ", Columns.Split(", ").Select(col => "@" + col))}, @LoanNo, @BranchId, @CreatedBy)
            """, p, tx, cancellationToken: ct));
    }

    public async Task<bool> UpdatePendingAsync(int branchId, int userId, int id, LoanRecord record, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var p = new DynamicParameters(record);
        p.AddDynamicParams(new { Id = id, BranchId = branchId, ModifiedBy = userId });
        var set = string.Join(", ", Columns.Split(", ").Select(col => $"{col} = @{col}"));
        return await c.ExecuteAsync(new CommandDefinition($"""
            UPDATE loan.LoanApplication SET {set}, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @ModifiedBy
            WHERE LoanId = @Id AND BranchId = @BranchId AND Status = 'PENDING'
            """, p, tx, cancellationToken: ct)) > 0;
    }

    public async Task ReplaceChildrenAsync(int loanId, IReadOnlyList<GuarantorInput> guarantors, IReadOnlyList<CollateralInput> collaterals, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "DELETE FROM loan.LoanGuarantor WHERE LoanId = @loanId; DELETE FROM loan.LoanCollateralDeposit WHERE LoanId = @loanId;",
            new { loanId }, tx, cancellationToken: ct));
        if (guarantors.Count > 0)
            await c.ExecuteAsync(new CommandDefinition("""
                INSERT loan.LoanGuarantor (LoanId, MemberId, GuarantorName, GuardianName, AddressLine, MobileNo, RelationId, IdProofNo, PhotoPath, SignaturePath)
                VALUES (@loanId, (SELECT MemberId FROM loan.Member WHERE MemberNo = @MemberNo), @GuarantorName, @GuardianName,
                        @AddressLine, @MobileNo, @RelationId, @IdProofNo, @PhotoPath, @SignaturePath)
                """, guarantors.Select(g => new { loanId, g.MemberNo, g.GuarantorName, g.GuardianName, g.AddressLine, g.MobileNo, g.RelationId, g.IdProofNo, g.PhotoPath, g.SignaturePath }),
                tx, cancellationToken: ct));
        if (collaterals.Count > 0)
            await c.ExecuteAsync(new CommandDefinition("""
                INSERT loan.LoanCollateralDeposit (LoanId, DepositAccountNo, DepositAmount, MaturityDate, LienAmount)
                VALUES (@loanId, @DepositAccountNo, @DepositAmount, @MaturityDate, @LienAmount)
                """, collaterals.Select(x => new { loanId, x.DepositAccountNo, x.DepositAmount, x.MaturityDate, x.LienAmount }),
                tx, cancellationToken: ct));
    }

    public async Task AddStatusHistoryAsync(int loanId, string action, string? fromStatus, string toStatus, DateOnly date, string? remarks, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            INSERT loan.LoanStatusHistory (LoanId, ActionType, FromStatus, ToStatus, ActionDate, Remarks, ActionBy)
            VALUES (@loanId, @action, @fromStatus, @toStatus, @date, @remarks, @userId)
            """, new { loanId, action, fromStatus, toStatus, date, remarks, userId }, tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<string>> GuarantorImagePathsAsync(int loanId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<string>(new CommandDefinition("""
            SELECT PhotoPath FROM loan.LoanGuarantor WHERE LoanId = @loanId AND PhotoPath IS NOT NULL
            UNION ALL
            SELECT SignaturePath FROM loan.LoanGuarantor WHERE LoanId = @loanId AND SignaturePath IS NOT NULL
            """, new { loanId }, tx, cancellationToken: ct))).AsList();
    }

    public async Task<bool> IsGuarantorImageAsync(int branchId, int loanId, string path, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM loan.LoanGuarantor g JOIN loan.LoanApplication l ON l.LoanId = g.LoanId
            WHERE g.LoanId = @loanId AND l.BranchId = @branchId AND (g.PhotoPath = @path OR g.SignaturePath = @path)
            """, new { branchId, loanId, path }, tx, cancellationToken: ct)) > 0;
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            DELETE FROM loan.LoanGuarantor WHERE LoanId = @id;
            DELETE FROM loan.LoanCollateralDeposit WHERE LoanId = @id;
            DELETE FROM loan.LoanStatusHistory WHERE LoanId = @id;
            DELETE FROM loan.LoanApplication WHERE LoanId = @id;
            """, new { id }, tx, cancellationToken: ct));
    }
}
