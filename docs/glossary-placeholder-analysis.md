# Glossary Placeholder Benchmark & Weight Analysis (`HachimiMT-60-QT-ONNX`)

This document summarizes our empirical benchmarks, embedding weight inspection (`embed_tokens.weight`), and SentencePiece tokenization analysis (`source.spm` / `target.spm`) used to design the context-preserving glossary replacement pipeline (`P0X`–`P8X` with per-chunk `SplitByGlossary` fallback) in `NovelForgeEngine.AI`.

- **Model tested**: `ngcsontrh/HachimiMT-60-QT-ONNX` (`fp32`, MarianMT `d_model=576`, `vocab_size=24000`, `share_encoder_decoder_embeddings=true`, `encoder_layers=8`, `decoder_layers=2`).
- **Decoding**: `NumBeams = 4`, CPU ONNX Runtime, .NET `11.0.101`.

---

## 1. Background & Motivation

Previously, [`OnnxMarianTranslator`](../src/NovelForgeEngine.AI/Inference/OnnxMarianTranslator.cs) only used [`TextChunker.SplitByGlossary`](../src/NovelForgeEngine.AI/TextProcessing/TextChunker.cs) to **split sentences** around glossary matches, translate each non-glossary fragment separately, and reassemble them with `JoinTranslatedParts`.

- **Strengths**: 100% accurate proper nouns, zero risk of leaked placeholders.
- **Weaknesses**: loss of sentence context around glossary terms causes reversed Vietnamese word order (`的`, `将`, `山巅`, `门主`) and slower inference because long sentences are fragmented into many short pieces.

### Real output comparison (`CUR` = `SplitByGlossary`, `P0X`/`Z0X` = full sentence context)

| Source | `SplitByGlossary` (old) | Placeholder full-sentence (new) |
|---|---|---|
| `大长老看着萧炎的背影…` | `Đại trưởng lão nhìn Tiêu Viêm bóng lưng…` | `Đại trưởng lão nhìn bóng lưng của Tiêu Viêm…` |
| `方源站在青茅山巅…` | `Phương Nguyên đứng ở Thanh Mao Sơn đỉnh…` | `Phương Nguyên đứng trên đỉnh Thanh Mao Sơn…` |
| `暴雨砸在新九龙地下城…` (`hard c15`, 7 terms) | `…giật xuống Khoang Tiềm Hành Thần Kinh cổng nối, đối đầu với người đang ngồi xổm… Lục Tri Hành nói` | `…giật đứt cổng kết nối Khoang Tiềm Hành Thần Kinh sau gáy, nói với Lục Tri Hành đang ngồi xổm…` |
| `首席谢停云端起白瓷杯…` (`hard c25`, 7 terms) | `“Thủ tịch Tạ Đình Vân… nhìn Cố Minh Triệt Đường Nhược Hư “Hai vị không cần nổi giận.”…` | `Thủ tịch Tạ Đình Vân… nhìn Cố Minh Triệt và Đường Nhược Hư: “Hai vị không cần nổi giận. …` |

---

## 2. Benchmark Results Across Iterations

### Round 1 — 15 strategies on 10 short xianxia sentences (22 term occurrences)

| Strategy | Pattern | Exact sentences | Exact terms | Notes |
|---|---|---:|---:|---|
| `P_DIGIT` | `P0`, `P1` | **10/10 (100%)** | **22/22 (100%)** | Short, no case flips |
| `X_DIGIT` | `X0`, `X1` | **10/10 (100%)** | **22/22 (100%)** | Matches `P_DIGIT` |
| `HASH_DIGIT` | `#0#`, `#1#` | **10/10 (100%)** | **22/22 (100%)** | Clean on short sentences, breaks on adjacent `##` (Round 2) |
| `BRACKET_SQ` | `[0]`, `[1]` | **10/10 (100%)** | **22/22 (100%)** | Likely to collide with `[...]` tags in system novels |
| `NUM_901x` | `9011`, `9012` | **10/10 (100%)** | **22/22 (100%)** | Longer, likely to collide with real numbers |
| `ANGLE_ASCII` | `<0>`, `<1>` | 9/10 (90%) | 20/22 (90%) | Missed 1 sentence |
| `AT_DIGIT` | `@0@`, `@1@` | 9/10 (90%) | 21/22 (95%) | Glued to adjacent text (`@1@Dực nhiên`) |
| `HEX8` | `a7f3c9d1` | 8/10 (80%) | 20/22 (90%) | Auto-capitalized at sentence start (`A7f3c9d1`) |
| `NUM_90000x` | `900001` | 8/10 (80%) | 20/22 (90%) | Dropped a digit (`90002`) |
| `BRACKET_SQ2` | `[[0]]` | 6/10 (60%) | 17/22 (77%) | Dropped bracket (`[0]]`) |
| `GUID_full` | `e4b8a1c2-…` | **3/10 (30%)** | **14/22 (63%)** | Corrupted and auto-capitalized |
| `UNDER_DIGIT` | `__0__` | 2/10 (20%) | 11/22 (50%) | Collapsed into `_____` |
| `ANGLE_UNI` | `⟨0⟩` | 0/10 (0%) | 0/22 (0%) | Replaced with `/0`, `‘0’` |
| `DIRECT_VI` | *(inline Vietnamese)* | 0/10 (0%) | 0/22 (0%) | Repetition loop (`fecacacacaca…`, `Lime sư huynh`) |
| `HAN_FAKE` | `张三`, `李四` | 0/10 (0%) | 0/22 (0%) | Translated literally (`Trương Tam`, `Lý Tứ`) |

### Round 2 — ~2,808-char xianxia chapter (38 paragraphs, 222 term occurrences)

| Strategy | Elapsed | Output tokens | Notes |
|---|---:|---:|---|
| `SplitByGlossary` *(old)* | `34,324 ms` | `2,198` | Fragmenting chunks slows inference |
| `P_DIGIT` (`P0..Pn`) | **`22,220 ms`** (-35%) | `2,484` | 100% exact copy across all 38 paragraphs |
| `X_DIGIT` (`X0..Xn`) | `22,987 ms` (-33%) | `2,489` | 100% exact copy across all 38 paragraphs |
| `HASH_DIGIT` (`#0#..#n#`) | `27,286 ms` (-20%) | `2,892` | Higher token overhead |

> Adding a stress chunk (`chunk 39`) with 4 back-to-back terms and no punctuation (`林尘林尘苏牧楚风`):
> - `P`, `X`, `A`, `Q`, `Z` all copied **100% accurately** (`X0X0X1X2`).
> - **`#0#` genuinely corrupted**: `#3##4##5##6#` became `#3#4##5#6#6#` (dropped `#4#`, duplicated `#6#`) and glued to Vietnamese text (`lâm#3#!`).

### Round 3 — Rare prefixes on 40 chunks (38 paragraphs + 2 stress chunks of 13–17 terms)

| Pattern | Exact chunks | Stress 13–17 terms | Exact occurrences | Tokens | Elapsed | Notes |
|---|---:|---:|---:|---:|---:|---|
| `QZ0..QZn` | **40/40 (100%)** | **2/2** | **253/253** | `2,856` | `25.8s` | Strong on xianxia |
| `ZX0..ZXn` | **40/40 (100%)** | **2/2** | **253/253** | `2,856` | `36.0s` | Strong on xianxia |
| `ZZ0..ZZn` | 39/40 (97.5%) | 1/2 | 251/253 | `2,864` | `25.2s` | Dropped repeated letter when adjacent (`ZZ1`→`Z1`, `ZZ6`→`Z6`) |
| `~0..~n` | 33/40 (82.5%) | 0/2 | 245/253 | `2,738` | `24.9s` | Severe gluing (`glued=50`) |
| `^0..^n` | 0/40 (0%) | 0/2 | 0/253 | `2,816` | `23.7s` | Replaced with `→0`, `>1` |
| `△0..△n` | 0/40 (0%) | 0/2 | 0/253 | `2,710` | `22.4s` | Replaced with `0`, `Kim 0`, `Hỏa 0`, `Dạ 0` |

### Round 4 — Fresh adversarial test (cyberpunk + space opera + court intrigue + system UI)

40 paragraphs, **4,152 total chars** (3,552 CJK chars), **404 term occurrences**, mixed with `HP`, `LV9`, `B3`, `X-407`, `A-12`, `D-01`, `2099年`. Average 9.6 distinct terms/chunk (24/40 chunks with ≥10 terms, max 19).

| Pattern | All 40 chunks | 32 narrative chunks | Exact occurrences | `caseFlips` | Elapsed |
|---|---:|---:|---:|---:|---:|
| `ZX0..ZXn` | 35/40 (87.5%) | **31/32 (96.9%)** | **396/404 (98.0%)** | `0` | `32.8s` |
| `QX0..QXn` | **36/40 (90.0%)** | 30/32 (93.8%) | 392/404 (97.0%) | `0` | **`31.5s`** |
| `QZ0..QZn` | 32/40 (80.0%) | 29/32 (90.6%) | 391/404 (96.8%) | `0` | `39.5s` |

### Round 5 — `z0r`, `Z0R`, `Z0X`, `ZX0` (38 chunks: 15 normal + 15 hard + 8 stress)

| Pattern | All 38 chunks | Normal (15) | Hard (15) | Stress (8) | Exact occurrences | `caseFlips` | Elapsed |
|---|---:|---:|---:|---:|---:|---:|---:|
| `Z0X` (upper) | **33/38 (86.8%)** | **15/15 (100%)** | **12/15 (80.0%)** | **6/8 (75.0%)** | **277/286 (96.9%)** | `0` | `23.9s` |
| `ZX0` (upper) | 32/38 (84.2%) | **15/15 (100%)** | **12/15 (80.0%)** | 5/8 (62.5%) | 273/286 (95.5%) | `0` | **`21.4s`** |
| `Z0R` (upper) | 28/38 (73.7%) | **15/15 (100%)** | 11/15 (73.3%) | 2/8 (25.0%) | 267/286 (93.4%) | `0` | `23.5s` |
| `z0r` (lower) | 25/38 (65.8%) | 11/15 (73.3%) | 10/15 (66.7%) | 4/8 (50.0%) | 245/286 (85.7%) | **`6`** | `30.5s` |

### Round 6 — Pre-processing spacing test (`Z0XZ1X` vs `Z0X Z1X`, names-only dictionary)

| Mode | Exact chunks | Exact occurrences | Tokens | Elapsed |
|---|---:|---:|---:|---:|
| **`Z0XZ1X` (adjacent/unspaced)** | **34/38 (89.5%)** | **224/228 (98.2%)** | `2,286` | `29.4s` |
| `Z0X Z1X` (1 space inserted) | 33/38 (86.8%) | 222/228 (97.4%) | `2,288` | `23.1s` |

Inserting spaces between adjacent placeholders during pre-processing **fixed zero failures** and introduced new errors on `stress c30` (`Z6X Z6X`) and `stress c32` (`Z5XZZ6XZZ7X`). Spaces should only be inserted **when restoring Vietnamese targets**.

### Round 7 — Embedding-selected candidates (`P0X`, `G0T`, `K0W`, `ZAX` vs `Z0X`, names-only)

| Pattern | All 38 chunks | Normal (15) | Hard (15) | Stress (8) | Exact occurrences | Tokens | Elapsed |
|---|---:|---:|---:|---:|---:|---:|---:|
| **`P0X`** | **35/38 (92.1%)** | **15/15** | **14/15** | **6/8** | **224/228 (98.2%)** | **`2,268`** | **`22.4s`** |
| **`G0T`** | **35/38 (92.1%)** | **15/15** | **14/15** | **6/8** | 223/228 (97.8%) | `2,307` | **`21.2s`** |
| `Z0X` *(base)* | 34/38 (89.5%) | **15/15** | **14/15** | 5/8 | **224/228 (98.2%)** | `2,286` | `30.0s` |
| `K0W` | 34/38 (89.5%) | **15/15** | **14/15** | 5/8 | 220/228 (96.5%) | `2,286` | `20.9s` |
| `ZAX` (`A..Z`) | 32/38 (84.2%) | **15/15** | 13/15 | 4/8 | 216/228 (94.7%) | `2,276` | `21.4s` |

### Round 8 — `MaxDistinctTerms` sweep (`5`–`10`) with `P0X` + `SplitToTermBudget` (38 mixed chunks, names-only)

| `MaxDistinctTerms` | Range | Sub-chunks | Split chunks | `P0X_ok` | `verifyFail` | `overLimitFB` | Total FB | Elapsed | Tokens | Leaked |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `5` | `P0X`–`P4X` | `57` | `12/38` | `52` | `0` | `5` | `5` | `36,375 ms` | `2,070` | `0` |
| `6` | `P0X`–`P5X` | `50` | `10/38` | `47` | `0` | `3` | `3` | `20,457 ms` | `2,155` | `0` |
| `7` | `P0X`–`P6X` | `45` | `6/38` | `42` | `0` | `3` | `3` | `20,195 ms` | `2,146` | `0` |
| **`8`** | **`P0X`–`P7X`** | **`44`** | **`5/38`** | **`41`** | **`0`** | `3` | `3` | **`19,622 ms`** | `2,145` | **`0`** |
| `9` | `P0X`–`P8X` | `43` | `5/38` | `40` | `1` | `2` | `3` | `21,349 ms` | `2,179` | `0` |
| `10` | `P0X`–`P9X` | `41` | `3/38` | `39` | `1` | `1` | `2` | `20,004 ms` | `2,210` | `0` |

