# syntax=docker/dockerfile:1

# 1) Build the React app. Vite writes it into the API's wwwroot folder.
FROM node:22-alpine AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# 2) Build and publish the API, with the web app inside it.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props nuget.config ./
COPY src/NorthPole.Core/NorthPole.Core.csproj src/NorthPole.Core/
COPY src/NorthPole.Api/NorthPole.Api.csproj src/NorthPole.Api/
RUN dotnet restore src/NorthPole.Api/NorthPole.Api.csproj
COPY src/ src/
COPY --from=web /src/src/NorthPole.Api/wwwroot src/NorthPole.Api/wwwroot
RUN dotnet publish src/NorthPole.Api -c Release -o /app --no-restore

# 3) Small runtime image, running as a non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TrustForwardedHeaders=true \
    Database__ConnectionString="Data Source=/tmp/northpole.db"
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "NorthPole.Api.dll"]
