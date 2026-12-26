namespace DocumentIntelligence.API.Features.Documents.Upload;

public static class UploadDocumentEndpoint
{
    public static void MapUploadDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/documents", async (IFormFile file, UploadDocumentHandler handler, UploadDocumentValidator validator, CancellationToken cancellationToken) =>
        {
            await validator.ValidateAsync(file, cancellationToken);

            await using var stream = file.OpenReadStream();

            var documentId = await handler.HandleAsync(stream, Path.GetFileName(file.FileName), file.Length, cancellationToken);

            return Results.Accepted($"/api/documents/{documentId}/status",
             new
             {
                 DocumentId = documentId,
                 Status = "Uploaded",
                 Message = "Document uploaded successfully. Processing is pending."
             });
        }).RequireAuthorization()
          .DisableAntiforgery();
    }
}
