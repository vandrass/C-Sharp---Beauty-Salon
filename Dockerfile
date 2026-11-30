# syntax=docker/dockerfile:1

# ---------- 1. Build the Angular app ----------
FROM node:22-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npx ng build --configuration production

# ---------- 2. Build and publish the API ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig BeautySalon.slnx ./
COPY src/BeautySalon.Domain/BeautySalon.Domain.csproj src/BeautySalon.Domain/
COPY src/BeautySalon.Infrastructure/BeautySalon.Infrastructure.csproj src/BeautySalon.Infrastructure/
COPY src/BeautySalon.Api/BeautySalon.Api.csproj src/BeautySalon.Api/
RUN dotnet restore src/BeautySalon.Api/BeautySalon.Api.csproj
COPY src/ src/
RUN dotnet publish src/BeautySalon.Api/BeautySalon.Api.csproj -c Release -o /app --no-restore

# ---------- 3. Runtime image ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    DOTNET_RUNNING_IN_CONTAINER=true
COPY --from=api /app ./
COPY --from=web /web/dist/frontend/browser ./wwwroot
# The aspnet image ships a non-root "app" user.
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "BeautySalon.Api.dll"]
