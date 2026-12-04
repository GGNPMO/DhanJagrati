namespace DhanJagrati.Application.Abstractions;

/// <summary>"Today" in the organisation's time zone (not the server's).</summary>
public interface IClock
{
    DateOnly Today { get; }
}

/// <summary>The signed-in user and the branch / business date chosen at login.</summary>
public interface IUserContext
{
    int UserId { get; }
    string UserName { get; }
    string RoleCode { get; }
    int BranchId { get; }
    DateOnly BusinessDate { get; }
}

public static class UserContextExtensions
{
    public static bool IsInRole(this IUserContext user, IEnumerable<string> roles) =>
        roles.Contains(user.RoleCode, StringComparer.OrdinalIgnoreCase);

    public static bool IsAdmin(this IUserContext user) => user.RoleCode == "ADMIN";
}

/// <summary>
/// One database transaction around several repository calls. Disposing without
/// <see cref="ITransactionScope.CommitAsync"/> rolls back.
/// </summary>
public interface IUnitOfWork
{
    Task<ITransactionScope> BeginAsync(CancellationToken ct);
}

public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
    Task RollbackAsync(CancellationToken ct);
}

/// <summary>Next document number (receipt, voucher, member no. ...) inside the current transaction.</summary>
public interface INumberSeries
{
    Task<string> NextAsync(string seriesKey, int branchId, CancellationToken ct);
}

public sealed record StoredFile(string FullPath, string ContentType);

/// <summary>Uploaded images (member photo / signature), stored outside the web root.</summary>
public interface IFileStore
{
    /// <summary>Validates (JPEG/PNG by signature, size) and saves; returns the relative path.</summary>
    Task<string> SaveImageAsync(Stream content, long length, string folder, string prefix, CancellationToken ct);
    StoredFile? Open(string? relativePath);
    void Delete(string? relativePath);
}

public enum PasswordCheck { Failed, Success, SuccessRehashNeeded }

public interface IPasswordHasher
{
    string Hash(string password);
    PasswordCheck Verify(string hash, string password);
}
