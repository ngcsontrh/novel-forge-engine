# NovelForge Engine

<p align="center">
  <strong>English</strong> | <a href="README.vi.md">Tiếng Việt</a> | <a href="README.zh.md">简体中文</a>
</p>

An extension engine (sidecar / microservice) providing local AI capabilities for **[novel-forge](https://github.com/ngcsontrh/novel-forge)**.

Currently, this engine delivers **offline Chinese → Vietnamese novel translation** powered by **ONNX Runtime (.NET NativeAOT)**, optimized for high CPU throughput, low memory footprint, and cross-platform Docker deployment (Windows / Linux).

## Key Features

- **Local AI Translation (ONNX Runtime CPU)**: Runs directly on CPU with Beam Search (`num_beams = 4`) or Greedy decoding (`num_beams = 1`), no dedicated GPU required.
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

## ONNX Model Setup

> **Note:** This repository **does not bundle ONNX model weights**. The exported ONNX model will be hosted on Hugging Face, with automatic first-run download support coming in a future update.

## Solution Structure

- **`src/NovelForgeEngine.AI`**: Core AI class library (ONNX inference, MarianMT SentencePiece tokenizer, text chunker, quote post-processor, DI extensions).
- **`src/NovelForgeEngine.API`**: NativeAOT Minimal API exposing HTTP endpoints for `novel-forge`.
- **`tests/NovelForgeEngine.AI.Tests`**: xUnit v3 unit & integration test suite.

## API Endpoints

| Method | Endpoint | Description |
| :--- | :--- | :--- |
| `GET` | `/api/health` | Service health check and list of currently loaded models. |
| `GET` | `/api/models` | List configured models with `available` and `loaded` status. |
| `POST` | `/api/translate` | Translate a single text payload (`model`, `maxNewTokens`, `numBeams`, `batchSize`, `glossary`). |
| `POST` | `/api/translate/file` | Upload a text file (`multipart/form-data`, UTF-8 / UTF-16 BOM) for translation. |
| `POST` | `/api/translate/batch` | Batch-translate multiple chapters at once (up to 200 chapters per request). |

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
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj
```

The API listens on `http://localhost:5166` by default (sample requests are available in `src/NovelForgeEngine.API/NovelForgeEngine.API.http`).

### Docker

```bash
docker build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine .
docker run -p 8080:8080 novelforge-engine
```

## License

See [LICENSE](LICENSE) for details.
