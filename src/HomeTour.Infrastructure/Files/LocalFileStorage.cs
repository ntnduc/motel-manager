using HomeTour.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace HomeTour.Infrastructure.Files;

public class FileStorageOptions
{
    public const string SectionName = "Files";

    /// <summary>Root folder for uploads; relative paths resolve against the working directory.</summary>
    public string RootPath { get; set; } = "App_Data/uploads";
}

/// <summary>Stores files on the local disk under <see cref="FileStorageOptions.RootPath"/>.</summary>
public class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    public async Task SaveAsync(string relativePath, Stream content, CancellationToken ct = default)
    {
        var full = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var target = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(target, ct);
    }

    public Stream? OpenRead(string relativePath)
    {
        var full = Resolve(relativePath);
        return File.Exists(full) ? new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var full = Resolve(relativePath);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    // Rejects paths that escape the root (e.g. "../").
    private string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("File path escapes the storage root.");
        return full;
    }
}
