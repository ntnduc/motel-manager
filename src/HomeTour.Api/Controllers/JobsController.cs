using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Jobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/jobs")]
public class JobsController(IStatusSyncService statusSync, ICurrentUser currentUser, IClock clock) : ControllerBase
{
    // Manual trigger: only the current user's properties are processed.
    [HttpPost("status-sync")]
    public Task<StatusSyncResult> RunStatusSync(CancellationToken ct)
    {
        var ownerId = currentUser.UserId ?? throw new UnauthorizedException();
        return statusSync.RunAsync(ownerId, clock.Today, ct);
    }

    [HttpGet("status-sync/last")]
    public Task<JobRunDto?> LastStatusSync(CancellationToken ct) => statusSync.GetLastRunAsync(ct);
}
