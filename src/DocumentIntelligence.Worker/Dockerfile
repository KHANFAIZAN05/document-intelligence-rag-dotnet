# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution-wide build/restore config first for better layer caching
COPY Directory.Build.props Directory.Packages.props NuGet.config global.json ./
COPY src/DocumentIntelligence.Core/DocumentIntelligence.Core.csproj src/DocumentIntelligence.Core/
COPY src/DocumentIntelligence.ServiceDefaults/DocumentIntelligence.ServiceDefaults.csproj src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.Worker/DocumentIntelligence.Worker.csproj src/DocumentIntelligence.Worker/

RUN dotnet restore src/DocumentIntelligence.Worker/DocumentIntelligence.Worker.csproj

COPY src/DocumentIntelligence.Core/ src/DocumentIntelligence.Core/
COPY src/DocumentIntelligence.ServiceDefaults/ src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.Worker/ src/DocumentIntelligence.Worker/

RUN dotnet publish src/DocumentIntelligence.Worker/DocumentIntelligence.Worker.csproj \
    --no-restore \
    --configuration Release \
    -o /app/publish

# Runtime stage (aspnet:10.0 is required because ServiceDefaults references Microsoft.AspNetCore.App;
# also reused from the same cached image as API and UI)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Ensure non-root app user can write Serilog rolling log files
RUN mkdir -p /app/Logs && chown -R $APP_UID:$APP_UID /app/Logs

COPY --from=build /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "DocumentIntelligence.Worker.dll"]

