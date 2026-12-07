# syntax=docker/dockerfile:1

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

COPY *.sln Directory.Build.props ./
COPY src/Contracts/*.csproj src/Contracts/
COPY src/Core/*.csproj src/Core/
COPY src/Infrastructure/*.csproj src/Infrastructure/
COPY src/Api/*.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj -a $TARGETARCH

COPY . .
RUN dotnet publish src/Api/Api.csproj -c Release -a $TARGETARCH --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source="https://github.com/the-darkkk/CrossApp" \
      org.opencontainers.image.description="CrossApp Library REST API (ASP.NET Core Minimal API + SQLite)"

WORKDIR /app/data
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__AppDb="Data Source=/app/data/app.db"
EXPOSE 8080
VOLUME ["/app/data"]

ENTRYPOINT ["dotnet", "Api.dll"]
