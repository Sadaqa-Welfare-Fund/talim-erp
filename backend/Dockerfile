# syntax=docker/dockerfile:1
# Multi-stage build for the ApiGateway — the single deployable host (modules register into it).
# Build context is the repository root.

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Central build/version config first so a dependency-graph change invalidates the restore layer.
COPY Directory.Build.props Directory.Packages.props ./

# Copy the full source. (For very large solutions, copy only *.csproj first + `dotnet restore` to
# cache the restore layer, then copy the rest — omitted here for simplicity.)
COPY . .

ARG BUILD_CONFIGURATION=Release
RUN dotnet restore Talim.Erp.ApiGateway/Talim.Erp.ApiGateway.csproj
RUN dotnet publish Talim.Erp.ApiGateway/Talim.Erp.ApiGateway.csproj \
    -c "$BUILD_CONFIGURATION" -o /app/publish --no-restore /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Kestrel listens on 8080 (the .NET container default). Map/route to this internally; terminate TLS at the
# ingress/load balancer. Health probes: GET /alive (liveness), GET /health (readiness).
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# PDF generation (Shared/...Pdf via PuppeteerSharp) needs headless Chromium + its native libs, which are NOT in
# the base image. The base is Ubuntu noble, where the apt `chromium` package is only a snap shim (no snapd in a
# container), so we take Google's pinned Chrome for Testing headless-shell build instead. Libraries below are
# the ones it links against. Bump CHROME_VERSION together with the PuppeteerSharp major.
ARG CHROME_VERSION=159.0.8154.112
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates curl unzip fonts-liberation \
    libnss3 libnspr4 libatk1.0-0t64 libatk-bridge2.0-0t64 libcups2t64 libdrm2 libxkbcommon0 \
    libxcomposite1 libxdamage1 libxfixes3 libxrandr2 libgbm1 libpango-1.0-0 libcairo2 libasound2t64 \
 && curl -fsSL -o /tmp/chs.zip \
    "https://storage.googleapis.com/chrome-for-testing-public/${CHROME_VERSION}/linux64/chrome-headless-shell-linux64.zip" \
 && unzip -q /tmp/chs.zip -d /opt \
 && rm /tmp/chs.zip \
 && apt-get purge -y curl unzip \
 && apt-get autoremove -y \
 && rm -rf /var/lib/apt/lists/*
ENV PUPPETEER_EXECUTABLE_PATH=/opt/chrome-headless-shell-linux64/chrome-headless-shell \
    PUPPETEER_DISABLE_DOWNLOAD=true

COPY --from=build /app/publish .

# Run as the non-root user provided by the .NET base image.
USER $APP_UID

ENTRYPOINT ["dotnet", "Talim.Erp.ApiGateway.dll"]
