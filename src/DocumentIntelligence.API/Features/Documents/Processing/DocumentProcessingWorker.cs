using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Entities;
using DocumentIntelligence.API.Infrastructure.Observability;
using DocumentIntelligence.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Diagnostics;

namespace DocumentIntelligence.API.Features.Documents.Processing;

public sealed class DocumentProcessingWorker(IServiceScopeFactory scopeFactory, ILogger<DocumentProcessingWorker> logger,
    IOptions<BackgroundServiceOptionsSettings> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.TaskDelay);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessNextDocumentAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Document processing cycle failed. Retrying on the next polling interval.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessNextDocumentAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<DocumentDbContext>();

        var handler = scope.ServiceProvider.GetRequiredService<DocumentProcessingHandler>();

        var document = await dbContext.Documents
            .Where(x => x.Status == DocumentStatus.Uploaded)
            .OrderBy(x => x.UploadedAt)
            .FirstOrDefaultAsync(stoppingToken);

        if (document is null)
            return;

        // Correlation scope for all processing logs
        using var correlationScope = logger.BeginScope(
            new Dictionary<string, object>
            {
                ["CorrelationId"] = document.Id.ToString(),
                ["DocumentId"] = document.Id
            });

        // Start a trace for this document processing operation.
        using var activity = ApplicationTelemetry.ActivitySource.StartActivity("Document.Process", ActivityKind.Internal);

        activity?.SetTag("document.id", document.Id.ToString());

        var claimedRows = await dbContext.Documents
            .Where(x => x.Id == document.Id && x.Status == DocumentStatus.Uploaded)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.Status, DocumentStatus.Processing),
                stoppingToken);

        if (claimedRows != 1)
        {
            logger.LogWarning("Document {DocumentId} could not be claimed for processing.", document.Id);
            return;
        }

        logger.LogInformation("Started processing document {DocumentId}", document.Id);

        try
        {
            await handler.ProcessAsync(document.Id, stoppingToken);

            var updatedRows = await dbContext.Documents
                .Where(x => x.Id == document.Id && x.Status == DocumentStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, DocumentStatus.Completed),
                    stoppingToken);

            if (updatedRows != 1)
                throw new InvalidOperationException($"Failed to update processing status for document {document.Id}.");

            logger.LogInformation("Document {DocumentId} processing completed", document.Id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);

            activity?.AddException(ex);

            logger.LogError(ex, "Document processing failed for {DocumentId}", document.Id);

            var updatedRows = await dbContext.Documents
                .Where(x => x.Id == document.Id && x.Status == DocumentStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, DocumentStatus.Failed),
                    stoppingToken);

            if (updatedRows != 1)
                logger.LogWarning("Failed to update document {DocumentId} status to Failed.", document.Id);
        }
    }
}