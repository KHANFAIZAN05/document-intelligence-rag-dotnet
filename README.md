# DocumentIntelligence

A **.NET 10** Retrieval-Augmented Generation (RAG) platform for uploading PDF documents, indexing their text as **768-dimensional pgvector embeddings** via **Ollama**, and answering questions grounded in retrieved passages with **server-validated source citations**.

Secured end-to-end with **Keycloak** (OIDC + Authorization Code/PKCE for the UI, JWT Bearer + per-user `sub` ownership enforcement for the API).

---

[![CD](https://github.com/KHANFAIZAN05/document-intelligence-rag-dotnet/actions/workflows/cd.yml/badge.svg)](https://github.com/KHANFAIZAN05/document-intelligence-rag-dotnet/actions/workflows/cd.yml)

## Table of Contents

- [Architecture](#architecture)
- [Project Structure](#project-structure)
- [How It Works](#how-it-works)
- [Prerequisites](#prerequisites)
- [Local Setup](#local-setup)
- [Configuration Reference](#configuration-reference)
- [API Reference](#api-reference)
- [Running Locally](#running-locally)
- [Health Checks & Observability](#health-checks--observability)
- [Troubleshooting](#troubleshooting)
- [CI/CD & Repository Standards](#cicd--repository-standards)
- [Production Deployment Checklist](#production-deployment-checklist)

---

## Architecture

```mermaid
flowchart LR
    User["Browser User"] --> UI["DocumentIntelligence.UI (Razor Pages)"]
    UI -- "OIDC + PKCE" --> KC["Keycloak (Auth)"]
    UI -- "Bearer JWT" --> API["DocumentIntelligence.API (Minimal API)"]
    API -- "JWT Validation" --> KC
    API -- "Upload / Download PDF" --> Blob["Azure Blob Storage / Azurite"]
    API -- "Metadata & Vectors" --> PG["PostgreSQL + pgvector"]
    Worker["DocumentProcessingWorker (BackgroundService)"] -- "Poll & Lease Claim" --> PG
    Worker -- "Download PDF" --> Blob
    Worker -- "Embeddings (nomic-embed-text)" --> Ollama["Ollama"]
    API -- "Cosine Search" --> PG
    API -- "Query Embedding & Chat (llama3.2)" --> Ollama
    API -. "OTLP/gRPC (optional)" .-> OTLP["OpenTelemetry Collector"]
```

### Tech Stack

| Layer | Technology |
| --- | --- |
| Runtime | .NET 10 (`net10.0`), ASP.NET Core Minimal APIs & Razor Pages |
| Auth | Keycloak (OpenID Connect + PKCE, JWT Bearer, `Duende.AccessTokenManagement`) |
| Storage | Azure Blob Storage (Azurite locally) |
| Database | PostgreSQL + EF Core 10 + `pgvector` (HNSW cosine index) |
| PDF Extraction & Chunking | PdfPig + Semantic Kernel `TextChunker` |
| AI / LLM | Ollama (`nomic-embed-text:latest`, `llama3.2:latest`) |
| Observability | Serilog (Console + rolling File), OpenTelemetry (Traces/Metrics/Logs), Health Checks |
| Protection | Per-user ownership (`OwnerId`), `%PDF-` magic-byte checks, rate limiting, RFC 7807 `ProblemDetails` |

---

## Project Structure

```text
DocumentIntelligence/
├── .github/
│   ├── workflows/
│   │   ├── ci.yml                 # Build, vulnerability scan, migration drift, test & publish checks
│   │   └── cd.yml                 # Tag/manual release build & publish workflow
│   └── dependabot.yml             # Automated weekly NuGet & GitHub Actions updates
├── .editorconfig                  # Shared formatting and C# style rules
├── Directory.Build.props          # Shared MSBuild properties, analyzers, CI TreatWarningsAsErrors
├── Directory.Packages.props       # Central Package Management (CPM) & transitive pinning
├── NuGet.config                   # Locked nuget.org source & package source mapping
├── global.json                    # Pinned .NET 10 SDK version
├── docker-compose.yml             # Local backing services (Postgres+pgvector, Azurite, Keycloak, Ollama, Jaeger)
├── DocumentIntelligence.slnx      # Solution file
├── README.md                      # This documentation
└── src/
    ├── DocumentIntelligence.API/
    │   ├── Configurations/        # Strongly-typed options + shared TimeoutValidation
    │   ├── Entities/              # Document, DocumentEmbedding
    │   ├── Features/Documents/
    │   │   ├── Upload/            # POST /api/documents (validation, blob upload, compensating delete)
    │   │   ├── Status/            # GET /api/documents/{id}/status
    │   │   ├── Get/               # GET /api/documents/{id}
    │   │   ├── ExtractText/       # Bounded buffered PDF download + PdfPig text extraction
    │   │   ├── Chunking/          # Per-page text chunking (500 tokens, 50 overlap)
    │   │   ├── Processing/        # Background worker (lease + retry cap) & batch embedder
    │   │   └── Ask/               # pgvector cosine search, RAG prompt, citation verification
    │   ├── Infrastructure/
    │   │   ├── AI/                # Ollama embedding & chat services
    │   │   ├── Auth/              # ClaimsPrincipalExtensions (sub claim lookup)
    │   │   ├── BlobService/       # Cached lazy container initializer
    │   │   ├── ExceptionHandling/ # GlobalExceptionHandler (ProblemDetails + AggregateException unwrap)
    │   │   ├── HealthChecks/      # Blob Storage & Ollama model checks
    │   │   ├── Logging/           # Serilog setup & X-Correlation-ID middleware
    │   │   ├── Observability/     # Optional OpenTelemetry OTLP exporter
    │   │   └── Persistence/       # DocumentDbContext (FK, unique index, HNSW vector index)
    │   ├── Migrations/            # EF Core migrations (auto-enables pgvector extension)
    │   └── DocumentIntelligence.API.http
    └── DocumentIntelligence.UI/
        ├── Models/                # API response DTOs (upload, status, citations)
        ├── Pages/                 # Razor Pages (Index with upload/status polling/Q&A, Error)
        └── Services/              # DocumentService (token forwarding, ProblemDetails parsing), FileSizeFormatter
    ├── DocumentIntelligence.AppHost/          # .NET Aspire 13 AppHost (orchestrates API, UI, dashboard & optional containers)
    └── DocumentIntelligence.ServiceDefaults/  # Shared OpenTelemetry, service discovery & health endpoints
```

---

## How It Works

1. **Upload (`POST /api/documents`)**
   - Kestrel and `FormOptions` enforce `MaxFileSizeInBytes + 1 MB` overhead before buffering.
   - `UploadDocumentValidator` checks file size (`1 byte .. MaxFileSizeInBytes`), extension (`SupportedFile`), and PDF magic bytes (`%PDF-`).
   - File streams to private Blob Storage; a `Document` row is saved with `Status = Uploaded` and `OwnerId = sub` using a dedicated persistence timeout (so a client disconnect after upload does not cancel DB save and trigger blob deletion).
   - If DB persistence fails, a compensating `DeleteIfExistsAsync` cleans up the blob.
   - Returns `202 Accepted` with `Location: /api/documents/{documentId}/status`.

2. **Background Indexing (`DocumentProcessingWorker`)**
   - Polls PostgreSQL every `TaskDelay` (default `10s`) and runs up to `MaxConcurrentTasks` documents concurrently, each in its own DI scope (safe for EF Core `DbContext`) with graceful drain on shutdown.
   - First fails any stale `Processing` rows that reached `MaxProcessingAttempts` (default `3`).
   - Atomically claims the oldest `Uploaded` row — or stale `Processing` row past `ProcessingLeaseTimeout` (`10m`) — using `ExecuteUpdateAsync`, setting `Status = Processing`, `ProcessingStartedAt = now`, and incrementing `AttemptCount`.
   - `ExtractDocumentTextHandler` loads `Document.BlobName` from PostgreSQL, buffers the blob into a bounded `MemoryStream` (respecting `MaxFileSizeInBytes` & `DownloadTimeout`), and extracts text per page with PdfPig.
   - `DocumentTextChunkingService` splits each page into overlapping chunks (`500` tokens, `50` token overlap).
   - `DocumentProcessingHandler` skips chunks already indexed for `(DocumentId, EmbeddingModel, PageNumber, ChunkIndex)` (idempotent retries), embeds each batch concurrently with `Parallel.ForAsync` (bounded by `MaxConcurrentEmbeddings`), and persists batches of `BatchSize` (`25`) sequentially on the single `DbContext`.
   - Marks the document `Completed` (or `Failed` on exception) and clears `ProcessingStartedAt`.

3. **Question Answering (`POST /api/documents/{documentId}/ask`)**
   - Verifies the document exists and belongs to the authenticated user (`404` otherwise), and has `Status == Completed` (`409` otherwise).
   - Generates a query embedding via Ollama and retrieves the top **5** nearest chunks using pgvector cosine distance (`EmbeddingModel`-scoped).
   - Prompts Ollama for strict JSON `{ status, answer, citationIds }` while framing document passages as untrusted data to resist prompt injection.
   - Validates server-side that every returned citation ID (e.g. `P1-C0`) belongs to the retrieved passages and that `"Answered"` includes at least one citation.

4. **UI Flow (`DocumentIntelligence.UI`)**
   - Forces Keycloak OIDC login (Authorization Code + PKCE).
   - Forwards the user's access token to the API via `Duende.AccessTokenManagement.OpenIdConnect`.
   - Shows client-side upload size feedback, displays live indexing status badges by polling `?handler=Status`, and renders answers with page-level source citations.

---

## Prerequisites

- **.NET 10 SDK** (`10.0.x`)
- **PostgreSQL** with the **`pgvector`** extension installed
- **Azurite** (local Azure Blob Storage emulator on port `10000`) — or an Azure Storage account
- **Ollama** running locally on `http://localhost:11434/` with required models:
  ```powershell
  ollama pull nomic-embed-text:latest
  ollama pull llama3.2:latest
  ```
- **Keycloak** running on `http://localhost:8080` with:
  - Realm: `documentIntelligenceRealm`
  - API audience: `documentIntelligence-api`
  - Confidential client for UI: `docintel-web` (Authorization Code + PKCE, redirect URI `https://localhost:7023/signin-oidc`, post-logout redirect URI `https://localhost:7023/signout-callback-oidc`)
- *(Optional)* **OpenTelemetry OTLP Collector** on `http://localhost:4317` (gRPC). If `OpenTelemetry:Endpoint` is blank/omitted, export is safely skipped.

---

## Local Setup

1. **Restore & build**
   ```powershell
   dotnet restore DocumentIntelligence.slnx
   dotnet build DocumentIntelligence.slnx
   ```

2. **Set local secrets** *(never commit real passwords/secrets to Git)*
   ```powershell
   # API — use single quotes in PowerShell if your password contains $
   dotnet user-secrets set 'ConnectionStrings:PostgreSQL' 'Host=localhost;Port=5432;Database=documentdb;Username=appuser;Password=<your-password>' --project src/DocumentIntelligence.API

   # Worker (separate background processor)
   dotnet user-secrets set 'ConnectionStrings:PostgreSQL' 'Host=localhost;Port=5432;Database=documentdb;Username=appuser;Password=<your-password>' --project src/DocumentIntelligence.Worker

   # UI
   dotnet user-secrets set 'Keycloak:ClientSecret' '<your-client-secret>' --project src/DocumentIntelligence.UI
   ```

3. **Apply EF Core migrations**
   ```powershell
   dotnet ef database update --project src/DocumentIntelligence.Core --startup-project src/DocumentIntelligence.API
   ```
   > The `AddDocumentEmbeddings` migration runs `CREATE EXTENSION IF NOT EXISTS vector;` automatically on fresh databases.
   > If upgrading an existing DB with pre-migration rows in `Documents`, backfill `OwnerId` to your Keycloak user's `sub` claim so you can access older documents.

4. **Start required services**
   - Using Docker Compose (quickest):
     ```powershell
     docker compose up -d
     # Optional Jaeger OTLP collector & UI (http://localhost:16686):
     docker compose --profile observability up -d
     ```
   - Or manually:
     - PostgreSQL
     - Azurite (`azurite --blobHost 127.0.0.1 --blobPort 10000` or VS Code Azurite extension)
     - Ollama (`ollama serve`)
     - Keycloak

---

## Configuration Reference

### `DocumentIntelligence.API`

All required options are validated on startup via `ValidateOnStart()`. Override any key in production using double-underscore environment variables (e.g., `AzureStorage__MaxFileSizeInBytes`).

| Setting | Required | Dev Default | Notes |
| --- | --- | --- | --- |
| `ConnectionStrings:PostgreSQL` | Yes | *(user-secrets)* | PostgreSQL connection string |
| `AzureStorage:ConnectionString` | Yes | `UseDevelopmentStorage=true` | Azure Storage / Azurite |
| `AzureStorage:ContainerName` | Yes | `documents` | Private container (auto-created lazily) |
| `AzureStorage:SupportedFile` | Yes | `.pdf` | File extension (include leading dot) |
| `AzureStorage:MaxFileSizeInBytes` | Yes | `10485760` (10 MB) | Max PDF file size |
| `AzureStorage:MultipartOverheadBytes` | No | `1048576` (1 MB) | Extra body-size buffer for multipart headers/boundaries |
| `AzureStorage:StreamBufferSizeBytes` | No | `81920` (80 KB) | Download buffer size in `ExtractDocumentTextHandler` |
| `AzureStorage:UploadTimeout` | Yes | `00:00:10` | Per-upload timeout |
| `AzureStorage:DownloadTimeout` | Yes | `00:00:10` | Per-download / extraction timeout |
| `AzureStorage:CleanupTimeout` | Yes | `00:00:10` | Timeout for DB save & compensating blob delete |
| `AzureStorage:MaxRetries` | No | `2` | Azure Blob SDK retry count |
| `AzureStorage:RetryDelay` | No | `00:00:00.200` | Initial retry delay |
| `AzureStorage:RetryMaxDelay` | No | `00:00:01` | Maximum retry backoff delay |
| `AzureStorage:NetworkTimeout` | No | `00:00:03` | Per-request Blob SDK network timeout |
| `BackgroundServiceOptions:MaxConcurrentTasks` | No | `1` | Max documents processed concurrently per API instance (keep 1–2 for local Ollama) |
| `BackgroundServiceOptions:TaskDelay` | Yes | `00:00:10` | Worker poll interval |
| `BackgroundServiceOptions:ProcessingLeaseTimeout` | Yes | `00:10:00` | Lease duration before reclaiming stale `Processing` rows |
| `BackgroundServiceOptions:MaxProcessingAttempts` | Yes | `3` | Retry cap before marking stale rows `Failed` |
| `DocumentProcessing:MaxTokensPerLine` | No | `500` | Max tokens per line during text chunking |
| `DocumentProcessing:MaxTokensPerParagraph` | No | `500` | Max tokens per chunk |
| `DocumentProcessing:OverlapTokens` | No | `50` | Overlapping tokens between adjacent chunks |
| `DocumentProcessing:TopKResults` | No | `5` | Number of nearest chunks retrieved per question |
| `DocumentProcessing:MaxQuestionLength` | No | `2000` | Max allowed question length in characters |
| `Ollama:BaseUrl` | Yes | `http://localhost:11434/` | Valid absolute URI |
| `Ollama:EmbeddingModel` | Yes | `nomic-embed-text:latest` | Scoped in DB unique index & search query |
| `Ollama:ChatModel` | Yes | `llama3.2:latest` | Chat model for grounded JSON answers |
| `Ollama:EmbeddingDimensions` | Yes | `768` | Must match `DocumentDbContext.EmbeddingDimensions` |
| `Ollama:BatchSize` | Yes | `25` | Chunks persisted per `SaveChangesAsync` |
| `Ollama:MaxConcurrentEmbeddings` | No | `2` | Max concurrent embedding requests per batch (tune to `OLLAMA_NUM_PARALLEL`) |
| `Ollama:Timeout` | Yes | `00:03:00` | Request timeout for embedding/chat calls |
| `Ollama:HealthCheckRequestTimeout` | No | `00:00:03` | Per-call timeout for Ollama readiness probe |
| `Ollama:HealthCheckTimeout` | No | `00:00:05` | Overall health check timeout for Ollama probe |
| `RateLimiting:UploadPermitLimit` | No | `10` | Upload requests permitted per window |
| `RateLimiting:UploadWindow` | No | `00:01:00` | Upload rate-limit window |
| `RateLimiting:AskPermitLimit` | No | `30` | Ask requests permitted per window |
| `RateLimiting:AskWindow` | No | `00:01:00` | Ask rate-limit window |
| `RateLimiting:QueueLimit` | No | `0` | Queued requests before returning `429` |
| `Authentication:Authority` | Yes | `http://localhost:8080/realms/documentIntelligenceRealm` | HTTPS metadata enforced outside Development |
| `Authentication:Audience` | Yes | `documentIntelligence-api` | Expected JWT `aud` claim |
| `Authentication:ClockSkew` | No | `00:00:30` | Allowed JWT clock skew |
| `OpenTelemetry:Endpoint` | No | `http://localhost:4317` | OTLP/gRPC endpoint; omitted = export disabled |

### `DocumentIntelligence.UI`

| Setting | Required | Dev Default | Notes |
| --- | --- | --- | --- |
| `DocumentIntelligenceApi:BaseUrl` | Yes | `https://localhost:7107/` | Valid absolute URI |
| `DocumentIntelligenceApi:Timeout` | No | `00:03:30` | Should exceed API's `Ollama:Timeout` |
| `DocumentIntelligenceApi:MaxUploadSizeInBytes` | No | `10485760` (10 MB) | Keep in sync with API's `AzureStorage:MaxFileSizeInBytes` |
| `DocumentIntelligenceApi:MultipartOverheadBytes` | No | `1048576` (1 MB) | Extra body-size buffer for multipart headers/boundaries |
| `DocumentIntelligenceApi:StatusPollInitialDelayMs` | No | `2000` | Delay before first status poll after upload |
| `DocumentIntelligenceApi:StatusPollIntervalMs` | No | `3000` | Interval between status polls while processing |
| `DocumentIntelligenceApi:StatusPollErrorRetryMs` | No | `5000` | Retry delay after a transient status poll failure |
| `DocumentIntelligenceApi:ToastAutoHideMs` | No | `4000` | Duration before upload toast auto-dismisses |
| `Authentication:Authority` | Yes | `http://localhost:8080/realms/documentIntelligenceRealm` | Keycloak realm URL |
| `Authentication:ClientId` | Yes | `docintel-web` | OIDC client ID |
| `Keycloak:ClientSecret` | Yes | *(user-secrets)* | Confidential client secret |

---

## API Reference

All `/api/documents/**` endpoints require `Authorization: Bearer <jwt>` and enforce document ownership (`sub` claim). Errors use **RFC 7807 `application/problem+json`**.

| Method | Route | Rate Limit | Responses | Description |
| --- | --- | --- | --- | --- |
| `POST` | `/api/documents` | 10 req/min per user | `202`, `400`, `401`, `413`, `429`, `503` | Upload PDF (`multipart/form-data`, field `file`) |
| `GET` | `/api/documents/{documentId}/status` | — | `200`, `401`, `404` | Get document processing status |
| `GET` | `/api/documents/{documentId}` | — | `200`, `401`, `404`, `503` | Download stored PDF |
| `POST` | `/api/documents/{documentId}/ask` | 30 req/min per user | `200`, `400`, `401`, `404`, `409`, `429`, `502`, `504` | Ask a question (`{ "question": "..." }`, max 2000 chars) |
| `GET` | `/health/live` | — | `200` | Liveness probe (process health only) |
| `GET` | `/health/ready` | — | `200`, `503` | Readiness probe (PostgreSQL, Azurite/Blob, Ollama + models) |

See [DocumentIntelligence.API.http](src/DocumentIntelligence.API/DocumentIntelligence.API.http) for ready-to-run request templates.

---

## Running Locally

### Option 1: .NET Aspire AppHost *(recommended)*

Starts the **Aspire Dashboard** (`https://localhost:17073`), **API**, and **UI** together with end-to-end OpenTelemetry traces, metrics, structured logs, service discovery, and health monitoring:

```powershell
# Uses your already-running local PostgreSQL, Azurite, Keycloak & Ollama (default):
dotnet run --project src/DocumentIntelligence.AppHost --launch-profile https
```

To also have Aspire spin up PostgreSQL (`pgvector`), Azurite, Keycloak, and Ollama containers in Docker, set `Aspire:UseContainers` to `true` and supply the parameter secrets:

```powershell
dotnet user-secrets set 'Parameters:postgres-password' '<your-password>' --project src/DocumentIntelligence.AppHost
dotnet user-secrets set 'Parameters:keycloak-admin-password' '<your-password>' --project src/DocumentIntelligence.AppHost
dotnet run --project src/DocumentIntelligence.AppHost --launch-profile https -- --Aspire:UseContainers=true
```

### Option 2: Run projects individually

```powershell
# Terminal 1 — API (https://localhost:7107, http://localhost:5181)
dotnet run --project src/DocumentIntelligence.API --launch-profile https

# Terminal 2 — Worker (background PDF indexing)
dotnet run --project src/DocumentIntelligence.Worker

# Terminal 3 — UI (https://localhost:7023, http://localhost:5074)
dotnet run --project src/DocumentIntelligence.UI --launch-profile https
```

Verify readiness:
```powershell
curl.exe -k https://localhost:7107/health/live
curl.exe -k https://localhost:7107/health/ready
```

---

## Health Checks & Observability

- **Health checks**: `/health/live` checks only the `self` probe (`live` tag); `/health/ready` checks PostgreSQL, Blob Storage container existence, and Ollama + required models (`ready` tag).
- **Logging**: Serilog writes to Console and daily rolling files under `src/DocumentIntelligence.API/Logs/` (14-day retention, git-ignored).
- **Correlation**: `CorrelationIdMiddleware` propagates or generates a sanitized `X-Correlation-ID` header alongside OpenTelemetry's W3C `TraceId` / `SpanId`.
- **Tracing**: `DocumentProcessingWorker` creates internal `Document.Process` spans with `document.id` tags.

---

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| `POST /api/documents` returns `503` with `No connection could be made (127.0.0.1:10000)` | Azurite isn't running | Start Azurite on port `10000` (or verify `AzureStorage:ConnectionString`). |
| `dotnet user-secrets set` corrupts password containing `$$` | PowerShell expands `$$` inside double quotes | Wrap the connection string in **single quotes** (`'...'`). |
| `ConnectionStrings:PostgreSQL is required` on startup | Secret not set or wrong project | Run `dotnet user-secrets list --project src/DocumentIntelligence.API` and confirm the key exists. |
| `HTTP ERROR 400` in browser when uploading >10 MB | Exceeds `MaxUploadSizeInBytes` + 1 MB overhead | Keep files under the configured limit, or raise both `AzureStorage:MaxFileSizeInBytes` (API) and `DocumentIntelligenceApi:MaxUploadSizeInBytes` (UI). |
| `409 Document not ready` on `/ask` | Background worker hasn't finished indexing yet | Wait for the UI status badge to turn `Completed` (or poll `/api/documents/{id}/status`). |
| `502` or `504` on `/ask` | Ollama unreachable, missing model, or slow generation | Check `GET /health/ready`, verify models via `ollama list`, or increase `Ollama:Timeout` (and UI `DocumentIntelligenceApi:Timeout`). |
| `dotnet ef` warns tools `10.0.5` older than runtime `10.0.16` | Global CLI tool version mismatch (harmless) | Optionally run `dotnet tool update --global dotnet-ef --version 10.0.16`. |
| `type "vector" does not exist` on migration | `pgvector` extension not installed on Postgres server | Install `pgvector` on PostgreSQL; the migration executes `CREATE EXTENSION IF NOT EXISTS vector;`. |
| Previously uploaded documents return `404` | Rows created before `OwnerId` migration have `OwnerId = ''` | Backfill `Documents."OwnerId"` with your Keycloak user's `sub` claim in PostgreSQL. |
| `System.InvalidOperationException: Endpoint ... contains anti-forgery metadata` | `AddAntiforgery()` / `UseAntiforgery()` removed while binding `IFormFile` | Keep `AddAntiforgery()`, `UseAntiforgery()`, and `.DisableAntiforgery()` on `POST /api/documents`. |
| Redirect loop / login failure on UI `http://localhost:5074` | `ASPNETCORE_ENVIRONMENT` isn't `Development` (forces `Secure` `__Host-` cookie) | Use the `https` launch profile or set `ASPNETCORE_ENVIRONMENT=Development`. |

---

## CI/CD & Repository Standards

- **[`.github/workflows/ci.yml`](.github/workflows/ci.yml)** — Runs on push/PR to `main` and `develop`:
  - Restores and builds in `Release` with `-warnaserror`
  - Checks for vulnerable NuGet packages (including transitive dependencies)
  - Verifies EF Core model matches the latest migration (`has-pending-model-changes`)
  - Runs automated tests whenever test projects are added (ready for Phase 2)
  - Verifies `dotnet publish` succeeds for both API and UI
- **[`.github/workflows/cd.yml`](.github/workflows/cd.yml)** — Runs on version tags (`v*.*.*`) or manual dispatch to build and upload release artifacts under a protected `production` GitHub environment (ready to wire up to Azure App Service / Container Apps / AKS).
- **[`.github/dependabot.yml`](.github/dependabot.yml)** — Weekly NuGet and GitHub Actions dependency updates.
- **[`.editorconfig`](.editorconfig)** — Consistent C# formatting and code-style rules.

---

## Production Deployment Checklist

- Supply all required secrets via a secret manager / environment variables (never `appsettings.json`).
- Rotate any credentials previously committed to Git history.
- Keep `ASPNETCORE_ENVIRONMENT=Production` so:
  - `RequireHttpsMetadata` is `true` for Keycloak/JWT validation.
  - UI session cookies use `__Host-docintel-session` with `CookieSecurePolicy.Always`.
- Run `dotnet ef database update` (or an EF migration bundle) as a controlled deployment step before rolling out API replicas.
- Configure an OTLP collector endpoint (`OpenTelemetry:Endpoint`) and wire `/health/live` and `/health/ready` into your orchestrator probes.
- Place behind HTTPS termination / reverse proxy and tune rate-limit windows and `DocumentDbContext` vector index parameters for expected load.

