namespace DhanJagrati.Application.Security;

public sealed record UserRecord(
    int UserId, string UserName, string DisplayName, string? PasswordHash, string RoleCode,
    int DefaultBranchId, bool MustChangePassword, int FailedLoginCount, DateTime? LockedUntil, bool IsActive);

public sealed class SessionInfo
{
    public Guid SessionId { get; init; }
    public int UserId { get; init; }
    public string UserName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string RoleCode { get; init; } = "";
    public int BranchId { get; init; }
    public string BranchCode { get; init; } = "";
    public string BranchName { get; init; } = "";
    public DateOnly BusinessDate { get; init; }
    public bool MustChangePassword { get; init; }
}

public sealed record BranchOption(int BranchId, string BranchCode, string BranchName, bool IsHeadOffice);

public sealed record CompanyInfo(string CompanyName, string? AddressLine, string? City, string? PinCode);

public sealed class UserListItem
{
    public int Id { get; init; }
    public string UserName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string RoleCode { get; init; } = "";
    public int DefaultBranchId { get; init; }
    public string DefaultBranchName { get; init; } = "";
    public string? EmployeeCode { get; init; }
    public bool IsActive { get; init; }
    public bool MustChangePassword { get; init; }
    public bool IsLocked { get; init; }
    public DateTime? LastLoginAt { get; init; }
    /// <summary>Comma-separated branch ids the user may work in.</summary>
    public string BranchIds { get; init; } = "";
}

public sealed class UserInput
{
    public string? UserName { get; set; }
    public string? DisplayName { get; set; }
    public string? RoleCode { get; set; }
    public int DefaultBranchId { get; set; }
    public int[] BranchIds { get; set; } = [];
    public string? EmployeeCode { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Required when creating a user; must be changed at first login.</summary>
    public string? TemporaryPassword { get; set; }
}


public sealed record LoginRequest(string? UserName, string? Password);
public sealed record ChangePasswordRequest(string? UserName, string? OldPassword, string? NewPassword, string? ConfirmPassword);
public sealed record SelectBranchRequest(int BranchId, DateOnly BusinessDate);
public sealed record ResetPasswordRequest(string? TemporaryPassword);

/// <summary>Key/value pair (not a dictionary, so the JSON key policy does not rewrite setting keys).</summary>
public sealed record SettingValue(string Key, string Value);

public sealed record MeResponse(
    string UserName, string DisplayName, string Role,
    int BranchId, string BranchCode, string BranchName, DateOnly BusinessDate, DateOnly Today,
    bool MustChangePassword, string? CompanyName, string? CompanyAddress, IReadOnlyList<SettingValue> Settings);

public enum LoginStatus { Ok, Missing, Locked, Invalid }

public sealed record LoginResult(LoginStatus Status, UserRecord? User = null, Guid SessionId = default);

public enum TemporaryPasswordResult { Set, UnknownUser, AlreadyHasPassword, WeakPassword }
