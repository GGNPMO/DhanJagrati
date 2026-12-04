namespace DhanJagrati.Application.Security;

public interface ISecurityRepository
{
    Task<UserRecord?> FindUserAsync(string userName, CancellationToken ct);
    Task<UserRecord?> GetUserAsync(int userId, CancellationToken ct);
    Task RecordFailedLoginAsync(int userId, int maxAttempts, TimeSpan lockFor, CancellationToken ct);
    /// <summary>Resets the failure counter and opens a session on the user's default branch.</summary>
    Task StartSessionAsync(Guid sessionId, UserRecord user, DateOnly businessDate, string? clientIp, CancellationToken ct);
    Task<SessionInfo?> GetActiveSessionAsync(Guid sessionId, int userId, TimeSpan idleTimeout, CancellationToken ct);
    Task EndSessionAsync(Guid sessionId, CancellationToken ct);
    Task<IReadOnlyList<BranchOption>> GetUserBranchesAsync(int userId, CancellationToken ct);
    /// <summary>False when the user may not work in the branch.</summary>
    Task<bool> SwitchBranchAsync(Guid sessionId, int userId, int branchId, DateOnly businessDate, CancellationToken ct);
    Task SetPasswordAsync(int userId, string passwordHash, bool mustChange, CancellationToken ct);
    Task AuditAsync(string userName, string eventType, int? branchId, string? clientIp, CancellationToken ct);
    Task<CompanyInfo?> GetCompanyAsync(CancellationToken ct);
    /// <summary>Temporary password (change at next login); without overwrite only for a user with no password. Returns rows updated.</summary>
    Task<int> SetTemporaryPasswordAsync(string userName, string passwordHash, bool overwrite, CancellationToken ct);
}

public interface IUserRepository
{
    Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken ct);
    Task<int?> FindEmployeeIdAsync(string employeeCode, CancellationToken ct);
    Task<int> InsertAsync(UserInput input, string passwordHash, int? employeeId, CancellationToken ct);
    Task<bool> UpdateAsync(int id, UserInput input, int? employeeId, CancellationToken ct);
    Task ReplaceBranchesAsync(int userId, IReadOnlyList<int> branchIds, CancellationToken ct);
    Task EndSessionsAsync(int userId, CancellationToken ct);
    /// <summary>Temporary password, unlock, end the user's sessions.</summary>
    Task<bool> ResetPasswordAsync(int id, string passwordHash, CancellationToken ct);
    Task<IReadOnlyList<BranchOption>> AllBranchesAsync(CancellationToken ct);
}

public static class PasswordPolicy
{
    public const string Description = "At least 8 characters with a letter and a digit.";

    public static bool IsStrong(string? password) =>
        password is { Length: >= 8 and <= 128 } && password.Any(char.IsLetter) && password.Any(char.IsDigit);
}

