# syntax=docker/dockerfile:1

# ---------- Build stage ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
# Fallback if the 10.0 SDK tag is not available yet:
# FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build

WORKDIR /src

# Restore first so this layer is cached while source code changes.
COPY ["Pos.Api.csproj", "./"]
RUN dotnet restore "Pos.Api.csproj"

# Copy the remaining source, then publish a trimmed release build.
COPY . .
RUN dotnet publish "Pos.Api.csproj" -c Release -o /app/publish --no-restore

# ---------- Runtime stage ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# Fallback if the 10.0 runtime tag is not available yet:
# FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final

# Non-root user plus curl for the HEALTHCHECK. Works on Debian-based runtime images.
RUN groupadd --gid 10001 appuser \
    && useradd --uid 10001 --gid appuser --create-home --shell /bin/bash appuser \
    && apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish ./
RUN chown -R appuser:appuser /app

USER appuser

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080

# Assumes the /health/live endpoint exposed by the API.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "Pos.Api.dll"]
