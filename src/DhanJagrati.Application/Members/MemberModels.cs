using DhanJagrati.Domain.Members;

namespace DhanJagrati.Application.Members;

/// <summary>Editable member (customer) fields.</summary>
public sealed class MemberInput
{
    public string? FileNo { get; set; }
    public string? AadhaarNo { get; set; }
    public DateOnly? RegistrationDate { get; set; }
    public int? SalutationId { get; set; }
    public string? MemberName { get; set; }
    public int? GuardianRelationId { get; set; }
    public string? GuardianName { get; set; }
    public string? MotherName { get; set; }
    public string? Gender { get; set; }
    public int? ReligionId { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public decimal? MonthlyIncome { get; set; }
    public string? MaritalStatus { get; set; }
    public bool IsSeniorCitizen { get; set; }
    public bool IsHandicapped { get; set; }
    public bool IsSpecialCategory { get; set; }
    public int? OccupationId { get; set; }
    public string? PanNo { get; set; }
    public int? BankId { get; set; }
    public string? IfscCode { get; set; }
    public string? BankAccountNo { get; set; }
    public string? AddressLine { get; set; }
    public string? PermanentAddress { get; set; }
    public int? VillageId { get; set; }
    public int? CityId { get; set; }
    public int? StateId { get; set; }
    public int? CountryId { get; set; }
    public string? PinCode { get; set; }
    public string? MobileNo { get; set; }
    public string? PhoneNo { get; set; }
    public string? Email { get; set; }
    public string? PassportNo { get; set; }
    public string? NomineeName { get; set; }
    public string? NomineeGuardianName { get; set; }
    public DateOnly? NomineeDob { get; set; }
    public int? NomineeRelationId { get; set; }
    public string? RefMemberNo { get; set; }
    public bool KycAadhaar { get; set; }
    public bool KycVoterId { get; set; }
    public bool KycDrivingLicense { get; set; }
    public bool KycOtherProof { get; set; }
    public string? IdProofNo { get; set; }
    public int? GroupId { get; set; }
    public int? DesignationId { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>GENERAL / OBC / SC_ST</summary>
    public string? SocialCategory { get; set; }
    /// <summary>Address proof document (code from <see cref="MemberRules.KycDocumentCodes"/>) and its number.</summary>
    public string? AddressProofType { get; set; }
    public string? AddressProofNo { get; set; }
    /// <summary>Identity proof document; its number is IdProofNo.</summary>
    public string? IdentityProofType { get; set; }
}

public sealed class MemberDetail
{
    public int Id { get; init; }
    public string MemberNo { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchName { get; init; } = "";
    public string? FileNo { get; init; }
    public string? AadhaarNo { get; init; }
    public DateOnly RegistrationDate { get; init; }
    public int? SalutationId { get; init; }
    public string MemberName { get; init; } = "";
    public int? GuardianRelationId { get; init; }
    public string? GuardianName { get; init; }
    public string? MotherName { get; init; }
    public string Gender { get; init; } = "";
    public int? ReligionId { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public decimal? MonthlyIncome { get; init; }
    public string? MaritalStatus { get; init; }
    public bool IsSeniorCitizen { get; init; }
    public bool IsHandicapped { get; init; }
    public bool IsSpecialCategory { get; init; }
    public int? OccupationId { get; init; }
    public string? PanNo { get; init; }
    public int? BankId { get; init; }
    public string? IfscCode { get; init; }
    public string? BankAccountNo { get; init; }
    public string AddressLine { get; init; } = "";
    public string? PermanentAddress { get; init; }
    public int? VillageId { get; init; }
    public int? CityId { get; init; }
    public int? StateId { get; init; }
    public int? CountryId { get; init; }
    public string? PinCode { get; init; }
    public string? MobileNo { get; init; }
    public string? PhoneNo { get; init; }
    public string? Email { get; init; }
    public string? PassportNo { get; init; }
    public string? NomineeName { get; init; }
    public string? NomineeGuardianName { get; init; }
    public DateOnly? NomineeDob { get; init; }
    public int? NomineeRelationId { get; init; }
    public string? RefMemberNo { get; init; }
    public bool KycAadhaar { get; init; }
    public bool KycVoterId { get; init; }
    public bool KycDrivingLicense { get; init; }
    public bool KycOtherProof { get; init; }
    public string? IdProofNo { get; init; }
    public int? GroupId { get; init; }
    public int? DesignationId { get; init; }
    public bool HasPhoto { get; init; }
    public bool HasSignature { get; init; }
    public bool IsPhotoVerified { get; init; }
    public bool IsActive { get; init; }
    public string? SocialCategory { get; init; }
    public string? AddressProofType { get; init; }
    public string? AddressProofNo { get; init; }
    public string? IdentityProofType { get; init; }
}

public sealed class MemberListItem
{
    public int Id { get; init; }
    public string MemberNo { get; init; } = "";
    public string? FileNo { get; init; }
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string? MobileNo { get; init; }
    public string? AadhaarNo { get; init; }
    public DateOnly RegistrationDate { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>Short member details used to auto-fill other screens (employee, loan application).</summary>
public sealed class MemberSummary
{
    public int Id { get; init; }
    public string MemberNo { get; init; } = "";
    public int BranchId { get; init; }
    public string MemberName { get; init; } = "";
    public string? GuardianName { get; init; }
    public string Gender { get; init; } = "";
    public DateOnly? DateOfBirth { get; init; }
    public string AddressLine { get; init; } = "";
    public int? CityId { get; init; }
    public int? StateId { get; init; }
    public int? CountryId { get; init; }
    public string? PinCode { get; init; }
    public string? MobileNo { get; init; }
    public string? Email { get; init; }
    public bool IsActive { get; init; }
    public bool HasPhoto { get; init; }
    public bool HasSignature { get; init; }
}

/// <summary>Another member already holding the same Aadhaar or PAN number.</summary>
public sealed class DuplicateMember
{
    /// <summary>aadhaarNo or panNo</summary>
    public string Field { get; init; } = "";
    public int MemberId { get; init; }
    public string MemberNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public string BranchName { get; init; } = "";

    public string Message => MemberRules.DuplicateIdentityMessage(Field, MemberNo, MemberName, BranchName);
}

/// <summary>Reference data the member points at, checked against the database.</summary>
public sealed record MemberReferenceCheck(bool RefMemberExists, bool GroupInBranch, bool GuardianRelationValid);

public enum MemberImage { Photo, Signature }

