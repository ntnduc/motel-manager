namespace HomeTour.Infrastructure.Security;

/// <summary>Bound from the "Jwt" configuration section. The secret must come from user-secrets/env in real deployments.</summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "HomeTour";
    public string Audience { get; set; } = "HomeTour";
    public string Secret { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 7;
}
