using System.Text.RegularExpressions;
using DhanJagrati.Application.Members;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Loans;

public sealed class LoanTermsRequest
{
    public int PlanId { get; set; }
    public decimal Amount { get; set; }
    /// <summary>M / F / O: selects the male or female rate of the plan.</summary>
    public string? Gender { get; set; }
    /// <summary>Overrides the plan rate (optional).</summary>
    public decimal? Rate { get; set; }
    /// <summary>EMI typed by the user: required for MANUAL plans, an override otherwise.</summary>
    public decimal? Emi { get; set; }
    public DateOnly? EmiStartDate { get; set; }
}

public sealed class LoanTerms
{
    public required int PlanId { get; init; }
    public required string PlanCode { get; init; }
    public required string EmiMode { get; init; }
    public required string Method { get; init; }
    public decimal? Factor { get; init; }
    public required decimal Rate { get; init; }
    public required decimal CalculatedEmi { get; init; }
    public required decimal Emi { get; init; }
    public required bool IsEmiOverridden { get; init; }
    public required int Installments { get; init; }
    public required int TenureMonths { get; init; }
    public required decimal TotalRepayable { get; init; }
    public required decimal TotalInterest { get; init; }
    public required decimal ProcessingFeePct { get; init; }
    public required decimal ProcessingFee { get; init; }
    public required bool AllowEmiOverride { get; init; }
    public required string InterestSplit { get; init; }
    public required DateOnly FirstDueDate { get; init; }
    public required IReadOnlyList<ScheduleLine> Schedule { get; init; }
}

public sealed class GuarantorInput
{
    public string? MemberNo { get; set; }
    public string? GuarantorName { get; set; }
    public string? GuardianName { get; set; }
    public string? AddressLine { get; set; }
    public string? MobileNo { get; set; }
    public int? RelationId { get; set; }
    public string? IdProofNo { get; set; }
    /// <summary>Path returned by the guarantor image upload (see <see cref="GuarantorImages"/>).</summary>
    public string? PhotoPath { get; set; }
    public string? SignaturePath { get; set; }
}

public sealed class CollateralInput
{
    public string? DepositAccountNo { get; set; }
    public decimal DepositAmount { get; set; }
    public DateOnly? MaturityDate { get; set; }
    public decimal? LienAmount { get; set; }
}

/// <summary>Loan application as entered on the screen; EMI terms are recomputed on the server.</summary>
public sealed class LoanInput
{
    public DateOnly? ApplicationDate { get; set; }
    public string? MemberNo { get; set; }
    public int PlanId { get; set; }
    public decimal LoanAmount { get; set; }
    public decimal? InterestRate { get; set; }
    public decimal? EmiAmount { get; set; }
    public short NoOfUnits { get; set; } = 1;
    public DateOnly? EmiStartDate { get; set; }
    public string? DisbursementMode { get; set; }
    public int? DisbursementLedgerId { get; set; }
    public string? ChequeNo { get; set; }
    public string? Remark { get; set; }
    public string? EmployeeCode { get; set; }
    public int? GroupId { get; set; }
    public decimal? ProcessingFeePct { get; set; }
    public decimal? ProcessingFee { get; set; }
    public decimal GstAmount { get; set; }
    public decimal ShareAmount { get; set; }
    public decimal InsuranceAmount { get; set; }
    public string? SavingAccountNo { get; set; }
    public List<GuarantorInput> Guarantors { get; set; } = [];
    public List<CollateralInput> Collaterals { get; set; } = [];
}

