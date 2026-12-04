namespace DhanJagrati.Application.Savings;

public interface ISavingRepository
{
    Task<IReadOnlyList<SavingProductRow>> ProductsAsync(CancellationToken ct);
    Task<IReadOnlyList<SavingListItem>> SearchAsync(int branchId, string? term, string? memberNo, CancellationToken ct);
    Task<SavingAccountDetail?> GetAsync(int branchId, int id, CancellationToken ct);
    Task<SavingAccountDetail?> FindByNumberAsync(int branchId, string accountNo, CancellationToken ct);
    Task<SavingOpenRefs> ResolveOpenRefsAsync(int branchId, SavingAccountInput input, CancellationToken ct);
    Task<int> InsertAccountAsync(string accountNo, int branchId, SavingOpenRefs refs, SavingAccountInput input, DateOnly openDate, int userId, CancellationToken ct);
    Task<int> DepositLedgerOfProductAsync(int productId, CancellationToken ct);
    /// <summary>Closes an open account with zero balance; false otherwise.</summary>
    Task<bool> CloseAsync(int branchId, int accountId, DateOnly date, int userId, CancellationToken ct);
    Task<bool> ExistsInBranchAsync(int branchId, int accountId, CancellationToken ct);
    Task<SavingStatement> StatementAsync(int accountId, DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>
    /// Adds <paramref name="delta"/> to an ACTIVE account atomically, refusing a debit below the product minimum
    /// (zero for reversals). Returns the new balance, or null when refused.
    /// </summary>
    Task<decimal?> TryMoveBalanceAsync(int accountId, decimal delta, string txnType, int userId, CancellationToken ct);
    Task<SavingAccountState?> GetStateAsync(int accountId, CancellationToken ct);
    Task<long> InsertTxnAsync(SavingTxnRecord txn, CancellationToken ct);
    Task<int> AccountOfTxnAsync(long txnId, CancellationToken ct);
    Task MarkTxnReversedAsync(long txnId, CancellationToken ct);
    /// <summary>The borrower's account in the branch (for paying a loan from savings).</summary>
    Task<SavingDebitAccount?> FindBorrowerAccountAsync(string accountNo, int branchId, int loanId, CancellationToken ct);
}