`MaxDistinctTerms = 8` (`P0X`–`P7X`) hits the best overall trade-off: **zero verification failures** (avoiding wasted ONNX passes on chunks that fail and retry), **fastest total runtime (`19.6s`)**, and minimal sentence splitting (`5/38` chunks).

---

## 3. Weight & Tokenizer Analysis (`embed_tokens.weight` & `source.spm`)

Shared embedding tensor: `embed_tokens.weight`, shape `(24000, 576)`, `dtype=float32`.
Global norm distribution: `min=0.611`, `median=0.705`, `mean=0.810`, `max=1.512`.

### Tokenization (`source.spm` = `target.spm`)

```text
P0X                -> ['▁P', '0', 'X']            (3 tokens, all in vocab)
Z0X                -> ['▁Z', '0', 'X']            (3 tokens, all in vocab)
Z11X               -> ['▁Z', '1', '1', 'X']       (4 tokens - no multi-digit '11' token)
Z0XZ1X             -> ['▁Z', '0', 'X', 'Z', '1', 'X'] (6 tokens)
Z0X Z1X            -> ['▁Z', '0', 'X', '▁Z', '1', 'X'] (6 tokens)
z0r                -> ['▁', 'z', '0', 'r']        (4 tokens - '▁z' NOT in vocab)
#0##1#             -> ['▁', '#', '0', '#', '#', '1', '#'] (7 tokens - adjacent '##')
GUID (36 chars)    -> 36 tokens
```

### Root causes explained by the embedding space

| Observed behavior | Evidence in `embed_tokens.weight` |
|---|---|
| `^0` turns into `→0`, `>1` | `^` has low norm (`0.636`, p46.1); cosine `^–→ = 0.92`, `^–< = 0.91`, `^–> = 0.88`. |
| `△0` turns into `Kim 0`, `Hỏa 0`, `Dạ 0` | `△` has low norm (`0.623`, p44.5); nearest neighbors at cosine `1.00`: `Đan`, `¥¥`, `Học`, `Cô`, `Tông`. |
| `⟨0⟩` turns into `0` / `Trần` | `⟨` has low norm (`0.674`, p48.4); cosine `0.96` with `Trần`, `▁đị`, `Nhưng`. |
| `z0r` performs much worse than `Z0X` | `▁z` is missing from `vocab.json`, splitting into bare `'▁'` (nearest neighbors: `▁“`, `</s>`, `的`) and triggering sentence-initial capitalization. |
| `Z0X Z1X` does not beat `Z0XZ1X` | Same 6 tokens, but adding a space forces `▁Z` (`norm=1.096`, near `▁Doug`, `Trần`, `Được`, `Nếu`) instead of the more neutral `Z` (`norm=0.960`). |
| `11` turns into `111` | No multi-digit tokens exist; digits `1`–`9` cluster tightly (cosine `0.67–0.72`). |
| **`P0X` outperforms `Z0X`** | `P` is well-trained (`norm=1.094`, p88.5) and well-separated from digits (`cos(P, 0) = 0.35`, `cos(P, 1) = 0.38`) and other letters (`cos(P, X) = 0.49`, `cos(P, Z) = 0.49`). |

---

## 4. Final Production Design

Implemented in [`GlossaryPlaceholders.cs`](../src/NovelForgeEngine.AI/TextProcessing/GlossaryPlaceholders.cs) and [`OnnxMarianTranslator.cs`](../src/NovelForgeEngine.AI/Inference/OnnxMarianTranslator.cs):

1. **Token format**: **`P0X`, `P1X`, …, `P7X`** (`MaxDistinctTerms = 8`, always single-digit, reset to `0` independently per chunk/sub-chunk).
2. **Clause splitting (`GlossaryPlaceholders.SplitToTermBudget`)**:
   - When a chunk has `> 8` distinct glossary terms, recursively splits near the midpoint at sentence/clause punctuation (`。！？!?；;，、,`, keeping trailing closing quotes/brackets attached) so each sub-chunk fits within `P0X`–`P7X` while preserving maximum context.
   - Indivisible clauses with no punctuation still exceeding `8` terms are returned as-is to trigger fallback.
3. **Pre-inference guards (`GlossaryPlaceholders.TryPrepare`)**:
   - Reuses `TextChunker.SplitByGlossary` to preserve *longest-match-first* and *case-insensitive* matching.
   - Repeated occurrences of the same term within a chunk reuse the same placeholder ID.
   - Falls back to `SplitByGlossary` if the source chunk already matches `P\d+X` or contains **`> 8` distinct terms**.
4. **Strict verification & restore (`GlossaryPlaceholders.TryRestore`)**:
   - Scans with `[GeneratedRegex(@"P(\d+)X")]` (zero reflection, NativeAOT-safe).
   - Rejects any out-of-range/corrupted placeholder ID (e.g. `P111X`, `P8X`) and enforces `actualCount == expectedCount` for every assigned ID.
   - Reassembles output via `TextChunker.JoinTranslatedParts` so adjacent placeholders restore with proper spacing (`P0XP1X` → `Trần Mặc Ngôn Lục Tri Hành`).
5. **Selective per-chunk fallback**:
   - Only indivisible clauses exceeding 8 distinct terms, chunks colliding with `P\d+X`, or chunks failing strict verification are retried through `TranslateSplitChunks` (`SplitByGlossary`). All other chunks retain full sentence context.
   - Guarantees **0% leaked placeholders** in the final translation output.

---
## 5. Appendix — Full Test Corpus & Verbatim Run Logs

All sections below are taken verbatim from the benchmark runs executed against `HachimiMT-60-QT-ONNX` (`fp32`, `NumBeams = 4`).

### 5.1 Glossary & 38-Chunk Mixed Corpus (Normal Xianxia + Hard Cyberpunk/Court/System UI + Synthetic Stress)

<details>
<summary>Glossary entries (click to expand)</summary>

```csharp
// Xianxia (normal)
    ("太古剑冢", "Thái Cổ Kiếm Trủng"),
    ("九转还魂丹", "Cửu Chuyển Hoàn Hồn Đan"),
    ("紫霄神雷", "Tử Tiêu Thần Lôi"),
    ("太虚神剑", "Thái Hư Thần Kiếm"),
    ("玄天秘境", "Huyền Thiên Bí Cảnh"),
    ("青莲剑歌", "Thanh Liên Kiếm Ca"),
    ("噬魂魔焰", "Phệ Hồn Ma Diễm"),
    ("青云宗", "Thanh Vân Tông"),
    ("天衍殿", "Thiên Diễn Điện"),
    ("寒冰谷", "Hàn Băng Cốc"),
    ("魔渊门", "Ma Uyên Môn"),
    ("星辰阁", "Tinh Thần Các"),
    ("落日城", "Lạc Nhật Thành"),
    ("黑风岭", "Hắc Phong Lĩnh"),
    ("厉无涯", "Lệ Vô Nhai"),
    ("叶倾城", "Diệp Khuynh Thành"),
    ("北冥雪", "Bắc Minh Tuyết"),
    ("沈清秋", "Thẩm Thanh Thu"),
    ("顾长歌", "Cố Trường Ca"),
    ("林尘", "Lâm Trần"),
    ("苏牧", "Tô Mục"),
    ("楚风", "Sở Phong"),
    ("萧炎", "Tiêu Viêm"),
    ("方源", "Phương Nguyên"),
    ("元婴期", "Nguyên Anh kỳ"),
    ("化神期", "Hóa Thần kỳ"),
    ("金丹期", "Kim Đan kỳ"),
    ("青茅山", "Thanh Mao Sơn"),
    // Sci-fi / cyberpunk / court (names-only)
    ("深空联合议会", "Liên Hợp Nghị Hội Thâm Không"),
    ("量子幽灵协议", "Giao Thức Bóng Ma Lượng Tử"),
    ("赤霄星际战舰", "Chiến Hạm Tinh Tế Xích Tiêu"),
    ("新九龙地下城", "Thành Ngầm Tân Cửu Long"),
    ("天穹防御矩阵", "Ma Trận Phòng Ngự Thiên Khung"),
    ("神经潜行舱", "Khoang Tiềm Hành Thần Kinh"),
    ("反物质反应堆", "Lò Phản Ứng Phản Vật Chất"),
    ("零号实验体", "Vật Thí Nghiệm Số Không"),
    ("暗影刺客团", "Đoàn Sát Thủ Ám Ảnh"),
    ("基因重构液", "Dung Dịch Tái Cấu Trúc Gen"),
    ("星辰航运集团", "Tập Đoàn Vận Tải Tinh Thần"),
    ("黑曜石监狱", "Nhà Tù Hắc Diệu Thạch"),
    ("紫微星域", "Tinh Vực Tử Vi"),
    ("苍穹重工", "Trọng Công Thương Khung"),
    ("铁血军团", "Quân Đoàn Thiết Huyết"),
    ("银翼财阀", "Tài Phiệt Ngân Dực"),
    ("北极星站", "Trạm Bắc Cực Tinh"),
    ("绯红码头", "Bến Cảng Phi Hồng"),
    ("翡翠回廊", "Hành Lang Phỉ Thúy"),
    ("东煌内阁", "Nội Các Đông Hoàng"),
    ("司天监", "Tư Thiên Giám"),
    ("玄甲卫", "Huyền Giáp Vệ"),
    ("赤鳞刀", "Xích Lân Đao"),
    ("寒鸦号", "Hàn Nha Hào"),
    ("陈默言", "Trần Mặc Ngôn"),
    ("陆知行", "Lục Tri Hành"),
    ("宋晚照", "Tống Vãn Chiếu"),
    ("周景明", "Chu Cảnh Minh"),
    ("贺兰烬", "Hạ Lan Tẫn"),
    ("裴观棋", "Bùi Quan Kỳ"),
    ("许清晏", "Hứa Thanh Yến"),
    ("孟长霄", "Mạnh Trường Tiêu"),
    ("沈既白", "Thẩm Ký Bạch"),
    ("江浸月", "Giang Tẩm Nguyệt"),
    ("温知夏", "Ôn Tri Hạ"),
    ("谢停云", "Tạ Đình Vân"),
    ("顾明彻", "Cố Minh Triệt"),
    ("唐若虚", "Đường Nhược Hư"),
    ("星河舰队", "Hạm Đội Tinh Hà"),
```

</details>

<details>
<summary>All 38 Chinese test chunks (click to expand)</summary>

