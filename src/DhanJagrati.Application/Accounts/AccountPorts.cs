namespace DhanJagrati.Application.Accounts;

public interface ILedgerRepository
{
    Task<IReadOnlyList<AccountNatureRow>> NaturesAsync(CancellationToken ct);
    Task<IReadOnlyList<LedgerRow>> ListAsync(int branchId, CancellationToken ct);
    Task<LedgerRow?> GetAsync(int id, CancellationToken ct);
    /// <summary>Parent group, and whether placing <paramref name="selfId"/> under it would create a loop.</summary>
    Task<LedgerParent?> GetParentAsync(int parentId, int? selfId, CancellationToken ct);
    Task<string?> NatureReportHeadAsync(byte natureId, CancellationToken ct);
    Task<int> InsertAsync(LedgerRecord ledger, int userId, CancellationToken ct);
    Task UpdateAsync(int id, LedgerRecord ledger, CancellationToken ct);
    /// <summary>Sets the branch opening balance; null or 0 removes it.</summary>
    Task SaveOpeningAsync(int ledgerId, int branchId, decimal? amount, string? balType, DateOnly date, CancellationToken ct);
    Task<LedgerUsage?> GetUsageAsync(int id, CancellationToken ct);
    Task<DeleteOutcome> DeleteAsync(int id, CancellationToken ct);
}

public interface IVoucherRepository
{
    Task<IReadOnlyList<VoucherListItem>> SearchAsync(int branchId, DateOnly from, DateOnly to, string? term, bool manualOnly, CancellationToken ct);
    Task<VoucherDetail?> GetAsync(int branchId, long id, CancellationToken ct);
    Task<long?> NavigateAsync(int branchId, Navigate direction, string? fromNo, CancellationToken ct);
    Task<IReadOnlyList<VoucherLedger>> GetLedgersAsync(int debitLedgerId, int creditLedgerId, CancellationToken ct);
    Task<bool> IsActiveBranchAsync(int branchId, CancellationToken ct);
    Task SetTransferInfoAsync(long voucherId, int? transferToBranchId, string? sanctionNo, CancellationToken ct);
    Task<VoucherCancelInfo?> LockForCancelAsync(int branchId, long id, CancellationToken ct);
}

public interface IAccountReports
{
    Task<CashBook> CashBookAsync(int branchId, DateOnly from, DateOnly to, int? cashLedgerId, int? groupLedgerId, string mode, CancellationToken ct);
    Task<IReadOnlyList<TrialBalanceRow>> TrialBalanceAsync(int? branchId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<ProfitLoss> ProfitLossAsync(int? branchId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<IReadOnlyList<StatementRow>> BalanceSheetAsync(int? branchId, DateOnly asOn, CancellationToken ct);
    Task<LedgerStatement> LedgerStatementAsync(int? branchId, int ledgerId, DateOnly from, DateOnly to, CancellationToken ct);
}
