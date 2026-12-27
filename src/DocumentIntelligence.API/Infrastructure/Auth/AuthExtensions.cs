using DocumentIntelligence.API.Configurations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace DocumentIntelligence.API.Infrastructure.Auth;

public static class AuthExtensions
{
    /// <summary>
    /// Configures JWT Bearer authentication against Keycloak and requires auth on all endpoints by default.
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var authOptions = configuration.GetSection("Authentication").Get<AuthenticationOptionsSettings>()
            ?? new AuthenticationOptionsSettings();

        if (!Uri.TryCreate(authOptions.Authority, UriKind.Absolute, out _))
            throw new InvalidOperationException("Authentication:Authority must be a valid absolute URI.");

        if (string.IsNullOrWhiteSpace(authOptions.Audience))
            throw new InvalidOperationException("Authentication:Audience is required.");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authOptions.Authority;
                options.Audience = authOptions.Audience;
                options.MapInboundClaims = false; // preserves "sub", "roles", "preferred_username"
                options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata ?? !environment.IsDevelopment();

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ClockSkew = authOptions.ClockSkew
                };
            });

        // Require authentication on all endpoints by default (health checks opt out via AllowAnonymous).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }
}