```csharp
("normal", "第一章 风起青云宗"),
    ("normal", "夜色深沉，寒风呼啸着掠过青云宗的群峰。林尘独自站在天衍殿外的石阶上，手中握着太虚神剑，目光冷冽地望向远方的黑风岭。"),
    ("normal", "“林尘师兄，宗主在天衍殿等你！”苏牧气喘吁吁地跑了过来，额头上满是汗珠。"),
    ("normal", "林尘微微眯起双眼，周身隐隐浮现出紫霄神雷的电弧。“厉无涯竟然敢亲自踏出寒冰谷，看来他是冲着玄天秘境的钥匙来的。”"),
    ("normal", "天衍殿内灯火通明，沈清秋端坐于大殿中央，眉头紧锁。在她身旁，顾长歌与楚风正在低声交谈。"),
    ("normal", "“噬魂魔焰？”林尘心中一震，立刻想到当年在青茅山中遇到的那名神秘老者。"),
    ("normal", "沈清秋抬手取出一枚玉瓶，递给林尘道：“这里面装着三枚九转还魂丹，你与叶倾城、北冥雪汇合后务必小心。”"),
    ("normal", "楚风冷哼一声：“他若敢来，我便用青莲剑歌会会他！只是落日城百姓众多，恐怕会波及无辜。”"),
    ("normal", "“不好，是厉无涯的噬魂魔焰！”北冥雪的声音从高空传来，身后跟着神色焦急的叶倾城与萧炎。"),
    ("normal", "顾长歌点头沉声道：“放心去吧，有我与沈清秋在，青云宗固若金汤。”"),
    ("normal", "大长老看着萧炎的背影，眼中闪过一丝忌惮。"),
    ("normal", "方源站在青茅山巅，望着远方的古月山寨。"),
    ("normal", "服下九转还魂丹后，方源苍白的脸色顿时红润了几分，连忙抱拳道：“多谢林尘兄！”"),
    ("normal", "半空中，厉无涯打量着林尘，忽然放声大笑：“没想到短短三年，你竟然从金丹期突破到了元婴期！”"),
    ("normal", "“是不是徒劳，试试便知！”林尘眼中战意熊熊燃烧，太虚神剑直指苍穹。"),
    ("hard", "暴雨砸在新九龙地下城的霓虹玻璃幕墙上，陈默言把左手那具老旧的义体浸进冷却液，终端屏幕立刻跳出刺眼的红字：【警告：HP仅剩18%，芯片温度87℃，建议立即注射基因重构液！】他盯着那行数字冷笑了三声，反手拽下颈后的神经潜行舱接口，对蹲在墙角修机甲的陆知行说：“别管警报了，宋晚照刚才在暗网发了秘钥，说赤霄星际战舰三分钟后强行跃迁。”"),
    ("hard", "陆知行手中的扳手顿住，抬头时左眼电子瞳孔闪过一道蓝光：“三分钟？那可是深空联合议会直接调拨的星河舰队主力！贺兰烬那个疯子真的敢在绯红码头动手？而且我们手里连一份完整的档案都没有，靠什么去黑掉天穹防御矩阵？”"),
    ("hard", "“靠这个。”陈默言陈默言陈默言——连他自己都觉得这个代号可笑——从风衣内袋摸出一枚沾血的芯片，轻轻拍在终端上。屏幕瞬间切换成深空联合议会内部频道，左上角赫然印着“LV9机密”与“PROJECT-09”。"),
    ("hard", "宋晚照湿透的斗篷带进一股铁锈味：“走！玄甲卫和铁血军团封锁了翡翠回廊，裴观棋亲自带着赤鳞刀堵在B3电梯口，连东煌内阁的司天监都派人来查档案了！”"),
    ("hard", "三人互视一眼，同时冲进阴冷潮湿的检修井。下方传来沉闷的轰鸣，那是反物质反应堆启动前的低频震颤。陈默言一手扣住滑腻的铁梯，一手护住怀里的秘钥和档案，耳边是不断叠加的警报声。宋晚照贴着他的后背，低声问道：“如果沈既白背叛了我们怎么办？他在银翼财阀的理事会里待了整整七年。”"),
    ("hard", "与此同时，赤霄星际战舰的舰桥内灯火通明。指挥官孟长霄负手立于全息星图前，身旁并肩站着贺兰烬与裴观棋。屏幕中央不断滚动着红白双色的坐标点：新九龙地下城、绯红码头、翡翠回廊、北极星站、黑曜石监狱，五个节点构成了一张覆盖整个紫微星域的绞杀网。"),
    ("hard", "孟长霄嘴角微扬：“通知玄甲卫和铁血军团，立刻封死绯红码头所有泊位；让暗影刺客团启用量子幽灵协议，务必在陈默言陈默言接触星河之前，把秘钥芯片终端档案全部夺回！”"),
    ("hard", "“遵命！”贺兰烬舔了舔干裂的嘴唇，反手拔出赤鳞刀，刀锋上刻着编号：X-407。“至于陆知行和宋晚照嘛——直接连同他们的机甲和义体一起烧成灰吧！”"),
    ("hard", "“（咳咳……）慢点走，宋晚照，你左肩的伤口裂开了。”陆知行一把扶住差点滑倒的女孩，从战术包里摸出半支基因重构液，“陈默言还指望你一会儿破解暗网的秘钥呢！”"),
    ("hard", "陈默言、陆知行、宋晚照——指挥官孟长霄让我带句话：‘交出零号实验体芯片和秘钥，或许还能留你们进黑曜石监狱养老；否则，就在这里陪周景明吧！’"),
    ("hard", "首席谢停云端起白瓷杯，笑吟吟地看着顾明彻与唐若虚：“二位不必动怒。司天监掌管历法，东煌内阁执掌政务，至于沈既白和江浸月那点小动作……”"),
    ("hard", "“孟长霄、裴观棋、贺兰烬，你们听着：深空联合议会理事会已正式签署停火令！东煌内阁首席谢停云、司天监顾明彻唐若虚联合认证——零号实验体档案归星辰航运集团与苍穹重工共同封存！”"),
    ("hard", "【紧急通告：赤霄星际战舰疑似遭到量子幽灵协议入侵！】【天穹防御矩阵离线倒计时：00:45！】"),
    ("hard", "刹那间，寒鸦号贴着新九龙地下城的外壳疯狂翻滚，机甲的义体接口火花直冒，陆知行嘶吼着把最后一份基因重构液拍进控制槽：“陈默言，撑住！警报红灯全亮了，芯片过热到99%了！”"),
    ("hard", "最终战报：2099年12月31日23:59:59，谢停云、孟长霄、周景明、陈默言、陆知行、宋晚照、贺兰烬、裴观棋、许清晏、沈既白、江浸月、温知夏、顾明彻、唐若虚十四人共同见证星河新纪元。"),
    ("stress", "陈默言陆知行宋晚照周景明贺兰烬裴观棋许清晏孟长霄沈既白江浸月温知夏谢停云顾明彻唐若虚齐聚北极星站。"),
    ("stress", "深空联合议会东煌内阁司天监银翼财阀苍穹重工星辰航运集团铁血军团玄甲卫暗影刺客团星河舰队全员集结。"),
    ("stress", "赤霄星际战舰寒鸦号赤鳞刀神经潜行舱反物质反应堆基因重构液量子幽灵协议天穹防御矩阵零号实验体秘钥芯片档案终端同时启动！"),
    ("stress", "（S级警报！）HP=12% MP=0%：【陈默言】【陆知行】【宋晚照】在【新九龙地下城】遭遇【贺兰烬】与【裴观棋】——损失义体×2、机甲×1、芯片×3！"),
    ("stress", "“陈默言陈默言陈默言，你听好了！”宋晚照宋晚照哭着喊，“周景明周景明早就把秘钥秘钥藏在暗网暗网的终端终端里了！”"),
    ("stress", "星河与星河舰队、星河舰队与星河，在星河深处同时遭到赤霄星际战舰和铁血军团夹击，指挥官指挥官与首席首席争吵不休。"),
    ("stress", "黑曜石监狱A-12区→翡翠回廊B-07口→绯红码头C-99泊位→北极星站D-01塔：沈既白、江浸月、温知夏、许清晏、顾明彻、唐若虚依次撤离。"),
    ("stress", "林尘林尘苏牧楚风，太虚神剑青莲剑歌紫霄神雷九转还魂丹齐出，魔渊门、黑风岭、青茅山、元婴期、化神期、金丹期尽皆震动。"),
```

</details>

<details>
<summary>Full ~2.8k-char Xianxia Chapter (Round 2, 38 paragraphs — click to expand)</summary>

```text
第一章 风起青云宗

夜色深沉，寒风呼啸着掠过青云宗的群峰。林尘独自站在天衍殿外的石阶上，手中握着太虚神剑，目光冷冽地望向远方的黑风岭。自三年前叶倾城被魔渊门掳走之后，他日夜苦修青莲剑歌，终于在今日踏入元婴期。

“林尘师兄，宗主在天衍殿等你！”一道清脆的声音打破了寂静。苏牧气喘吁吁地跑了过来，额头上满是汗珠，“刚刚接到星辰阁传来的急报，厉无涯已经带着魔渊门的精锐出现在落日城外，而且北冥雪和沈清秋也在那里！”

林尘微微眯起双眼，周身隐隐浮现出紫霄神雷的电弧。“厉无涯竟然敢亲自踏出寒冰谷，看来他是冲着玄天秘境的钥匙来的。走，我们去见宗主！”

天衍殿内灯火通明，沈清秋端坐于大殿中央，眉头紧锁。在她身旁，顾长歌与楚风正在低声交谈，两人气息沉凝，竟都已达到了化神期。见林尘与苏牧踏入大殿，顾长歌率先开口：“林尘，你来得正好。太古剑冢昨日再次发生异动，我们怀疑与噬魂魔焰有关。”

“噬魂魔焰？”林尘心中一震，立刻想到当年在青茅山中遇到的那名神秘老者。那时萧炎与方源也曾提醒过他，魔渊门一直暗中收集各种异火，企图借太古剑冢的力量开启玄天秘境。

沈清秋抬手取出一枚玉瓶，递给林尘道：“这里面装着三枚九转还魂丹，你与叶倾城、北冥雪汇合后务必小心。厉无涯此人阴险狡诈，早已不是当年的金丹期修士，如今他的实力恐怕还在化神期之上。”

楚风冷哼一声，腰间长剑发出一声清越的剑鸣：“他若敢来，我便用青莲剑歌会会他！只是落日城百姓众多，若在城内动手，恐怕会波及无辜。”

众人议论之际，殿外忽然传来一阵急促的钟鸣声。苏牧脸色大变，转身冲出天衍殿，只见天边一片漆黑，无数血色云雾自黑风岭方向滚滚而来，遮天蔽日，令人窒息。

“不好，是厉无涯的噬魂魔焰！”北冥雪的声音从高空传来。她踏着一道冰蓝色剑光疾驰而至，身后跟着神色焦急的叶倾城与萧炎。叶倾城刚一落地便急切地喊道：“林尘！魔渊门围住了星辰阁，方源还在城主府苦苦支撑！”

林尘闻言不再犹豫，手中太虚神剑轰然出鞘，紫霄神雷在剑身上疯狂跳跃。“苏牧、楚风，你们随我先去落日城！顾长歌师兄、沈清秋长老，烦请坐镇青云宗，以防魔渊门调虎离山！”

顾长歌点头沉声道：“放心去吧，有我与沈清秋在，青云宗固若金汤。若遇不可敌之强敌，立即捏碎传讯玉符，我立刻动身支援。”

话音未落，林尘已化作一道雷光冲天而起，叶倾城、北冥雪、苏牧、楚风与萧炎紧随其后。六道流光划破夜空，直奔落日城而去。

落日城此刻已陷入一片火海。噬魂魔焰在街巷间肆虐，凄厉的惨叫声此起彼伏。星辰阁外，方源手持一柄黑色古尺，浑身浴血，死死挡在阵法之前。在他对面，厉无涯负手而立，嘴角挂着残忍的笑意。

“方源，交出玄天秘境的地图，本座可以留你一具全尸。”厉无涯淡淡开口，话音中蕴含着化神期的恐怖威压，震得方源嘴角溢出鲜血。

“做梦！”方源咬牙怒喝，拼尽体内最后一丝元婴期灵力，狠狠挥出古尺，“只要我方源还有一口气在，魔渊门就休想踏进星辰阁半步！”

厉无涯眼中寒光一闪，抬手凝聚出一道漆黑的鬼爪，眼看就要将方源当场斩杀。就在这千钧一发之际，一道耀眼的雷光自九天坠落，紫霄神雷轰然炸响，竟将那道鬼爪硬生生击碎！

“厉无涯，你的对手是我！”林尘手持太虚神剑缓缓降落，衣袂在狂风中猎猎作响。在他身后，叶倾城与北冥雪迅速扶住重伤的方源，塞进他口中一枚九转还魂丹。

服下九转还魂丹后，方源苍白的脸色顿时红润了几分，连忙抱拳道：“多谢林尘兄，多谢叶倾城姑娘与北冥雪姑娘！厉无涯不仅带来了噬魂魔焰，还在落日城四周布下了绝杀大阵！”

“绝杀大阵？”萧炎眉头微皱，掌心升起一团炽热的火焰，“让我试试这魔渊门的阵法到底有多坚固！”说完便化作一道火影冲向城墙边缘。

楚风也毫不示弱，青莲剑歌瞬间展开，漫天剑气如莲花绽放，将扑上来的魔渊门弟子逼退数十丈。苏牧则守在星辰阁大门前，双手快速结印，加固受损的护阁大阵。

半空中，厉无涯打量着林尘，忽然放声大笑：“哈哈哈哈！没想到短短三年，你竟然从金丹期突破到了元婴期，还练成了青莲剑歌与紫霄神雷！不过在化神期面前，一切都是徒劳！”

“是不是徒劳，试试便知！”林尘眼中战意熊熊燃烧，太虚神剑直指苍穹。下一刻，太古剑冢的方向竟传来一声震耳欲聋的龙吟，一道跨越千里的剑意轰然降临落日城！

厉无涯脸色骤变，猛地回头望向太古剑冢的方向：“怎么可能！太古剑冢的封印不是还没有解开吗？！”

沈清秋与顾长歌的声音同时自云层之上响起：“厉无涯，今日便是你魔渊门覆灭之时！”只见两人踏空而来，身后跟着数十名青云宗与寒冰谷的精英弟子。

面对林尘、叶倾城、北冥雪、方源、萧炎、楚风以及赶来的沈清秋与顾长歌，厉无涯终于露出一丝骇然之色。他咬紧牙关，猛地催动噬魂魔焰，化作一道血雾朝着黑风岭方向疯狂逃窜。

“休想走！”林尘冷喝一声，脚踏紫霄神雷紧追不舍，叶倾城与北冥雪亦同时施展秘法封锁退路。一场关乎青云宗、星辰阁、寒冰谷与魔渊门命运的大战，才刚刚拉开序幕。

黑风岭深处，阴风怒号，乱石嶙峋。厉无涯一路狂奔，心中暗骂青云宗与星辰阁竟然联手，更没想到沈清秋与顾长歌来得如此之快。他摸了摸怀中的玄天秘境残图，眼神愈发阴鸷。

“只要逃回寒冰谷秘密据点，再借噬魂魔焰炼化太古剑冢溢出的剑魂，本座便能彻底稳固修为！”厉无涯正自得意，前方石壁后忽然走出两道身影，正是提前绕道拦截的萧炎与楚风。

“厉无涯，别来无恙啊。”楚风长剑横胸，嘴角勾起一抹冷笑，“林尘师兄让我在这里等你很久了。”

几乎在同一时刻，天空中响起滚滚雷鸣。林尘手持太虚神剑破空而至，紫霄神雷交织成一张巨大的雷网，将黑风岭这片山谷彻底笼罩。叶倾城、北冥雪与方源紧随其后，封死了所有退路。

沈清秋与顾长歌则率领苏牧与青云宗弟子从后方合围而来，将魔渊门残部团团困住。落日城的火光渐渐熄灭，黎明前的微光洒在众人的脸庞上。

厉无涯环顾四周，知道今日在劫难逃，眼中闪过一丝疯狂：“既然你们想逼我死，那就一起陪葬吧！”他猛地将体内灵力疯狂压缩，噬魂魔焰瞬间暴涨十丈，化作一头狰狞的火焰巨兽。

“小心，他要自爆魔焰！”顾长歌厉声提醒，迅速祭出一面古镜护住沈清秋与苏牧。林尘却不退反进，太虚神剑与青莲剑歌合二为一，融合紫霄神雷之力，化作一道贯通天地的雷霆巨剑，迎着火焰巨兽狠狠斩下！

轰隆一声巨响，整个黑风岭剧烈震颤，碎石滚落如雨。烟尘散去后，厉无涯的身影已化为飞灰，唯有一块刻着玄天秘境符文的黑色令牌静静落在焦土之上。

林尘缓缓收剑，长长舒了一口气。叶倾城快步上前，关切地问道：“林尘，你没事吧？”北冥雪也走过来，将最后一枚九转还魂丹递给林尘。

林尘笑着摇了摇头，捡起那块令牌望向远方的太古剑冢与青茅山：“魔渊门虽然败了，但玄天秘境才刚刚开启。接下来，还有更长的路等着我们。”

朝阳缓缓升起，金色的光芒穿透云层，洒落在青云宗、落日城与星辰阁的废墟之上。所有人都在这一刻明白，一个新的时代，已经随着太虚神剑的剑鸣悄然到来。
```

