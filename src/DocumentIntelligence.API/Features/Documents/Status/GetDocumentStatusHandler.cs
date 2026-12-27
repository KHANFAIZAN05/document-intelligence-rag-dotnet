using DocumentIntelligence.Core.Entities;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.API.Features.Documents.Status;

public sealed record DocumentStatusResponse(
    Guid DocumentId,
    string FileName,
    DocumentStatus Status,
    DateTimeOffset UploadedAt,
    DateTimeOffset? ProcessingStartedAt);

public sealed class GetDocumentStatusHandler(DocumentDbContext dbContext)
{
    public async Task<DocumentStatusResponse> HandleAsync(Guid documentId, string ownerId, CancellationToken cancellationToken)
    {
        return await dbContext.Documents
            .AsNoTracking()
            .Where(x => x.Id == documentId && x.OwnerId == ownerId)
            .Select(x => new DocumentStatusResponse(
                x.Id,
                x.FileName,
                x.Status,
                x.UploadedAt,
                x.ProcessingStartedAt))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");
    }
}

