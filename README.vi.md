# NovelForge Engine

<p align="center">
  <a href="README.md">English</a> | <strong>Tiếng Việt</strong> | <a href="README.zh.md">简体中文</a>
</p>

Engine mở rộng (sidecar / microservice) bổ sung các tính năng AI local cho dự án **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.

Hiện tại engine cung cấp dịch vụ **dịch thuật truyện Trung → Việt hoàn toàn offline (local AI)** bằng **ONNX Runtime (.NET NativeAOT)**, tối ưu cho tốc độ cao trên cả CPU lẫn GPU/accelerator, nhẹ RAM và dễ dàng đóng gói Docker cross-platform (Windows / Linux / macOS).

## Tính năng chính

- **Dịch thuật AI local (CPU & GPU đa nền tảng)**: Chạy offline với Beam Search (`num_beams = 4`) hoặc Greedy (`num_beams = 1`) trên CPU hoặc tăng tốc phần cứng qua các gói ONNX Runtime đa nền tảng chính thức (`cuda`, `tensorrt`, `webgpu` [Vulkan / D3D12 / Metal, alias `amd`], `openvino`, và `auto` kèm tự động fallback về CPU).
- **Tiền xử lý & Chia đoạn thông minh**:
  - Tự động chuyển Phồn thể → Giản thể (`OpenCC t2s`).
  - Chia chunk theo giới hạn token/ký tự/dòng và giữ nguyên cấu trúc tiêu đề chương, đoạn văn.
  - Hỗ trợ thay thế thuật ngữ / tên riêng theo `glossary`.
- **Hậu xử lý bản dịch**:
  - Tự động chuẩn hóa ngoặc thoại lồng nhau (`“... ‘...’ ...”`), quy đổi ngoặc thẳng/fullwidth/ngoặc Nhật (`"`, `＂`, `「`, `『`).
  - Tự động cân bằng ngoặc đóng/mở thoại bị thiếu, xóa khoảng trắng thừa ngay sau dấu mở thoại và viết hoa đầu câu thoại.
- **Dịch Batch nhiều chương**: Gom chunk nhiều chương vào cùng một hàng đợi batch giúp tối ưu thông lượng khi dịch hàng loạt.
- **NativeAOT & Docker-ready**: Biên dịch native gọn nhẹ, khởi động nhanh, không cần cài .NET Runtime trong container production.

## Model sử dụng & Lời cảm ơn

Engine sử dụng model dịch thuật **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)** (xuất sang định dạng ONNX FP32).