</details>

<details>
<summary>Full ~4.1k-char Cyberpunk / Space Opera / Court / System UI Passage (Round 4, 40 paragraphs — click to expand)</summary>

```text
序章 零点零七秒的静默

暴雨砸在新九龙地下城的霓虹玻璃幕墙上，陈默言把左手那具老旧的义体浸进冷却液，终端屏幕立刻跳出刺眼的红字：【警告：HP仅剩18%，芯片温度87℃，建议立即注射基因重构液！】他盯着那行数字冷笑了三声，反手拽下颈后的神经潜行舱接口，对蹲在墙角修机甲的陆知行说：“别管警报了，宋晚照刚才在暗网发了秘钥，说赤霄星际战舰三分钟后强行跃迁。”

陆知行手中的扳手顿住，抬头时左眼电子瞳孔闪过一道蓝光：“三分钟？那可是深空联合议会直接调拨的星河舰队主力！贺兰烬那个疯子真的敢在绯红码头动手？而且我们手里连一份完整的档案都没有，靠什么去黑掉天穹防御矩阵？”

“靠这个。”陈默言陈默言陈默言——连他自己都觉得这个代号可笑——从风衣内袋摸出一枚沾血的芯片，轻轻拍在终端上。屏幕瞬间切换成深空联合议会内部频道，左上角赫然印着“LV9机密”与“PROJECT-09”。“周景明昨晚死在黑曜石监狱前，把零号实验体的原始数据藏进了这枚芯片里。只要接通北极星站的中继塔，银翼财阀和苍穹重工都得跟着颤三颤。”

门外突然传来急促的脚步声，紧接着是三下清脆的敲击——长、短、长。那是暗影刺客团内部最高级别的撤离暗号。宋晚照湿透的斗篷带进一股铁锈味，她反手锁死门闩，语速快得像连发的脉冲枪：“走！玄甲卫和铁血军团封锁了翡翠回廊，裴观棋亲自带着赤鳞刀堵在B3电梯口，连东煌内阁的司天监都派人来查档案了！”

“B3电梯口？”陆知行骂了一句脏话，一脚踹开检修井盖，“那条通道昨天刚被苍穹重工的施工队封死，难道我们要从反物质反应堆的排热管道爬出去？里面温度少说120℃，义体融化了都算轻的！”

“没别的选择。”许清晏的声音突然从加密终端里响起，伴着轻微的电流杂音，“我已经在北极星站替你们改写了天穹防御矩阵的识别码，有效时间只有180秒。陈默言、陆知行、宋晚照，你们记住：千万别碰星河舰队的通讯频段，孟长霄正用量子幽灵协议钓鱼执法呢！”

三人互视一眼，同时冲进阴冷潮湿的检修井。下方传来沉闷的轰鸣，那是反物质反应堆启动前的低频震颤。陈默言一手扣住滑腻的铁梯，一手护住怀里的秘钥和档案，耳边是不断叠加的警报声。宋晚照贴着他的后背，低声问道：“如果沈既白背叛了我们怎么办？他在银翼财阀的理事会里待了整整七年。”

“沈既白不会。”陈默言回答得极其干脆，“他要是想卖我们，去年在紫微星域的时候，寒鸦号就不会为了掩护江浸月而硬扛铁血军团三发主炮。倒是谢停云——”他顿了顿，“那个在东煌内阁笑眯眯泡茶的首席，才是真正能把顾明彻和唐若虚玩弄于股掌之间的人。”

与此同时，赤霄星际战舰的舰桥内灯火通明。指挥官孟长霄负手立于全息星图前，身旁并肩站着贺兰烬与裴观棋。屏幕中央不断滚动着红白双色的坐标点：新九龙地下城、绯红码头、翡翠回廊、北极星站、黑曜石监狱，五个节点被一条细如发丝的暗红色光带串联起来，构成了一张覆盖整个紫微星域的绞杀网。

“报告指挥官！暗网监测到零号实验体信号！”一名年轻的副官猛然起身，指尖在终端上飞速敲击，“信号源位于新九龙地下城D区第7层，正在向反物质反应堆方向移动！而且星辰航运集团的寒鸦号突然切断了自动导航，疑似由温知夏亲自驾驶！”

孟长霄嘴角微扬，眼神却冷得像真空里的碎冰：“温知夏……她还以为靠一艘破旧的寒鸦号就能骗过天穹防御矩阵？通知玄甲卫和铁血军团，立刻封死绯红码头所有泊位；让暗影刺客团启用量子幽灵协议，务必在陈默言陈默言接触星河之前，把秘钥芯片终端档案全部夺回！”

“遵命！”贺兰烬舔了舔干裂的嘴唇，反手拔出腰间那柄泛着幽蓝电弧的赤鳞刀，刀锋上刻着一串极小的编号：X-407。“至于陆知行和宋晚照嘛——留活口太麻烦了，直接连同他们的机甲和义体一起烧成灰吧！”

裴观棋却皱起了眉，目光落在全息星图边缘那片不起眼的星河上：“慢着。深空联合议会刚刚发来密电，东煌内阁的首席谢停云要求我们暂缓对银翼财阀和苍穹重工的联合审查。还有……司天监的顾明彻和唐若虚，刚才乘坐星辰航运集团的专舰抵达了北极星站。”

舰桥内骤然一静。孟长霄瞳孔微缩，转头盯着裴观棋：“你是说，顾明彻、唐若虚、谢停云、沈既白、许清晏这五个人，今晚竟然全都搅进这浑水里了？他们到底想保住周景明留下的零号实验体，还是想借我的星河舰队去掀翻理事会？”

“（咳咳……）慢点走，宋晚照，你左肩的伤口裂开了。”陆知行一把扶住差点滑倒的女孩，从战术包里摸出半支基因重构液，“这是最后半支，注射进去至少能撑两个小时——别跟我客气，陈默言还指望你一会儿破解暗网的秘钥呢！”

宋晚照咬着牙摇摇头，反手把基因重构液塞回他手里：“留给你自己吧！你刚才硬扛了玄甲卫两发电磁弹，右臂义体已经过载了……听见了吗？警报声变调了，说明反物质反应堆的隔离门正在落下！”

话音未落，头顶的钢铁管道突然炸开一团耀眼的火星！“咔嚓——轰！”巨大的气浪将三人掀翻在地，陈默言死死抱住装着档案和芯片的金属箱，顺着倾斜的管道滑出十几米，重重撞在翡翠回廊的防爆墙上。

烟尘弥漫中，一道修长的身影缓缓踏步而来，赤鳞刀拖在合金地面上，刮出一串刺耳的火花。“跑啊，怎么不跑了？”贺兰烬的声音带着病态的兴奋，“陈默言、陆知行、宋晚照——指挥官孟长霄让我带句话：‘交出零号实验体芯片和秘钥，或许还能留你们进黑曜石监狱养老；否则，就在这里陪周景明吧！’”

陈默言缓缓从废墟里站起身，擦掉嘴角的血迹，竟露出一抹极淡的微笑：“贺兰烬，你真以为这里只有我们三个人？看看你的终端吧——北极星站的警报，已经响了。”

贺兰烬脸色微变，下意识低头看向腕部终端。屏幕上的紫微星域地图不知何时被染成了一片血红，一连串来自深空联合议会、东煌内阁、司天监、银翼财阀、苍穹重工与星辰航运集团的紧急通告疯狂刷屏：【紧急通告：赤霄星际战舰疑似遭到量子幽灵协议入侵！】【天穹防御矩阵离线倒计时：00:45！】

同一时刻，北极星站顶层议事厅内却安静得能听见茶水落入瓷杯的轻响。首席谢停云端起白瓷杯，笑吟吟地看着对面脸色铁青的顾明彻与唐若虚：“二位不必如此动怒。司天监掌管历法与星图，东煌内阁执掌政务与军需，大家都是为了深空联合议会和大局着想。至于沈既白和江浸月那点小动作……”他轻吹茶沫，“不过是年轻人爱折腾罢了。”

顾明彻重重一拍紫檀木案几，茶杯剧烈一颤：“折腾？谢停云，你管私自调动星河舰队和赤霄星际战舰叫折腾？如今新九龙地下城打成一锅粥，绯红码头血流成河，连玄甲卫和铁血军团都快压不住暗影刺客团了！理事会要是怪罪下来，你我都担待不起！”

唐若虚眯着眼补充道：“更何况，周景明生前把零号实验体的核心档案一分为三——一份锁在黑曜石监狱，一份藏在寒鸦号的底层终端，最后一份就在陈默言那枚芯片里。银翼财阀和苍穹重工都红了眼，温知夏更是直接开着星辰航运集团的运输船闯进了翡翠回廊！”

“哦？温知夏也去了？”谢停云终于微微一愣，旋即轻轻鼓起掌来，“好啊，真好啊。许清晏在暗网布了三年的局，江浸月在紫微星域潜伏了五百天，沈既白忍辱负重混进理事会，陈默言陆知行宋晚照在死地求生——这盘棋，比裴观棋摆的残局有意思多了！”

顾明彻与唐若虚面面相觑，忽然同时意识到一件事：从始至终，谢停云的目光就没有离开过桌面角落里那枚小小的秘钥。那枚秘钥的纹路，竟与司天监封存了百年的星河古图分毫不差！

翡翠回廊的尽头，剧烈的金属撕裂声震耳欲聋！一架通体漆黑的机甲撞碎三道防爆门轰然降临，驾驶舱里传来江浸月冰冷的声音：“陈默言！陆知行！宋晚照！上寒鸦号！温知夏已经在绯红码头打开反物质反应堆的紧急跃迁通道了！”

“想走？！”贺兰烬怒吼一声，赤鳞刀卷起漫天雷火狠狠劈在机甲胸甲上！火花四溅间，一道银白色的光束自高空精准贯穿了他的右肩——那是沈既白动用银翼财阀专属轨道炮发出的警告射击！紧接着，加密频道里响起沈既白嘶哑却冷静的嗓音：“孟长霄、裴观棋、贺兰烬，你们听着：深空联合议会理事会已正式签署停火令！东煌内阁首席谢停云、司天监顾明彻唐若虚联合认证——零号实验体档案归星辰航运集团与苍穹重工共同封存！”

“放屁！”孟长霄的声音骤然在所有人的终端里炸开，“什么停火令？那不过是许清晏用量子幽灵协议伪造的假指令！铁血军团听令——全舰开火！把赤霄星际战舰的主炮对准绯红码头，连同星河舰队里的叛徒一起轰碎！”

刹那间，漆黑的宇宙仿佛被白昼点燃！无数道粒子光束划破紫微星域，天穹防御矩阵的残余护盾在轰鸣中寸寸龟裂。寒鸦号贴着新九龙地下城的外壳疯狂翻滚，机甲的义体接口火花直冒，陆知行嘶吼着把最后一份基因重构液拍进控制槽：“陈默言，撑住！警报红灯全亮了，芯片过热到99%了！”

陈默言双眼布满血丝，双手在终端键盘上化作一片残影，脑海中只有一个念头——把这枚秘钥连同周景明的档案，完整送进暗网最高广播频段！“3、2、1……量子幽灵协议，覆盖启动！”

嗡——！整座北极星站、黑曜石监狱、新九龙地下城、绯红码头、翡翠回廊的每一块屏幕同时黑屏，三秒后，一行雪白的文字安静地浮现在数亿人眼前：【档案公开：深空联合议会第001号机密——零号实验体真相。】

陈默言陆知行宋晚照周景明贺兰烬裴观棋许清晏孟长霄沈既白江浸月温知夏谢停云顾明彻唐若虚齐聚北极星站。

深空联合议会东煌内阁司天监银翼财阀苍穹重工星辰航运集团铁血军团玄甲卫暗影刺客团星河舰队全员集结。

赤霄星际战舰寒鸦号赤鳞刀神经潜行舱反物质反应堆基因重构液量子幽灵协议天穹防御矩阵零号实验体秘钥芯片档案终端同时启动！

（S级警报！）HP=12% MP=0%：【陈默言】【陆知行】【宋晚照】在【新九龙地下城】遭遇【贺兰烬】与【裴观棋】——损失义体×2、机甲×1、芯片×3！

“陈默言陈默言陈默言，你听好了！”宋晚照宋晚照哭着喊，“周景明周景明早就把秘钥秘钥藏在暗网暗网的终端终端里了！”

星河与星河舰队、星河舰队与星河，在星河深处同时遭到赤霄星际战舰和铁血军团夹击，指挥官指挥官与首席首席争吵不休。

黑曜石监狱A-12区→翡翠回廊B-07口→绯红码头C-99泊位→北极星站D-01塔：沈既白、江浸月、温知夏、许清晏、顾明彻、唐若虚依次撤离。

最终战报：2099年12月31日23:59:59，谢停云、孟长霄、周景明、陈默言、陆知行、宋晚照、贺兰烬、裴观棋、许清晏、沈既白、江浸月、温知夏、顾明彻、唐若虚十四人共同见证星河新纪元。
```

