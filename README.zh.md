# NovelForge Engine

<p align="center">
  <a href="README.md">English</a> | <a href="README.vi.md">Tiếng Việt</a> | <strong>简体中文</strong>
</p>

为 **[novel-forge](https://github.com/ngcsontrh/novel-forge)** 提供本地 AI 扩展能力的配套引擎（sidecar / 微服务）。

目前支持基于 **ONNX Runtime (.NET NativeAOT)** 的**完全离线中译越小说翻译**，针对 CPU 高吞吐、低内存占用以及跨平台 Docker 部署（Windows / Linux）进行了优化。

## 核心特性

- **本地 AI 翻译（ONNX Runtime CPU）**：直接在 CPU 上运行，支持束搜索（`num_beams = 4`）或贪心解码（`num_beams = 1`），无需独立显卡。
- **智能预处理与分段**：
  - 自动繁转简（`OpenCC t2s`）。
  - 按 token / 字符 / 行数预算智能切分，保留章节标题与段落结构。
  - 支持通过 `glossary` 自定义专有名词与术语替换。
- **小说对话后处理**：
  - 自动规范嵌套对话引号（`“... ‘...’ ...”`），统一转换直引号、全角引号与直角引号（`"`, `＂`, `「`, `『`）。
  - 自动补全缺失的开闭引号、去除左引号后的多余空格，并自动大写对话首字母。
- **多章节批量翻译**：将多个章节的文本块合并到同一批推理队列中，大幅提升批量翻译吞吐量。
- **NativeAOT 与 Docker 就绪**：编译为轻量级原生可执行文件，启动极快，生产容器无需安装 .NET 运行时。

## 模型来源与致谢

翻译模型采用 **[ngocdang83/HachimiMT-60-QT](https://huggingface.co/ngocdang83/HachimiMT-60-QT)**（导出为 ONNX FP32 格式）。

> 衷心感谢作者 **[ngocdang83](https://huggingface.co/ngocdang83)** 训练并开源高质量的 `HachimiMT-60-QT` 小说翻译模型！

## ONNX 模型说明

> **注意：** 本仓库**不包含 ONNX 模型权重文件**。导出的 ONNX 模型将在后续上传至 Hugging Face，并支持应用首次启动时自动拉取下载。

## 解决方案结构

- **`src/NovelForgeEngine.AI`**：AI 核心类库（ONNX 推理、MarianMT SentencePiece 分词器、文本分段器、引号后处理器、DI 扩展）。
- **`src/NovelForgeEngine.API`**：NativeAOT Minimal API，为 `novel-forge` 提供 HTTP 接口。
- **`tests/NovelForgeEngine.AI.Tests`**：xUnit v3 单元与集成测试套件。

## API 接口

| Method | Endpoint | 说明 |
| :--- | :--- | :--- |
| `GET` | `/api/health` | 健康检查及当前已加载到内存的模型列表。 |
| `GET` | `/api/models` | 获取已配置的模型列表及其 `available` / `loaded` 状态。 |
| `POST` | `/api/translate` | 翻译单段文本（支持 `model`、`maxNewTokens`、`numBeams`、`batchSize`、`glossary`）。 |
| `POST` | `/api/translate/file` | 上传文本文件进行翻译（`multipart/form-data`，支持 UTF-8 / UTF-16 BOM）。 |
| `POST` | `/api/translate/batch` | 批量翻译多个章节（单次请求最多 200 章）。 |

### 多章节批量翻译示例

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

## 运行项目

### 本地运行（.NET 11 SDK）

```powershell
dotnet run --project src/NovelForgeEngine.API/NovelForgeEngine.API.csproj
```

API 默认监听 `http://localhost:5166`（可直接使用 `src/NovelForgeEngine.API/NovelForgeEngine.API.http` 进行测试）。

### Docker 运行

```bash
docker build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine .
docker run -p 8080:8080 novelforge-engine
```

## 开源协议

Copyright (C) 2026 [Son Trinh](https://github.com/ngcsontrh)。基于 [GNU GPL v3 或更高版本](LICENSE) 许可发布。

预训练 ONNX 模型权重（`HachimiMT`）需单独下载，仍遵循其原始 **CC BY 4.0** 许可证（`ngocdang83/HachimiMT-60-QT`）。
