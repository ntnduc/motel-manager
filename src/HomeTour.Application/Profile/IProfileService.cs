using HomeTour.Application.Files;

namespace HomeTour.Application.Profile;

public interface IProfileService
{
    Task<ProfileDto> GetAsync(CancellationToken ct = default);

    /// <summary>Email is lower-cased and must be unique (409); phone is normalized and must be unique (409).</summary>
    Task<ProfileDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>Uploads a new avatar (category avatar); the previous file is soft-deleted quietly.</summary>
    Task<ProfileDto> UploadAvatarAsync(FileUpload? file, CancellationToken ct = default);

    Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default);
}
