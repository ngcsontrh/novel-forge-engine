# NovelForge Engine

<p align="center">
  <strong>English</strong> | <a href="README.vi.md">Tiếng Việt</a> | <a href="README.zh.md">简体中文</a>
</p>

An offline AI translation companion for **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.  
It translates **Chinese web novels into Vietnamese** right on your own computer — no API keys, no monthly fees, and no internet needed after downloading a model.

---

## What It Does

- **100% offline & private**: Your chapters stay on your machine.
- **Handles both Traditional & Simplified Chinese**: No need to convert text first.
- **Cleaner novel dialogue**: Automatically fixes quotation marks and preserves chapter headings and paragraph breaks.
- **Custom glossary support**: Keep character names, sects, and cultivation terms consistent.
- **Fast batch translation**: Translate many chapters at once.
- **Runs on almost any PC**: Works on CPU out of the box, with optional GPU acceleration (NVIDIA, AMD, Intel, Apple).

---

## Quick Start (3 Steps)

### Step 1: Download a Translation Model

This repository does **not** include the model files to keep the download small. You only need to download **one** model into a `models/` folder.

**On Windows (easiest):**
- Double-click [`scripts/download-model.bat`](scripts/download-model.bat) and follow the on-screen menu.

**Or with PowerShell:**
```powershell
.\scripts\download-model.ps1 -Model hachimi60 -Dtype fp32
```

**Which model should I pick?**

| Choice | Best For |
| :--- | :--- |
| **`hachimi60`** *(recommended)* | Best translation quality. |
| **`hachimi40`** | Lighter and slightly faster on older PCs. |
| **`fp32`** *(recommended)* | Best quality and GPU compatibility. |
| **`int8`** | Smaller download and lower RAM usage (good for CPU-only PCs). |

Your folder should look like this:

```text
models/
└── HachimiMT-60-QT-ONNX/
    └── fp32/
        ├── encoder_model.onnx
        ├── decoder_model.onnx
        ├── decoder_with_past_model.onnx
        ├── config.json
        ├── vocab.json
        ├── source.spm
        └── target.spm
```

---

### Step 2: Run the Engine

Pick the image that matches your hardware:

| Your Computer | Image Tag | Notes |
| :--- | :--- | :--- |
| Any PC (CPU only) | `:latest` | Easiest option, works everywhere. |
| NVIDIA GPU | `:cuda` | Fastest on NVIDIA graphics cards. |
| AMD / Intel / Apple GPU | `:webgpu` | Hardware acceleration via Vulkan / D3D12 / Metal. |
| Intel CPU / GPU / NPU | `:openvino` | Optimized for Intel hardware. |

#### Option A: Docker (Recommended)

Run the command for your hardware from the folder containing `models/`:

```bash
# Any PC (CPU)
docker run -d --name novelforge-engine -p 8080:8080 \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

<details>
<summary><strong>GPU commands (NVIDIA / AMD / Intel)</strong></summary>

```bash
# NVIDIA GPU (CUDA)
docker run -d --name novelforge-engine -p 8080:8080 --gpus all \
  -e NOVELFORGE_EXECUTION_PROVIDER=cuda \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:cuda

# AMD / Intel / NVIDIA GPU (WebGPU / Vulkan)
docker run -d --name novelforge-engine -p 8080:8080 \
  --device=/dev/dri --group-add video --group-add render \
  -e NOVELFORGE_EXECUTION_PROVIDER=webgpu \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:webgpu

# Intel CPU / GPU / NPU (OpenVINO)
docker run -d --name novelforge-engine -p 8080:8080 --device=/dev/dri \
  -e NOVELFORGE_EXECUTION_PROVIDER=openvino \
  -e NOVELFORGE_GPU_DEVICE_TYPE=AUTO \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:openvino
```

</details>

<details>
<summary><strong>Using docker-compose.yml</strong></summary>

```yaml
services:
  novelforge-engine:
    image: ghcr.io/ngcsontrh/novel-forge-engine-api:latest
    ports:
      - "8080:8080"
    environment:
      NOVELFORGE_MODEL: hachimi60
      NOVELFORGE_DTYPE: fp32
    volumes:
      - ./models:/app/models:ro
    restart: unless-stopped
```

</details>

#### Option B: Windows 11 Without Docker Desktop (`wslc`)

Windows 11 (WSL 2.9.3+) has built-in Linux container support. Run `wsl --update` first if needed, then run in PowerShell:

```powershell
wslc run -d --name novelforge-engine -p 8080:8080 `
  -e NOVELFORGE_MODEL=hachimi60 `
  -e NOVELFORGE_DTYPE=fp32 `
  -v "${PWD}\models:/app/models:ro" `
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

Useful commands:
```powershell
wslc container list                       # See running containers
wslc container logs novelforge-engine     # View logs
wslc container stop novelforge-engine     # Stop
wslc container remove novelforge-engine   # Remove
```

---

### Step 3: Verify It's Running

Open **http://localhost:8080/api/health** in your browser.  
If your downloaded model shows `"available": true`, you're ready to connect it to **`novel-forge`**!

---

## Common Settings

You only need these environment variables for normal use:

| Setting | Default | What It Controls |
| :--- | :--- | :--- |
| `NOVELFORGE_MODEL` | `hachimi60` | Default model (`hachimi60` or `hachimi40`). |
| `NOVELFORGE_DTYPE` | `fp32` | Model precision (`fp32` or `int8`). |
| `NOVELFORGE_EXECUTION_PROVIDER` | `auto` | Hardware mode: `auto`, `cpu`, `cuda`, `webgpu`, or `openvino`. |
| `NOVELFORGE_FALLBACK_TO_CPU` | `true` | Automatically switch to CPU if GPU setup fails. |
| `NOVELFORGE_GPU_DEVICE_ID` | `0` | Which GPU to use if you have more than one. |

---

## Quick Troubleshooting

- **Error `503 Service Unavailable` / model not found**: Make sure you mounted the folder that *contains* `HachimiMT-60-QT-ONNX/...` to `/app/models`, and that `NOVELFORGE_MODEL` and `NOVELFORGE_DTYPE` match the files you downloaded.
- **GPU isn't being used**: Check that you pulled the matching GPU image tag (`:cuda`, `:webgpu`, or `:openvino`) and passed the GPU flag (`--gpus all` or `--device=/dev/dri`). Use `fp32` models for best GPU compatibility.
- **Want to use a different port?** Change `-p 8080:8080` to e.g. `-p 9000:8080`, then use `http://localhost:9000`.
- **Running low on RAM?** Switch to the `int8` version of the model (or `hachimi40`).

---

## For Developers

- API specification: [docs/openapi.json](docs/openapi.json)
- Architecture & contributor notes: [AGENTS.md](AGENTS.md)

## Credits & License

Translation models are provided by **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)**. Special thanks to **[ngocdang83](https://huggingface.co/ngocdang83)** for training and sharing them with the community!

- **Engine**: Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh) — licensed under [GNU GPL v3 or later](LICENSE).
- **Model weights (`HachimiMT`)**: Downloaded separately and remain under **CC BY 4.0**.
