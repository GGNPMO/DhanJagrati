namespace DhanJagrati.Application.Savings;

public sealed class SavingProductRow
{
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public decimal InterestRate { get; init; }
    public decimal MinOpeningDeposit { get; init; }
    public decimal MinBalance { get; init; }
    public bool AllowWithdrawal { get; init; }
}

public sealed class SavingAccountInput
{
    public string? MemberNo { get; set; }
    public string? JointMemberNo { get; set; }
    public int ProductId { get; set; }
    public DateOnly? OpenDate { get; set; }
    public string? EmployeeCode { get; set; }
    public string? NomineeName { get; set; }
    public int? NomineeRelationId { get; set; }
    public decimal OpeningDeposit { get; set; }
    public string? PaymentMode { get; set; }
    public int? LedgerId { get; set; }
    public string? ChequeNo { get; set; }
}

public sealed class SavingAccountDetail
{
    public int Id { get; init; }
    public string AccountNo { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string? MobileNo { get; init; }
    public string? JointMemberNo { get; init; }
    public string? JointMemberName { get; init; }
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public DateOnly OpenDate { get; init; }
    public string? EmployeeCode { get; init; }
    public string? EmployeeName { get; init; }
    public string? NomineeName { get; init; }
    public int? NomineeRelationId { get; init; }
    public decimal CurrentBalance { get; init; }
    public decimal MinBalance { get; init; }
    public bool AllowWithdrawal { get; init; }
    public string Status { get; init; } = "";
    public DateOnly? ClosedOn { get; init; }
}

public sealed class SavingListItem
{
    public int Id { get; init; }
    public string AccountNo { get; init; } = "";
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string ProductCode { get; init; } = "";
    public decimal CurrentBalance { get; init; }
    public string Status { get; init; } = "";
    public DateOnly OpenDate { get; init; }
}

public sealed class SavingTxnInput
{
    public string? TxnType { get; set; }
    public DateOnly? TxnDate { get; set; }
    public decimal Amount { get; set; }
    public string? PaymentMode { get; set; }
    public int? LedgerId { get; set; }
    public string? ChequeNo { get; set; }
    public string? Narration { get; set; }
}

public sealed class StatementLine
{
    public string TxnNo { get; init; } = "";
    public DateOnly TxnDate { get; init; }
    public string TxnType { get; init; } = "";
    public string PaymentMode { get; init; } = "";
    public string? ChequeNo { get; init; }
    public string? Narration { get; init; }
    public decimal Withdrawal { get; init; }
    public decimal Deposit { get; init; }
    public decimal BalanceAfter { get; init; }
}

public sealed record SavingStatement(decimal OpeningBalance, IReadOnlyList<StatementLine> Lines);
public sealed record SavingTxnResult(long TxnId, string TxnNo, decimal BalanceAfter);

/// <summary>References resolved while opening an account.</summary>
public sealed class SavingOpenRefs
{
    public int? MemberId { get; init; }
    public int? JointMemberId { get; init; }
    public int? EmployeeId { get; init; }
    public decimal? MinOpeningDeposit { get; init; }
    public int? DepositLedgerId { get; init; }
    public bool? ProductActive { get; init; }
}

public sealed class SavingAccountState
{
    public string Status { get; init; } = "";
    public decimal CurrentBalance { get; init; }
    public decimal MinBalance { get; init; }
}

/// <summary>Member's saving account debited for a loan receipt, with the product's deposit ledger.</summary>
public sealed class SavingDebitAccount
{
    public int AccountId { get; init; }
    public int DepositLedgerId { get; init; }
}

public sealed record SavingTxnRecord(
    string TxnNo, int AccountId, DateOnly Date, int BranchId, string TxnType, char Direction, decimal Amount, decimal BalanceAfter,
    string PaymentMode, string? ChequeNo, string? Narration, string? SourceModule, long? SourceId, long? VoucherId, int UserId);
