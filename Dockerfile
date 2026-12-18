# syntax=docker/dockerfile:1
# Production image: multi-stage, runs as a non-root user.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Copy only the csproj first, so the restore layer is cached until the packages change.
COPY src/EventBoard.EngagementService/EventBoard.EngagementService.csproj src/EventBoard.EngagementService/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages dotnet restore src/EventBoard.EngagementService/EventBoard.EngagementService.csproj
COPY src/ src/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/EventBoard.EngagementService/EventBoard.EngagementService.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# The normal (not chiseled) aspnet image is used on purpose: it has tzdata and ICU,
# which the app needs for TZ=Asia/Bangkok and the en-US culture.
# There is no HEALTHCHECK on purpose: the image has no curl, and Kubernetes probes do this job.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG APP_VERSION=dev
ENV APP_VERSION=$APP_VERSION \
    ASPNETCORE_HTTP_PORTS=8080 \
    TZ=Asia/Bangkok \
    DOTNET_gcServer=0
WORKDIR /app
COPY --from=build /app/publish .
# APP_UID is set by the base image (non-root user, 1654).
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "EventBoard.EngagementService.dll"]
