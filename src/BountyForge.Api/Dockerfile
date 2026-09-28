# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
WORKDIR /src

COPY src/BountyForge.Domain/BountyForge.Domain.csproj src/BountyForge.Domain/
COPY src/BountyForge.Application/BountyForge.Application.csproj src/BountyForge.Application/
COPY src/BountyForge.Infrastructure/BountyForge.Infrastructure.csproj src/BountyForge.Infrastructure/
COPY src/BountyForge.Workers/BountyForge.Workers.csproj src/BountyForge.Workers/
COPY src/BountyForge.Api/BountyForge.Api.csproj src/BountyForge.Api/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore src/BountyForge.Api/BountyForge.Api.csproj

FROM restore AS build
COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/BountyForge.Api/BountyForge.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
ARG CODEX_CLI_VERSION=0.152.1

# Use the patched host SQLite library instead of the vulnerable native binary
# included by the default EF SQLite meta-package.
RUN apk add --no-cache curl nodejs npm sqlite-libs \
    && npm install --global "@openai/codex@${CODEX_CLI_VERSION}" \
    && npm cache clean --force \
    && ln -s /usr/lib/libsqlite3.so.0 /usr/lib/libsqlite3.so \
    && mkdir -p /data /data/repositories /home/app/.codex /tmp/bountyforge-codex \
    && chown -R "$APP_UID:$APP_UID" /data /home/app /tmp/bountyforge-codex

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__BountyForge="Data Source=/data/bountyforge.db" \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
EXPOSE 8080

HEALTHCHECK --interval=20s --timeout=5s --start-period=20s --retries=5 \
    CMD curl --fail --silent http://127.0.0.1:8080/health >/dev/null || exit 1

ENTRYPOINT ["dotnet", "BountyForge.Api.dll"]
