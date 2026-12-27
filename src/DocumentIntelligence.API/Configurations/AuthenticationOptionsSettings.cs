namespace DocumentIntelligence.API.Configurations;

/// <summary>
/// Settings for JWT Bearer authentication against Keycloak.
/// </summary>
public sealed class AuthenticationOptionsSettings
{
    public string Authority { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Defaults to <c>true</c> outside Development. Set to <c>false</c> only for trusted private HTTP/LAN deployments.
    /// </summary>
    public bool? RequireHttpsMetadata { get; set; }
}

