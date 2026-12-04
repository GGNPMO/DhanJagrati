using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Recovery;

public sealed class LoanHeader
{
    public int LoanId { get; init; }
    public string LoanNo { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public string Status { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
    public DateOnly? ApprovedOn { get; init; }
    public DateOnly? DisbursedOn { get; init; }
    public DateOnly? ClosedOn { get; init; }
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string PlanCode { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal InterestRate { get; init; }
    public short NoOfInstallments { get; init; }
    public decimal EmiAmount { get; init; }
    public string EmiMode { get; init; } = "";
    public int EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public decimal LateFeePerInstallment { get; init; }
    public decimal PreCloseChargesPct { get; init; }
    public int? SavingAccountId { get; init; }
    public string? SavingAccountNo { get; init; }
}

public sealed class ScheduleState
{
    public short InstallmentNo { get; init; }
    public DateOnly DueDate { get; init; }
    public decimal EmiAmount { get; init; }
    public decimal PrincipalAmount { get; init; }
    public decimal InterestAmount { get; init; }
    public decimal PrincipalPaid { get; init; }
    public decimal InterestPaid { get; init; }
    public decimal LateFeePaid { get; init; }
    public string Status { get; init; } = "";

    public InstallmentPosition ToPosition() =>
        new(InstallmentNo, DueDate, EmiAmount, PrincipalAmount, InterestAmount, PrincipalPaid,
            Status == "WAIVED" ? InterestAmount : InterestPaid, LateFeePaid);
}

/// <summary>A loan with its repayment schedule.</summary>
public sealed record LoanPosition(LoanHeader Loan, IReadOnlyList<ScheduleState> Schedule);

public sealed record LateFeeSettings(bool Enabled, int GraceDays);

public sealed record SchedulePayment(int InstallmentNo, decimal Principal, decimal Interest, decimal LateFee);

public sealed class RecoveryInput
{
    public int LoanId { get; set; }
    public DateOnly? TransDate { get; set; }
    /// <summary>Amount towards EMIs (principal + interest).</summary>
    public decimal Amount { get; set; }
    public decimal LateFee { get; set; }
    public decimal ChequeBounceCharges { get; set; }
    public string? PaymentMode { get; set; }
    public int? LedgerId { get; set; }
    public string? ChequeNo { get; set; }
    public DateOnly? ChequeDate { get; set; }
    public string? BankName { get; set; }
    public string? RefTransNo { get; set; }
    public string? Remarks { get; set; }
    public string? EmployeeCode { get; set; }
    public string? SavingAccountNo { get; set; }
}

public sealed class RecoveryPrefill
{
    public required LoanHeader Loan { get; init; }
    public int? NextInstallmentNo { get; init; }
    public DateOnly? NextDueDate { get; init; }
    public DateOnly? FollowingDueDate { get; init; }
    public decimal NextInstallmentBalance { get; init; }
    public int OverdueCount { get; init; }
    public decimal OverdueAmount { get; init; }
    public decimal LateFeeSuggested { get; init; }
    public decimal TotalOutstanding { get; init; }
    public int PaidInstallments { get; init; }
    public required IReadOnlyList<ScheduleState> Schedule { get; init; }
}

public sealed record ReceiptLine(int InstallmentNo, string TransNo, decimal Principal, decimal Interest, decimal LateFee);

public sealed record RecoveryReceipt(
    string ReceiptNo, string VoucherNo, DateOnly TransDate, int LoanId, string LoanNo, string MemberName, string PaymentMode,
    IReadOnlyList<ReceiptLine> Lines, decimal BounceCharges, decimal Total, bool LoanClosed, decimal? SavingBalance);

public sealed class ReceiptHistoryItem
{
    public string ReceiptNo { get; init; } = "";
    public DateOnly TransDate { get; init; }
    public string PaymentMode { get; init; } = "";
    public string Installments { get; init; } = "";
    public decimal Principal { get; init; }
    public decimal Interest { get; init; }
    public decimal LateFee { get; init; }
    public decimal BounceCharges { get; init; }
    public decimal Total { get; init; }
    public bool IsReversed { get; init; }
    public string? VoucherNo { get; init; }
    public bool IsBulk { get; init; }
}

public sealed class BulkDueItem
{
    public int LoanId { get; init; }
    public string LoanNo { get; init; } = "";
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string? SavingAccountNo { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public string? GroupName { get; init; }
    public decimal EmiAmount { get; init; }
    public short FirstInstallmentNo { get; init; }
    public DateOnly FirstDueDate { get; init; }
    public int DueCount { get; init; }
    public decimal DueAmount { get; init; }
}

public sealed class BulkRecoveryInput
{
    public DateOnly? PaidDate { get; set; }
    public string? PaymentMode { get; set; }
    public int? LedgerId { get; set; }
    public string? EmployeeCode { get; set; }
    public int? GroupId { get; set; }
    public DateOnly DueFrom { get; set; }
    public DateOnly DueTo { get; set; }
    public List<BulkItem> Items { get; set; } = [];
}

public sealed class BulkItem
{
    public int LoanId { get; set; }
    public decimal Amount { get; set; }
}

public sealed record BulkResult(int LoanId, string? LoanNo, bool Success, string Message, string? ReceiptNo);

public sealed record ReverseRequest(DateOnly? Date);

/// <summary>One installment line of a receipt (loan.LoanRecovery).</summary>
public sealed record RecoveryLineRecord(
    string TransNo, DateOnly Date, int BranchId, int LoanId, int InstallmentNo, decimal EmiAmount, decimal Principal, decimal Interest,
    decimal CurrentLateFee, decimal LateFee, decimal BounceCharges, decimal NetAmount, string PaymentMode, string? RefTransNo, string? ChequeNo,
    DateOnly? ChequeDate, string? BankName, string ReceiptNo, string? Remarks, int EmployeeId, int? BatchId, long VoucherId, long? SavingTxnId, int UserId);

public sealed class ReceiptLineForReversal
{
    public long RecoveryId { get; init; }
    public int LoanId { get; init; }
    public short InstallmentNo { get; init; }
    public decimal PrincipalAmount { get; init; }
    public decimal InterestAmount { get; init; }
    public decimal LateFeePaid { get; init; }
    public decimal NetAmount { get; init; }
    public long? VoucherId { get; init; }
    public long? SavingTxnId { get; init; }
    public string LoanStatus { get; init; } = "";
    public string LoanNo { get; init; } = "";
}

public sealed record BulkBatchRecord(
    int BranchId, int? EmployeeId, int? GroupId, DateOnly DueFrom, DateOnly DueTo, DateOnly PaidDate, string PaymentMode, string SelectionMode, int UserId);

public sealed class SettlementView
{
    public required LoanHeader Loan { get; init; }
    public required SettlementQuote Quote { get; init; }
    public decimal SuggestedLateFee { get; init; }
    public int OpenInstallments { get; init; }
    public bool CanClose { get; init; }
    public bool CanReopen { get; init; }
    public LastSettlement? Last { get; init; }
}

public sealed class LastSettlement
{
    public int SettlementId { get; init; }
    public string ActionType { get; init; } = "";
    public DateOnly ActionDate { get; init; }
    public decimal NetCloseAmount { get; init; }
    public string? VoucherNo { get; init; }
    public string? Remarks { get; init; }
}

public sealed class SettlementInput
{
    public int LoanId { get; set; }
    public DateOnly? Date { get; set; }
    public decimal? LateFee { get; set; }
    public decimal? PreCloseCharges { get; set; }
    public string? PaymentMode { get; set; }
    public int? LedgerId { get; set; }
    public string? ChequeNo { get; set; }
    public string? SavingAccountNo { get; set; }
    public string? Remarks { get; set; }
}

public sealed record ReopenRequest(int LoanId, DateOnly? Date, string? Remarks);

public sealed record SettlementCloseRecord(
    int LoanId, DateOnly Date, SettlementQuote Quote, decimal LateFee, decimal Charges, decimal Net, string PaymentMode, string? Remarks, int UserId);

public sealed record SettlementLineRecord(int InstallmentNo, decimal PrincipalPaid, decimal InterestPaid, string PreviousStatus);

public sealed class SettlementState
{
    public int SettlementId { get; init; }
    public string ActionType { get; init; } = "";
    public long? VoucherId { get; init; }
    public long? SavingTxnId { get; init; }
    public decimal NetCloseAmount { get; init; }
}
