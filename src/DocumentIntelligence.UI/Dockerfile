# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution-wide build/restore config first for better layer caching
COPY Directory.Build.props Directory.Packages.props NuGet.config global.json ./
COPY src/DocumentIntelligence.ServiceDefaults/DocumentIntelligence.ServiceDefaults.csproj src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.UI/DocumentIntelligence.UI.csproj src/DocumentIntelligence.UI/

RUN dotnet restore src/DocumentIntelligence.UI/DocumentIntelligence.UI.csproj

COPY src/DocumentIntelligence.ServiceDefaults/ src/DocumentIntelligence.ServiceDefaults/
COPY src/DocumentIntelligence.UI/ src/DocumentIntelligence.UI/

RUN dotnet publish src/DocumentIntelligence.UI/DocumentIntelligence.UI.csproj \
    --no-restore \
    --configuration Release \
    -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "DocumentIntelligence.UI.dll"]

