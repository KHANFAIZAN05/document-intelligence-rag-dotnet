namespace DocumentIntelligence.API.Infrastructure.Logging;

/// <summary>
/// Propagates or generates an <c>X-Correlation-ID</c> header for every request and attaches it to
/// the logging scope. Kept alongside OpenTelemetry's <c>TraceId</c> so external callers can pass
/// their own correlation identifier and find matching log entries in Console/File sinks.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
    {
        var incomingId = context.Request.Headers[HeaderName].ToString();

        // Restrict accepted characters and length to prevent log injection.
        var correlationId =
            !string.IsNullOrWhiteSpace(incomingId) &&
            incomingId.Length <= 128 &&
            incomingId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? incomingId
                : Guid.NewGuid().ToString("N");

        context.Items["CorrelationId"] = correlationId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId
        }))
        {
            await next(context);
        }
    }
}