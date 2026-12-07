# syntax=docker/dockerfile:1
# Multi-stage образ для Blazor-клієнта src/Web.
# Контекст збирання — корінь репозиторію (context: . у docker-compose.yml).

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

COPY *.sln Directory.Build.props ./
COPY src/Contracts/*.csproj src/Contracts/
COPY src/Web/*.csproj src/Web/
RUN dotnet restore src/Web/Web.csproj -a $TARGETARCH

COPY . .
RUN dotnet publish src/Web/Web.csproj -c Release -a $TARGETARCH --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source="https://github.com/the-darkkk/CrossApp" \
      org.opencontainers.image.description="CrossApp Library Blazor web client"
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "Web.dll"]
