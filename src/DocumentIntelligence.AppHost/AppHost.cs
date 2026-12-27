using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Toggle Aspire:UseContainers = true to spin up backing services inside Docker via Aspire.
// Defaults to false so AppHost works immediately with already-running local services
// (PostgreSQL, Azurite, Keycloak, Ollama) without port conflicts.
var useContainers = builder.Configuration.GetValue<bool>("Aspire:UseContainers");

var api = builder.AddProject<Projects.DocumentIntelligence_API>("api")
    .WithHttpHealthCheck("/health/ready");

var worker = builder.AddProject<Projects.DocumentIntelligence_Worker>("worker");

var ui = builder.AddProject<Projects.DocumentIntelligence_UI>("ui")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api)
    .WithEnvironment("DocumentIntelligenceApi__BaseUrl", api.GetEndpoint("https"));

if (useContainers)
{
    var postgresPassword = builder.AddParameter("postgres-password", secret: true);
    var keycloakAdminPassword = builder.AddParameter("keycloak-admin-password", secret: true);

    var postgres = builder.AddContainer("postgres", "pgvector/pgvector", "pg17")
        .WithEnvironment("POSTGRES_DB", "documentdb")
        .WithEnvironment("POSTGRES_USER", "appuser")
        .WithEnvironment("POSTGRES_PASSWORD", postgresPassword)
        .WithVolume("docintel-postgres-data", "/var/lib/postgresql/data")
        .WithEndpoint(port: 5432, targetPort: 5432, name: "tcp");

    var azurite = builder.AddContainer("azurite", "mcr.microsoft.com/azure-storage/azurite", "latest")
        .WithArgs("azurite-blob", "--blobHost", "0.0.0.0", "--blobPort", "10000", "--location", "/data")
        .WithVolume("docintel-azurite-data", "/data")
        .WithHttpEndpoint(port: 10000, targetPort: 10000, name: "blob");

    var keycloak = builder.AddContainer("keycloak", "quay.io/keycloak/keycloak", "latest")
        .WithArgs("start-dev")
        .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
        .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", keycloakAdminPassword)
        .WithVolume("docintel-keycloak-data", "/opt/keycloak/data")
        .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http");

    var ollama = builder.AddContainer("ollama", "ollama/ollama", "latest")
        .WithVolume("docintel-ollama-data", "/root/.ollama")
        .WithHttpEndpoint(port: 11434, targetPort: 11434, name: "http");

    api
        .WaitFor(postgres)
        .WaitFor(azurite)
        .WaitFor(keycloak)
        .WaitFor(ollama)
        .WithEnvironment("Ollama__BaseUrl", ollama.GetEndpoint("http"))
        .WithEnvironment("Authentication__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/documentIntelligenceRealm"));

    worker
        .WaitFor(postgres)
        .WaitFor(azurite)
        .WaitFor(ollama)
        .WithEnvironment("Ollama__BaseUrl", ollama.GetEndpoint("http"));

    ui
        .WaitFor(keycloak)
        .WithEnvironment("Authentication__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/documentIntelligenceRealm"));
}

builder.Build().Run();
