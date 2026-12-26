namespace DocumentIntelligence.API.Features.Documents.Get;

public static class GetDocumentEndpoint
{
    public static void MapGetDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/documents/{documentId:guid}", async (Guid documentId, GetDocumentHandler handler, CancellationToken cancellationToken) =>
        {
            var stream = await handler.HandleAsync(documentId, cancellationToken);

            return Results.File(stream, "application/pdf");
        }).RequireAuthorization();
    }
}