/// <summary>HELP menu: login, sessions, change password, select branch; plus the one-time admin password.</summary>
public sealed class AuthService(ISecurityRepository security, Admin.IAdminRepository admin, IPasswordHasher hasher, IUnitOfWork uow, IClock clock)
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);
    private static readonly string[] BackDateRoles = ["ADMIN", "MANAGER"];
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(60);

    public async Task<LoginResult> LoginAsync(LoginRequest request, string? clientIp, CancellationToken ct)
    {
        var userName = request.UserName?.Trim() ?? "";
        if (userName.Length == 0 || string.IsNullOrEmpty(request.Password)) return new LoginResult(LoginStatus.Missing);

        var user = await security.FindUserAsync(userName, ct);
        if (user is { LockedUntil: { } lockedUntil } && lockedUntil > DateTime.UtcNow)
        {
            await security.AuditAsync(userName, "LOGIN_FAIL", null, clientIp, ct);
            return new LoginResult(LoginStatus.Locked);
        }

        var verified = user is { IsActive: true, PasswordHash: not null } ? hasher.Verify(user.PasswordHash, request.Password) : PasswordCheck.Failed;
        if (user is null || verified == PasswordCheck.Failed)
        {
            if (user is not null) await security.RecordFailedLoginAsync(user.UserId, MaxFailedLogins, LockDuration, ct);
            await security.AuditAsync(userName, "LOGIN_FAIL", null, clientIp, ct);
            return new LoginResult(LoginStatus.Invalid);
        }

        if (verified == PasswordCheck.SuccessRehashNeeded)
            await security.SetPasswordAsync(user.UserId, hasher.Hash(request.Password), user.MustChangePassword, ct);

        var sessionId = Guid.NewGuid();
        await using (var tx = await uow.BeginAsync(ct))
        {
            await security.StartSessionAsync(sessionId, user, clock.Today, clientIp, ct);
            await tx.CommitAsync(ct);
        }
        await security.AuditAsync(user.UserName, "LOGIN_OK", user.DefaultBranchId, clientIp, ct);
        return new LoginResult(LoginStatus.Ok, user, sessionId);
    }

    public Task<SessionInfo?> ValidateSessionAsync(Guid sessionId, int userId, CancellationToken ct) =>
        security.GetActiveSessionAsync(sessionId, userId, IdleTimeout, ct);

    public async Task LogoutAsync(SessionInfo session, string? clientIp, CancellationToken ct)
    {
        await security.EndSessionAsync(session.SessionId, ct);
        await security.AuditAsync(session.UserName, "LOGOUT", session.BranchId, clientIp, ct);
    }

    public async Task<MeResponse> MeAsync(SessionInfo s, CancellationToken ct)
    {
        var company = await security.GetCompanyAsync(ct);
        var settings = await admin.GetSettingsAsync(ct);
        return new MeResponse(
            s.UserName, s.DisplayName, s.RoleCode, s.BranchId, s.BranchCode, s.BranchName, s.BusinessDate, clock.Today,
            s.MustChangePassword, company?.CompanyName,
            company is null ? null : string.Join(", ", new[] { company.AddressLine, company.City, company.PinCode }.Where(x => !string.IsNullOrWhiteSpace(x))),
            settings.Select(x => new SettingValue(x.SettingKey, x.SettingValue)).ToList());
    }

    public async Task ChangePasswordAsync(SessionInfo s, ChangePasswordRequest request, string? clientIp, CancellationToken ct)
    {
        var v = new FieldValidator();
        if (!string.Equals(request.UserName?.Trim(), s.UserName, StringComparison.OrdinalIgnoreCase))
            v.Add("userName", "You can only change the password of the logged-in user.");
        if (string.IsNullOrEmpty(request.OldPassword)) v.Add("oldPassword", "Required.");
        if (!PasswordPolicy.IsStrong(request.NewPassword)) v.Add("newPassword", PasswordPolicy.Description);
        else if (request.NewPassword == request.OldPassword) v.Add("newPassword", "New password must differ from the old password.");
        if (request.NewPassword != request.ConfirmPassword) v.Add("confirmPassword", "Passwords do not match.");
        v.ThrowIfAny();

        var user = await security.GetUserAsync(s.UserId, ct);
        if (user?.PasswordHash is null || hasher.Verify(user.PasswordHash, request.OldPassword!) == PasswordCheck.Failed)
        {
            v.Add("oldPassword", "Old password is incorrect.");
            v.ThrowIfAny();
        }

        await security.SetPasswordAsync(s.UserId, hasher.Hash(request.NewPassword!), mustChange: false, ct);
        await security.AuditAsync(s.UserName, "PASSWORD_CHANGE", s.BranchId, clientIp, ct);
    }

    public Task<IReadOnlyList<BranchOption>> BranchesAsync(SessionInfo s, CancellationToken ct) => security.GetUserBranchesAsync(s.UserId, ct);

    public async Task SelectBranchAsync(SessionInfo s, SelectBranchRequest request, string? clientIp, CancellationToken ct)
    {
        var today = clock.Today;
        var v = new FieldValidator();
        if (request.BusinessDate > today) v.Add("businessDate", "Login date cannot be in the future.");
        else if (request.BusinessDate < today && !BackDateRoles.Contains(s.RoleCode, StringComparer.OrdinalIgnoreCase))
            v.Add("businessDate", "Only managers can work on a back date.");
        v.ThrowIfAny();

        if (!await security.SwitchBranchAsync(s.SessionId, s.UserId, request.BranchId, request.BusinessDate, ct))
            throw new DomainException("You are not allowed to work in this branch.", 403);
        await security.AuditAsync(s.UserName, "BRANCH_CHANGE", request.BranchId, clientIp, ct);
    }

    /// <summary>create-admin command: sets a temporary password that must be changed at first login.</summary>
    public async Task<(TemporaryPasswordResult Result, UserRecord? User)> SetTemporaryPasswordAsync(string userName, string? password, bool reset, CancellationToken ct)
    {
        if (!PasswordPolicy.IsStrong(password)) return (TemporaryPasswordResult.WeakPassword, null);
        var user = await security.FindUserAsync(userName, ct);
        if (user is null) return (TemporaryPasswordResult.UnknownUser, null);
        if (await security.SetTemporaryPasswordAsync(userName, hasher.Hash(password!), reset, ct) == 0)
            return (TemporaryPasswordResult.AlreadyHasPassword, user);
        await security.AuditAsync(userName, "PASSWORD_CHANGE", null, "create-admin", ct);
        return (TemporaryPasswordResult.Set, user);
    }
}

