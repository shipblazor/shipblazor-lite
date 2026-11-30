# syntax=docker/dockerfile:1
# Multi-stage build: SDK image compiles, small ASP.NET runtime image runs (as a non-root user).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/SaaSStarter.Web/SaaSStarter.Web.csproj src/SaaSStarter.Web/
RUN dotnet restore src/SaaSStarter.Web/SaaSStarter.Web.csproj
COPY . .
RUN dotnet publish src/SaaSStarter.Web/SaaSStarter.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Writable folder for the SQLite option (unused with PostgreSQL / SQL Server).
RUN mkdir -p /app/Data && chown -R $APP_UID /app/Data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SaaSStarter.Web.dll"]
