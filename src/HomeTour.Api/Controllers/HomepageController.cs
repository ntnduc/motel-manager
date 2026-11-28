using HomeTour.Application.Homepage;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/homepage")]
public class HomepageController(IHomepageService homepage) : ControllerBase
{
    [HttpGet("summary")]
    public Task<HomepageSummaryDto> Summary([FromQuery] Guid? propertyId, CancellationToken ct) =>
        homepage.GetSummaryAsync(propertyId, ct);

    [HttpGet("room-feed")]
    public Task<IReadOnlyList<RoomFeedItemDto>> RoomFeed(
        [FromQuery] Guid? propertyId, [FromQuery] int? limit, CancellationToken ct) =>
        homepage.GetRoomFeedAsync(propertyId, limit, ct);

    [HttpGet("alerts")]
    public Task<HomepageAlertsDto> Alerts([FromQuery] Guid? propertyId, [FromQuery] int? limit, CancellationToken ct) =>
        homepage.GetAlertsAsync(propertyId, limit, ct);
}
