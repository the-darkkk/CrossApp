# syntax=docker/dockerfile:1
# Multi-stage образ для src/Api. Збирається з кореня репозиторію: docker compose build api

# ---------- Етап 1: build (SDK) ----------
# --platform=$BUILDPLATFORM: SDK завжди запускається нативно на машині збирання,
# а під цільову архітектуру (amd64/arm64) код крос-компілюється через -a $TARGETARCH.
# Так buildx збирає arm64-образ без емуляції QEMU.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Спочатку лише файли проєктів -> окремий шар з dotnet restore.
# Зміна .cs-файлу не інвалідує цей шар, тож NuGet-пакети не тягнуться повторно.
COPY *.sln Directory.Build.props ./
COPY src/Contracts/*.csproj src/Contracts/
COPY src/Core/*.csproj src/Core/
COPY src/Infrastructure/*.csproj src/Infrastructure/
COPY src/Api/*.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj -a $TARGETARCH

# Решта вихідного коду (bin/obj/.git відсікає .dockerignore) і публікація.
COPY . .
RUN dotnet publish src/Api/Api.csproj -c Release -a $TARGETARCH --no-restore -o /app/publish /p:UseAppHost=false

# ---------- Етап 2: final (ASP.NET Core Runtime) ----------
# Лише runtime + результат publish: без SDK, компілятора, вихідного коду та obj.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source="https://github.com/the-darkkk/CrossApp" \
      org.opencontainers.image.description="CrossApp Library REST API (ASP.NET Core Minimal API + SQLite)"

# Каталог під SQLite-БД (точка монтування тому). WORKDIR створює його без RUN,
# тому фінальний етап не потребує емуляції при мультиплатформній збірці.
WORKDIR /app/data
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__AppDb="Data Source=/app/data/app.db"
EXPOSE 8080
VOLUME ["/app/data"]

ENTRYPOINT ["dotnet", "Api.dll"]
