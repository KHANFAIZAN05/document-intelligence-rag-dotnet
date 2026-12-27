using System.Security.Claims;
using DocumentIntelligence.API.Infrastructure.Auth;
using DocumentIntelligence.API.Infrastructure.RateLimiting;

namespace DocumentIntelligence.API.Features.Documents.Upload;

public static class UploadDocumentEndpoint
{
    public static void MapUploadDocument(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/documents", async (IFormFile file, ClaimsPrincipal user, UploadDocumentHandler handler, UploadDocumentValidator validator, CancellationToken cancellationToken) =>
        {
            await validator.ValidateAsync(file, cancellationToken);

            await using var stream = file.OpenReadStream();

            var ownerId = user.GetUserId();

            var documentId = await handler.HandleAsync(stream, Path.GetFileName(file.FileName), file.Length, ownerId, cancellationToken);

            return Results.Accepted($"/api/documents/{documentId}/status",
             new
             {
                 DocumentId = documentId,
                 Status = "Uploaded",
                 Message = "Document uploaded successfully. Processing is pending."
             });
        }).RequireAuthorization()
          .DisableAntiforgery()
          .RequireRateLimiting(RateLimitingExtensions.UploadPolicy);
    }
}
