# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution-wide build/restore config first for better layer caching
COPY Directory.Build.props Directory.Packages.props NuGet.config global.json ./
COPY src/DocumentIntelligence.Core/DocumentIntelligence.Core.csproj src/DocumentIntelligence.Core/
COPY src/DocumentIntelligence.ServiceDefaults/DocumentIntelligence.ServiceDefaults.csproj src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.API/DocumentIntelligence.API.csproj src/DocumentIntelligence.API/

RUN dotnet restore src/DocumentIntelligence.API/DocumentIntelligence.API.csproj

COPY src/DocumentIntelligence.Core/ src/DocumentIntelligence.Core/
COPY src/DocumentIntelligence.ServiceDefaults/ src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.API/ src/DocumentIntelligence.API/

RUN dotnet publish src/DocumentIntelligence.API/DocumentIntelligence.API.csproj \
    --no-restore \
    --configuration Release \
    -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Ensure non-root app user can write Serilog rolling log files
RUN mkdir -p /app/Logs && chown -R $APP_UID:$APP_UID /app/Logs

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "DocumentIntelligence.API.dll"]

