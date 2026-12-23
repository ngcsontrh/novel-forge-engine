# syntax=docker/dockerfile:1

ARG LAUNCHING_FROM_VS
ARG ORT_BACKEND=cpu
ARG CUDA_BASE_IMAGE=nvidia/cuda:13.3.1-cudnn-runtime-ubuntu26.04
ARG RUNTIME_STAGE=runtime-${ORT_BACKEND}
ARG FINAL_BASE_IMAGE=${LAUNCHING_FROM_VS:+aotdebug}

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG ORT_BACKEND=cpu
RUN apt-get update \
    && apt-get install -y --no-install-recommends clang zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*
ARG BUILD_CONFIGURATION=Release
WORKDIR /repo
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/NovelForgeEngine.API/NovelForgeEngine.API.csproj", "src/NovelForgeEngine.API/"]
COPY ["src/NovelForgeEngine.AI/NovelForgeEngine.AI.csproj", "src/NovelForgeEngine.AI/"]
RUN dotnet restore "./src/NovelForgeEngine.API/NovelForgeEngine.API.csproj" -p:OnnxRuntimeBackend=${ORT_BACKEND}
COPY . .
WORKDIR "/repo/src/NovelForgeEngine.API"
RUN dotnet publish "./NovelForgeEngine.API.csproj" \
    -c $BUILD_CONFIGURATION \
    -p:OnnxRuntimeBackend=${ORT_BACKEND} \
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

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS runtime-cpu
ENV NOVELFORGE_EXECUTION_PROVIDER=cpu

FROM ${CUDA_BASE_IMAGE} AS runtime-cuda
ENV APP_UID=1654 \
    NVIDIA_VISIBLE_DEVICES=all \
    NVIDIA_DRIVER_CAPABILITIES=compute,utility \
    LD_LIBRARY_PATH=/app:/usr/local/cuda/lib64:/usr/lib/x86_64-linux-gnu \
    NOVELFORGE_EXECUTION_PROVIDER=cuda \
    NOVELFORGE_FALLBACK_TO_CPU=true
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates libssl3t64 zlib1g libstdc++6 \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --gid $APP_UID app \
    && useradd --uid $APP_UID --gid $APP_UID --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /app \
    && chown $APP_UID:$APP_UID /app

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS runtime-webgpu
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends libvulkan1 mesa-vulkan-drivers \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
ENV NOVELFORGE_EXECUTION_PROVIDER=webgpu \
    NOVELFORGE_FALLBACK_TO_CPU=true

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS runtime-openvino
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends ocl-icd-libopencl1 libgomp1 \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
ENV LD_LIBRARY_PATH=/app \
    NOVELFORGE_EXECUTION_PROVIDER=openvino \
    NOVELFORGE_FALLBACK_TO_CPU=true

FROM ${CUDA_BASE_IMAGE} AS runtime-all
ENV APP_UID=1654 \
    NVIDIA_VISIBLE_DEVICES=all \
    NVIDIA_DRIVER_CAPABILITIES=compute,utility \
    LD_LIBRARY_PATH=/app:/usr/local/cuda/lib64:/usr/lib/x86_64-linux-gnu \
    NOVELFORGE_EXECUTION_PROVIDER=auto \
    NOVELFORGE_FALLBACK_TO_CPU=true
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates libssl3t64 zlib1g libstdc++6 libvulkan1 mesa-vulkan-drivers ocl-icd-libopencl1 libgomp1 \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --gid $APP_UID app \
    && useradd --uid $APP_UID --gid $APP_UID --create-home --shell /usr/sbin/nologin app \
    && mkdir -p /app \
    && chown $APP_UID:$APP_UID /app

FROM ${FINAL_BASE_IMAGE:-${RUNTIME_STAGE}} AS final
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
