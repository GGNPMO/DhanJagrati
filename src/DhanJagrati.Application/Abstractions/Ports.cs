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
    int BranchId { get; }
    DateOnly BusinessDate { get; }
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
