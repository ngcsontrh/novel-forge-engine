# syntax=docker/dockerfile:1

ARG LAUNCHING_FROM_VS
ARG FINAL_BASE_IMAGE=${LAUNCHING_FROM_VS:+aotdebug}

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
RUN apt-get update \
    && apt-get install -y --no-install-recommends clang zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*
ARG BUILD_CONFIGURATION=Release
WORKDIR /repo
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/NovelForgeEngine.API/NovelForgeEngine.API.csproj", "src/NovelForgeEngine.API/"]
COPY ["src/NovelForgeEngine.AI/NovelForgeEngine.AI.csproj", "src/NovelForgeEngine.AI/"]
RUN dotnet restore "./src/NovelForgeEngine.API/NovelForgeEngine.API.csproj"
COPY . .
WORKDIR "/repo/src/NovelForgeEngine.API"
RUN dotnet publish "./NovelForgeEngine.API.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    /p:UseAppHost=true \
    /p:DebugType=None \
    /p:DebugSymbols=false \
    /p:StripSymbols=true \
    && rm -f /app/publish/*.pdb /app/publish/*.dbg /app/publish/*.lib /app/publish/*.a /app/publish/appsettings.Development.json

FROM base AS aotdebug
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends gdb \
    && rm -rf /var/lib/apt/lists/*
USER app

FROM ${FINAL_BASE_IMAGE:-mcr.microsoft.com/dotnet/runtime-deps:11.0} AS final
USER $APP_UID
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080 \
    NOVELFORGE_MODELS_ROOT=/app/models \
    NOVELFORGE_DICTIONARY_ROOT=/app/dictionary \
    NOVELFORGE_MODEL=hachimi60 \
    NOVELFORGE_DTYPE=fp32
VOLUME ["/app/models", "/app/dictionary"]
COPY --from=build /app/publish .
ENTRYPOINT ["./NovelForgeEngine.API"]
