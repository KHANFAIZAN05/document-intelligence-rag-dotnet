using DocumentIntelligence.Core;
using Microsoft.AspNetCore.Http.Features;

namespace DocumentIntelligence.API.Configurations;

public static class OptionsExtensions
{
    /// <summary>
    /// Binds and validates API and shared Core options on startup so invalid configuration fails fast.
    /// </summary>
    public static IServiceCollection AddValidatedOptions(this IServiceCollection services)
    {
        services.AddCoreOptions();

        services.AddOptions<AuthenticationOptionsSettings>()
            .BindConfiguration("Authentication")
            .Validate(s => Uri.TryCreate(s.Authority, UriKind.Absolute, out _), "Authentication:Authority must be a valid absolute URI.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.Audience), "Authentication:Audience is required.")
            .Validate(s => s.ClockSkew >= TimeSpan.Zero, "Authentication:ClockSkew must be non-negative.")
            .ValidateOnStart();

        services.AddOptions<RateLimitingOptionsSettings>()
            .BindConfiguration("RateLimiting")
            .Validate(s => s.UploadPermitLimit > 0, "RateLimiting:UploadPermitLimit must be positive.")
            .Validate(s => DocumentIntelligence.Core.Configurations.TimeoutValidation.IsSupportedTimeout(s.UploadWindow), "RateLimiting:UploadWindow must be a positive duration.")
            .Validate(s => s.AskPermitLimit > 0, "RateLimiting:AskPermitLimit must be positive.")
            .Validate(s => DocumentIntelligence.Core.Configurations.TimeoutValidation.IsSupportedTimeout(s.AskWindow), "RateLimiting:AskWindow must be a positive duration.")
            .Validate(s => s.QueueLimit >= 0, "RateLimiting:QueueLimit must be non-negative.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Applies upload body-size caps to Kestrel and multipart form parsing before buffering occurs.
    /// </summary>
    public static WebApplicationBuilder ConfigureUploadLimits(this WebApplicationBuilder builder)
    {
        var blobOptions = builder.Configuration.GetSection("AzureStorage").Get<DocumentIntelligence.Core.Configurations.BlobUploadOptionsSettings>();
        if (blobOptions is { MaxFileSizeInBytes: > 0 })
        {
            var maxBodySize = blobOptions.MaxFileSizeInBytes + blobOptions.MultipartOverheadBytes;
            builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxBodySize);
            builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxBodySize);
        }

        return builder;
    }
}