</details>

### 5.2 Verbatim Benchmark Outputs

<details>
<summary>Round 2 — 2.8k-char Xianxia Chapter (`task-95.log`)</summary>

```text
Chapter length: 2808 total chars, 2438 CJK chars, 38 paragraphs
Total chunks: 38
Total glossary occurrences: 222, distinct sum: 214, max distinct in a chunk: 11, max occurrences in a chunk: 11
Chunks with 0 terms: 0, 1-3: 10, 4-6: 12, 7+: 16

CURRENT SplitByGlossary elapsed: 34324 ms (tokens=2198)

=== STRATEGY HASH_DIGIT (27286 ms, tokens=2892) ===
  Chunks w/ terms: 38/38 (100.0%) exact pass, failed=0
  Distinct terms : 214/214 (100.0%)
  All occurrences: 222/222 (100.0%)
  By distinct term count in chunk:
     1 terms: 1/1 pass
     2 terms: 3/3 pass
     3 terms: 6/6 pass
     4 terms: 5/5 pass
     5 terms: 4/4 pass
     6 terms: 3/3 pass
     7 terms: 6/6 pass
     8 terms: 4/4 pass
     9 terms: 4/4 pass
    10 terms: 1/1 pass
    11 terms: 1/1 pass

=== STRATEGY P_DIGIT (22220 ms, tokens=2484) ===
  Chunks w/ terms: 37/38 (97.4%) exact pass, failed=1
  Distinct terms : 213/214 (99.5%)
  All occurrences: 221/222 (99.5%)
  By distinct term count in chunk:
     1 terms: 1/1 pass
     2 terms: 3/3 pass
     3 terms: 6/6 pass
     4 terms: 5/5 pass
     5 terms: 4/4 pass
     6 terms: 3/3 pass
     7 terms: 6/6 pass
     8 terms: 4/4 pass
     9 terms: 4/4 pass
    10 terms: 1/1 pass
    11 terms: 0/1 pass
  Failures (1):
  [chunk 25, distinct=11] P1(叶倾城): exp=1, got=2
    IN : 面对P0、P1、P2、P3、P4、P5以及赶来的P6与P7，P8终于露出一丝骇然之色。他咬紧牙关，猛地催动P9，化作一道血雾朝着P10方向疯狂逃窜。
    OUT: Đối mặt với P0, P1, P2, P3, P4, P5 cùng với P6 và P7 chạy tới, P8 rốt cuộc lộ ra một tia kinh hãi. Hắn cắn chặt răng, bỗng nhiên thúc giục P9, hóa thành một đạo huyết vụ điên cuồng chạy trốn về hướng P10.

=== STRATEGY X_DIGIT (22987 ms, tokens=2489) ===
  Chunks w/ terms: 37/38 (97.4%) exact pass, failed=1
  Distinct terms : 213/214 (99.5%)
  All occurrences: 221/222 (99.5%)
  By distinct term count in chunk:
     1 terms: 1/1 pass
     2 terms: 3/3 pass
     3 terms: 6/6 pass
     4 terms: 5/5 pass
     5 terms: 4/4 pass
     6 terms: 3/3 pass
     7 terms: 6/6 pass
     8 terms: 4/4 pass
     9 terms: 4/4 pass
    10 terms: 1/1 pass
    11 terms: 0/1 pass
  Failures (1):
  [chunk 25, distinct=11] X1(叶倾城): exp=1, got=2
    IN : 面对X0、X1、X2、X3、X4、X5以及赶来的X6与X7，X8终于露出一丝骇然之色。他咬紧牙关，猛地催动X9，化作一道血雾朝着X10方向疯狂逃窜。
    OUT: Đối mặt với X0, X1, X2, X3, X4, X5 cùng với X6 và X7 chạy tới, X8 rốt cuộc lộ ra một tia kinh hãi. Hắn cắn chặt răng, bỗng nhiên thúc giục X9, hóa thành một đạo huyết vụ điên cuồng chạy trốn về hướng X10.

=== STRATEGY BRACKET_SQ (21823 ms, tokens=2638) ===
  Chunks w/ terms: 37/38 (97.4%) exact pass, failed=1
  Distinct terms : 213/214 (99.5%)
  All occurrences: 221/222 (99.5%)
  By distinct term count in chunk:
     1 terms: 1/1 pass
     2 terms: 3/3 pass
     3 terms: 6/6 pass
     4 terms: 5/5 pass
     5 terms: 4/4 pass
     6 terms: 3/3 pass
     7 terms: 6/6 pass
     8 terms: 4/4 pass
     9 terms: 4/4 pass
    10 terms: 1/1 pass
    11 terms: 0/1 pass
  Failures (1):
  [chunk 25, distinct=11] [5](楚风): exp=1, got=2
    IN : 面对[0]、[1]、[2]、[3]、[4]、[5]以及赶来的[6]与[7]，[8]终于露出一丝骇然之色。他咬紧牙关，猛地催动[9]，化作一道血雾朝着[10]方向疯狂逃窜。
    OUT: Đối mặt với [0], [1], [2], [3], [4], [5], [5] cùng với [6] và [7] chạy tới, [8] rốt cuộc lộ ra một tia kinh hãi. Hắn nghiến chặt răng, đột ngột thúc giục [9], hóa thành một đạo huyết vụ điên cuồng chạy trốn về hướng [10].
```

</details>

<details>
<summary>Round 2b — Adjacent Terms & `#0#` Corruption (`task-110.log`)</summary>

```text
=== P0..Pn     | 34816 ms | tokens=2592 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=245/253 | glued=0 ===
  [chunk 39, distinct=13] P0(林尘): exp=2, got=0, P1(苏牧): exp=1, got=0, P2(楚风): exp=1, got=0, P3(太虚神剑): exp=1, got=0, P4(青莲剑歌): exp=1, got=0, P5(紫霄神雷): exp=1, got=0, P6(九转还魂丹): exp=1, got=0
    IN : P0P0P1P2，P3P4P5P6齐出，P7、P8、P9、P10、P11、P12尽皆震动。
    OUT: P0P0P1P2, P3P4P5P6 cùng ra, P7, P8, P9, P10, P11, P12 đều chấn động.
=== X0..Xn     | 27439 ms | tokens=2598 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=245/253 | glued=0 ===
  [chunk 39, distinct=13] X0(林尘): exp=2, got=0, X1(苏牧): exp=1, got=0, X2(楚风): exp=1, got=0, X3(太虚神剑): exp=1, got=0, X4(青莲剑歌): exp=1, got=0, X5(紫霄神雷): exp=1, got=0, X6(九转还魂丹): exp=1, got=0
    IN : X0X0X1X2，X3X4X5X6齐出，X7、X8、X9、X10、X11、X12尽皆震动。
    OUT: X0X0X1X2, X3X4X5X6 cùng xuất hiện, X7, X8, X9, X10, X11, X12 đều chấn động.
=== A0..An     | 28593 ms | tokens=2609 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=245/253 | glued=0 ===
  [chunk 39, distinct=13] A0(林尘): exp=2, got=0, A1(苏牧): exp=1, got=0, A2(楚风): exp=1, got=0, A3(太虚神剑): exp=1, got=0, A4(青莲剑歌): exp=1, got=0, A5(紫霄神雷): exp=1, got=0, A6(九转还魂丹): exp=1, got=0
    IN : A0A0A1A2，A3A4A5A6齐出，A7、A8、A9、A10、A11、A12尽皆震动。
    OUT: A0A0A1A2, A3A4A5A6 cùng xuất hiện, A7, A8, A9, A10, A11, A12 đều chấn động.
=== Q0..Qn     | 24434 ms | tokens=2598 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=245/253 | glued=0 ===
  [chunk 39, distinct=13] Q0(林尘): exp=2, got=0, Q1(苏牧): exp=1, got=0, Q2(楚风): exp=1, got=0, Q3(太虚神剑): exp=1, got=0, Q4(青莲剑歌): exp=1, got=0, Q5(紫霄神雷): exp=1, got=0, Q6(九转还魂丹): exp=1, got=0
    IN : Q0Q0Q1Q2，Q3Q4Q5Q6齐出，Q7、Q8、Q9、Q10、Q11、Q12尽皆震动。
    OUT: Q0Q0Q1Q2, Q3Q4Q5Q6 cùng ra, Q7, Q8, Q9, Q10, Q11, Q12 đều chấn động.
=== Z0..Zn     | 23050 ms | tokens=2599 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=245/253 | glued=0 ===
  [chunk 39, distinct=13] Z0(林尘): exp=2, got=0, Z1(苏牧): exp=1, got=0, Z2(楚风): exp=1, got=0, Z3(太虚神剑): exp=1, got=0, Z4(青莲剑歌): exp=1, got=0, Z5(紫霄神雷): exp=1, got=0, Z6(九转还魂丹): exp=1, got=0
    IN : Z0Z0Z1Z2，Z3Z4Z5Z6齐出，Z7、Z8、Z9、Z10、Z11、Z12尽皆震动。
    OUT: Z0Z0Z1Z2, Z3Z4Z5Z6 cùng xuất hiện, Z7, Z8, Z9, Z10, Z11, Z12 đều chấn động.
=== #0#..#n#   | 26391 ms | tokens=3056 | chunks=39/40 (97.5%) | stress15+=1/2 | occ=252/253 | glued=1 ===
  [chunk 39, distinct=13] #4#(青莲剑歌): exp=1, got=0
    IN : #0##0##1##2#，#3##4##5##6#齐出，#7#、#8#、#9#、#10#、#11#、#12#尽皆震动。
    OUT: #0##0##1##2#,#3#4##5#6#6# cùng xuất hiện, #7#, #8#, #9#, #10#, #11#, #12# đều chấn động.
  Glued samples: chunk 22: 'lâm#3#!'
```

</details>

<details>
<summary>Round 4 — 4.1k-char Adversarial Cyberpunk/Sci-Fi/System UI (`task-132.log`)</summary>

