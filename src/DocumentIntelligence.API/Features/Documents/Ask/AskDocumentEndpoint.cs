using Microsoft.AspNetCore.Mvc;

namespace DocumentIntelligence.API.Features.Documents.Ask;

public static class AskDocumentEndpoint
{
    public static void MapAskDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/documents/{documentId:guid}/ask", async (Guid documentId, AskDocumentRequest request,
                [FromServices] AskDocumentHandler handler, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Question))
            {
                return Results.BadRequest(new
                {
                    Error = "Question is required."
                });
            }

            if (request.Question.Length > 2000)
            {
                return Results.BadRequest(new
                {
                    Error = "Question cannot exceed 2000 characters."
                });
            }

            var result = await handler.HandleAsync(documentId, request.Question, cancellationToken);

            return Results.Ok(result);
        }).RequireAuthorization();
    }
}

public sealed record AskDocumentRequest(string Question);