using System.Security.Claims;
using DocumentIntelligence.API.Infrastructure.Auth;

namespace DocumentIntelligence.API.Features.Documents.Get;

public static class GetDocumentEndpoint
{
    public static void MapGetDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/documents/{documentId:guid}", async (Guid documentId, ClaimsPrincipal user, GetDocumentHandler handler, CancellationToken cancellationToken) =>
        {
            var document = await handler.HandleAsync(documentId, user.GetUserId(), cancellationToken);

            return Results.File(document.Stream, "application/pdf", document.FileName);
        }).RequireAuthorization();
    }
}
