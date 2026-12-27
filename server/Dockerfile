# Build from the project's main folder: docker build -f server/Dockerfile -t seep-server .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/Seep.Server/ server/Seep.Server/
COPY Assets/Seep/Core/ Assets/Seep/Core/
COPY Assets/Seep/Persistence/ Assets/Seep/Persistence/
COPY src/ src/
COPY docs/privacy-policy.md docs/terms.md docs/
COPY docs/release/whatsnew/ docs/release/whatsnew/
RUN dotnet publish server/Seep.Server -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
VOLUME /data
ENV SEEP_Server__DatabasePath=/data/seep.db SEEP_Server__BackupFolder=/data/backups ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Seep.Server.dll"]
