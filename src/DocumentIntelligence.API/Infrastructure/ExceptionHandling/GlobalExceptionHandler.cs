using Azure;
using DocumentIntelligence.API.Features.Documents.Get.Exceptions;
using DocumentIntelligence.API.Features.Documents.Upload.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using System.Diagnostics;

namespace DocumentIntelligence.API.Infrastructure.ExceptionHandling;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Determine the appropriate status code based on the exception type
        var statusCode = exception switch
        {
            DocumentValidationException => StatusCodes.Status400BadRequest,

            RequestFailedException { Status: 404 } => StatusCodes.Status404NotFound,

            BlobUploadTimeoutException or BlobDownloadTimeoutException => StatusCodes.Status503ServiceUnavailable,

            RequestFailedException => StatusCodes.Status503ServiceUnavailable,

            NpgsqlException => StatusCodes.Status503ServiceUnavailable,

            InvalidOperationException when exception.InnerException is NpgsqlException => StatusCodes.Status503ServiceUnavailable,

            _ => StatusCodes.Status500InternalServerError
        };

        // Log the exception details based on the status code
        if (statusCode >= 500)
        {
            logger.LogError(exception, "Request failed. StatusCode: {StatusCode}", statusCode);
        }
        else
        {
            logger.LogWarning("Request rejected. StatusCode: {StatusCode}, Reason: {Reason}", statusCode, exception.Message);
        }

        // Create a ProblemDetails response to provide structured error information
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                400 => "Invalid request",
                404 => "Resource not found",
                503 => "Service temporarily unavailable",
                _ => "Internal server error"
            },
            Detail = statusCode == 400 ? exception.Message : "The request could not be completed.",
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
