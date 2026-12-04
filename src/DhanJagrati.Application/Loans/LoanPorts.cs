using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Loans;

public interface ILoanRepository
{
    Task<IReadOnlyList<LoanListItem>> SearchAsync(int branchId, string? term, string? status, CancellationToken ct);
    Task<LoanDetail?> GetAsync(int branchId, int id, CancellationToken ct);
    Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromLoanNo, CancellationToken ct);
    Task<IReadOnlyList<ScheduleRow>> ScheduleAsync(int branchId, int id, CancellationToken ct);
    Task<LoanReferences> ResolveReferencesAsync(int branchId, LoanInput input, IReadOnlyList<string> guarantorMemberNos, CancellationToken ct);
    /// <summary>Current status (optionally row-locked); null when the loan is not in the branch.</summary>
    Task<string?> GetStatusAsync(int branchId, int id, bool forUpdate, CancellationToken ct);
    Task<int> InsertAsync(string loanNo, int branchId, int userId, LoanRecord record, CancellationToken ct);
    /// <summary>Updates a PENDING application; false when it is no longer pending.</summary>
    Task<bool> UpdatePendingAsync(int branchId, int userId, int id, LoanRecord record, CancellationToken ct);
    Task ReplaceChildrenAsync(int loanId, IReadOnlyList<GuarantorInput> guarantors, IReadOnlyList<CollateralInput> collaterals, CancellationToken ct);
    Task AddStatusHistoryAsync(int loanId, string action, string? fromStatus, string toStatus, DateOnly date, string? remarks, int userId, CancellationToken ct);
    /// <summary>Image paths of the loan's guarantors (to delete files that are no longer used).</summary>
    Task<IReadOnlyList<string>> GuarantorImagePathsAsync(int loanId, CancellationToken ct);
    /// <summary>The image belongs to a guarantor of this loan, and the loan is in the branch.</summary>
    Task<bool> IsGuarantorImageAsync(int branchId, int loanId, string path, CancellationToken ct);
    /// <summary>Removes the application with its guarantors, collaterals and history.</summary>
    Task DeleteAsync(int id, CancellationToken ct);
}

public interface ILoanApprovalRepository
{
    Task<IReadOnlyList<ApprovalListItem>> ListAsync(int branchId, DateOnly from, DateOnly to, string status, string? loanNo, CancellationToken ct);
    Task<ApprovalLoan?> LockAsync(int branchId, int id, CancellationToken ct);
    Task InsertScheduleAsync(int loanId, IReadOnlyList<ScheduleLine> schedule, CancellationToken ct);
    Task MarkApprovedAsync(int id, DateOnly date, int userId, long voucherId, string remarks, CancellationToken ct);
    /// <summary>APPROVED -> PENDING: schedule removed, approval cleared.</summary>
    Task RevertToPendingAsync(int id, DateOnly date, int userId, string? remarks, CancellationToken ct);
    Task MarkRejectedAsync(int id, DateOnly date, int userId, string? remarks, CancellationToken ct);
}
