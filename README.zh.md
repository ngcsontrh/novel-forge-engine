# NovelForge Engine

<p align="center">
  <a href="README.md">English</a> | <a href="README.vi.md">Tiếng Việt</a> | <strong>简体中文</strong>
</p>

**[novel-forge](https://github.com/ngcsontrh/novel-forge)** 的离线 AI 翻译配套引擎。  
在你的本地电脑上直接将**中文网文翻译为越南语**——无需 API 密钥、无需月费，下载模型后完全离线运行。

---

## 主要功能

- **完全离线、保护隐私**：小说内容仅在本地处理。
- **支持繁体与简体中文**：无需提前手动转换。
- **优化小说对话格式**：自动规范引号，保留章节标题与段落结构。
- **支持自定义词表（`glossary`）**：保持人名、宗门、境界等专有名词一致。
- **高效批量翻译**：支持一次提交多个章节。
- **适配大多数电脑**：开箱即支持 CPU，也可选 GPU 加速（NVIDIA、AMD、Intel、Apple）。

---

## 快速开始（3 步）

### 第 1 步：下载翻译模型

本仓库**不包含模型文件**以保持体积精简。你只需下载**一个**模型到 `models/` 文件夹即可。

**Windows（最简单）：**
- 双击运行 [`scripts/download-model.bat`](scripts/download-model.bat)，按屏幕提示选择下载。

**或使用 PowerShell：**
```powershell
.\scripts\download-model.ps1 -Model hachimi60 -Dtype fp32
```

**应该选哪个？**

| 选项 | 适用场景 |
| :--- | :--- |
| **`hachimi60`** *（推荐）* | 翻译质量最佳。 |
| **`hachimi40`** | 体积更小，在老旧电脑上略快。 |
| **`fp32`** *（推荐）* | 质量与 GPU 兼容性最佳。 |
| **`int8`** | 下载更小、内存占用更低（适合纯 CPU 电脑）。 |

下载完成后的目录结构如下：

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

### 第 2 步：启动引擎

根据你的硬件选择对应的镜像标签：

| 你的硬件 | 镜像标签 | 说明 |
| :--- | :--- | :--- |
| 任意电脑（纯 CPU） | `:latest` | 最简单，通用所有设备。 |
| NVIDIA 显卡 | `:cuda` | NVIDIA 显卡上速度最快。 |
| AMD / Intel / Apple GPU | `:webgpu` | 通过 Vulkan / D3D12 / Metal 加速。 |
| Intel CPU / GPU / NPU | `:openvino` | 针对 Intel 硬件优化。 |

#### 方式 A：使用 Docker（推荐）

在包含 `models/` 文件夹的目录下执行：

```bash
# 任意电脑（CPU）
docker run -d --name novelforge-engine -p 8080:8080 \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

<details>
<summary><strong>GPU 启动命令（NVIDIA / AMD / Intel）</strong></summary>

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
<summary><strong>使用 docker-compose.yml</strong></summary>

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

#### 方式 B：Windows 11 免 Docker Desktop（`wslc`）

Windows 11（WSL 2.9.3+）内置了 Linux 容器支持。如有需要请先运行 `wsl --update`，然后在 PowerShell 中运行：

```powershell
wslc run -d --name novelforge-engine -p 8080:8080 `
  -e NOVELFORGE_MODEL=hachimi60 `
  -e NOVELFORGE_DTYPE=fp32 `
  -v "${PWD}\models:/app/models:ro" `
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

常用管理命令：
```powershell
wslc container list                       # 查看运行中的容器
wslc container logs novelforge-engine     # 查看日志
wslc container stop novelforge-engine     # 停止
wslc container remove novelforge-engine   # 删除
```

---

### 第 3 步：确认服务正常

在浏览器打开 **http://localhost:8080/api/health**。  
如果已下载的模型显示 `"available": true`，就可以连接到 **`novel-forge`** 开始翻译了！

---

## 常用配置

日常使用只需关注以下几个环境变量：

| 配置项 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `NOVELFORGE_MODEL` | `hachimi60` | 默认模型（`hachimi60` 或 `hachimi40`）。 |
| `NOVELFORGE_DTYPE` | `fp32` | 模型精度（`fp32` 或 `int8`）。 |
| `NOVELFORGE_EXECUTION_PROVIDER` | `auto` | 硬件模式：`auto`、`cpu`、`cuda`、`webgpu` 或 `openvino`。 |
| `NOVELFORGE_FALLBACK_TO_CPU` | `true` | GPU 初始化失败时自动回退到 CPU。 |
| `NOVELFORGE_GPU_DEVICE_ID` | `0` | 多显卡环境下指定使用的 GPU 编号。 |

---

## 常见问题排查

- **报错 `503 Service Unavailable` / 找不到模型**：请确认挂载到 `/app/models` 的是*包含* `HachimiMT-60-QT-ONNX/...` 的目录，且 `NOVELFORGE_MODEL`、`NOVELFORGE_DTYPE` 与已下载的模型一致。
- **没有使用 GPU**：确认已拉取对应的 GPU 标签（`:cuda`、`:webgpu` 或 `:openvino`），并传入了 GPU 参数（`--gpus all` 或 `--device=/dev/dri`）。推荐使用 `fp32` 模型以获得最佳兼容性。
- **想更换端口？** 把 `-p 8080:8080` 改为例如 `-p 9000:8080`，然后访问 `http://localhost:9000`。
- **内存不足？** 改用 `int8` 精度模型（或 `hachimi40`）。

---

## 开发者参考

- API 规范：[docs/openapi.json](docs/openapi.json)
- 架构与贡献说明：[AGENTS.md](AGENTS.md)

## 致谢与许可证

翻译模型来自 **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)**。衷心感谢作者 **[ngocdang83](https://huggingface.co/ngocdang83)** 训练并开源分享给社区！

- **引擎**：Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh) — 基于 [GNU GPL v3 或更高版本](LICENSE) 许可发布。
- **模型权重（`HachimiMT`）**：需单独下载，仍遵循 **CC BY 4.0** 许可证。
