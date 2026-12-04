namespace DhanJagrati.Application.Employees;

public sealed class EmployeeInput
{
    public DateOnly? JoiningDate { get; set; }
    /// <summary>Introducer advisor code; empty = company is the introducer (root of the chain).</summary>
    public string? IntroducerCode { get; set; }
    public int? InitialRankId { get; set; }
    public int? CurrentRankId { get; set; }
    public string? MemberNo { get; set; }
    public string? EmployeeName { get; set; }
    public string? GuardianName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? AddressLine { get; set; }
    public int? CityId { get; set; }
    public int? StateId { get; set; }
    public int? CountryId { get; set; }
    public string? PinCode { get; set; }
    public string? MobileNo { get; set; }
    public string? PhoneNo { get; set; }
    public string? Email { get; set; }
    public string? PassportNo { get; set; }
    public string? NomineeName { get; set; }
    public DateOnly? NomineeDob { get; set; }
    public int? NomineeRelationId { get; set; }
    public decimal JoiningFee { get; set; }
    public string? JoiningFeeMode { get; set; }
    public string? JoiningFeeRefNo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class EmployeeDetail
{
    public int Id { get; init; }
    public string EmployeeCode { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public DateOnly JoiningDate { get; init; }
    public string? IntroducerCode { get; init; }
    public string? IntroducerName { get; init; }
    public short? IntroducerRankNo { get; init; }
    public int? InitialRankId { get; init; }
    public int? CurrentRankId { get; init; }
    public string? MemberNo { get; init; }
    public string EmployeeName { get; init; } = "";
    public string? GuardianName { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? AddressLine { get; init; }
    public int? CityId { get; init; }
    public int? StateId { get; init; }
    public int? CountryId { get; init; }
    public string? PinCode { get; init; }
    public string? MobileNo { get; init; }
    public string? PhoneNo { get; init; }
    public string? Email { get; init; }
    public string? PassportNo { get; init; }
    public string? NomineeName { get; init; }
    public DateOnly? NomineeDob { get; init; }
    public int? NomineeRelationId { get; init; }
    public decimal JoiningFee { get; init; }
    public string? JoiningFeeMode { get; init; }
    public string? JoiningFeeRefNo { get; init; }
    public bool IsActive { get; init; }
}

public sealed class EmployeeListItem
{
    public int Id { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public string? RankCode { get; init; }
    public string? MobileNo { get; init; }
    public DateOnly JoiningDate { get; init; }
    public string? IntroducerCode { get; init; }
    public string BranchName { get; init; } = "";
    public bool IsActive { get; init; }
}

public sealed class EmployeeSummary
{
    public int Id { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public short? RankNo { get; init; }
    public string? RankCode { get; init; }
    public bool IsActive { get; init; }
}

public sealed record ChainLink(int Level, string AdvisorCode, string? AdvisorRank, string AdvisorName);

public sealed class AttendanceRow
{
    public int EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string EmployeeName { get; init; } = "";
    public string? Status { get; init; }
    /// <summary>HH:mm:ss</summary>
    public string? InTime { get; init; }
    public string? OutTime { get; init; }
    public string? Remarks { get; init; }
}

public sealed class AttendanceEntry
{
    public int EmployeeId { get; set; }
    public string? Status { get; set; }
    /// <summary>HH:mm or HH:mm:ss</summary>
    public string? InTime { get; set; }
    public string? OutTime { get; set; }
    public string? Remarks { get; set; }
}

public sealed record AttendanceSaveRequest(DateOnly Date, List<AttendanceEntry> Entries);

/// <summary>Introducer and member resolved for an advisor.</summary>
public sealed class EmployeeLinks
{
    public int? IntroducerId { get; init; }
    public short? IntroducerRankNo { get; init; }
    public int? MemberId { get; init; }
    public int CreatesCycle { get; init; }
}

public sealed record AttendanceMark(int EmployeeId, string Status, TimeOnly? InTime, TimeOnly? OutTime, string? Remarks);
