using Azure.Storage.Blobs;
using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Infrastructure.HealthChecks;

public sealed class BlobStorageHealthCheck(BlobServiceClient blobServiceClient, IOptions<BlobUploadOptionsSettings> settings,
    ILogger<BlobStorageHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var container = blobServiceClient.GetBlobContainerClient(settings.Value.ContainerName);

            var response = await container.ExistsAsync(cancellationToken);

            return response.Value ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Documents container is missing.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Blob Storage health check timed out.");

            return HealthCheckResult.Unhealthy("Blob Storage health check timed out.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Blob Storage health check failed.");
            return HealthCheckResult.Unhealthy("Blob Storage is unavailable.");
        }
    }
}