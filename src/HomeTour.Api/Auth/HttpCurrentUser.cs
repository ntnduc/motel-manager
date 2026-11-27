using System.Security.Claims;
using HomeTour.Application.Abstractions;

namespace HomeTour.Api.Auth;

/// <summary>Reads the current user id from the HTTP context claims principal.</summary>
public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId
    {
        get
        {
            var principal = accessor.HttpContext?.User;
            var raw = principal?.FindFirst("sub")?.Value
                      ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public bool IsAuthenticated => UserId.HasValue;
}
