# NovelForge Engine

<p align="center">
  <a href="README.md">English</a> | <strong>Tiếng Việt</strong> | <a href="README.zh.md">简体中文</a>
</p>

Công cụ dịch thuật AI chạy offline đi kèm cho **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.  
Giúp bạn dịch **truyện chữ Trung → Việt** ngay trên máy tính cá nhân — không cần API key, không tốn phí hàng tháng, và không cần internet sau khi tải model.

---

## Engine này làm được gì?

- **Hoàn toàn offline & riêng tư**: Nội dung truyện chỉ xử lý ngay trên máy bạn.
- **Hỗ trợ cả Phồn thể & Giản thể**: Không cần tự chuyển chữ trước khi dịch.
- **Xử lý thoại truyện gọn gàng**: Tự chuẩn hóa dấu ngoặc kép/thoại và giữ nguyên tiêu đề chương, ngắt đoạn.
- **Hỗ trợ từ điển riêng (`glossary`)**: Giữ nhất quán tên nhân vật, tông môn, cảnh giới, thuật ngữ.
- **Dịch hàng loạt nhanh**: Hỗ trợ dịch nhiều chương cùng lúc.
- **Chạy được trên hầu hết mọi máy**: Mặc định chạy CPU, hỗ trợ tăng tốc GPU (NVIDIA, AMD, Intel, Apple).

---

## Bắt đầu nhanh (3 bước)

### Bước 1: Tải model dịch thuật

Repo này **không đính kèm sẵn file model** để tránh nặng dung lượng. Bạn chỉ cần tải **1 model** vào thư mục `models/`.

**Trên Windows (dễ nhất):**
- Bấm đúp vào file [`scripts/download-model.bat`](scripts/download-model.bat) rồi chọn theo menu trên màn hình.

**Hoặc dùng PowerShell:**
```powershell
.\scripts\download-model.ps1 -Model hachimi60 -Dtype fp32
```

**Nên chọn bản nào?**

| Lựa chọn | Phù hợp với |
| :--- | :--- |
| **`hachimi60`** *(khuyên dùng)* | Chất lượng dịch tốt nhất. |
| **`hachimi40`** | Nhẹ hơn và nhanh hơn một chút trên máy cấu hình thấp. |
| **`fp32`** *(khuyên dùng)* | Chất lượng và tương thích GPU tốt nhất. |
| **`int8`** | Dung lượng nhẹ, ít tốn RAM (phù hợp máy chỉ chạy CPU). |

Sau khi tải xong, thư mục sẽ trông như sau:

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

### Bước 2: Chạy Engine

Chọn đúng phiên bản theo phần cứng máy bạn:

| Máy của bạn | Tag image | Ghi chú |
| :--- | :--- | :--- |
| Mọi máy (chỉ CPU) | `:latest` | Dễ dùng nhất, chạy được ở mọi nơi. |
| Card NVIDIA | `:cuda` | Nhanh nhất trên GPU NVIDIA. |
| Card AMD / Intel / Apple | `:webgpu` | Tăng tốc qua Vulkan / D3D12 / Metal. |
| Intel CPU / GPU / NPU | `:openvino` | Tối ưu cho phần cứng Intel. |

#### Cách A: Dùng Docker (Khuyên dùng)

Mở terminal tại thư mục chứa `models/` và chạy lệnh phù hợp:

```bash
# Mọi máy (CPU)
docker run -d --name novelforge-engine -p 8080:8080 \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

<details>
<summary><strong>Lệnh cho GPU (NVIDIA / AMD / Intel)</strong></summary>

```bash
# GPU NVIDIA (CUDA)
docker run -d --name novelforge-engine -p 8080:8080 --gpus all \
  -e NOVELFORGE_EXECUTION_PROVIDER=cuda \
  -e NOVELFORGE_MODEL=hachimi60 \
  -e NOVELFORGE_DTYPE=fp32 \
  -v ./models:/app/models:ro \
  ghcr.io/ngcsontrh/novel-forge-engine-api:cuda

