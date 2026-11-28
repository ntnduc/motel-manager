namespace HomeTour.Application.Abstractions;

/// <summary>Blob storage for uploaded files (local disk in the demo). Paths are relative, '/'-separated.</summary>
public interface IFileStorage
{
    /// <summary>Stores the content under <paramref name="relativePath"/>, creating folders as needed.</summary>
    Task SaveAsync(string relativePath, Stream content, CancellationToken ct = default);

    /// <summary>Opens the stored file for reading; null when it does not exist.</summary>
    Stream? OpenRead(string relativePath);

    /// <summary>Removes the stored file; missing files are ignored.</summary>
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
}
