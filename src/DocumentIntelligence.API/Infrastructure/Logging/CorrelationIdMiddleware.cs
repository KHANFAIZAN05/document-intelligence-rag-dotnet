namespace DocumentIntelligence.API.Infrastructure.Logging;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
    {
        var incomingId = context.Request.Headers[HeaderName].ToString();

        // Validate the incoming correlation ID and generate a new one if necessary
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