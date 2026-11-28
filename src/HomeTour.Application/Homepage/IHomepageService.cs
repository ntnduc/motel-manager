namespace HomeTour.Application.Homepage;

public interface IHomepageService
{
    Task<HomepageSummaryDto> GetSummaryAsync(Guid? propertyId, CancellationToken ct = default);
    Task<IReadOnlyList<RoomFeedItemDto>> GetRoomFeedAsync(Guid? propertyId, int? limit, CancellationToken ct = default);
    Task<HomepageAlertsDto> GetAlertsAsync(Guid? propertyId, int? limit, CancellationToken ct = default);
}