# GPU AMD / Intel / NVIDIA (WebGPU / Vulkan)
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
<summary><strong>Dùng docker-compose.yml</strong></summary>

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

#### Cách B: Windows 11 không cần Docker Desktop (`wslc`)

Windows 11 (WSL 2.9.3+) hỗ trợ chạy Linux container có sẵn. Chạy `wsl --update` nếu cần, sau đó mở PowerShell:

```powershell
wslc run -d --name novelforge-engine -p 8080:8080 `
  -e NOVELFORGE_MODEL=hachimi60 `
  -e NOVELFORGE_DTYPE=fp32 `
  -v "${PWD}\models:/app/models:ro" `
  ghcr.io/ngcsontrh/novel-forge-engine-api:latest
```

Các lệnh quản lý thường dùng:
```powershell
wslc container list                       # Xem container đang chạy
wslc container logs novelforge-engine     # Xem log
wslc container stop novelforge-engine     # Dừng
wslc container remove novelforge-engine   # Xoá
```

---

### Bước 3: Kiểm tra hoạt động

Mở **http://localhost:8080/api/health** trên trình duyệt.  
Nếu model bạn đã tải hiển thị `"available": true` là xong — bạn có thể kết nối vào **`novel-forge`** để bắt đầu dịch!

---

## Các tùy chọn thường dùng

Khi sử dụng bình thường bạn chỉ cần quan tâm vài biến sau:

| Tùy chọn | Mặc định | Ý nghĩa |
| :--- | :--- | :--- |
| `NOVELFORGE_MODEL` | `hachimi60` | Model mặc định (`hachimi60` hoặc `hachimi40`). |
| `NOVELFORGE_DTYPE` | `fp32` | Độ chính xác model (`fp32` hoặc `int8`). |
| `NOVELFORGE_EXECUTION_PROVIDER` | `auto` | Chế độ phần cứng: `auto`, `cpu`, `cuda`, `webgpu`, `openvino`. |
| `NOVELFORGE_FALLBACK_TO_CPU` | `true` | Tự chuyển về CPU nếu khởi tạo GPU thất bại. |
| `NOVELFORGE_GPU_DEVICE_ID` | `0` | Chọn số thứ tự GPU nếu máy có nhiều GPU. |

---

## Khắc phục lỗi nhanh

- **Lỗi `503 Service Unavailable` / không tìm thấy model**: Kiểm tra lại bạn đã mount đúng thư mục *chứa* `HachimiMT-60-QT-ONNX/...` vào `/app/models`, và `NOVELFORGE_MODEL` / `NOVELFORGE_DTYPE` khớp với bản đã tải.
- **Không thấy dùng GPU**: Đảm bảo bạn kéo đúng tag GPU (`:cuda`, `:webgpu`, `:openvino`) và đã thêm cờ GPU (`--gpus all` hoặc `--device=/dev/dri`). Nên dùng bản `fp32` để tương thích GPU tốt nhất.
- **Muốn đổi cổng (port)?** Đổi `-p 8080:8080` thành ví dụ `-p 9000:8080`, sau đó dùng `http://localhost:9000`.
- **Máy ít RAM?** Chuyển sang tải bản `int8` (hoặc `hachimi40`).

---

## Dành cho lập trình viên

- Tài liệu API (OpenAPI): [docs/openapi.json](docs/openapi.json)
- Kiến trúc & hướng dẫn đóng góp: [AGENTS.md](AGENTS.md)

## Ghi nhận & Giấy phép

Model dịch thuật được cung cấp bởi **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)**. Chân thành cảm ơn tác giả **[ngocdang83](https://huggingface.co/ngocdang83)** đã huấn luyện và chia sẻ miễn phí cho cộng đồng!

- **Engine**: Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh) — giấy phép [GNU GPL v3 trở lên](LICENSE).
- **Trọng số model (`HachimiMT`)**: Tải riêng và giữ nguyên giấy phép **CC BY 4.0**.
