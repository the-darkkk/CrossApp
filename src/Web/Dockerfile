# syntax=docker/dockerfile:1
# Multi-stage образ для Blazor-клієнта src/Web.
# Контекст збирання — корінь репозиторію (context: . у docker-compose.yml).

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Шар з restore лише по csproj: кешує завантажені NuGet-пакети.
COPY *.sln Directory.Build.props ./
COPY src/Contracts/*.csproj src/Contracts/
COPY src/Web/*.csproj src/Web/
RUN dotnet restore src/Web/Web.csproj -a $TARGETARCH

# Тут БЕЗ --no-restore: Web SDK додає неявний пакет зі скриптами Blazor
# (_framework/blazor.web.js), лише коли бачить .razor-компоненти, а на етапі
# restore вище їх ще немає. Повторний restore після COPY . . доповнює залежності
# (пакети вже в кеші попереднього шару, тож це швидко). Без цього сторінки
# рендеряться, але інтерактивність Blazor не працює.
COPY . .
RUN dotnet publish src/Web/Web.csproj -c Release -a $TARGETARCH -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source="https://github.com/the-darkkk/CrossApp" \
      org.opencontainers.image.description="CrossApp Library Blazor web client"
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "Web.dll"]
