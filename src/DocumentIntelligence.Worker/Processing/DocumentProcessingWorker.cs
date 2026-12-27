using System.Diagnostics;
using System.Linq.Expressions;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Entities;
using DocumentIntelligence.Core.Infrastructure.Observability;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Worker.Processing;

/// <summary>
/// Polls PostgreSQL for newly uploaded or stale <c>Processing</c> documents and indexes up to
/// <see cref="BackgroundServiceOptionsSettings.MaxConcurrentTasks"/> documents concurrently.
/// Uses atomic <c>ExecuteUpdateAsync</c> claims with a lease timeout and retry cap so concurrent
/// tasks (within one instance or across replicas) cannot double-process the same row.
/// </summary>
public sealed class DocumentProcessingWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DocumentProcessingWorker> logger,
    IOptions<BackgroundServiceOptionsSettings> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var maxConcurrency = options.Value.MaxConcurrentTasks;
        using var timer = new PeriodicTimer(options.Value.TaskDelay);
        var inFlight = new List<Task>(maxConcurrency);

        logger.LogInformation(
            "DocumentProcessingWorker started. MaxConcurrentTasks={MaxConcurrentTasks}, PollInterval={TaskDelay}.",
            maxConcurrency,
            options.Value.TaskDelay);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Reap finished background tasks before filling available concurrency slots.
                    inFlight.RemoveAll(t => t.IsCompleted);

                    await FailExhaustedDocumentsAsync(stoppingToken);

                    // Fill available slots up to MaxConcurrentTasks without waiting for the next timer tick.
                    while (inFlight.Count < maxConcurrency && !stoppingToken.IsCancellationRequested)
                    {
                        var documentId = await TryClaimNextDocumentAsync(stoppingToken);
                        if (documentId is null)
                            break;

                        inFlight.Add(ProcessClaimedDocumentAsync(documentId.Value, stoppingToken));
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Document processing polling cycle failed. Retrying on the next interval.");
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
        finally
        {
            // Drain active jobs cleanly so scoped DbContext/HTTP resources aren't torn down mid-flight.
            if (inFlight.Count > 0)
            {
                logger.LogInformation("Waiting for {Count} in-flight document processing task(s) to stop.", inFlight.Count);
                await Task.WhenAll(inFlight);
            }
        }
    }

    private async Task FailExhaustedDocumentsAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DocumentDbContext>();

        var staleBefore = DateTimeOffset.UtcNow - options.Value.ProcessingLeaseTimeout;
        var maxAttempts = options.Value.MaxProcessingAttempts;

        // Permanently fail any stale Processing rows that have exhausted retry attempts.
        var exhaustedCount = await dbContext.Documents
            .Where(x =>
                x.Status == DocumentStatus.Processing &&
                x.AttemptCount >= maxAttempts &&
                (x.ProcessingStartedAt == null || x.ProcessingStartedAt < staleBefore))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, DocumentStatus.Failed)
                    .SetProperty(x => x.ProcessingStartedAt, (DateTimeOffset?)null),
                stoppingToken);

        if (exhaustedCount > 0)
        {
            logger.LogError(
                "Marked {Count} stale document(s) as Failed after reaching max processing attempts ({MaxAttempts}).",
                exhaustedCount,
                maxAttempts);
        }
    }

    private async Task<Guid?> TryClaimNextDocumentAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DocumentDbContext>();

        var now = DateTimeOffset.UtcNow;
        var staleBefore = now - options.Value.ProcessingLeaseTimeout;
        var maxAttempts = options.Value.MaxProcessingAttempts;

        // Shared predicate used both to locate and atomically claim the row (prevents TOCTOU races).
        Expression<Func<Document, bool>> isClaimable = x =>
            x.Status == DocumentStatus.Uploaded ||
            (x.Status == DocumentStatus.Processing &&
             x.AttemptCount < maxAttempts &&
             (x.ProcessingStartedAt == null || x.ProcessingStartedAt < staleBefore));

        var documentId = await dbContext.Documents
            .Where(isClaimable)
            .OrderBy(x => x.UploadedAt)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(stoppingToken);

        if (documentId is null)
            return null;

        var claimedRows = await dbContext.Documents
            .Where(x => x.Id == documentId.Value)
            .Where(isClaimable)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, DocumentStatus.Processing)
                    .SetProperty(x => x.ProcessingStartedAt, now)
                    .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1),
                stoppingToken);

        if (claimedRows != 1)
        {
            logger.LogWarning("Document {DocumentId} could not be claimed for processing.", documentId.Value);
            return null;
        }

        return documentId.Value;
    }

    private async Task ProcessClaimedDocumentAsync(Guid documentId, CancellationToken stoppingToken)
    {
        // Each concurrent document gets its own DI scope (EF Core DbContext is not thread-safe).
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DocumentDbContext>();
        var handler = scope.ServiceProvider.GetRequiredService<DocumentProcessingHandler>();

        using var correlationScope = logger.BeginScope(
            new Dictionary<string, object>
            {
                ["CorrelationId"] = documentId.ToString(),
                ["DocumentId"] = documentId
            });

        using var activity = ApplicationTelemetry.ActivitySource.StartActivity("Document.Process", ActivityKind.Internal);
        activity?.SetTag("document.id", documentId.ToString());

        logger.LogInformation("Started processing document {DocumentId}", documentId);

        try
        {
            await handler.ProcessAsync(documentId, stoppingToken);

            var updatedRows = await dbContext.Documents
                .Where(x => x.Id == documentId && x.Status == DocumentStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.Status, DocumentStatus.Completed)
                        .SetProperty(x => x.ProcessingStartedAt, (DateTimeOffset?)null),
                    stoppingToken);

            if (updatedRows != 1)
                throw new InvalidOperationException($"Failed to update processing status for document {documentId}.");

            logger.LogInformation("Document {DocumentId} processing completed", documentId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Leave row in Processing on graceful shutdown so the lease timeout reclaims it on restart.
            logger.LogInformation("Processing cancelled due to host shutdown for document {DocumentId}", documentId);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);

            logger.LogError(ex, "Document processing failed for {DocumentId}", documentId);

            try
            {
                var updatedRows = await dbContext.Documents
                    .Where(x => x.Id == documentId && x.Status == DocumentStatus.Processing)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.Status, DocumentStatus.Failed)
                            .SetProperty(x => x.ProcessingStartedAt, (DateTimeOffset?)null),
                        CancellationToken.None);

                if (updatedRows != 1)
                    logger.LogWarning("Failed to update document {DocumentId} status to Failed.", documentId);
            }
            catch (Exception statusEx)
            {
                logger.LogError(statusEx, "Could not mark document {DocumentId} as Failed.", documentId);
            }
        }
    }
}