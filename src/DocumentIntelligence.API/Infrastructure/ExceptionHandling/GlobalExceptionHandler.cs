using Azure;
using DocumentIntelligence.API.Features.Documents.Ask.Exceptions;
using DocumentIntelligence.API.Features.Documents.Get.Exceptions;
using DocumentIntelligence.API.Features.Documents.Upload.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using System.Diagnostics;
using System.Text.Json;

namespace DocumentIntelligence.API.Infrastructure.ExceptionHandling;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Azure SDK wraps retried failures in AggregateException; unwrap when all inner exceptions are RequestFailedException.
        var effectiveException = exception is AggregateException aggregate
            && aggregate.Flatten().InnerExceptions is { Count: > 0 } inners
            && inners.All(e => e is RequestFailedException)
                ? inners[0]
                : exception;

        // Determine the appropriate status code based on the exception type
        var statusCode = effectiveException switch
        {
            DocumentValidationException => StatusCodes.Status400BadRequest,

            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,

            KeyNotFoundException => StatusCodes.Status404NotFound,

            RequestFailedException { Status: 404 } => StatusCodes.Status404NotFound,

            DocumentNotReadyException => StatusCodes.Status409Conflict,

            BlobUploadTimeoutException or BlobDownloadTimeoutException => StatusCodes.Status503ServiceUnavailable,

            HttpRequestException => StatusCodes.Status502BadGateway,

            JsonException => StatusCodes.Status502BadGateway,

            TimeoutException or TaskCanceledException when !httpContext.RequestAborted.IsCancellationRequested => StatusCodes.Status504GatewayTimeout,

            RequestFailedException => StatusCodes.Status503ServiceUnavailable,

            NpgsqlException => StatusCodes.Status503ServiceUnavailable,

            InvalidOperationException when effectiveException.InnerException is NpgsqlException => StatusCodes.Status503ServiceUnavailable,

            _ => StatusCodes.Status500InternalServerError
        };

        // Log the exception details based on the status code
        if (statusCode >= 500)
        {
            logger.LogError(exception, "Request failed. StatusCode: {StatusCode}", statusCode);
        }
        else
        {
            logger.LogWarning("Request rejected. StatusCode: {StatusCode}, Reason: {Reason}", statusCode, effectiveException.Message);
        }

        // Create a ProblemDetails response to provide structured error information
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                400 => "Invalid request",
                401 => "Unauthorized",
                404 => "Resource not found",
                409 => "Document not ready",
                502 => "Upstream service error",
                503 => "Service temporarily unavailable",
                504 => "Upstream service timed out",
                _ => "Internal server error"
            },
            Detail = effectiveException is DocumentValidationException or KeyNotFoundException or DocumentNotReadyException
                ? effectiveException.Message
                : "The request could not be completed.",
            Instance = httpContext.Request.Path
        };

        // Add trace identifier to the ProblemDetails for correlation

        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
       
        httpContext.Response.StatusCode = statusCode;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, options: null,
            contentType: "application/problem+json", cancellationToken: cancellationToken);

        return true;
    }
}
