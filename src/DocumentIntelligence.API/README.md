# DocumentIntelligence.API

See the [root README](../../README.md) for full architecture, local setup, configuration reference, API docs, troubleshooting, and CI/CD details.

Quick commands (run from the repo root):

```powershell
dotnet user-secrets set 'ConnectionStrings:PostgreSQL' '<connection-string>' --project src/DocumentIntelligence.API
dotnet ef database update --project src/DocumentIntelligence.API
dotnet run --project src/DocumentIntelligence.API --launch-profile https
```