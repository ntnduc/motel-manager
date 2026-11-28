using HomeTour.Application.Auth;
using HomeTour.Application.Profile;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/profile")]
public class ProfileController(IProfileService profile, IAuthService auth) : ControllerBase
{
    private const long MaxAvatarRequestBytes = 6L * 1024 * 1024;

    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => profile.GetAsync(ct);

    [HttpPut]
    public Task<ProfileDto> Update(UpdateProfileRequest request, CancellationToken ct) =>
        profile.UpdateAsync(request, ct);

    [HttpPost("avatar")]
    [RequestSizeLimit(MaxAvatarRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxAvatarRequestBytes)]
    public Task<ProfileDto> UploadAvatar(IFormFile? file, CancellationToken ct) =>
        profile.UploadAvatarAsync(file is null ? null : FilesController.ToUpload(file), ct);

    [HttpDelete("avatar")]
    public Task<ProfileDto> RemoveAvatar(CancellationToken ct) => profile.RemoveAvatarAsync(ct);

    /// <summary>
    /// Same as /api/auth/change-password. The refresh cookie is scoped to /api/auth, so it is not sent here and
    /// every refresh token is revoked; the web app should prefer the auth endpoint to keep its session.
    /// </summary>
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, null, ct);
        return Ok(null);
    }
}