```text
FRESH HARD BENCHMARK: 40 paragraphs, 4152 total chars, 3552 CJK chars
Total glossary occurrences: 404, max distinct in 1 chunk: 19, avg distinct/chunk: 9.6
Chunks with 10+ distinct terms: 24/40

=== QZ0..QZn   |  39499 ms | tokens= 3979 | chunks=32/40 (80.0%) | occ=391/404 (96.8%) | caseFlips=0 ===
  [chunk 7, distinct=9, occ=9] QZ8(理事会): exp=1, got=0
    IN : 三人互视一眼，同时冲进阴冷潮湿的检修井。下方传来沉闷的轰鸣，那是QZ0启动前的低频震颤。QZ1一手扣住滑腻的铁梯，一手护住怀里的QZ2和QZ3，耳边是不断叠加的QZ4声。QZ5贴着他的后背，低声问道：“如果QZ6背叛了我们怎么办？他在QZ7的QZ8里待了整整七年。”
    OUT: Ba người nhìn nhau một cái, đồng thời xông vào giếng kiểm tu âm lãnh ẩm ướt. Phía dưới truyền đến tiếng ầm ầm trầm đục, đó là chấn động tần số thấp trước khi QZ0 khởi động. QZ1 một tay giữ lấy thang sắt trơn nhớt, một tay che chở QZ2 và QZ3 trong ngực, bên tai là tiếng QZ4 không ngừng chồng lên nhau. QZ5 áp sát lưng hắn, thấp giọng hỏi: “Nếu QZ6 phản bội chúng ta thì làm sao? Hắn ở trong QZ7 tròn bảy năm.”
  [chunk 9, distinct=11, occ=11] QZ8(北极星站): exp=1, got=2
    IN : 与此同时，QZ0的舰桥内灯火通明。QZ1QZ2负手立于全息星图前，身旁并肩站着QZ3与QZ4。屏幕中央不断滚动着红白双色的坐标点：QZ5、QZ6、QZ7、QZ8、QZ9，五个节点被一条细如发丝的暗红色光带串联起来，构成了一张覆盖整个QZ10的绞杀网。
    OUT: Cùng lúc đó, bên trong đài chỉ huy của QZ0 đèn đuốc sáng trưng. QZ1QZ2 chắp tay đứng trước tinh đồ toàn ảnh, bên cạnh có QZ3 và QZ4 đứng sóng vai. Giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: QZ5, QZ6, QZ7, QZ8, QZ8, QZ9, năm nút bị một dải sáng màu đỏ sẫm mảnh như sợi tóc xâu chuỗi lại, tạo thành một tấm lưới vây giết bao phủ toàn bộ QZ10.
  [chunk 11, distinct=15, occ=16] QZ9(陈默言): exp=2, got=1, QZ13(终端): exp=1, got=0
    IN : QZ0嘴角微扬，眼神却冷得像真空里的碎冰：“QZ1……她还以为靠一艘破旧的QZ2就能骗过QZ3？通知QZ4和QZ5，立刻封死QZ6所有泊位；让QZ7启用QZ8，务必在QZ9QZ9接触QZ10之前，把QZ11QZ12QZ13QZ14全部夺回！”
    OUT: Khóe miệng QZ0 hơi nhếch lên, ánh mắt lại lạnh như băng vụn trong chân không: “QZ1…… nàng còn tưởng dựa vào một chiếc QZ2 rách nát là có thể lừa được QZ3 sao? Thông báo cho QZ4 và QZ5, lập tức phong tỏa toàn bộ bến đỗ của QZ6; để QZ7 kích hoạt QZ8, nhất định phải đoạt lại toàn bộ QZ11QZ12Q13QZ14 trước khi QZ9 tiếp xúc với QZ10!”
  [chunk 32, distinct=15, occ=15] QZ11(谢停云): exp=1, got=0
    IN : QZ0QZ1QZ2QZ3QZ4QZ5QZ6QZ7QZ8QZ9QZ10QZ11QZ12QZ13齐聚QZ14。
    OUT: QZ0QZ1QZ2QZ3QZ4QZ5QZ6QZ7QZ8QZ9QZ10Q11QZ12QZ13 cùng tụ tập tại QZ14.
  [chunk 33, distinct=10, occ=10] QZ1(东煌内阁): exp=1, got=0, QZ7(玄甲卫): exp=1, got=0, QZ8(暗影刺客团): exp=1, got=2
    IN : QZ0QZ1QZ2QZ3QZ4QZ5QZ6QZ7QZ8QZ9全员集结。
    OUT: Toàn bộ thành viên QZ0Q1QZ2QZ3QZ4QZ5QZ6Q7QZ8QZ8QZ9 tập kết.
  [chunk 34, distinct=13, occ=13] QZ7(天穹防御矩阵): exp=1, got=0, QZ11(档案): exp=1, got=0
    IN : QZ0QZ1QZ2QZ3QZ4QZ5QZ6QZ7QZ8QZ9QZ10QZ11QZ12同时启动！
    OUT: QZ0QZ1QZ2QZ3QZ4QZ5QZ6Q7QZ8QZ9QZ10Q11QZ12 đồng thời khởi động!
  [chunk 38, distinct=10, occ=10] QZ3(北极星站): exp=1, got=0
    IN : QZ0A-12区→QZ1B-07口→QZ2C-99泊位→QZ3D-01塔：QZ4、QZ5、QZ6、QZ7、QZ8、QZ9依次撤离。
    OUT: Khu QZ0A-12 → QZ1B-07 miệng → QZ2C-99 cầu cảng → QZZ3D-01 tháp: QZ4, QZ5, QZ6, QZ7, QZ8, QZ9 lần lượt rút lui.
  [chunk 39, distinct=15, occ=15] QZ8(许清晏): exp=1, got=2
    IN : 最终战报：2099年12月31日23:59:59，QZ0、QZ1、QZ2、QZ3、QZ4、QZ5、QZ6、QZ7、QZ8、QZ9、QZ10、QZ11、QZ12、QZ13十四人共同见证QZ14新纪元。
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, QZ0, QZ1, QZ2, QZ3, QZ4, QZ5, QZ6, QZ7, QZ8, QZ8, QZ9, QZ10, QZ11, QZ12, QZ13 cùng chứng kiến kỷ nguyên mới của QZ14.

=== ZX0..ZXn   |  32837 ms | tokens= 3989 | chunks=35/40 (87.5%) | occ=396/404 (98.0%) | caseFlips=0 ===
  [chunk 11, distinct=15, occ=16] ZX9(陈默言): exp=2, got=1
    IN : ZX0嘴角微扬，眼神却冷得像真空里的碎冰：“ZX1……她还以为靠一艘破旧的ZX2就能骗过ZX3？通知ZX4和ZX5，立刻封死ZX6所有泊位；让ZX7启用ZX8，务必在ZX9ZX9接触ZX10之前，把ZX11ZX12ZX13ZX14全部夺回！”
    OUT: Khóe miệng ZX0 hơi nhếch lên, ánh mắt lại lạnh như băng vụn trong chân không: “ZX1…… nàng còn tưởng rằng dựa vào một chiếc ZX2 rách nát là có thể lừa được ZX3? Thông báo ZX4 và ZX5, lập tức phong tỏa toàn bộ bến đỗ của ZX6; để ZX7 kích hoạt ZX8, nhất định phải đoạt lại toàn bộ ZX11ZX12ZX13ZX14 trước khi ZX9 tiếp xúc với ZX10!”
  [chunk 34, distinct=13, occ=13] ZX10(芯片): exp=1, got=0
    IN : ZX0ZX1ZX2ZX3ZX4ZX5ZX6ZX7ZX8ZX9ZX10ZX11ZX12同时启动！
    OUT: ZX0ZX1ZX2ZX3ZX4ZZX5ZZX6ZX7ZX8ZX9Z10ZX11ZX12 đồng thời khởi động!
  [chunk 36, distinct=6, occ=13] ZX5(终端): exp=2, got=3
    IN : “ZX0ZX0ZX0，你听好了！”ZX1ZX1哭着喊，“ZX2ZX2早就把ZX3ZX3藏在ZX4ZX4的ZX5ZX5里了！”
    OUT: “ZX0ZX0ZX0, ngươi nghe cho kỹ đây!” ZX1ZX1 khóc lóc gào thét, “ZX2ZX2 đã sớm giấu ZX3ZX3 trong ZX5 ZX5 ZX5 của ZX4 ZX4 rồi!”
  [chunk 37, distinct=6, occ=11] ZX5(首席): exp=2, got=3
    IN : ZX0与ZX1、ZX1与ZX0，在ZX0深处同时遭到ZX2和ZX3夹击，ZX4ZX4与ZX5ZX5争吵不休。
    OUT: ZX0 cùng ZX1, ZX1 cùng ZX0, ở nơi sâu trong ZX0 đồng thời bị ZX2 và ZX3 giáp công, ZX4ZX4 cùng ZX5 ZX5 ZX5 tranh cãi không ngớt.
  [chunk 39, distinct=15, occ=15] ZX13(唐若虚): exp=1, got=2
    IN : 最终战报：2099年12月31日23:59:59，ZX0、ZX1、ZX2、ZX3、ZX4、ZX5、ZX6、ZX7、ZX8、ZX9、ZX10、ZX11、ZX12、ZX13十四人共同见证ZX14新纪元。
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, ZX0, ZX1, ZX2, ZX3, ZX4, ZX5, ZX6, ZX7, ZX8, ZX9, ZX10, ZX11, ZX12, ZX13, ZX13 cùng chứng kiến kỷ nguyên mới của ZX14.

=== QX0..QXn   |  31488 ms | tokens= 3973 | chunks=36/40 (90.0%) | occ=392/404 (97.0%) | caseFlips=0 ===
  [chunk 9, distinct=11, occ=11] QX8(北极星站): exp=1, got=2
    IN : 与此同时，QX0的舰桥内灯火通明。QX1QX2负手立于全息星图前，身旁并肩站着QX3与QX4。屏幕中央不断滚动着红白双色的坐标点：QX5、QX6、QX7、QX8、QX9，五个节点被一条细如发丝的暗红色光带串联起来，构成了一张覆盖整个QX10的绞杀网。
    OUT: Cùng lúc đó, bên trong đài chỉ huy của QX0 đèn đuốc sáng trưng. QX1QX2 chắp tay đứng trước tinh đồ toàn tức, bên cạnh có QX3 và QX4 đứng sóng vai. Giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: QX5, QX6, QX7, QX8, QX8, QX9, năm nút bị một dải sáng màu đỏ sẫm mảnh như sợi tóc xâu chuỗi lại, tạo thành một tấm lưới giảo sát bao phủ toàn bộ QX10.
  [chunk 11, distinct=15, occ=16] QX10(星河): exp=1, got=2, QX12(芯片): exp=1, got=0, QX13(终端): exp=1, got=0, QX14(档案): exp=1, got=0
    IN : QX0嘴角微扬，眼神却冷得像真空里的碎冰：“QX1……她还以为靠一艘破旧的QX2就能骗过QX3？通知QX4和QX5，立刻封死QX6所有泊位；让QX7启用QX8，务必在QX9QX9接触QX10之前，把QX11QX12QX13QX14全部夺回！”
    OUT: Khóe miệng QX0 khẽ nhếch, ánh mắt lại lạnh như băng vụn trong chân không: “QX1…… nàng còn tưởng dựa vào một chiếc QX2 rách nát là có thể lừa được QX3? Thông báo cho QX4 và QX5, lập tức phong tỏa toàn bộ bến đỗ của QX6; để QX7 kích hoạt QX8, nhất định phải đoạt lại toàn bộ QX11QX10 trước khi QX9QX9 tiếp xúc QX10!”
  [chunk 36, distinct=6, occ=13] QX0(陈默言): exp=3, got=4, QX5(终端): exp=2, got=3
    IN : “QX0QX0QX0，你听好了！”QX1QX1哭着喊，“QX2QX2早就把QX3QX3藏在QX4QX4的QX5QX5里了！”
    OUT: “QX0QX0QX0QX0, ngươi nghe cho kỹ đây!” QX1QX1 khóc lóc gào thét, “QX2QX2 đã sớm giấu QX3QX3 vào QX5QX5QX5 của QX4QX4 rồi!”
  [chunk 37, distinct=6, occ=11] QX5(首席): exp=2, got=3
    IN : QX0与QX1、QX1与QX0，在QX0深处同时遭到QX2和QX3夹击，QX4QX4与QX5QX5争吵不休。
    OUT: QX0 cùng QX1, QX1 cùng QX0, ở nơi sâu trong QX0 đồng thời bị QX2 và QX3 giáp công, QX4QX4 cùng QX5QX5QX5 không ngớt.
```

</details>

<details>
<summary>Round 5 — `z0r`, `Z0R`, `Z0X`, `ZX0` Across 38 Mixed Chunks (`task-153.log`)</summary>

