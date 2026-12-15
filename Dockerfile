# syntax=docker/dockerfile:1
# Image multi-architecture (linux/amd64 + linux/arm64 pour Oracle Cloud Ampere).
# Le SDK tourne sur l'architecture de la machine de build ($BUILDPLATFORM) et compile
# pour l'architecture cible ($TARGETARCH) : pas d'émulation QEMU pendant la compilation.
#
#   docker buildx build --platform linux/amd64,linux/arm64 -t fsmhub-api:latest .

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restauration en cache : uniquement les fichiers de projet d'abord.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/BuildingBlocks/FsmHub.SharedKernel/FsmHub.SharedKernel.csproj src/BuildingBlocks/FsmHub.SharedKernel/
COPY src/BuildingBlocks/FsmHub.Infrastructure/FsmHub.Infrastructure.csproj src/BuildingBlocks/FsmHub.Infrastructure/
COPY src/Modules/Groups/FsmHub.Modules.Groups.Contracts/FsmHub.Modules.Groups.Contracts.csproj src/Modules/Groups/FsmHub.Modules.Groups.Contracts/
COPY src/Modules/Groups/FsmHub.Modules.Groups/FsmHub.Modules.Groups.csproj src/Modules/Groups/FsmHub.Modules.Groups/
COPY src/Modules/Identity/FsmHub.Modules.Identity.Contracts/FsmHub.Modules.Identity.Contracts.csproj src/Modules/Identity/FsmHub.Modules.Identity.Contracts/
COPY src/Modules/Identity/FsmHub.Modules.Identity/FsmHub.Modules.Identity.csproj src/Modules/Identity/FsmHub.Modules.Identity/
COPY src/Modules/Timetable/FsmHub.Modules.Timetable.Contracts/FsmHub.Modules.Timetable.Contracts.csproj src/Modules/Timetable/FsmHub.Modules.Timetable.Contracts/
COPY src/Modules/Timetable/FsmHub.Modules.Timetable/FsmHub.Modules.Timetable.csproj src/Modules/Timetable/FsmHub.Modules.Timetable/
COPY src/Modules/Resources/FsmHub.Modules.Resources.Contracts/FsmHub.Modules.Resources.Contracts.csproj src/Modules/Resources/FsmHub.Modules.Resources.Contracts/
COPY src/Modules/Resources/FsmHub.Modules.Resources/FsmHub.Modules.Resources.csproj src/Modules/Resources/FsmHub.Modules.Resources/
COPY src/Modules/Announcements/FsmHub.Modules.Announcements/FsmHub.Modules.Announcements.csproj src/Modules/Announcements/FsmHub.Modules.Announcements/
COPY src/Modules/Communities/FsmHub.Modules.Communities.Contracts/FsmHub.Modules.Communities.Contracts.csproj src/Modules/Communities/FsmHub.Modules.Communities.Contracts/
COPY src/Modules/Communities/FsmHub.Modules.Communities/FsmHub.Modules.Communities.csproj src/Modules/Communities/FsmHub.Modules.Communities/
COPY src/Modules/Network/FsmHub.Modules.Network.Contracts/FsmHub.Modules.Network.Contracts.csproj src/Modules/Network/FsmHub.Modules.Network.Contracts/
COPY src/Modules/Network/FsmHub.Modules.Network/FsmHub.Modules.Network.csproj src/Modules/Network/FsmHub.Modules.Network/
COPY src/Modules/Search/FsmHub.Modules.Search/FsmHub.Modules.Search.csproj src/Modules/Search/FsmHub.Modules.Search/
COPY src/Modules/Notifications/FsmHub.Modules.Notifications.Contracts/FsmHub.Modules.Notifications.Contracts.csproj src/Modules/Notifications/FsmHub.Modules.Notifications.Contracts/
COPY src/Modules/Notifications/FsmHub.Modules.Notifications/FsmHub.Modules.Notifications.csproj src/Modules/Notifications/FsmHub.Modules.Notifications/
COPY src/Modules/Classroom/FsmHub.Modules.Classroom/FsmHub.Modules.Classroom.csproj src/Modules/Classroom/FsmHub.Modules.Classroom/
COPY src/Modules/Interactions/FsmHub.Modules.Interactions.Contracts/FsmHub.Modules.Interactions.Contracts.csproj src/Modules/Interactions/FsmHub.Modules.Interactions.Contracts/
COPY src/Modules/Interactions/FsmHub.Modules.Interactions/FsmHub.Modules.Interactions.csproj src/Modules/Interactions/FsmHub.Modules.Interactions/
COPY src/Modules/Traffic/FsmHub.Modules.Traffic/FsmHub.Modules.Traffic.csproj src/Modules/Traffic/FsmHub.Modules.Traffic/
COPY src/Host/FsmHub.Api/FsmHub.Api.csproj src/Host/FsmHub.Api/
RUN dotnet restore src/Host/FsmHub.Api/FsmHub.Api.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/Host/FsmHub.Api/FsmHub.Api.csproj -c Release -a $TARGETARCH --no-restore -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# ffmpeg / ffprobe : recompression des vidéos des clubs (paquets disponibles en amd64 et arm64).
RUN apt-get -o Acquire::Retries=5 update \
    && apt-get -o Acquire::Retries=5 install -y --no-install-recommends ffmpeg \
    && rm -rf /var/lib/apt/lists/* \
    && ffmpeg -hide_banner -version | head -n 1
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
COPY --from=build /app .
# Utilisateur non-root fourni par les images .NET.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FsmHub.Api.dll"]
