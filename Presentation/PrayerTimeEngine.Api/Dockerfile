# Container of the ASP.NET Core API. Build from the repository root:
#   docker build -f Presentation/PrayerTimeEngine.Api/Dockerfile -t prayertimeengine-api .
# See README.md in this folder for running it behind Caddy.

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# only what the API needs: build settings, the three inner rings and the API itself
COPY global.json Directory.Build.props Directory.Build.targets .editorconfig ./
COPY Domain/ Domain/
COPY Application/ Application/
COPY Infrastructure/ Infrastructure/
COPY Presentation/PrayerTimeEngine.Api/ Presentation/PrayerTimeEngine.Api/

# global.json pins a workload set; the SDK refuses to evaluate projects until its manifests are there
RUN dotnet workload update
# code style is checked by the normal builds; on Linux IDE0055 also fails files that pass on Windows
RUN dotnet publish Presentation/PrayerTimeEngine.Api/PrayerTimeEngine.Api.csproj -c Release -o /app -p:EnforceCodeStyleInBuild=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

# the database (caches of the providers) lives in a volume the non-root user can write to
RUN mkdir /data && chown app:app /data
ENV Api__DatabasePath=/data/prayertimeengine-api.db \
    ASPNETCORE_HTTP_PORTS=8080
VOLUME /data
EXPOSE 8080

USER app
ENTRYPOINT ["dotnet", "PrayerTimeEngine.Api.dll"]
