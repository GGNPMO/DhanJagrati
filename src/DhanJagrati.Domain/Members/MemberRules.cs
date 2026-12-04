namespace DhanJagrati.Domain.Members;

/// <summary>Business rules for a member (customer), independent of storage and transport.</summary>
public static class MemberRules
{
    public const int MinimumAge = 18;
    public const int MaximumAge = 100;

    public static readonly string[] Genders = ["M", "F", "O"];
    public static readonly string[] MaritalStatuses = ["SINGLE", "MARRIED", "WIDOWED", "DIVORCED"];
    public static readonly string[] SocialCategories = ["GENERAL", "OBC", "SC_ST"];

    /// <summary>Documents listed on the application form ("any two of the following"): one as address proof, another as identity proof.</summary>
    public static readonly string[] KycDocumentCodes =
    [
        "PAN", "VOTER_ID", "AADHAAR", "GRAM_PRADHAN", "KISAN_PASSBOOK", "ARMS_LICENCE",
        "ELECTRICITY_BILL", "RATION_CARD", "DRIVING_LICENCE", "PASSPORT", "BANK_PASSBOOK", "OTHER"
    ];

    public const string AadhaarPattern = @"^\d{12}$";
    public const string PanPattern = @"^[A-Z]{5}\d{4}[A-Z]$";
    public const string MobilePattern = @"^[6-9]\d{9}$";
    public const string PinCodePattern = @"^\d{6}$";
    public const string IfscPattern = @"^[A-Z]{4}0[A-Z0-9]{6}$";
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";

    /// <summary>Completed years on <paramref name="onDate"/>.</summary>
    public static int AgeOn(DateOnly dateOfBirth, DateOnly onDate) =>
        onDate.Year - dateOfBirth.Year - (onDate < dateOfBirth.AddYears(onDate.Year - dateOfBirth.Year) ? 1 : 0);

    /// <summary>Aadhaar and PAN identify one person, so each may belong to only one member.</summary>
    public static string DuplicateIdentityMessage(string field, string memberNo, string memberName, string branchName) =>
        $"{(field == "panNo" ? "PAN" : "Aadhaar")} already registered for member {memberNo} - {memberName} ({branchName} branch).";
}
