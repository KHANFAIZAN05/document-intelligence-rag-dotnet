using System.Security.Claims;
using System.Threading.RateLimiting;
using DocumentIntelligence.API.Configurations;
using Microsoft.AspNetCore.Mvc;

namespace DocumentIntelligence.API.Infrastructure.RateLimiting;

public static class RateLimitingExtensions
{
    public const string UploadPolicy = "upload";
    public const string AskPolicy = "ask";

    /// <summary>
    /// Registers per-user (fallback: IP) fixed-window rate limits configured via <c>RateLimiting</c>,
    /// returning RFC 7807 <c>ProblemDetails</c> on HTTP 429 rejections.
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var rateLimits = configuration.GetSection("RateLimiting").Get<RateLimitingOptionsSettings>()
            ?? new RateLimitingOptionsSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests",
                    Detail = "Rate limit exceeded. Please try again later.",
                    Instance = context.HttpContext.Request.Path
                };
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };

            static string GetPartitionKey(HttpContext httpContext) =>
                httpContext.User.FindFirstValue("sub")
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous";

            options.AddPolicy(UploadPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimits.UploadPermitLimit,
                        Window = rateLimits.UploadWindow,
                        QueueLimit = rateLimits.QueueLimit
                    }));

            options.AddPolicy(AskPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimits.AskPermitLimit,
                        Window = rateLimits.AskWindow,
                        QueueLimit = rateLimits.QueueLimit
                    }));
        });

        return services;
    }
}