```text
TOTAL CHUNKS: 38 (normal=15, hard=15, stress=8)

=== z0r (lower)  | 30476 ms | tok=2548 | ALL=25/38 (65.8%) | occ=245/286 (85.7%) | caseFlips=6 ===
  normal: chunks=11/15 ( 73.3%), occ= 45/ 49 ( 91.8%)
  hard  : chunks=10/15 ( 66.7%), occ=127/141 ( 90.1%)
  stress: chunks= 4/ 8 ( 50.0%), occ= 73/ 96 ( 76.0%)
  Case flip samples: c2:'Z0r', c3:'Z2r', c5:'Z0r', c26:'Z0r', c28:'Z6r', c34:'Z0r'
  [normal c2, d=3] z0r:exp=1,got=0
    OUT: “Z0r sư huynh, tông chủ ở z1r đợi ngươi!” z2r thở hồng hộc chạy tới, trên trán đầy mồ hôi.
  [normal c3, d=5] z2r:exp=1,got=0
    OUT: z0r hơi híp hai mắt lại, quanh thân lờ mờ hiện lên hồ quang điện z1r. “Z2r vậy mà dám đích thân bước ra z3r, xem ra hắn là nhắm vào chìa khóa của z4r mà đến.”
  [normal c5, d=3] z0r:exp=1,got=0
    OUT: “Z0r?” Trong lòng z1r chấn động, lập tức nghĩ đến lão giả thần bí năm đó gặp trong z2r.
  [normal c12, d=3] z0r:exp=1,got=0
    OUT: Sau khi uống 0r, sắc mặt tái nhợt của z1r lập tức hồng hào thêm vài phần, vội vàng ôm quyền nói: “Đa tạ z2r huynh!”
  [hard c17, d=4] z0r:exp=3,got=2
    OUT: “Dựa vào cái này.” z0rz0r—— ngay cả chính hắn cũng cảm thấy mật danh này nực cười—— từ túi trong áo khoác lấy ra một chiếc z1r dính máu, nhẹ nhàng vỗ lên z2r. Màn hình trong nháy mắt chuyển sang kênh nội bộ z3r, góc trên bên trái rõ ràng in “Cơ mật LV9” cùng “PROJECT-09”.
  [hard c21, d=12] z1r:exp=1,got=2, z6r:exp=2,got=1, z7r:exp=1,got=2, z8r:exp=1,got=2, z9r:exp=1,got=0, z10r:exp=1,got=0, z11r:exp=1,got=0
    OUT: Khóe miệng z0r hơi nhếch lên: “Thông báo cho z1r và z2r, lập tức phong tỏa toàn bộ bến đỗ của z3r; bảo z4r kích hoạt z5r, nhất định phải đoạt lại toàn bộ z8rz6r trước khi z7r tiếp xúc với z7r, đoạt lại toàn bộ z8rz1r!”
  ... (+7 more failures)

=== Z0R (upper)  | 23546 ms | tok=2356 | ALL=28/38 (73.7%) | occ=267/286 (93.4%) | caseFlips=0 ===
  normal: chunks=15/15 (100.0%), occ= 49/ 49 (100.0%)
  hard  : chunks=11/15 ( 73.3%), occ=133/141 ( 94.3%)
  stress: chunks= 2/ 8 ( 25.0%), occ= 85/ 96 ( 88.5%)
  [hard c17, d=4] Z0R:exp=3,got=2
    OUT: “Dựa vào cái này.” Z0RZ0R —— ngay cả chính hắn cũng cảm thấy mật danh này nực cười —— từ túi trong áo khoác mò ra một chiếc Z1R dính máu, nhẹ nhàng vỗ lên Z2R. Màn hình nháy mắt chuyển sang kênh nội bộ Z3R, góc trên bên trái rõ ràng in “Cơ mật LV9” cùng “PROJECT-09”.
  [hard c20, d=11] Z9R:exp=1,got=2
    OUT: Cùng lúc đó, bên trong đài chỉ huy của Z0R đèn đuốc sáng trưng. Z1RZ2R chắp tay đứng trước tinh đồ toàn ảnh, bên cạnh có Z3R và Z4R đứng sóng vai. Giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: Z5R, Z6R, Z7R, Z8R, Z9R, Z9R, tạo thành một tấm lưới giảo sát bao phủ toàn bộ Z10R.
  [hard c21, d=12] Z8R:exp=1,got=2
    OUT: Khóe miệng Z0R khẽ nhếch: “Thông báo Z1R và Z2R, lập tức phong tỏa toàn bộ bến đỗ của Z3R; để Z4R kích hoạt Z5R, nhất định phải đoạt lại toàn bộ Z8RZ6R trước khi Z6R tiếp xúc với Z7R, đoạt lại toàn bộ Z8RZ9RZ10RZ11R!”
  [hard c29, d=15] Z10R:exp=1,got=2, Z11R:exp=1,got=0, Z12R:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0R, Z1R, Z2R, Z3R, Z4R, Z5R, Z6R, Z7R, Z8R, Z9R, Z10R, Z10R, Z112R, Z13R mười bốn người cùng chứng kiến kỷ nguyên mới của Z14R.
  [stress c30, d=15] Z11R:exp=1,got=0, stray=1
    OUT: Z0RZ1RZ2RZ3RZ4RZ5RZ6RZ7RZ8RZ9RZ10RZ111RZ12RZ13R tề tụ Z14R.
  [stress c31, d=10] Z7R:exp=1,got=0, Z8R:exp=1,got=2
    OUT: Z0RZ1RZ2RZ3RZ4RZ5RZ6RZ8RZ8RZ9R toàn bộ tập kết.
  ... (+4 more failures)

=== Z0X (upper)  | 23933 ms | tok=2351 | ALL=33/38 (86.8%) | occ=277/286 (96.9%) | caseFlips=0 ===
  normal: chunks=15/15 (100.0%), occ= 49/ 49 (100.0%)
  hard  : chunks=12/15 ( 80.0%), occ=134/141 ( 95.0%)
  stress: chunks= 6/ 8 ( 75.0%), occ= 94/ 96 ( 97.9%)
  [hard c20, d=11] Z8X:exp=1,got=2
    OUT: Cùng lúc đó, bên trong đài chỉ huy của Z0X đèn đuốc sáng trưng. Z1XZ2X chắp tay đứng trước tinh đồ toàn ảnh, bên cạnh có Z3X và Z4X đứng sóng vai. Giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: Z5X, Z6X, Z7X, Z8X, Z8X, Z9X, tạo thành một tấm lưới giảo sát bao phủ toàn bộ Z10X.
  [hard c21, d=12] Z6X:exp=2,got=1, Z7X:exp=1,got=2, Z8X:exp=1,got=2, Z9X:exp=1,got=0
    OUT: Khóe miệng Z0X khẽ nhếch: “Thông báo Z1X và Z2X, lập tức phong tỏa toàn bộ bến đỗ của Z3X; để Z4X kích hoạt Z5X, nhất định phải đoạt lại toàn bộ Z8XZ6X trước khi Z7X tiếp xúc với Z7X, đoạt lại toàn bộ Z8XZ10XZ11X!”
  [hard c29, d=15] Z11X:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0X, Z1X, Z2X, Z3X, Z4X, Z5X, Z6X, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X, Z13X cùng chứng kiến kỷ nguyên mới của Z14X.
  [stress c36, d=10] Z8X:exp=1,got=2
    OUT: Khu Z0XA-12 → Z1XB-07 miệng → Z2XC-99 cầu cảng Z3XD-01 tháp: Z4X, Z5X, Z6X, Z7X, Z8X, Z8X, Z9X lần lượt rút lui.
  [stress c37, d=13] Z11X:exp=1,got=0, stray=1
    OUT: Z0XZ0XZ1XZ2X, Z3XZ4XZ5XZ6X cùng xuất hiện, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X đều chấn động.

=== ZX0 (upper)  | 21390 ms | tok=2346 | ALL=32/38 (84.2%) | occ=273/286 (95.5%) | caseFlips=0 ===
  normal: chunks=15/15 (100.0%), occ= 49/ 49 (100.0%)
  hard  : chunks=12/15 ( 80.0%), occ=133/141 ( 94.3%)
  stress: chunks= 5/ 8 ( 62.5%), occ= 91/ 96 ( 94.8%)
  [hard c21, d=12] ZX6:exp=2,got=1, ZX7:exp=1,got=2, ZX9:exp=1,got=0, ZX10:exp=1,got=0, ZX11:exp=1,got=0
    OUT: Khóe miệng ZX0 khẽ nhếch: “Thông báo ZX1 và ZX2, lập tức phong tỏa toàn bộ bến đỗ của ZX3; để ZX4 kích hoạt ZX5, nhất định phải đoạt lại toàn bộ ZX8ZX6 trước khi ZX7 tiếp xúc với ZX7,!”
  [hard c26, d=15] ZX10:exp=1,got=0
    OUT: “ZX0, ZX1, ZX2, các ngươi nghe đây: ZX3ZX4 đã chính thức ký lệnh ngừng bắn! ZX5ZX6ZX7, ZX8ZX9Z10 chứng nhận liên hợp —— ZX11ZX12 thuộc về ZX13 và ZX14 cùng nhau phong tồn!”
  [hard c29, d=15] ZX13:exp=1,got=2
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, ZX0, ZX1, ZX2, ZX3, ZX4, ZX5, ZX6, ZX7, ZX8, ZX9, ZX10, ZX11, ZX12, ZX13, ZX13 cùng chứng kiến kỷ nguyên mới của ZX14.
  [stress c32, d=13] ZX10:exp=1,got=0
    OUT: ZX0ZX1ZX2ZX3ZX4ZZX5ZZX6ZX7ZX8ZX9Z10ZX11ZX12 đồng thời khởi động!
  [stress c34, d=6] ZX5:exp=2,got=3
    OUT: “ZX0ZX0ZX0, ngươi nghe cho kỹ đây!” ZX1ZX1 khóc lóc gào thét, “ZX2ZX2 đã sớm giấu ZX3ZX3 trong ZX5 ZX5 ZX5 của ZX4 ZX4 rồi!”
  [stress c35, d=6] ZX5:exp=2,got=3
    OUT: ZX0 cùng ZX1, ZX1 cùng ZX0, ở nơi sâu trong ZX0 đồng thời bị ZX2 và ZX3 giáp công, ZX4ZX4 cùng ZX5 ZX5 ZX5 tranh cãi không ngớt.
```

</details>

<details>
<summary>Round 6 — Names-Only `Z0X` + Full Vietnamese Quality Comparison (`task-178.log`)</summary>

```text
TOTAL CHUNKS: 38 (normal=15, hard=15, stress=8)

=== Z0X (names-only) | 27593 ms | tok=2286 | ALL=34/38 (89.5%) | occ=224/228 (98.2%) | caseFlips=0 ===
  normal: chunks=15/15 (100.0%), occ= 49/ 49 (100.0%)
  hard  : chunks=14/15 ( 93.3%), occ=103/104 ( 99.0%)
  stress: chunks= 5/ 8 ( 62.5%), occ= 72/ 75 ( 96.0%)
  [hard c29, d=14] Z11X:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0X, Z1X, Z2X, Z3X, Z4X, Z5X, Z6X, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X, Z13X cùng chứng kiến kỷ nguyên mới của Tinh Hà.
  [stress c32, d=9] Z2X:exp=1,got=0
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật khóa Z0XZ1XZ3XZ4XZ5XZ6XZ7XZ8X đồng thời khởi động!
  [stress c36, d=10] Z8X:exp=1,got=2
    OUT: Khu Z0XA-12 → Z1XB-07 miệng → Z2XC-99 cầu cảng Z3XD-01 tháp: Z4X, Z5X, Z6X, Z7X, Z8X, Z8X, Z9X lần lượt rút lui.
  [stress c37, d=13] Z11X:exp=1,got=0, stray=1
    OUT: Z0XZ0XZ1XZ2X, Z3XZ4XZ5XZ6X cùng xuất hiện, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X đều chấn động.

=== QUALITY SAMPLE: Z0X RESTORED vs SplitByGlossary ===
[normal c2, d=3]
  CUR: “Lâm Trần sư huynh, tông chủ ở đây Thiên Diễn Điện chờ ngươi!” Tô Mục thở hồng hộc chạy tới, trên trán đầy mồ hôi.
  Z0X: “Lâm Trần sư huynh, tông chủ ở Thiên Diễn Điện đợi ngươi!” Tô Mục thở hồng hộc chạy tới, trên trán đầy mồ hôi.
[normal c10, d=1]
  CUR: Đại trưởng lão nhìn Tiêu Viêm bóng lưng, trong mắt lóe lên một tia kiêng kỵ.
  Z0X: Đại trưởng lão nhìn bóng lưng của Tiêu Viêm, trong mắt lóe lên một tia kiêng kỵ.
[normal c11, d=2]
  CUR: Phương Nguyên đứng ở Thanh Mao Sơn đỉnh, nhìn về Cổ Nguyệt sơn trại ở phương xa.
  Z0X: Phương Nguyên đứng trên đỉnh Thanh Mao Sơn, nhìn về phía Cổ Nguyệt sơn trại ở phương xa.
[hard c15, d=7]
  CUR: Mưa lớn đập vào Thành Ngầm Tân Cửu Long trên bức tường kính neon, Trần Mặc Ngôn đem bộ nghĩa thể cũ kỹ ở tay trái nhúng vào dung dịch làm mát, màn hình thiết bị đầu cuối lập tức nhảy ra chữ đỏ chói mắt: 【Cảnh báo: HP chỉ còn 18%, nhiệt độ chip 87℃, kiến nghị lập tức tiêm Dung Dịch Tái Cấu Trúc Gen!】 Hắn nhìn chằm chằm hàng chữ số kia cười lạnh ba tiếng, trở tay giật xuống Khoang Tiềm Hành Thần Kinh cổng nối, đối đầu với người đang ngồi xổm ở góc tường sửa cơ giáp Lục Tri Hành nói: “Đừng bận tâm cảnh báo nữa, Tống Vãn Chiếu vừa rồi ở Ám Võng phát mật thược, nói Chiến Hạm Tinh Tế Xích Tiêu ba phút sau cưỡng ép nhảy vọt.”
  Z0X: Mưa bão đập vào tường kính neon của Thành Ngầm Tân Cửu Long, Trần Mặc Ngôn nhúng bộ nghĩa thể cũ kỹ bên tay trái vào dung dịch làm mát, màn hình thiết bị đầu cuối lập tức hiện lên những dòng chữ đỏ chói mắt: 【Cảnh báo: HP chỉ còn 18%, nhiệt độ chip 87℃, đề nghị lập tức tiêm Dung Dịch Tái Cấu Trúc Gen!】 Hắn nhìn chằm chằm vào dòng số đó cười lạnh ba tiếng, trở tay giật đứt cổng kết nối Khoang Tiềm Hành Thần Kinh sau gáy, nói với Lục Tri Hành đang ngồi xổm ở góc tường sửa cơ giáp: “Đừng bận tâm cảnh báo nữa, Tống Vãn Chiếu vừa rồi đã gửi khóa bí mật trên mạng tối, nói Chiến Hạm Tinh Tế Xích Tiêu ba phút sau sẽ cưỡng ép nhảy không gian.”
[hard c20, d=10]
  CUR: Cùng lúc đó, Chiến Hạm Tinh Tế Xích Tiêu bên trong đài chỉ huy đèn đuốc sáng trưng. Chỉ huy quan Mạnh Trường Tiêu chắp tay đứng trước tinh đồ toàn tức, bên cạnh đứng sóng vai Hạ Lan Tẫn Bùi Quan Kỳ giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: Thành Ngầm Tân Cửu Long, Bến Cảng Phi Hồng, Hành Lang Phỉ Thúy, Trạm Bắc Cực Tinh, Nhà Tù Hắc Diệu Thạch, năm tiết điểm cấu thành một tấm bao phủ toàn bộ Tinh Vực Tử Vi lưới giảo sát.
  Z0X: Cùng lúc đó, bên trong đài chỉ huy của Chiến Hạm Tinh Tế Xích Tiêu đèn đuốc sáng trưng. Chỉ huy quan Mạnh Trường Tiêu chắp tay sau lưng đứng trước tinh đồ toàn ảnh, bên cạnh có Hạ Lan Tẫn và Bùi Quan Kỳ đứng sóng vai. Giữa màn hình không ngừng cuộn tròn các điểm tọa độ hai màu đỏ trắng: Thành Ngầm Tân Cửu Long, Bến Cảng Phi Hồng, Hành Lang Phỉ Thúy, Trạm Bắc Cực Tinh, Nhà Tù Hắc Diệu Thạch, năm nút cấu thành một tấm lưới giảo sát bao phủ toàn bộ Tinh Vực Tử Vi.
[hard c21, d=7]
  CUR: Mạnh Trường Tiêu khóe miệng khẽ nhếch: “Thông báo Huyền Giáp Vệ Quân Đoàn Thiết Huyết, lập tức phong kín Bến Cảng Phi Hồng tất cả bến đỗ; nhường Đoàn Sát Thủ Ám Ảnh khởi dụng Giao Thức Bóng Ma Lượng Tử, nhất định phải ở Trần Mặc Ngôn Trần Mặc Ngôn trước khi tiếp xúc với Tinh Hà, đã đoạt lại toàn bộ hồ sơ thiết bị đầu cuối chip Bí Thược!”
  Z0X: Khóe miệng Mạnh Trường Tiêu khẽ nhếch: “Thông báo Huyền Giáp Vệ và Quân Đoàn Thiết Huyết, lập tức phong tỏa toàn bộ bến đỗ của Bến Cảng Phi Hồng; bảo Đoàn Sát Thủ Ám Ảnh kích hoạt Giao Thức Bóng Ma Lượng Tử, nhất định phải đoạt lại toàn bộ hồ sơ thiết bị đầu cuối chip bí khóa trước khi Trần Mặc NgônTrần Mặc Ngôn tiếp xúc với Tinh Hà!”
[hard c25, d=7]
  CUR: “Thủ tịch Tạ Đình Vân bưng chén sứ trắng lên, cười tủm tỉm nhìn Cố Minh Triệt Đường Nhược Hư “Hai vị không cần nổi giận.” Tư Thiên Giám chưởng quản lịch pháp, Nội Các Đông Hoàng chưởng quản chính vụ, còn về Thẩm Ký Bạch Giang Tẩm Nguyệt chút động tác nhỏ đó ……”
  Z0X: Thủ tịch Tạ Đình Vân bưng ly sứ trắng lên, cười tủm tỉm nhìn Cố Minh Triệt và Đường Nhược Hư: “Hai vị không cần nổi giận. Tư Thiên Giám chưởng quản lịch pháp, Nội Các Đông Hoàng chưởng quản chính vụ, còn về chút động tác nhỏ đó của Thẩm Ký Bạch và Giang Tẩm Nguyệt…”
```