public sealed class LoanDetail
{
    public int Id { get; init; }
    public string LoanNo { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public string Status { get; init; } = "";
    // Member
    public int MemberId { get; init; }
    public string MemberNo { get; init; } = "";
    public bool MemberHasPhoto { get; init; }
    public bool MemberHasSignature { get; init; }
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string? FileNo { get; init; }
    public string Gender { get; init; } = "";
    public string MemberAddress { get; init; } = "";
    public string? MemberMobile { get; init; }
    public string? MemberEmail { get; init; }
    public string? PinCode { get; init; }
    public string? CityName { get; init; }
    public string? StateName { get; init; }
    // Terms
    public int PlanId { get; init; }
    public string PlanCode { get; init; } = "";
    public string EmiMode { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal InterestRate { get; init; }
    public short TenureYears { get; init; }
    public short TenureMonths { get; init; }
    public short NoOfInstallments { get; init; }
    public decimal EmiAmount { get; init; }
    public string? EmiCalcMethod { get; init; }
    public bool IsEmiOverridden { get; init; }
    public short NoOfUnits { get; init; }
    public DateOnly EmiStartDate { get; init; }
    // Disbursement
    public string DisbursementMode { get; init; } = "";
    public int? DisbursementLedgerId { get; init; }
    public string? DisbursementLedgerName { get; init; }
    public string? ChequeNo { get; init; }
    public decimal? ChequeAmount { get; init; }
    public string? Remark { get; init; }
    // Relationship
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public int? GroupId { get; init; }
    // Deductions
    public decimal ProcessingFeePct { get; init; }
    public decimal ProcessingFee { get; init; }
    public decimal GstAmount { get; init; }
    public decimal ShareAmount { get; init; }
    public decimal InsuranceAmount { get; init; }
    public decimal NetDisbursedAmount { get; init; }
    public string? SavingAccountNo { get; init; }
    // Workflow
    public DateOnly? ApprovedOn { get; init; }
    public DateOnly? DisbursedOn { get; init; }
    public string? DisbursementVoucherNo { get; init; }
    public DateOnly? ClosedOn { get; init; }
    public List<GuarantorRow> Guarantors { get; set; } = [];
    public List<CollateralRow> Collaterals { get; set; } = [];
}

public sealed class GuarantorRow
{
    public string? MemberNo { get; init; }
    public string GuarantorName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string? AddressLine { get; init; }
    public string? MobileNo { get; init; }
    public int? RelationId { get; init; }
    public string? IdProofNo { get; init; }
    public string? PhotoPath { get; init; }
    public string? SignaturePath { get; init; }
}

public sealed class CollateralRow
{
    public string DepositAccountNo { get; init; } = "";
    public decimal DepositAmount { get; init; }
    public DateOnly? MaturityDate { get; init; }
    public decimal? LienAmount { get; init; }
}

public sealed class LoanListItem
{
    public int Id { get; init; }
    public string LoanNo { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string PlanCode { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal EmiAmount { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string Status { get; init; } = "";
}

public sealed class ScheduleRow
{
    public short InstallmentNo { get; init; }
    public DateOnly DueDate { get; init; }
    public decimal EmiAmount { get; init; }
    public decimal PrincipalAmount { get; init; }
    public decimal InterestAmount { get; init; }
    public decimal PrincipalPaid { get; init; }
    public decimal InterestPaid { get; init; }
    public string Status { get; init; } = "";
}

public sealed class ApprovalListItem
{
    public int LoanId { get; init; }
    public string LoanNo { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string PlanCode { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal InterestRate { get; init; }
    public short NoOfInstallments { get; init; }
    public decimal EmiAmount { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public string Status { get; init; } = "";
    public DateOnly? ApprovedOn { get; init; }
}

public sealed record ApprovalResult(int LoanId, string? LoanNo, bool Success, string Message);

public sealed record EmiPreviewRequest(decimal Amount, char Gender, decimal? Rate, decimal? ManualEmi, DateOnly? FirstDueDate);

public sealed record EmiPreviewResponse(
    string Method, decimal Rate, decimal Emi, int Installments, decimal TotalRepayable, decimal TotalInterest,
    decimal ProcessingFee, bool AllowEmiOverride, IReadOnlyList<ScheduleLine> Schedule);

public sealed record ApprovalActionRequest(List<int> LoanIds, DateOnly? Date, string? Remarks);

/// <summary>Member, employee, plan, group, ledger and guarantors referenced by an application.</summary>
public sealed class LoanReferences
{
    public int? MemberId { get; init; }
    public string Gender { get; init; } = "M";
    public bool MemberActive { get; init; }
    public int? EmployeeId { get; init; }
    public bool EmployeeActive { get; init; }
    public bool PlanActive { get; init; }
    public int GroupOk { get; init; }
    public int LedgerOk { get; init; }
    public string GuarantorMemberNos { get; init; } = "";
}

/// <summary>Values stored in loan.LoanApplication (property names match the columns).</summary>
public sealed class LoanRecord
{
    public DateOnly? ApplicationDate { get; init; }
    public int? MemberId { get; init; }
    public int PlanId { get; init; }
    public string EmiMode { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal InterestRate { get; init; }
    public short TenureYears { get; init; }
    public short TenureMonths { get; init; }
    public short NoOfInstallments { get; init; }
    public decimal EmiAmount { get; init; }
    public short NoOfUnits { get; init; }
    public DateOnly EmiStartDate { get; init; }
    public string? DisbursementMode { get; init; }
    public string? ChequeNo { get; init; }
    public decimal? ChequeAmount { get; init; }
    public int? DisbursementLedgerId { get; init; }
    public string? Remark { get; init; }
    public int? EmployeeId { get; init; }
    public int? GroupId { get; init; }
    public decimal ProcessingFeePct { get; init; }
    public decimal ProcessingFee { get; init; }
    public decimal GstAmount { get; init; }
    public decimal ShareAmount { get; init; }
    public decimal InsuranceAmount { get; init; }
    public string? SavingAccountNo { get; init; }
    public bool IsSavingTransfer { get; init; }
    public string EmiCalcMethod { get; init; } = "";
    public decimal? EmiFactor { get; init; }
    public bool IsEmiOverridden { get; init; }
}

/// <summary>A loan locked for an approval action.</summary>
public sealed class ApprovalLoan
{
    public string LoanNo { get; init; } = "";
    public string Status { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
    public string MemberName { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public decimal ProcessingFee { get; init; }
    public decimal GstAmount { get; init; }
    public decimal ShareAmount { get; init; }
    public decimal InsuranceAmount { get; init; }
    public decimal NetDisbursedAmount { get; init; }
    public int? DisbursementLedgerId { get; init; }
    public string DisbursementMode { get; init; } = "";
    public string? ChequeNo { get; init; }
    public decimal EmiAmount { get; init; }
    public short NoOfInstallments { get; init; }
    public string EmiMode { get; init; } = "";
    public DateOnly EmiStartDate { get; init; }
    public string InterestSplit { get; init; } = "FLAT";
    public long? DisbursementVoucherId { get; init; }
    public int Recoveries { get; init; }
}

public sealed class CardSearchItem
{
    public int LoanId { get; init; }
    public string LoanNo { get; init; } = "";
    public string? FileNo { get; init; }
    public string MemberName { get; init; } = "";
    public DateOnly? DisbursedOn { get; init; }
    public decimal LoanAmount { get; init; }
    public int Prints { get; init; }
}

public sealed class LoanCard
{
    public int LoanId { get; init; }
    public int MemberId { get; init; }
    public string LoanNo { get; init; } = "";
    public string? FileNo { get; init; }
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string AddressLine { get; init; } = "";
    public string? MobileNo { get; init; }
    public string Gender { get; init; } = "";
    public int? Age { get; init; }
    public string? OccupationName { get; init; }
    public DateOnly DateOfJoining { get; init; }
    public DateOnly ApplicationDate { get; init; }
    public DateOnly? DisbursedOn { get; init; }
    public decimal LoanAmount { get; init; }
    public decimal InterestRate { get; init; }
    public decimal EmiAmount { get; init; }
    public short NoOfInstallments { get; init; }
    public string EmiMode { get; init; } = "";
    public DateOnly EmiStartDate { get; init; }
    public string PlanCode { get; init; } = "";
    public string DisbursementMode { get; init; } = "";
    public string? ChequeNo { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public string BranchName { get; init; } = "";
    public bool HasPhoto { get; init; }
    public bool HasSignature { get; init; }
    public List<ScheduleRow> Schedule { get; set; } = [];
}

public sealed record CardPrintRequest(string CardType);

public sealed record UploadedImage(string Path);

/// <summary>Guarantor photo / signature files: uploaded first, then saved with the guarantor row.</summary>
public static partial class GuarantorImages
{
    public const string Folder = "guarantors";

    public static string Prefix(MemberImage kind) => kind == MemberImage.Signature ? "signature" : "photo";

    /// <summary>Only paths produced by the upload are accepted (no client-chosen file names).</summary>
    public static bool IsValid(string? path, MemberImage kind) =>
        path is null || (UploadedPath().IsMatch(path) && path.StartsWith($"{Folder}/{Prefix(kind)}-", StringComparison.Ordinal));

    [GeneratedRegex(@"^guarantors/(photo|signature)-[0-9a-f]{32}\.(jpg|png)$")]
    private static partial Regex UploadedPath();
}
