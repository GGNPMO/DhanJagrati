namespace DhanJagrati.Application.Recovery;

/// <summary>Loan + schedule state shared by recovery and settlement.</summary>
public interface ILoanPositionStore
{
    /// <summary>Loan of the branch by id or number, optionally locked with its schedule rows.</summary>
    Task<LoanPosition?> LoadAsync(int branchId, int? loanId, string? loanNo, bool forUpdate, CancellationToken ct);
    /// <summary>LOAN.LATEFEE.MODE / GRACE_DAYS.</summary>
    Task<LateFeeSettings> LateFeeSettingsAsync(CancellationToken ct);
    /// <summary>Adds paid amounts (negative to undo) to schedule rows and recomputes their status.</summary>
    Task ApplyToScheduleAsync(int loanId, IEnumerable<SchedulePayment> parts, DateOnly? paidDate, CancellationToken ct);
    Task<int> CountOpenInstallmentsAsync(int loanId, CancellationToken ct);
    /// <summary>Status change with a loan.LoanStatusHistory row; closing sets ClosedOn, re-opening clears it.</summary>
    Task ChangeStatusAsync(int loanId, string action, string fromStatus, string toStatus, DateOnly date, string? remarks, int userId, CancellationToken ct);
    Task<int?> FindEmployeeIdAsync(string employeeCode, CancellationToken ct);
}

public interface IRecoveryRepository
{
    Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(int branchId, int loanId, CancellationToken ct);
    Task<IReadOnlyList<BulkDueItem>> BulkDueAsync(int branchId, string? employeeCode, int? groupId, DateOnly from, DateOnly to, CancellationToken ct);
    Task InsertLineAsync(RecoveryLineRecord line, CancellationToken ct);
    /// <summary>Lines of a receipt that is not reversed (locked).</summary>
    Task<IReadOnlyList<ReceiptLineForReversal>> LockReceiptAsync(int branchId, string receiptNo, CancellationToken ct);
    Task MarkReceiptReversedAsync(string receiptNo, CancellationToken ct);
    /// <summary>The loan's latest settlement is a CLOSE that has not been re-opened.</summary>
    Task<bool> IsClosedBySettlementAsync(int loanId, CancellationToken ct);
    Task<int> CreateBulkBatchAsync(BulkBatchRecord batch, CancellationToken ct);
    Task SetBulkBatchTotalAsync(int batchId, decimal total, CancellationToken ct);
}

public interface ISettlementRepository
{
    Task<LastSettlement?> LastAsync(int loanId, CancellationToken ct);
    Task<int> InsertCloseAsync(SettlementCloseRecord close, CancellationToken ct);
    /// <summary>Settlement lines plus the schedule update: principal and due interest paid, future interest waived.</summary>
    Task ApplyCloseLinesAsync(int settlementId, int loanId, DateOnly date, IReadOnlyList<SettlementLineRecord> lines, CancellationToken ct);
    Task SetPostingRefsAsync(int settlementId, long voucherId, long? savingTxnId, CancellationToken ct);
    Task<SettlementState?> LockLastAsync(int loanId, CancellationToken ct);
    /// <summary>Restores the schedule rows changed by the settlement.</summary>
    Task RevertScheduleAsync(int loanId, int settlementId, CancellationToken ct);
    Task InsertReopenAsync(int loanId, DateOnly date, string remarks, int userId, CancellationToken ct);
}
