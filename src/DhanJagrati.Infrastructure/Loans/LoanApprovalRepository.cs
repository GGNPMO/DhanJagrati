using System.Data;
using Dapper;
using DhanJagrati.Application.Loans;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Infrastructure.Loans;

/// <summary>SQL Server implementation of <see cref="ILoanApprovalRepository"/>.</summary>
public sealed class LoanApprovalRepository(DbSession db) : ILoanApprovalRepository
{
    public async Task<IReadOnlyList<ApprovalListItem>> ListAsync(int branchId, DateOnly from, DateOnly to, string status, string? loanNo, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<ApprovalListItem>(new CommandDefinition("loan.usp_LoanApprovalList",
            new { BranchId = branchId, FromDate = from, ToDate = to, Status = status, LoanNo = loanNo },
            tx, commandType: CommandType.StoredProcedure, cancellationToken: ct))).AsList();
    }

    public async Task<ApprovalLoan?> LockAsync(int branchId, int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<ApprovalLoan>(new CommandDefinition("""
            SELECT l.LoanNo, l.Status, l.ApplicationDate, m.MemberName, l.LoanAmount, l.ProcessingFee, l.GstAmount, l.ShareAmount,
                   l.InsuranceAmount, l.NetDisbursedAmount, l.DisbursementLedgerId, l.DisbursementMode, l.ChequeNo, l.EmiAmount,
                   l.NoOfInstallments, l.EmiMode, l.EmiStartDate, p.InterestSplit, l.DisbursementVoucherId,
                   (SELECT COUNT(*) FROM loan.LoanRecovery r WHERE r.LoanId = l.LoanId AND r.IsReversed = 0) AS Recoveries
            FROM loan.LoanApplication l WITH (UPDLOCK, ROWLOCK)
            JOIN loan.Member m ON m.MemberId = l.MemberId
            JOIN mst.LoanPlan p ON p.PlanId = l.PlanId
            WHERE l.LoanId = @id AND l.BranchId = @branchId
            """, new { id, branchId }, tx, cancellationToken: ct));
    }

    public async Task InsertScheduleAsync(int loanId, IReadOnlyList<ScheduleLine> schedule, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            INSERT loan.EmiSchedule (LoanId, InstallmentNo, DueDate, EmiAmount, PrincipalAmount, InterestAmount)
            VALUES (@loanId, @InstallmentNo, @DueDate, @EmiAmount, @PrincipalAmount, @InterestAmount)
            """, schedule.Select(s => new { loanId, InstallmentNo = (short)s.InstallmentNo, s.DueDate, s.EmiAmount, s.PrincipalAmount, s.InterestAmount }),
            tx, cancellationToken: ct));
    }

    public async Task MarkApprovedAsync(int id, DateOnly date, int userId, long voucherId, string remarks, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.LoanApplication
            SET Status = 'APPROVED', ApprovedOn = @date, ApprovedBy = @userId, DisbursedOn = @date,
                DisbursementVoucherId = @voucherId, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE LoanId = @id;
            INSERT loan.LoanStatusHistory (LoanId, ActionType, FromStatus, ToStatus, ActionDate, Remarks, ActionBy)
            VALUES (@id, 'APPROVE', 'PENDING', 'APPROVED', @date, @remarks, @userId);
            """, new { id, date, userId, voucherId, remarks }, tx, cancellationToken: ct));
    }

    public async Task RevertToPendingAsync(int id, DateOnly date, int userId, string? remarks, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            DELETE FROM loan.EmiSchedule WHERE LoanId = @id;
            UPDATE loan.LoanApplication
            SET Status = 'PENDING', ApprovedOn = NULL, ApprovedBy = NULL, DisbursedOn = NULL, DisbursementVoucherId = NULL,
                ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE LoanId = @id;
            INSERT loan.LoanStatusHistory (LoanId, ActionType, FromStatus, ToStatus, ActionDate, Remarks, ActionBy)
            VALUES (@id, 'DISAPPROVE', 'APPROVED', 'PENDING', @date, @remarks, @userId);
            """, new { id, date, userId, remarks }, tx, cancellationToken: ct));
    }

    public async Task MarkRejectedAsync(int id, DateOnly date, int userId, string? remarks, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.LoanApplication SET Status = 'REJECTED', ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId WHERE LoanId = @id;
            INSERT loan.LoanStatusHistory (LoanId, ActionType, FromStatus, ToStatus, ActionDate, Remarks, ActionBy)
            VALUES (@id, 'REJECT', 'PENDING', 'REJECTED', @date, @remarks, @userId);
            """, new { id, date, userId, remarks }, tx, cancellationToken: ct));
    }
}
