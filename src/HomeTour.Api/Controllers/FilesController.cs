using HomeTour.Application.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/files")]
public class FilesController(IFileService fileService) : ControllerBase
{
    // 10 files x 20 MB (largest category) plus form overhead.
    private const long MaxRequestBytes = 210L * 1024 * 1024;

    [HttpPost("upload")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public Task<FileEntryDto> Upload(IFormFile? file, [FromForm] FileUploadRequest request, CancellationToken ct) =>
        fileService.UploadAsync(request, file is null ? null : ToUpload(file), ct);

    [HttpPost("upload/multiple")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public Task<FileCollectionDto> UploadMultiple(
        List<IFormFile>? files, [FromForm] FileUploadRequest request, CancellationToken ct) =>
        fileService.UploadManyAsync(request, (files ?? []).Select(ToUpload).ToList(), ct);

    [HttpGet("collections/{id:guid}")]
    public Task<FileCollectionDto> GetCollection(Guid id, CancellationToken ct) => fileService.GetCollectionAsync(id, ct);

    [HttpGet("entity/{relatedEntityType}/{relatedEntityId:guid}")]
    public Task<IReadOnlyList<FileCollectionDto>> GetByEntity(
        string relatedEntityType, Guid relatedEntityId, [FromQuery] string? category, CancellationToken ct) =>
        fileService.GetByEntityAsync(relatedEntityType, relatedEntityId, category, ct);

    /// <summary>Inline content; anonymous for public files, owner only for private ones.</summary>
    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var file = await fileService.OpenAsync(id, ct);
        return File(file.Content, file.MimeType);
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await fileService.OpenAsync(id, ct);
        return File(file.Content, file.MimeType, file.OriginalName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await fileService.DeleteAsync(id, ct);
        return Ok(null);
    }

    internal static FileUpload ToUpload(IFormFile f) => new(f.FileName, f.ContentType, f.Length, f.OpenReadStream);
}
