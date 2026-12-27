using System.Security.Claims;
using DocumentIntelligence.API.Infrastructure.Auth;

namespace DocumentIntelligence.API.Features.Documents.Status;

public static class GetDocumentStatusEndpoint
{
    public static void MapGetDocumentStatus(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/documents/{documentId:guid}/status", async (
            Guid documentId,
            ClaimsPrincipal user,
            GetDocumentStatusHandler handler,
            CancellationToken cancellationToken) =>
        {
            var status = await handler.HandleAsync(documentId, user.GetUserId(), cancellationToken);
            return Results.Ok(status);
        }).RequireAuthorization();
    }
}

