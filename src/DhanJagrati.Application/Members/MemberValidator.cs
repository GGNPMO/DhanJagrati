using DhanJagrati.Domain.Members;

namespace DhanJagrati.Application.Members;

/// <summary>Normalisation and field rules for <see cref="MemberInput"/> (no I/O).</summary>
public static class MemberValidator
{
    public static void Normalize(MemberInput m)
    {
        m.FileNo = Text.Clean(m.FileNo, upper: true);
        m.AadhaarNo = NormalizeAadhaar(m.AadhaarNo);
        m.MemberName = Text.Clean(m.MemberName, upper: true);
        m.GuardianName = Text.Clean(m.GuardianName, upper: true);
        m.MotherName = Text.Clean(m.MotherName, upper: true);
        m.Gender = Text.Clean(m.Gender, upper: true);
        m.MaritalStatus = Text.Clean(m.MaritalStatus, upper: true);
        m.PanNo = NormalizePan(m.PanNo);
        m.IfscCode = Text.Clean(m.IfscCode, upper: true);
        m.BankAccountNo = Text.Clean(m.BankAccountNo);
        m.AddressLine = Text.Clean(m.AddressLine, upper: true);
        m.PermanentAddress = Text.Clean(m.PermanentAddress, upper: true);
        m.PinCode = Text.Clean(m.PinCode);
        m.MobileNo = Text.Clean(m.MobileNo);
        m.PhoneNo = Text.Clean(m.PhoneNo);
        m.Email = Text.Clean(m.Email)?.ToLowerInvariant();
        m.PassportNo = Text.Clean(m.PassportNo, upper: true);
        m.NomineeName = Text.Clean(m.NomineeName, upper: true);
        m.NomineeGuardianName = Text.Clean(m.NomineeGuardianName, upper: true);
        m.RefMemberNo = Text.Clean(m.RefMemberNo, upper: true);
        m.IdProofNo = Text.Clean(m.IdProofNo, upper: true);
        m.SocialCategory = Text.Clean(m.SocialCategory, upper: true);
        m.AddressProofType = Text.Clean(m.AddressProofType, upper: true);
        m.AddressProofNo = Text.Clean(m.AddressProofNo, upper: true);
        m.IdentityProofType = Text.Clean(m.IdentityProofType, upper: true);
    }

    public static string? NormalizeAadhaar(string? value) => Text.Clean(value)?.Replace(" ", "");
    public static string? NormalizePan(string? value) => Text.Clean(value, upper: true);

    /// <summary>Field rules that need no database access.</summary>
    public static FieldValidator Validate(MemberInput m, DateOnly today)
    {
        var v = new FieldValidator();
        v.Required(m.MemberName, "memberName");
        v.MaxLength(m.MemberName, 100, "memberName");
        v.Required(m.Gender, "gender");
        v.OneOf(m.Gender, MemberRules.Genders, "gender");
        v.OneOf(m.MaritalStatus, MemberRules.MaritalStatuses, "maritalStatus");
        v.Required(m.SocialCategory, "socialCategory");
        v.OneOf(m.SocialCategory, MemberRules.SocialCategories, "socialCategory");

        // KYC: two different documents from the application form
        v.Required(m.AddressProofType, "addressProofType");
        v.OneOf(m.AddressProofType, MemberRules.KycDocumentCodes, "addressProofType");
        v.Required(m.IdentityProofType, "identityProofType");
        v.OneOf(m.IdentityProofType, MemberRules.KycDocumentCodes, "identityProofType");
        if (m.AddressProofType is not null && m.AddressProofType == m.IdentityProofType)
            v.Add("identityProofType", "Choose a different document from the address proof (two documents are required).");
        string[] proofs = [m.AddressProofType ?? "", m.IdentityProofType ?? ""];
        if (proofs.Contains("AADHAAR") && m.AadhaarNo is null) v.Add("aadhaarNo", "Enter the Aadhaar number (Aadhaar card is a proof).");
        if (proofs.Contains("PAN") && m.PanNo is null) v.Add("panNo", "Enter the PAN number (PAN card is a proof).");
        v.MaxLength(m.AddressProofNo, 30, "addressProofNo");

        v.Required(m.RegistrationDate, "registrationDate");
        v.Required(m.AddressLine, "addressLine");
        v.MaxLength(m.AddressLine, 300, "addressLine");
        v.MaxLength(m.PermanentAddress, 300, "permanentAddress");
        v.MaxLength(m.GuardianName, 100, "guardianName");
        v.MaxLength(m.MotherName, 100, "motherName");
        v.MaxLength(m.FileNo, 20, "fileNo");
        v.MaxLength(m.BankAccountNo, 30, "bankAccountNo");
        v.MaxLength(m.PhoneNo, 20, "phoneNo");
        v.MaxLength(m.PassportNo, 20, "passportNo");
        v.MaxLength(m.IdProofNo, 30, "idProofNo");
        v.MaxLength(m.NomineeName, 100, "nomineeName");
        v.MaxLength(m.NomineeGuardianName, 100, "nomineeGuardianName");
        v.MaxLength(m.Email, 120, "email");
        v.Pattern(m.AadhaarNo, MemberRules.AadhaarPattern, "aadhaarNo", "Aadhaar must be 12 digits.");
        v.Pattern(m.MobileNo, MemberRules.MobilePattern, "mobileNo", "Enter a 10-digit mobile number.");
        v.Pattern(m.PhoneNo, MemberRules.MobilePattern, "phoneNo", "Enter a 10-digit mobile number.");
        v.Pattern(m.PinCode, MemberRules.PinCodePattern, "pinCode", "PIN code must be 6 digits.");
        v.Pattern(m.PanNo, MemberRules.PanPattern, "panNo", "Invalid PAN format (e.g. ABCDE1234F).");
        v.Pattern(m.IfscCode, MemberRules.IfscPattern, "ifscCode", "Invalid IFSC code (e.g. SBIN0001234).");
        v.Pattern(m.Email, MemberRules.EmailPattern, "email", "Invalid email address.");
        if (m.MonthlyIncome is < 0) v.Add("monthlyIncome", "Cannot be negative.");
        if (m.RegistrationDate > today) v.Add("registrationDate", "Cannot be in the future.");
        if (m.DateOfBirth is { } dob)
        {
            var age = MemberRules.AgeOn(dob, m.RegistrationDate ?? today);
            if (dob > today) v.Add("dateOfBirth", "Cannot be in the future.");
            else if (age < MemberRules.MinimumAge) v.Add("dateOfBirth", $"Member must be at least {MemberRules.MinimumAge} years old.");
            else if (age > MemberRules.MaximumAge) v.Add("dateOfBirth", "Check the date of birth.");
        }
        if (m.NomineeDob > today) v.Add("nomineeDob", "Cannot be in the future.");
        return v;
    }
}
