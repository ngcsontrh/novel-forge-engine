# NovelForge Engine

<p align="center">
  <strong>English</strong> | <a href="README.vi.md">Tiếng Việt</a> | <a href="README.zh.md">简体中文</a>
</p>

An extension engine (sidecar / microservice) providing local AI capabilities for **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.

Currently, this engine delivers **offline Chinese → Vietnamese novel translation** powered by **ONNX Runtime (.NET NativeAOT)**, optimized for CPU throughput, GPU/hardware acceleration, low memory footprint, and cross-platform Docker deployment (Windows / Linux / macOS).

## Key Features

- **Local AI Translation (Cross-Platform CPU & GPU)**: Runs offline with Beam Search (`num_beams = 4`) or Greedy decoding (`num_beams = 1`) on CPU or hardware accelerators via official cross-platform ONNX Runtime packages (`cuda`, `tensorrt`, `webgpu` [Vulkan / D3D12 / Metal, alias `amd`], `openvino`, and `auto` with safe CPU fallback).
- **Smart Preprocessing & Chunking**:
  - Automatic Traditional → Simplified Chinese conversion (`OpenCC t2s`).
  - Token/character/line-budget chunking that preserves chapter headings and paragraph structure.
  - Custom term / proper-noun replacement via `glossary`.
- **Novel Dialogue Post-Processing**:
  - Normalizes nested dialogue quotes (`“... ‘...’ ...”`), converting straight, fullwidth, and CJK corner quotes (`"`, `＂`, `「`, `『`).
  - Balances missing opening/closing quotes, removes stray spaces after opening quotes, and capitalizes dialogue starts.
- **Multi-Chapter Batch Translation**: Pools chunks across multiple chapters into full inference batches for maximum throughput.
- **NativeAOT & Docker-Ready**: Compiles to a lightweight native binary with fast startup and no .NET Runtime needed in production containers.

## Model & Credits

Powered by **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)** (exported to ONNX FP32).

