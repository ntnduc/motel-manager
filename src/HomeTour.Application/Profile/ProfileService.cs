using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Files;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeTour.Application.Profile;

public class ProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IFileService files,
    ILogger<ProfileService> logger) : IProfileService
{
    public async Task<ProfileDto> GetAsync(CancellationToken ct = default) => ToDto(await LoadAsync(ct));

    public async Task<ProfileDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await LoadAsync(ct);
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        var phone = PhoneNormalizer.Normalize(request.Phone);

        if (email is not null && await db.Users.AnyAsync(u => u.Id != user.Id && u.Email == email, ct))
            throw new ConflictException("Email đã được sử dụng!");
        if (phone is not null && await db.Users.AnyAsync(u => u.Id != user.Id && u.Phone == phone, ct))
            throw new ConflictException("Số điện thoại đã được sử dụng!");

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.Phone = phone;
        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    public async Task<ProfileDto> UploadAvatarAsync(FileUpload? file, CancellationToken ct = default)
    {
        var user = await LoadAsync(ct);
        var uploaded = await files.UploadAsync(
            new FileUploadRequest { Category = FileCategories.Avatar, IsPublic = true }, file, ct);

        var previous = user.AvatarFileId;
        user.AvatarFileId = uploaded.Id;
        await db.SaveChangesAsync(ct);
        await DeleteQuietlyAsync(previous, ct);
        return ToDto(user);
    }

    public async Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default)
    {
        var user = await LoadAsync(ct);
        var previous = user.AvatarFileId;
        user.AvatarFileId = null;
        await db.SaveChangesAsync(ct);
        await DeleteQuietlyAsync(previous, ct);
        return ToDto(user);
    }

    // Failing to clean up the old avatar must not fail the request.
    private async Task DeleteQuietlyAsync(Guid? fileId, CancellationToken ct)
    {
        if (fileId is null) return;
        try
        {
            await files.DeleteAsync(fileId.Value, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not delete previous avatar {FileId}", fileId);
        }
    }

    private async Task<User> LoadAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        return await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new UnauthorizedException();
    }

    private static ProfileDto ToDto(User u) => new(
        u.Id, u.Username, u.FullName, u.Email, u.Phone, u.AvatarFileId,
        u.AvatarFileId is { } fileId ? FileService.UrlFor(fileId) : null, u.CreatedAt);
}