/// <summary>User Master (administrators): logins, roles, branch access, password reset.</summary>
public sealed class UserService(IUserRepository users, ISecurityRepository security, IPasswordHasher hasher, IUnitOfWork uow, IUserContext user)
{
    public static readonly string[] Roles = ["ADMIN", "MANAGER", "ACCOUNTANT", "OPERATOR", "FIELD_OFFICER"];

    public Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken ct) => users.ListAsync(ct);

    public Task<IReadOnlyList<BranchOption>> BranchesAsync(CancellationToken ct) => users.AllBranchesAsync(ct);

    public async Task<int> CreateAsync(UserInput input, CancellationToken ct)
    {
        Validate(input, isNew: true);
        var employeeId = await ResolveEmployeeAsync(input, ct);
        await using var tx = await uow.BeginAsync(ct);
        var id = await users.InsertAsync(input, hasher.Hash(input.TemporaryPassword!), employeeId, ct);
        await users.ReplaceBranchesAsync(id, input.BranchIds, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateAsync(int id, UserInput input, CancellationToken ct)
    {
        Validate(input, isNew: false);
        if (id == user.UserId && (!input.IsActive || input.RoleCode != "ADMIN"))
            throw new DomainException("You cannot deactivate yourself or remove your own administrator role.", 400);
        var employeeId = await ResolveEmployeeAsync(input, ct);
        await using var tx = await uow.BeginAsync(ct);
        if (!await users.UpdateAsync(id, input, employeeId, ct)) return false;
        await users.ReplaceBranchesAsync(id, input.BranchIds, ct);
        // Deactivated users lose their open sessions immediately.
        if (!input.IsActive) await users.EndSessionsAsync(id, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> ResetPasswordAsync(int id, ResetPasswordRequest request, string? clientIp, CancellationToken ct)
    {
        if (!PasswordPolicy.IsStrong(request.TemporaryPassword))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["temporaryPassword"] = [PasswordPolicy.Description] });
        if (!await users.ResetPasswordAsync(id, hasher.Hash(request.TemporaryPassword!), ct)) return false;
        await security.AuditAsync($"{user.UserName}>{id}", "PASSWORD_CHANGE", user.BranchId, clientIp, ct);
        return true;
    }

    private static void Validate(UserInput input, bool isNew)
    {
        input.UserName = Text.Clean(input.UserName, upper: true);
        input.DisplayName = Text.Clean(input.DisplayName, upper: true);
        input.RoleCode = Text.Clean(input.RoleCode, upper: true);
        input.EmployeeCode = Text.Clean(input.EmployeeCode, upper: true);
        input.BranchIds = input.BranchIds.Distinct().ToArray();

        var v = new FieldValidator();
        if (isNew)
        {
            v.Required(input.UserName, "userName");
            v.Pattern(input.UserName, @"^[A-Z0-9._-]{3,50}$", "userName", "3-50 letters, digits, dot, dash or underscore.");
            if (!PasswordPolicy.IsStrong(input.TemporaryPassword)) v.Add("temporaryPassword", PasswordPolicy.Description);
        }
        v.Required(input.DisplayName, "displayName");
        v.MaxLength(input.DisplayName, 100, "displayName");
        v.Required(input.RoleCode, "roleCode");
        v.OneOf(input.RoleCode, Roles, "roleCode");
        if (input.BranchIds.Length == 0) v.Add("branchIds", "Select at least one branch.");
        if (!input.BranchIds.Contains(input.DefaultBranchId)) v.Add("defaultBranchId", "Default branch must be one of the allowed branches.");
        v.ThrowIfAny();
    }

    private async Task<int?> ResolveEmployeeAsync(UserInput input, CancellationToken ct)
    {
        if (input.EmployeeCode is null) return null;
        return await users.FindEmployeeIdAsync(input.EmployeeCode, ct)
               ?? throw new ValidationFailedException(new Dictionary<string, string[]> { ["employeeCode"] = ["Employee code not found."] });
    }
}
