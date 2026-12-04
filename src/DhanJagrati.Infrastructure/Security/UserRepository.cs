using Dapper;
using DhanJagrati.Application.Security;

namespace DhanJagrati.Infrastructure.Security;

/// <summary>SQL Server implementation of <see cref="IUserRepository"/>.</summary>
public sealed class UserRepository(DbSession db) : IUserRepository
{

    public async Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<UserListItem>(new CommandDefinition("""
            SELECT u.UserId AS Id, u.UserName, u.DisplayName, u.RoleCode, u.DefaultBranchId, b.BranchName AS DefaultBranchName,
                   e.EmployeeCode, u.IsActive, u.MustChangePassword,
                   CAST(CASE WHEN u.LockedUntil > SYSUTCDATETIME() THEN 1 ELSE 0 END AS BIT) AS IsLocked, u.LastLoginAt,
                   ISNULL(STUFF((SELECT ',' + CAST(ub.BranchId AS VARCHAR(10)) FROM sec.UserBranch ub
                                 WHERE ub.UserId = u.UserId FOR XML PATH('')), 1, 1, ''), '') AS BranchIds
            FROM sec.AppUser u
            JOIN sec.Branch b ON b.BranchId = u.DefaultBranchId
            LEFT JOIN emp.Employee e ON e.EmployeeId = u.EmployeeId
            ORDER BY u.UserName
            """, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<int?> FindEmployeeIdAsync(string employeeCode, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT EmployeeId FROM emp.Employee WHERE EmployeeCode = @employeeCode", new { employeeCode }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertAsync(UserInput input, string passwordHash, int? employeeId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await SqlGuard.RunAsync(() => c.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT sec.AppUser (UserName, DisplayName, PasswordHash, RoleCode, DefaultBranchId, EmployeeId, MustChangePassword, IsActive, PasswordChangedAt)
            OUTPUT INSERTED.UserId
            VALUES (@UserName, @DisplayName, @passwordHash, @RoleCode, @DefaultBranchId, @employeeId, 1, @IsActive, SYSUTCDATETIME())
            """, new { input.UserName, input.DisplayName, passwordHash, input.RoleCode, input.DefaultBranchId, employeeId, input.IsActive },
            tx, cancellationToken: ct)), "This user name is already taken.");
    }

    public async Task<bool> UpdateAsync(int id, UserInput input, int? employeeId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition("""
            UPDATE sec.AppUser
            SET DisplayName = @DisplayName, RoleCode = @RoleCode, DefaultBranchId = @DefaultBranchId,
                EmployeeId = @employeeId, IsActive = @IsActive
            WHERE UserId = @id
            """, new { id, input.DisplayName, input.RoleCode, input.DefaultBranchId, employeeId, input.IsActive }, tx, cancellationToken: ct))) > 0;
    }

    public async Task ReplaceBranchesAsync(int userId, IReadOnlyList<int> branchIds, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("DELETE FROM sec.UserBranch WHERE UserId = @userId", new { userId }, tx, cancellationToken: ct));
        await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition(
            "INSERT sec.UserBranch (UserId, BranchId) VALUES (@userId, @branchId)",
            branchIds.Select(branchId => new { userId, branchId }), tx, cancellationToken: ct)));
    }

    public async Task EndSessionsAsync(int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "UPDATE sec.UserSession SET LogoutAt = SYSUTCDATETIME() WHERE UserId = @userId AND LogoutAt IS NULL", new { userId }, tx, cancellationToken: ct));
    }

    /// <summary>Admin password reset: temporary password, unlock, end the user's sessions.</summary>
    public async Task<bool> ResetPasswordAsync(int id, string passwordHash, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteAsync(new CommandDefinition("""
            UPDATE sec.AppUser
            SET PasswordHash = @passwordHash, MustChangePassword = 1, PasswordChangedAt = SYSUTCDATETIME(),
                FailedLoginCount = 0, LockedUntil = NULL
            WHERE UserId = @id;
            UPDATE sec.UserSession SET LogoutAt = SYSUTCDATETIME() WHERE UserId = @id AND LogoutAt IS NULL;
            """, new { id, passwordHash }, transaction: tx, cancellationToken: ct)) > 0;
    }

    public async Task<IReadOnlyList<BranchOption>> AllBranchesAsync(CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<BranchOption>(new CommandDefinition(
            "SELECT BranchId, BranchCode, BranchName, IsHeadOffice FROM sec.Branch WHERE IsActive = 1 ORDER BY BranchName",
            transaction: tx, cancellationToken: ct))).AsList();
    }
}
