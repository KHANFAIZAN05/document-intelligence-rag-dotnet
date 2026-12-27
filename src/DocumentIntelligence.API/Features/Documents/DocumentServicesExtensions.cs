using DocumentIntelligence.API.Features.Documents.Ask;
using DocumentIntelligence.API.Features.Documents.Get;
using DocumentIntelligence.API.Features.Documents.Status;
using DocumentIntelligence.API.Features.Documents.Upload;
using DocumentIntelligence.API.Infrastructure.AI;
using DocumentIntelligence.Core;

namespace DocumentIntelligence.API.Features.Documents;

public static class DocumentServicesExtensions
{
    /// <summary>
    /// Registers API-only document handlers and shared Core infrastructure.
    /// Background indexing runs in the separate <c>DocumentIntelligence.Worker</c> service.
    /// </summary>
    public static IServiceCollection AddDocumentServices(
        this IServiceCollection services,
        string dbConnectionString)
    {
        services.AddCoreInfrastructure(dbConnectionString);

        services.AddScoped<UploadDocumentValidator>();
        services.AddScoped<UploadDocumentHandler>();
        services.AddScoped<GetDocumentHandler>();
        services.AddScoped<GetDocumentStatusHandler>();
        services.AddScoped<SemanticSearchHandler>();
        services.AddScoped<OllamaChatService>();
        services.AddScoped<AskDocumentHandler>();

        return services;
    }
}