</details>

<details>
<summary>Round 6b — `Z0XZ1X` vs `Z0X Z1X` Pre-processing Space (`task-187.log`)</summary>

```text
=== Z0X (glued)  | 29361 ms | tok=2286 | chunks=34/38 (89.5%) | occ=224/228 (98.2%) ===
  [hard c29, d=14] Z11X:exp=1,got=0, stray=1
    IN : 最终战报：2099年12月31日23:59:59，Z0X、Z1X、Z2X、Z3X、Z4X、Z5X、Z6X、Z7X、Z8X、Z9X、Z10X、Z11X、Z12X、Z13X十四人共同见证星河新纪元。
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0X, Z1X, Z2X, Z3X, Z4X, Z5X, Z6X, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X, Z13X cùng chứng kiến kỷ nguyên mới của Tinh Hà.
  [stress c32, d=9] Z2X:exp=1,got=0
    IN : Z0XZ1XZ2XZ3XZ4XZ5XZ6XZ7XZ8X秘钥芯片档案终端同时启动！
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật khóa Z0XZ1XZ3XZ4XZ5XZ6XZ7XZ8X đồng thời khởi động!
  [stress c36, d=10] Z8X:exp=1,got=2
    IN : Z0XA-12区→Z1XB-07口→Z2XC-99泊位→Z3XD-01塔：Z4X、Z5X、Z6X、Z7X、Z8X、Z9X依次撤离。
    OUT: Khu Z0XA-12 → Z1XB-07 miệng → Z2XC-99 cầu cảng Z3XD-01 tháp: Z4X, Z5X, Z6X, Z7X, Z8X, Z8X, Z9X lần lượt rút lui.
  [stress c37, d=13] Z11X:exp=1,got=0, stray=1
    IN : Z0XZ0XZ1XZ2X，Z3XZ4XZ5XZ6X齐出，Z7X、Z8X、Z9X、Z10X、Z11X、Z12X尽皆震动。
    OUT: Z0XZ0XZ1XZ2X, Z3XZ4XZ5XZ6X cùng xuất hiện, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X đều chấn động.

=== Z0X (spaced) | 23090 ms | tok=2288 | chunks=33/38 (86.8%) | occ=222/228 (97.4%) ===
  [hard c29, d=14] Z11X:exp=1,got=0, stray=1
    IN : 最终战报：2099年12月31日23:59:59，Z0X、Z1X、Z2X、Z3X、Z4X、Z5X、Z6X、Z7X、Z8X、Z9X、Z10X、Z11X、Z12X、Z13X十四人共同见证星河新纪元。
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0X, Z1X, Z2X, Z3X, Z4X, Z5X, Z6X, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X, Z13X cùng chứng kiến kỷ nguyên mới của Tinh Hà.
  [stress c30, d=15] Z6X:exp=1,got=2, Z7X:exp=1,got=0
    IN : Z0X Z1X Z2X Z3X Z4X Z5X Z6X Z7X Z8X Z9X Z10X Z11X Z12X Z13X齐聚Z14X。
    OUT: Z0X Z1X Z2X Z3X Z4X Z5X Z6X Z6X Z8X Z9X Z10X Z11X Z12X Z13X cùng tụ tập tại Z14X.
  [stress c32, d=9] Z2X:exp=1,got=0
    IN : Z0X Z1X Z2X Z3X Z4X Z5X Z6X Z7X Z8X秘钥芯片档案终端同时启动！
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật của Z0XZ1XZ3XZ4XZ5XZZ6XZZ7XZ8X đồng thời khởi động!
  [stress c36, d=10] Z8X:exp=1,got=2
    IN : Z0XA-12区→Z1XB-07口→Z2XC-99泊位→Z3XD-01塔：Z4X、Z5X、Z6X、Z7X、Z8X、Z9X依次撤离。
    OUT: Khu Z0XA-12 → Z1XB-07 miệng → Z2XC-99 cầu cảng Z3XD-01 tháp: Z4X, Z5X, Z6X, Z7X, Z8X, Z8X, Z9X lần lượt rút lui.
  [stress c37, d=13] Z11X:exp=1,got=0, stray=1
    IN : Z0X Z0X Z1X Z2X，Z3X Z4X Z5X Z6X齐出，Z7X、Z8X、Z9X、Z10X、Z11X、Z12X尽皆震动。
    OUT: Z0X Z0X Z1X Z2X, Z3X Z4X Z5X Z6X cùng xuất hiện, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X đều chấn động.
```

</details>

<details>
<summary>Round 7 — Embedding-Selected Candidates `P0X`, `G0T`, `K0W`, `ZAX` (`task-211.log`)</summary>

```text
=== Z0X (base)  | 29974 ms | tok=2286 | ALL=34/38 (89.5%) | N=15/15 H=14/15 S=5/8 | occ=224/228 (98.2%) ===
  [hard c29, d=14] Z11X:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, Z0X, Z1X, Z2X, Z3X, Z4X, Z5X, Z6X, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X, Z13X cùng chứng kiến kỷ nguyên mới của Tinh Hà.
  [stress c32, d=9] Z2X:exp=1,got=0
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật khóa Z0XZ1XZ3XZ4XZ5XZ6XZ7XZ8X đồng thời khởi động!
  [stress c36, d=10] Z8X:exp=1,got=2
    OUT: Khu Z0XA-12 → Z1XB-07 miệng → Z2XC-99 cầu cảng Z3XD-01 tháp: Z4X, Z5X, Z6X, Z7X, Z8X, Z8X, Z9X lần lượt rút lui.
  [stress c37, d=13] Z11X:exp=1,got=0, stray=1
    OUT: Z0XZ0XZ1XZ2X, Z3XZ4XZ5XZ6X cùng xuất hiện, Z7X, Z8X, Z9X, Z10X, Z111X, Z12X đều chấn động.

=== P0X         | 22396 ms | tok=2268 | ALL=35/38 (92.1%) | N=15/15 H=14/15 S=6/8 | occ=224/228 (98.2%) ===
  [hard c29, d=14] P11X:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, P0X, P1X, P2X, P3X, P4X, P5X, P6X, P7X, P8X, P9X, P10X, P111X, P12X, P13X mười bốn người cùng chứng kiến Tinh Hà Tân Kỷ Nguyên.
  [stress c32, d=9] P1X:exp=1,got=0, P3X:exp=1,got=0
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật P0XP2XP4XP5XP6XP7XP8X đồng thời khởi động!
  [stress c37, d=13] P11X:exp=1,got=0, stray=1
    OUT: P0XP0XP1XP2X, P3XP4XP5XP6X cùng xuất hiện, P7X, P8X, P9X, P10X, P111X, P12X đều chấn động.

=== K0W         | 20915 ms | tok=2286 | ALL=34/38 (89.5%) | N=15/15 H=14/15 S=5/8 | occ=220/228 (96.5%) ===
  [hard c29, d=14] K10W:exp=1,got=2
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, K0W, K1W, K2W, K3W, K4W, K5W, K6W, K7W, K8W, K9W, K10W, K10W, K11W, K12W, K13W mười bốn người cùng chứng kiến Tinh Hà Tân Kỷ Nguyên.
  [stress c30, d=15] K9W:exp=1,got=0, K11W:exp=1,got=0, K13W:exp=1,got=2, stray=1
    OUT: K0WK1WK2WK3WK4WK5WK6WK7WK8WK10WK110WK12WK13WK13W cùng tụ tập K14W.
  [stress c31, d=10] K7W:exp=1,got=0
    OUT: K0WK1WK2WK3WK4WK5WK6WK8WK9W toàn bộ tập kết.
  [stress c32, d=9] K1W:exp=1,got=0, K7W:exp=1,got=0, K8W:exp=1,got=2
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật K0WK2WK3WK4WK5WK6WK8W K8W đồng thời khởi động!

=== G0T         | 21159 ms | tok=2307 | ALL=35/38 (92.1%) | N=15/15 H=14/15 S=6/8 | occ=223/228 (97.8%) ===
  [hard c29, d=14] G11T:exp=1,got=0, stray=1
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, G0T, G1T, G2T, G3T, G4T, G5T, G6T, G7T, G8T, G9T, G10T, G111T, G12T, G13T mười bốn người cùng chứng kiến Tinh Hà Tân Kỷ Nguyên.
  [stress c30, d=15] G3T:exp=1,got=2, G9T:exp=1,got=2
    OUT: G0TG1TG2TG3TG3TG4TG5TG6TG7TG8TG9TG9TG10TG11TG12TG13T cùng tề tựu ở G14T.
  [stress c32, d=9] G5T:exp=1,got=2, G7T:exp=1,got=0
    OUT: Thiết bị đầu cuối hồ sơ chip khóa bí mật G0TG1TG2TG3TG4TG5TG5TG6TG8TC8T đồng thời khởi động!

=== ZAX (A..Z)  | 21447 ms | tok=2276 | ALL=32/38 (84.2%) | N=15/15 H=13/15 S=4/8 | occ=216/228 (94.7%) ===
  [hard c26, d=12] ZHX:exp=1,got=0
    OUT: “ZAX, ZBX, ZCX, các ngươi nghe đây: Hội đồng ZDX đã chính thức ký lệnh ngừng bắn! Thủ tịch ZEX ZFX, ZGXZZZZIX chứng nhận liên hợp —— Hồ sơ ZJX thuộc về ZKX và ZLX cùng nhau niêm phong!”
  [hard c29, d=14] ZHX:exp=1,got=2
    OUT: Chiến báo cuối cùng: 23:59:59 ngày 31 tháng 12 năm 2099, ZAX, ZBX, ZCX, ZDX, ZEX, ZFX, ZGX, ZHX, ZHX, ZIX, ZJX, ZKX, ZLX, ZMX, ZNX cùng chứng kiến mười bốn người Tinh Hà Tân Kỷ Nguyên.
  [stress c30, d=15] ZHX:exp=1,got=2, ZIX:exp=1,got=0, ZJX:exp=1,got=0, ZMX:exp=1,got=0
    OUT: ZAXZBXZCXZDXZEXZFXZGXZHXZHXZZKXZLXZNX cùng tề tựu tại ZOX.
  [stress c31, d=10] ZGX:exp=1,got=0, ZIX:exp=1,got=0, stray=1
    OUT: ZAXZBXZCXZDXZEXZFXZZZHXZZXZXZJX toàn bộ thành viên tập kết.
  [stress c32, d=9] ZBX:exp=1,got=0, ZGX:exp=1,got=0
    OUT: Thiết bị đầu cuối hồ sơ chip bí mật của ZAXZCXZDXZEXZFXZZHXZIX đồng thời khởi động!
  [stress c36, d=10] ZDX:exp=1,got=0, ZHX:exp=1,got=2
    OUT: Khu ZAXA-12 → ZBXB-07 miệng → bến đỗ ZCXC-99 →zDXD-01 tháp: ZEX, ZFX, ZGX, ZHX, ZHX, ZIX, ZJX lần lượt rút lui.
```

</details>

<details>
<summary>Final Verification — `NovelForgeEngine.AI.Tests` With Live Model (`task-251.log`)</summary>

```text
Running tests from /home/antigravity/ngcsontrh/novel-forge-engine/tests/NovelForgeEngine.AI.Tests/bin/Debug/net11.0/NovelForgeEngine.AI.Tests.dll (net11.0|x64)
/home/antigravity/ngcsontrh/novel-forge-engine/tests/NovelForgeEngine.AI.Tests/bin/Debug/net11.0/NovelForgeEngine.AI.Tests.dll (net11.0|x64) passed [+82/x0/?0] (15s 541ms)

Test run summary: Passed!
  total: 82
  failed: 0
  succeeded: 82
  skipped: 0
  duration: 16s 029ms
```

</details>
