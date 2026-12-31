# The Askesis host. Build it from the root of the repository:
#   docker build -f infra/docker/Dockerfile -t askesis .

# The output runs on any architecture, so the build always runs on the native one.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
WORKDIR /askesis
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/backend/Askesis.Host --configuration Release --output /app \
      -p:UseAppHost=false -p:PublishDocumentationFiles=false -p:PublishReferencesDocumentationFiles=false

# Chiseled: no shell, no package manager and no root user. "extra" adds the time zones the local day needs.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra@sha256:d423e62cc92855b5bfcd0ddde7d03d11731d5e689ec82f7e93a1756302a400a8
LABEL org.opencontainers.image.source="https://github.com/rafast/askesis" \
      org.opencontainers.image.description="Askesis, an AI agent for behavior change"
# The image has no Kerberos library, and Npgsql would complain about it on every start.
ENV PGGSSENCMODE=disable
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Askesis.Host.dll"]
