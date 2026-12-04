namespace DhanJagrati.Infrastructure.Files;

/// <summary>
/// Stores uploaded images on disk under <c>rootPath</c>. The database keeps only the relative
/// path; files are served through authorised endpoints.
/// </summary>
public sealed class FileStore : IFileStore
{
    public const long MaxImageBytes = 1024 * 1024;
    private readonly string _root;

    public FileStore(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveImageAsync(Stream content, long length, string folder, string prefix, CancellationToken ct)
    {
        if (length == 0) throw new DomainException("The file is empty.");
        if (length > MaxImageBytes) throw new DomainException("Image must be 1 MB or smaller.");

        var header = new byte[8];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        var extension = header switch
        {
            [0xFF, 0xD8, 0xFF, ..] => ".jpg",
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A] => ".png",
            _ => throw new DomainException("Only JPEG or PNG images are allowed.")
        };

        var relative = Path.Combine(folder, $"{prefix}-{Guid.NewGuid():N}{extension}");
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var target = File.Create(full);
        await target.WriteAsync(header.AsMemory(0, read), ct);
        await content.CopyToAsync(target, ct);
        return relative.Replace('\\', '/');
    }

    public StoredFile? Open(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return null;
        var full = Resolve(relativePath);
        if (!File.Exists(full)) return null;
        return new StoredFile(full, full.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
    }

    public void Delete(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return;
        var full = Resolve(relativePath);
        if (File.Exists(full)) File.Delete(full);
    }

    /// <summary>Maps a stored relative path to disk, refusing anything outside the upload root.</summary>
    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid file path.");
        return full;
    }
}
