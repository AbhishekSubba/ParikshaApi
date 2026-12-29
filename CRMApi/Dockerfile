# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so Docker can reuse this layer when only code changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Pariksha.Domain/Pariksha.Domain.csproj src/Pariksha.Domain/
COPY src/Pariksha.Application/Pariksha.Application.csproj src/Pariksha.Application/
COPY src/Pariksha.Infrastructure/Pariksha.Infrastructure.csproj src/Pariksha.Infrastructure/
COPY src/Pariksha.Api/Pariksha.Api.csproj src/Pariksha.Api/
RUN dotnet restore src/Pariksha.Api/Pariksha.Api.csproj

COPY src/ src/
RUN dotnet publish src/Pariksha.Api/Pariksha.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# QuestPDF (the PDF receipts) draws with SkiaSharp, which needs fontconfig on Linux. Installed as root, before the switch below.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*

# The image defines APP_UID for a non-root user.
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Pariksha.Api.dll"]
