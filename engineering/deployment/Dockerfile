# syntax=docker/dockerfile:1
# The restores read GitHub Packages (NuGet.config and .npmrc, copied in below; neither holds a token) with the
# BuildKit secret wod_packages_token, mounted for the one RUN that restores or installs and in no layer. The shared
# publish workflow passes it; a local build, run from engineering/codebase:
#
#   WOD_PACKAGES_TOKEN=... docker buildx build --secret id=wod_packages_token,env=WOD_PACKAGES_TOKEN \
#     -f engineering/deployment/Dockerfile engineering/codebase
FROM node:24.11.0-alpine AS spa
RUN npm install --global pnpm@10.33.2
WORKDIR /src/wheelhouse.frontend-services
COPY wheelhouse.frontend-services/package.json wheelhouse.frontend-services/pnpm-lock.yaml wheelhouse.frontend-services/pnpm-workspace.yaml wheelhouse.frontend-services/.npmrc ./
COPY wheelhouse.frontend-services/apps/web/package.json ./apps/web/package.json
# .npmrc reads ${WOD_PACKAGES_TOKEN}: the secret becomes that variable for this command only.
RUN --mount=type=secret,id=wod_packages_token,env=WOD_PACKAGES_TOKEN pnpm install --frozen-lockfile
COPY wheelhouse.frontend-services/ ./
# The build's version from the shared publish workflow (X.Y.Z or a pre-release); unset in a local build. Declared
# after the dependency layers, since a changed build argument misses the cache of every RUN after it.
ARG APP_VERSION
RUN pnpm build

# Matches global.json's 11.0.1xx band: the pin refuses a floating tag that moves to another band.
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
ARG TARGETARCH
WORKDIR /src
# The copy brings NuGet.config, which reads %WOD_PACKAGES_TOKEN%.
COPY wheelhouse.backend-services/ ./
COPY --from=spa /src/wheelhouse.frontend-services/apps/web/dist ./Wheelhouse.Api/wwwroot
# MSBuild reads APP_VERSION from the environment; Directory.Build.props turns it into the product version.
ARG APP_VERSION
# The publish restores, so it takes the secret (WoD.* comes from GitHub Packages).
RUN --mount=type=secret,id=wod_packages_token,env=WOD_PACKAGES_TOKEN \
    case "$TARGETARCH" in amd64) rid=linux-x64 ;; arm64) rid=linux-arm64 ;; *) exit 1 ;; esac \
    && dotnet publish Wheelhouse.Api/Wheelhouse.Api.csproj -c Release -o /app -r "$rid" --self-contained false -p:BuildSpa=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends curl python3 openssh-client \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
COPY wheelhouse.runner-services/runner.py wheelhouse.runner-services/transport.py wheelhouse.runner-services/fleet.py \
     wheelhouse.runner-services/artifacts.py wheelhouse.runner-services/catalog.py wheelhouse.runner-services/inventory.py \
     wheelhouse.runner-services/history.py wheelhouse.runner-services/registry.py wheelhouse.runner-services/release_sets.py \
     wheelhouse.runner-services/infra.py wheelhouse.runner-services/infra_jobs.py wheelhouse.runner-services/tailnet.py \
     wheelhouse.runner-services/enroll.py wheelhouse.runner-services/placement.py wheelhouse.runner-services/kit.py \
     wheelhouse.runner-services/upkeep.py wheelhouse.runner-services/self_check.py \
     wheelhouse.runner-services/files_migration.py \
     /app/runner/
# The app user cannot write /app/runner, so Python would compile every module the runner imports on each of its starts:
# ship the bytecode. checked-hash keeps it valid whatever timestamps the layers carry.
RUN python3 -m compileall -q --invalidation-mode checked-hash /app/runner
# The products-host kit an enrollment uploads, from the `kit` build context (deploy.yml): it ships with the release, so
# an enrollment never fetches it, and its digest is recorded on each job.
COPY --from=kit enroll-products.sh bootstrap-products.sh create-admin.sh repair-networks.sh authorize-runner.sh prepare.py \
     postgres-move.py products.compose.yml tailscale-serve-products.json tailnet-policy.hujson /app/kit/
RUN mkdir -p /data/keys /data/deployments && chown -R app:app /data
ENV ASPNETCORE_HTTP_PORTS=8080 DataProtection__KeyPath=/data/keys
USER app
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=60s --retries=4 \
    CMD curl --fail --silent http://localhost:8080/api/system/ready || exit 1
ENTRYPOINT ["dotnet", "Wheelhouse.Api.dll"]
