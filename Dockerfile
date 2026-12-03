# Multi-stage production Dockerfile for TrailFlow Retail Backend API (.NET 8 LTS)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files and restore dependencies
COPY ["src/backend/TrailFlow.Domain/TrailFlow.Domain.csproj", "src/backend/TrailFlow.Domain/"]
COPY ["src/backend/TrailFlow.Application/TrailFlow.Application.csproj", "src/backend/TrailFlow.Application/"]
COPY ["src/backend/TrailFlow.Infrastructure/TrailFlow.Infrastructure.csproj", "src/backend/TrailFlow.Infrastructure/"]
COPY ["src/backend/TrailFlow.Api/TrailFlow.Api.csproj", "src/backend/TrailFlow.Api/"]

RUN dotnet restore "src/backend/TrailFlow.Api/TrailFlow.Api.csproj"

# Copy source code and build release
COPY src/backend/ src/backend/
WORKDIR "/src/src/backend/TrailFlow.Api"
RUN dotnet build "TrailFlow.Api.csproj" -c Release -o /app/build

# Publish runtime binaries
FROM build AS publish
RUN dotnet publish "TrailFlow.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Production runtime container
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Security: Run as non-root user
USER $APP_UID

EXPOSE 8080
EXPOSE 8081

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD curl -f http://localhost:8080/api/health || exit 1

COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "TrailFlow.Api.dll"]

