namespace DhanJagrati.Application.Accounts;

public sealed record AccountNatureRow(byte NatureId, string NatureCode, string NatureName, string ReportHead, string NormalBalance);

public sealed class LedgerRow
{
    public int Id { get; init; }
    public string LedgerName { get; init; } = "";
    public byte NatureId { get; init; }
    public string NatureName { get; init; } = "";
    public bool IsGroup { get; init; }
    public int? ParentLedgerId { get; init; }
    public string ReportHead { get; init; } = "";
    public string CashBankType { get; init; } = "N";
    public string? BankAccountNo { get; init; }
    public string? IfscCode { get; init; }
    public bool IsEditable { get; init; }
    public bool IsVisibleInBranch { get; init; }
    public bool IsDefaultGroup { get; init; }
    public bool ApplySanction { get; init; }
    public bool IsSystem { get; init; }
    public bool IsActive { get; init; }
    public decimal? OpeningBalance { get; init; }
    public string? OpeningBalType { get; init; }
    public DateOnly? OpeningDate { get; init; }
    public bool HasPostings { get; init; }
    public string? MappingKeys { get; init; }
}

public sealed class LedgerInput
{
    public string? LedgerName { get; set; }
    public bool IsGroup { get; set; }
    public byte? NatureId { get; set; }
    public int? ParentLedgerId { get; set; }
    public string? ReportHead { get; set; }
    public string? CashBankType { get; set; }
    public string? BankAccountNo { get; set; }
    public string? IfscCode { get; set; }
    public bool IsVisibleInBranch { get; set; } = true;
    public bool IsDefaultGroup { get; set; }
    public bool ApplySanction { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Opening balance for the session branch (0 / null removes it).</summary>
    public decimal? OpeningBalance { get; set; }
    public string? OpeningBalType { get; set; }
    public DateOnly? OpeningDate { get; set; }
}

public sealed class VoucherInput
{
    public DateOnly? VoucherDate { get; set; }
    public int DebitLedgerId { get; set; }
    public int CreditLedgerId { get; set; }
    public decimal Amount { get; set; }
    public string? PaymentMode { get; set; }
    public string? ChequeNo { get; set; }
    public DateOnly? ChequeDate { get; set; }
    public string? PayeeName { get; set; }
    public string? Narration { get; set; }
    /// <summary>Other branch that receives the debit side (branch transfer via INTER BRANCH A/C).</summary>
    public int? TransferToBranchId { get; set; }
    public string? SanctionNo { get; set; }
}

public sealed class VoucherListItem
{
    public long Id { get; init; }
    public string VoucherNo { get; init; } = "";
    public DateOnly VoucherDate { get; init; }
    public string VoucherType { get; init; } = "";
    public string PaymentMode { get; init; } = "";
    public decimal Amount { get; init; }
    public string? Narration { get; init; }
    public string? DebitLedgers { get; init; }
    public string? CreditLedgers { get; init; }
    public string? SourceModule { get; init; }
    public bool IsCancelled { get; init; }
}

public sealed class VoucherDetail
{
    public long Id { get; init; }
    public string VoucherNo { get; init; } = "";
    public DateOnly VoucherDate { get; init; }
    public string BranchName { get; init; } = "";
    public string VoucherType { get; init; } = "";
    public string PaymentMode { get; init; } = "";
    public string? ChequeNo { get; init; }
    public DateOnly? ChequeDate { get; init; }
    public string? PayeeName { get; init; }
    public string? Narration { get; init; }
    public decimal Amount { get; init; }
    public string? TransferToBranchName { get; init; }
    public string? SanctionNo { get; init; }
    public string? SourceModule { get; init; }
    public bool IsCancelled { get; init; }
    public DateTime? CancelledAt { get; init; }
    public string? CreatedByName { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<VoucherLineRow> Lines { get; set; } = [];
}

public sealed class VoucherLineRow
{
    public short LineNumber { get; init; }
    public string BranchName { get; init; } = "";
    public string LedgerName { get; init; } = "";
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
    public string? Narration { get; init; }
}

public sealed class CashBookTotals
{
    public decimal OpeningBalance { get; init; }
    public decimal TotalReceipts { get; init; }
    public decimal TotalPayments { get; init; }
    public decimal ClosingBalance { get; init; }
}

public sealed class CashBookSummaryRow
{
    public int LedgerId { get; init; }
    public string LedgerName { get; init; } = "";
    public decimal Receipt { get; init; }
    public decimal Payment { get; init; }
}

public sealed class CashBookDetailRow
{
    public long SrNo { get; init; }
    public DateOnly VoucherDate { get; init; }
    public string VoucherNo { get; init; } = "";
    public int LedgerId { get; init; }
    public string AccountHead { get; init; } = "";
    public string? Particulars { get; init; }
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
    public string PaymentMode { get; init; } = "";
    public string? ChequeNo { get; init; }
}

public sealed record CashBook(CashBookTotals Totals, IReadOnlyList<CashBookSummaryRow> Summary, IReadOnlyList<CashBookDetailRow> Detail);

public sealed class TrialBalanceRow
{
    public long SrNo { get; init; }
    public int LedgerId { get; init; }
    public string LedgerName { get; init; } = "";
    public string NatureName { get; init; } = "";
    public string? GroupName { get; set; }
    public decimal OpeningNet { get; init; }
    public decimal PeriodDebit { get; init; }
    public decimal PeriodCredit { get; init; }
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
}

public sealed class StatementRow
{
    public int? LedgerId { get; init; }
    public string LedgerName { get; init; } = "";
    public string Side { get; init; } = "";
    public decimal Amount { get; init; }
    public string? GroupName { get; set; }
}

public sealed class ProfitLossTotals
{
    public decimal TotalExpense { get; init; }
    public decimal TotalIncome { get; init; }
    public decimal NetProfit { get; init; }
    public decimal NetLoss { get; init; }
}

public sealed record ProfitLoss(IReadOnlyList<StatementRow> Rows, ProfitLossTotals Totals);

public sealed class LedgerStatementLine
{
    public DateOnly VoucherDate { get; init; }
    public string VoucherNo { get; init; } = "";
    public string VoucherType { get; init; } = "";
    public string PaymentMode { get; init; } = "";
    public string? ChequeNo { get; init; }
    public string? Particulars { get; init; }
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
    public decimal RunningBalance { get; init; }
}

public sealed record LedgerStatement(decimal OpeningNet, IReadOnlyList<LedgerStatementLine> Lines);


/// <summary>Ledger / group columns written from <see cref="LedgerInput"/> after normalising.</summary>
public sealed record LedgerRecord(
    string LedgerName, byte NatureId, bool IsGroup, int? ParentLedgerId, string ReportHead, string CashBankType, string? BankAccountNo,
    string? IfscCode, bool IsVisibleInBranch, bool IsDefaultGroup, bool ApplySanction, bool IsActive);

public sealed class LedgerParent
{
    public byte NatureId { get; init; }
    public string ReportHead { get; init; } = "";
    public bool IsGroup { get; init; }
    public bool CreatesCycle { get; init; }
}

public sealed class LedgerUsage
{
    public bool IsSystem { get; init; }
    public bool IsEditable { get; init; }
    public int Children { get; init; }
    public int Postings { get; init; }
    public int Mappings { get; init; }
}

public sealed class VoucherLedger
{
    public int LedgerId { get; init; }
    public string LedgerName { get; init; } = "";
    public bool IsGroup { get; init; }
    public bool IsActive { get; init; }
    public string CashBankType { get; init; } = "N";
    public bool ApplySanction { get; init; }
}

public sealed class VoucherCancelInfo
{
    public string? SourceModule { get; init; }
    public bool IsCancelled { get; init; }
    public int? TransferToBranchId { get; init; }
    public DateOnly VoucherDate { get; init; }
}
