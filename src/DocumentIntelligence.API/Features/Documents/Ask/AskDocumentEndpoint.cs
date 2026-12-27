using System.Security.Claims;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.API.Infrastructure.Auth;
using DocumentIntelligence.API.Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Ask;

public static class AskDocumentEndpoint
{
    public static void MapAskDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/documents/{documentId:guid}/ask", async (
            Guid documentId,
            AskDocumentRequest request,
            ClaimsPrincipal user,
            [FromServices] AskDocumentHandler handler,
            [FromServices] IOptions<DocumentProcessingOptionsSettings> processingOptions,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Question))
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: "Question is required.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var maxLength = processingOptions.Value.MaxQuestionLength;
            if (request.Question.Length > maxLength)
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: $"Question cannot exceed {maxLength} characters.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var result = await handler.HandleAsync(documentId, user.GetUserId(), request.Question, cancellationToken);

            return Results.Ok(result);
        }).RequireAuthorization()
          .RequireRateLimiting(RateLimitingExtensions.AskPolicy);
    }
}

public sealed record AskDocumentRequest(string Question);