> Chân thành cảm ơn tác giả **[ngocdang83](https://huggingface.co/ngocdang83)** đã huấn luyện và chia sẻ công khai model `HachimiMT-60-QT` cho cộng đồng dịch thuật truyện!

## Cài đặt Model ONNX & Cấu trúc thư mục

> **Lưu ý:** Repository này **không đính kèm sẵn file model ONNX**. Bạn **không bắt buộc phải tải hết tất cả model** — chỉ cần tải bản muốn dùng vào thư mục `models/`:

```powershell
# Bấm đúp chạy trực tiếp trên Windows (có menu chọn)
.\scripts\download-model.bat

# Hoặc tải trực tiếp bằng PowerShell (không cần Python)
.\scripts\download-model.ps1 -Model hachimi60 -Dtype fp32
```

### Quy ước thư mục `models/`

```text
models/
├── HachimiMT-60-QT-ONNX/
│   ├── int8/   (encoder_model.onnx, decoder_model.onnx, decoder_with_past_model.onnx, config.json, vocab.json, source.spm, target.spm)
│   └── fp32/
└── HachimiMT-40-QT-ONNX/
    ├── int8/
    └── fp32/
```

### Cấu hình từ bên ngoài (Environment Variables)

| Biến môi trường | Mặc định | Mô tả |
| :--- | :--- | :--- |
| `NOVELFORGE_MODELS_ROOT` | `./models` (`/app/models` trong Docker) | Thư mục gốc chứa các thư mục `<Model>-ONNX/<dtype>/`. |
| `NOVELFORGE_MODEL` | `hachimi60` | Model mặc định (`hachimi60` hoặc `hachimi40`). |
| `NOVELFORGE_DTYPE` | `fp32` | Định dạng ONNX mặc định (`fp32` hoặc `int8`). |
| `NOVELFORGE_MODEL_DIR` | *(trống)* | Tuỳ chọn chỉ định cứng đường dẫn thư mục cho model mặc định. |
| `NOVELFORGE_EXECUTION_PROVIDER` | `auto` | Execution provider (`auto`/`gpu`, `cpu`, `cuda`/`nvidia`, `tensorrt`/`trt`, `webgpu`/`wgpu`/`vulkan`/`amd`, `openvino`/`ov`/`intel`). Alias: `NOVELFORGE_DEVICE`. |
| `NOVELFORGE_GPU_DEVICE_ID` | `0` | Chỉ số thiết bị GPU/accelerator (bắt đầu từ 0). |
| `NOVELFORGE_GPU_DEVICE_TYPE` | *(trống)* | Loại thiết bị tùy chọn (ví dụ OpenVINO: `GPU`, `GPU.0`, `NPU`, `CPU`, `AUTO`). |
| `NOVELFORGE_GPU_MEMORY_LIMIT_MB` | *(trống)* | Giới hạn bộ nhớ GPU arena theo MB (`cuda`). |
| `NOVELFORGE_FALLBACK_TO_CPU` | `true` | Tự động fallback về `CPUExecutionProvider` nếu accelerator yêu cầu khởi tạo thất bại. |
| `NOVELFORGE_EP_OPTIONS` | *(trống)* | Tuỳ chọn thô `key=value;key2=value2` chuyển thẳng tới execution provider. |

### Ma trận hỗ trợ GPU & Tăng tốc phần cứng

> **Lưu ý:** Khi chạy trên GPU execution provider, khuyến nghị dùng `NOVELFORGE_DTYPE=fp32` thay vì `int8` để tương thích và đạt hiệu năng tốt nhất.

| Phần cứng / Hệ điều hành | `OnnxRuntimeBackend` | `NOVELFORGE_EXECUTION_PROVIDER` | Docker Tag | Gói NuGet chính thức |
| :--- | :--- | :--- | :--- | :--- |
| CPU (Mọi OS) | `cpu` *(mặc định)* | `cpu` | `:latest` | `Microsoft.ML.OnnxRuntime` (`1.32.0`) |
| NVIDIA (Linux / Windows) | `cuda` | `cuda` hoặc `tensorrt` | `:cuda` | `Microsoft.ML.OnnxRuntime.Gpu.*` (`1.32.0`) |
| AMD / Intel / NVIDIA / Apple (Vulkan / D3D12 / Metal) | `webgpu` | `webgpu` *(alias: `amd`)* | `:webgpu` | `Microsoft.ML.OnnxRuntime.EP.WebGpu` (`0.6.0`) |
| Intel CPU / GPU / NPU (Linux / Windows) | `openvino` | `openvino` | `:openvino` | `Intel.ML.OnnxRuntime.EP.OpenVINO` (`1.9.0`) |
| Kết hợp CUDA + WebGPU + OpenVINO (Linux / Windows) | `all` *(alias: `gpu`)* | `auto` | *(build arg `ORT_BACKEND=all`)* | Đóng gói cả 3 gói trên; tự chọn backend tốt nhất. |

- `GET /api/health` và `GET /api/models` **quét trực tiếp thư mục `models/` ở mỗi request** và chỉ hiển thị những model thực sự đang có trên đĩa (có 1 model thì hiện 1, chưa có model nào thì trả `[]`). `GET /api/health` cũng trả thêm `configuredExecutionProvider`, `gpuDeviceId`, `availableExecutionProviders`, và các model đã load sẽ hiển thị `executionProvider` đang dùng.
- Mọi request `/api/translate*` đều đi qua **`ModelAvailabilityMiddleware`**, hỗ trợ truyền `model` và `dtype` (qua JSON body hoặc query string; mặc định lấy theo `NOVELFORGE_MODEL` / `NOVELFORGE_DTYPE`) và trả ngay `503 Service Unavailable` kèm lỗi JSON nếu model/dtype yêu cầu không tồn tại trên đĩa.

## Cấu trúc Solution

- **`src/NovelForgeEngine.AI`**: Thư viện lõi AI (ONNX inference, cấu hình & fallback execution provider, MarianMT SentencePiece tokenizer, text chunker, quote post-processor, DI extensions).
- **`src/NovelForgeEngine.API`**: Minimal API NativeAOT cung cấp các HTTP endpoint cho `novel-forge`.
- **`tests/NovelForgeEngine.AI.Tests`**: Bộ unit & integration test xUnit v3.

## API Endpoints

Tài liệu đặc tả OpenAPI v1 nằm tại [docs/openapi.json](docs/openapi.json) (và chạy live tại `/openapi/v1.json` ở môi trường `Development`).

| Method | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/health` | Kiểm tra trạng thái service, execution provider đã cấu hình/khả dụng, model đã load và trạng thái khả dụng thực tế trong thư mục `models/` (`models[].available`). |
| `GET` | `/api/models` | Danh sách model được cấu hình, trạng thái sẵn có (`available`), `loaded` và `executionProvider` đang hoạt động. |
| `POST` | `/api/translate` | Dịch một đoạn văn bản (`text`, tuỳ chọn `model`, `dtype`, `glossary`). |
| `POST` | `/api/translate/batch` | Dịch batch nhiều chương cùng lúc (tối đa 200 chương/request; tuỳ chọn `model`, `dtype`, `glossary`). |

### Ví dụ gọi dịch batch nhiều chương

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

## Chạy dự án

### Chạy Local (.NET 11 SDK)

```powershell
# Backend CPU mặc định
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj

# Chạy với GPU backend (cpu | cuda | webgpu | openvino | all)
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=cuda
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=webgpu
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=openvino
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -p:OnnxRuntimeBackend=all
```

API mặc định lắng nghe tại `http://localhost:5166` (có thể test nhanh bằng file `src/NovelForgeEngine.API/NovelForgeEngine.API.http`).

### Chạy bằng Docker (Mount thư mục model từ bên ngoài)

Kéo image đã build sẵn từ GitHub Container Registry (`ghcr.io/ngcsontrh/novel-forge-engine-api:latest`), mount thư mục `models/` từ máy host vào `/app/models` và truyền `NOVELFORGE_MODEL`, `NOVELFORGE_DTYPE`:

```bash
# CPU (mặc định)
docker pull ghcr.io/ngcsontrh/novel-forge-engine-api:latest

docker run -p 8080:8080 \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest

# GPU NVIDIA (CUDA)
docker run -p 8080:8080 --gpus all \
  -e NOVELFORGE_EXECUTION_PROVIDER=cuda \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:cuda

# GPU AMD / Intel / NVIDIA qua WebGPU (Vulkan)
docker run -p 8080:8080 --device=/dev/dri --group-add video --group-add render \
  -e NOVELFORGE_EXECUTION_PROVIDER=webgpu \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:webgpu

# Intel CPU / GPU / NPU qua OpenVINO
docker run -p 8080:8080 --device=/dev/dri \
  -e NOVELFORGE_EXECUTION_PROVIDER=openvino \
  -e NOVELFORGE_GPU_DEVICE_TYPE=AUTO \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:openvino
```

Hoặc dùng đoạn cấu hình mẫu sau trong `docker-compose.yml` của bạn:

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

Nếu muốn tự build image từ mã nguồn:

```bash
docker build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=cuda -t novelforge-engine:cuda .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=webgpu -t novelforge-engine:webgpu .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=openvino -t novelforge-engine:openvino .
docker build -f src/NovelForgeEngine.API/Dockerfile --build-arg ORT_BACKEND=all -t novelforge-engine:all .
```

### Chạy bằng WSL Containers tích hợp sẵn trên Windows 11 (`wslc` — Không cần Docker Desktop)

Windows 11 tích hợp sẵn runtime chạy Linux container trực tiếp trong WSL (**WSL 2.9.3+**) qua lệnh **`wslc.exe`** (alias **`container.exe`**). Cập nhật WSL nếu cần (`wsl --update`), sau đó kéo và chạy trực tiếp từ PowerShell:

```powershell
# Kéo image từ GHCR
wslc image pull ghcr.io/ngcsontrh/novel-forge-engine-api:latest

# Chạy nền và mount thư mục models/ từ máy host (chỉ đọc)
wslc run -d --name novelforge-engine -p 8080:8080 `
  -e NOVELFORGE_MODEL=hachimi60 `
  -e NOVELFORGE_DTYPE=fp32 `
  -v "${PWD}\models:/app/models:ro" `
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

Quản lý container ngay từ PowerShell:

```powershell
wslc container list                          # Xem danh sách container đang chạy
wslc container logs novelforge-engine        # Xem log container
wslc container stop novelforge-engine        # Dừng container
wslc container remove novelforge-engine      # Xoá container
```

Kiểm tra danh sách model đang khả dụng bất cứ lúc nào tại `GET http://localhost:8080/api/health`.

## License

Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh). Phát hành theo giấy phép [GNU GPL v3 trở lên](LICENSE).

Trọng số model ONNX (`HachimiMT`) được tải riêng và giữ nguyên giấy phép gốc **CC BY 4.0** (`ngocdang83/HachimiMT-60-QT`).