> Special thanks to **[ngocdang83](https://huggingface.co/ngocdang83)** for training and openly sharing `HachimiMT-60-QT` with the novel translation community!

## ONNX Model Setup & Folder Convention

> **Note:** This repository **does not bundle ONNX model weights**. You do **not** need to download every model — only download the variant(s) you want into `models/`:

```powershell
# Interactive launcher (Windows — double-click or run in PowerShell)
.\scripts\download-model.bat

# Or download directly via PowerShell (no Python required)
.\scripts\download-model.ps1 -Model hachimi60 -Dtype fp32
```

### Expected Folder Structure

```text
models/
├── HachimiMT-60-QT-ONNX/
│   ├── int8/   (encoder_model.onnx, decoder_model.onnx, decoder_with_past_model.onnx, config.json, vocab.json, source.spm, target.spm)
│   └── fp32/
└── HachimiMT-40-QT-ONNX/
    ├── int8/
    └── fp32/
```

### External Configuration (Environment Variables)

| Variable | Default | Description |
| :--- | :--- | :--- |
| `NOVELFORGE_MODELS_ROOT` | `./models` (`/app/models` in Docker) | Root folder containing the `<Model>-ONNX/<dtype>/` subdirectories. |
| `NOVELFORGE_MODEL` | `hachimi60` | Default model preset (`hachimi60` or `hachimi40`). |
| `NOVELFORGE_DTYPE` | `fp32` | Default ONNX precision (`fp32` or `int8`). |
| `NOVELFORGE_MODEL_DIR` | *(unset)* | Optional explicit directory override for the default model. |
| `NOVELFORGE_EXECUTION_PROVIDER` | `auto` | Execution provider (`auto`/`gpu`, `cpu`, `cuda`/`nvidia`, `tensorrt`/`trt`, `webgpu`/`wgpu`/`vulkan`/`amd`, `openvino`/`ov`/`intel`). Alias: `NOVELFORGE_DEVICE`. |
| `NOVELFORGE_GPU_DEVICE_ID` | `0` | Zero-based GPU/accelerator device index. |
| `NOVELFORGE_GPU_DEVICE_TYPE` | *(unset)* | Optional target device type (e.g. OpenVINO `GPU`, `GPU.0`, `NPU`, `CPU`, `AUTO`). |
| `NOVELFORGE_GPU_MEMORY_LIMIT_MB` | *(unset)* | Optional GPU arena memory cap in MB (`cuda`). |
| `NOVELFORGE_FALLBACK_TO_CPU` | `true` | Automatically fall back to `CPUExecutionProvider` if the requested accelerator fails to initialize. |
| `NOVELFORGE_EP_OPTIONS` | *(unset)* | Optional raw `key=value;key2=value2` options forwarded to the execution provider. |

### GPU & Hardware Acceleration Support Matrix

> **Tip:** On GPU execution providers, `NOVELFORGE_DTYPE=fp32` is recommended over `int8` for maximum compatibility and throughput.

| Hardware / OS | `OnnxRuntimeBackend` | `NOVELFORGE_EXECUTION_PROVIDER` | Docker Image Tag | Official NuGet Package |
| :--- | :--- | :--- | :--- | :--- |
| CPU (All OS) | `cpu` *(default)* | `cpu` | `:latest` | `Microsoft.ML.OnnxRuntime` (`1.32.0`) |
| NVIDIA (Linux / Windows) | `cuda` | `cuda` or `tensorrt` | `:cuda` | `Microsoft.ML.OnnxRuntime.Gpu.*` (`1.32.0`) |
| AMD / Intel / NVIDIA / Apple (Vulkan / D3D12 / Metal) | `webgpu` | `webgpu` *(alias: `amd`)* | `:webgpu` | `Microsoft.ML.OnnxRuntime.EP.WebGpu` (`0.6.0`) |
| Intel CPU / GPU / NPU (Linux / Windows) | `openvino` | `openvino` | `:openvino` | `Intel.ML.OnnxRuntime.EP.OpenVINO` (`1.9.0`) |
| Combined CUDA + WebGPU + OpenVINO (Linux / Windows) | `all` *(alias: `gpu`)* | `auto` | *(build arg `ORT_BACKEND=all`)* | Bundles all 3 above; auto-selects best available. |

- `GET /api/health` and `GET /api/models` inspect the `models/` folder **live on every request** and only list models currently present on disk (0 models → `[]`, 1 model → `[1 model]`). `GET /api/health` also reports `configuredExecutionProvider`, `gpuDeviceId`, and `availableExecutionProviders`, and loaded models report their active `executionProvider`.
- Every `/api/translate*` request passes through **`ModelAvailabilityMiddleware`**, which accepts `model` and `dtype` (via JSON body or query string, falling back to `NOVELFORGE_MODEL` / `NOVELFORGE_DTYPE`) and returns `503 Service Unavailable` with a JSON error if the requested model files are missing on disk.

## Solution Structure

- **`src/NovelForgeEngine.AI`**: Core AI class library (ONNX inference, execution provider configuration & fallback, MarianMT SentencePiece tokenizer, text chunker, quote post-processor, DI extensions).
- **`src/NovelForgeEngine.API`**: NativeAOT Minimal API exposing HTTP endpoints for `novel-forge`.
- **`tests/NovelForgeEngine.AI.Tests`**: xUnit v3 unit & integration test suite.

## API Endpoints

OpenAPI v1 specification is available at [docs/openapi.json](docs/openapi.json) (and live at `/openapi/v1.json` in `Development`).

| Method | Endpoint | Description |
| :--- | :--- | :--- |
| `GET` | `/api/health` | Service health check, configured/available execution providers, currently loaded models, and live disk availability (`models[].available`). |
| `GET` | `/api/models` | List configured models with `available`, `loaded`, and active `executionProvider` status. |
| `POST` | `/api/translate` | Translate a single text payload (`text`, optional `model`, `dtype`, `glossary`). |
| `POST` | `/api/translate/batch` | Batch-translate multiple chapters at once (up to 200 chapters per request; optional `model`, `dtype`, `glossary`). |

### Batch Translation Example

```http
POST http://localhost:5166/api/translate/batch
Content-Type: application/json

{
  "model": "hachimi60",
  "chapters": [
    {
      "id": "ch-1",
      "title": "第一章 初入仙途",
      "text": "夜色深沉，山林间寒风呼啸。\n林尘轻声道：“从今日起，便是我逆天改命之时！”"
    },
    {
      "id": "ch-2",
      "title": "第二章 剑鸣九霄",
      "text": "“狂妄小儿，受死！”厉无涯挥刀斩下，血光漫天。"
    }
  ]
}
```

## Running the Project

### Local (.NET 11 SDK)

```powershell
# Default CPU backend
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj

# Run with a GPU backend (cpu | cuda | webgpu | openvino | all)
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=cuda
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=webgpu
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=openvino
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=all
```

The API listens on `http://localhost:5166` by default (sample requests are available in `src/NovelForgeEngine.API/NovelForgeEngine.API.http`).

### Docker (Mount External Models Folder)

Pull the prebuilt image from GitHub Container Registry (`ghcr.io/ngcsontrh/novel-forge-engine-api:latest`) and mount your local `models/` directory into `/app/models`:

```bash
# CPU (default)
docker pull ghcr.io/ngcsontrh/novel-forge-engine-api:latest

docker run -p 8080:8080 \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest

# NVIDIA GPU (CUDA)
docker run -p 8080:8080 --gpus all \
  -e NOVELFORGE_EXECUTION_PROVIDER=cuda \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:cuda

# AMD / Intel / NVIDIA GPU via WebGPU (Vulkan)
docker run -p 8080:8080 --device=/dev/dri --group-add video --group-add render \
  -e NOVELFORGE_EXECUTION_PROVIDER=webgpu \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:webgpu

# Intel CPU / GPU / NPU via OpenVINO
docker run -p 8080:8080 --device=/dev/dri \
  -e NOVELFORGE_EXECUTION_PROVIDER=openvino \
  -e NOVELFORGE_GPU_DEVICE_TYPE=AUTO \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:openvino
```

Or drop this snippet into your own `docker-compose.yml`:

```yaml
services:
  novelforge-engine:
    image: ghcr.io/ngcsontrh/novel-forge-engine-api:latest
    ports:
      - "8080:8080"
    environment:
      NOVELFORGE_MODELS_ROOT: /app/models
      NOVELFORGE_MODEL: hachimi60
      NOVELFORGE_DTYPE: fp32
      NOVELFORGE_EXECUTION_PROVIDER: auto
    volumes:
      - ./models:/app/models:ro
    restart: unless-stopped
```

To build the image locally from source instead:

```bash
docker build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=cuda -t novelforge-engine:cuda .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=webgpu -t novelforge-engine:webgpu .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=openvino -t novelforge-engine:openvino .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=all -t novelforge-engine:all .
```

### Running with Windows 11 Built-in WSL Containers (`wslc` — No Docker Desktop Required)

Windows 11 includes native Linux container support built directly into WSL (**WSL 2.9.3+**) via **`wslc.exe`** (alias **`container.exe`**). Update WSL if needed (`wsl --update`), then pull and run directly from PowerShell:

```powershell
# Pull the image from GHCR
wslc image pull ghcr.io/ngcsontrh/novel-forge-engine-api:latest

# Run in the background and mount your local models/ folder read-only
wslc run -d --name novelforge-engine -p 8080:8080 `
  -e NOVELFORGE_MODEL=hachimi60 `
  -e NOVELFORGE_DTYPE=fp32 `
  -v "${PWD}\models:/app/models:ro" `
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

Manage the container from PowerShell:

```powershell
wslc container list                          # Check running containers
wslc container logs novelforge-engine        # View container logs
wslc container stop novelforge-engine        # Stop container
wslc container remove novelforge-engine      # Remove container
```

Verify currently available models anytime via `GET http://localhost:8080/api/health`.

## License

Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh). Licensed under the [GNU GPL v3 or later](LICENSE).

Pretrained ONNX model weights (`HachimiMT`) are downloaded separately and remain under their original **CC BY 4.0** license (`ngocdang83/HachimiMT-60-QT`).
