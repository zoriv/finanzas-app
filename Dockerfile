# syntax=docker/dockerfile:1

# ---------- 1. Estilos: compila Tailwind ----------
FROM node:22-alpine AS css
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY src/Finanzas.Api/Styles src/Finanzas.Api/Styles
COPY src/Finanzas.Api/wwwroot src/Finanzas.Api/wwwroot
RUN npm run build:css

# ---------- 2. Compilación .NET ----------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
# Restaurar primero solo con los .csproj aprovecha la caché de capas de Docker.
COPY src/Finanzas.Domain/Finanzas.Domain.csproj src/Finanzas.Domain/
COPY src/Finanzas.Infrastructure/Finanzas.Infrastructure.csproj src/Finanzas.Infrastructure/
COPY src/Finanzas.Api/Finanzas.Api.csproj src/Finanzas.Api/
RUN dotnet restore src/Finanzas.Api/Finanzas.Api.csproj
COPY src/ src/
COPY --from=css /src/src/Finanzas.Api/wwwroot/css src/Finanzas.Api/wwwroot/css
RUN dotnet publish src/Finanzas.Api/Finanzas.Api.csproj -c Release -o /app --no-restore -p:SkipTailwind=true

# ---------- 3. Imagen final (solo runtime, usuario sin privilegios) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/home/app/keys \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
RUN mkdir -p /home/app/keys && chown "$APP_UID" /home/app/keys
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Finanzas.Api.dll"]
