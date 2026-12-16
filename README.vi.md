# NovelForge Engine

<p align="center">
  <a href="README.md">English</a> | <strong>Tiếng Việt</strong> | <a href="README.zh.md">简体中文</a>
</p>

Engine mở rộng (sidecar / microservice) bổ sung các tính năng AI local cho dự án **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.

Hiện tại engine cung cấp dịch vụ **dịch thuật truyện Trung → Việt hoàn toàn offline (local AI)** bằng **ONNX Runtime (.NET NativeAOT)**, tối ưu cho tốc độ cao, nhẹ RAM và dễ dàng đóng gói Docker cross-platform (Windows / Linux).

## Tính năng chính

- **Dịch thuật AI local (ONNX Runtime CPU)**: Chạy trực tiếp trên CPU với Beam Search (`num_beams = 4`) hoặc Greedy (`num_beams = 1`), không cần GPU rời.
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

## Cài đặt Model ONNX

> **Lưu ý:** Repository này **không đính kèm sẵn file model ONNX**. Bản model ONNX sẽ được đăng tải lên Hugging Face và cập nhật cơ chế tự động tải về khi khởi chạy lần đầu trong phiên bản tiếp theo.

## Cấu trúc Solution

- **`src/NovelForgeEngine.AI`**: Thư viện lõi AI (ONNX inference, MarianMT SentencePiece tokenizer, text chunker, quote post-processor, DI extensions).
- **`src/NovelForgeEngine.API`**: Minimal API NativeAOT cung cấp các HTTP endpoint cho `novel-forge`.
- **`tests/NovelForgeEngine.AI.Tests`**: Bộ unit & integration test xUnit v3.

## API Endpoints

| Method | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/health` | Kiểm tra trạng thái service và danh sách model đã load vào RAM. |
| `GET` | `/api/models` | Danh sách model được cấu hình, trạng thái sẵn có (`available`) và `loaded`. |
| `POST` | `/api/translate` | Dịch một đoạn văn bản (hỗ trợ `model`, `maxNewTokens`, `numBeams`, `batchSize`, `glossary`). |
| `POST` | `/api/translate/file` | Upload file văn bản (`multipart/form-data`, hỗ trợ UTF-8 / UTF-16 BOM) để dịch. |
| `POST` | `/api/translate/batch` | Dịch batch nhiều chương cùng lúc (tối đa 200 chương/request). |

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
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj
```

API mặc định lắng nghe tại `http://localhost:5166` (có thể test nhanh bằng file `src/NovelForgeEngine.API/NovelForgeEngine.API.http`).

### Chạy bằng Docker

```bash
docker build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine .
docker run -p 8080:8080 novelforge-engine
```

## License

Xem chi tiết trong file [LICENSE](LICENSE).
