# Multi-stage backend: SDK build → ASP.NET Core runtime (port 8106)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY apps/backend/DigitalBookLibrary.Api.csproj apps/backend/
RUN dotnet restore apps/backend/DigitalBookLibrary.Api.csproj
COPY apps/backend/ apps/backend/
RUN dotnet publish apps/backend/DigitalBookLibrary.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8106
# SQLite file lives on a mounted volume
ENV ConnectionStrings__Library="Data Source=/data/library.db;Cache=Shared"
EXPOSE 8106
HEALTHCHECK --interval=10s --timeout=5s --start-period=25s --retries=5 \
  CMD curl -sf http://localhost:8106/api/health || exit 1
ENTRYPOINT ["dotnet", "DigitalBookLibrary.Api.dll"]
