using System.Text.Json;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class DesktopJsonSerializerContextTests
{
    [Fact]
    public void GlossaryItemDto_Defaults_AreTermAndEnabled()
    {
        var item = new GlossaryItemDto("张三", "Trương Tam");

        Assert.Equal("term", item.Category);
        Assert.True(item.Enabled);

        string json = JsonSerializer.Serialize(item, DesktopJsonSerializerContext.Default.GlossaryItemDto);
        Assert.Contains("\"category\":\"term\"", json, StringComparison.Ordinal);
        Assert.Contains("\"enabled\":true", json, StringComparison.Ordinal);

        var roundTripped = JsonSerializer.Deserialize(json, DesktopJsonSerializerContext.Default.GlossaryItemDto);
        Assert.Equal(item, roundTripped);
    }

    [Fact]
    public void SidecarRequest_OmitsNullParams_AndUsesCamelCase()
    {
        var req = new SidecarRequest("42", "health");

        string json = JsonSerializer.Serialize(req, DesktopJsonSerializerContext.Default.SidecarRequest);

        Assert.Equal("{\"id\":\"42\",\"method\":\"health\"}", json);
    }

    [Fact]
    public void TranslateDtos_RoundTrip_PreservesFields()
    {
        var request = new TranslateParamsDto(
            Text: "你好世界",
            Title: "第一章",
            Model: "hachimi60",
            Dtype: "int8",
            Glossary: [new GlossaryItemDto("世界", "thế giới", "noun", true)]);

        string reqJson = JsonSerializer.Serialize(request, DesktopJsonSerializerContext.Default.TranslateParamsDto);
        var reqCopy = JsonSerializer.Deserialize(reqJson, DesktopJsonSerializerContext.Default.TranslateParamsDto);

        Assert.NotNull(reqCopy);
        Assert.Equal("你好世界", reqCopy.Text);
        Assert.Equal("第一章", reqCopy.Title);
        Assert.Equal("hachimi60", reqCopy.Model);
        Assert.Equal("int8", reqCopy.Dtype);
        Assert.Single(reqCopy.Glossary!);
        Assert.Equal("noun", reqCopy.Glossary![0].Category);

        var response = new TranslateResultDto("hachimi60", "Xin chào thế giới", 123, "Chương 1");
        string resJson = JsonSerializer.Serialize(response, DesktopJsonSerializerContext.Default.TranslateResultDto);
        var resCopy = JsonSerializer.Deserialize(resJson, DesktopJsonSerializerContext.Default.TranslateResultDto);

        Assert.Equal(response, resCopy);
    }

    [Fact]
    public void BatchTranslateDtos_RoundTrip_PreservesChapters()
    {
        var request = new BatchTranslateParamsDto(
            Chapters:
            [
                new ChapterRequestDto("c1", "内容1", "标题1"),
                new ChapterRequestDto("c2", "内容2"),
            ],
            Model: "hachimi60",
            Dtype: "fp32");

        string json = JsonSerializer.Serialize(request, DesktopJsonSerializerContext.Default.BatchTranslateParamsDto);
        var copy = JsonSerializer.Deserialize(json, DesktopJsonSerializerContext.Default.BatchTranslateParamsDto);

        Assert.NotNull(copy);
        Assert.Equal(2, copy.Chapters.Count);
        Assert.Equal("c1", copy.Chapters[0].Id);
        Assert.Equal("标题1", copy.Chapters[0].Title);
        Assert.Null(copy.Chapters[1].Title);
    }

    [Fact]
    public void DownloadDtos_RoundTrip_PreservesProgressFields()
    {
        var ev = new DownloadProgressEventDto(
            Model: "hachimi60",
            Dtype: "int8",
            File: "encoder.onnx",
            FileIndex: 1,
            FileCount: 4,
            DownloadedBytes: 512,
            TotalBytes: 1024,
            Percent: 50,
            Skipped: false);

        string evJson = JsonSerializer.Serialize(ev, DesktopJsonSerializerContext.Default.DownloadProgressEventDto);
        var evCopy = JsonSerializer.Deserialize(evJson, DesktopJsonSerializerContext.Default.DownloadProgressEventDto);
        Assert.Equal(ev, evCopy);

        var result = new DownloadModelResultDto("hachimi60", "int8", "/models/hachimi60-int8", 3, 1);
        string resJson = JsonSerializer.Serialize(result, DesktopJsonSerializerContext.Default.DownloadModelResultDto);
        var resCopy = JsonSerializer.Deserialize(resJson, DesktopJsonSerializerContext.Default.DownloadModelResultDto);
        Assert.Equal(result, resCopy);
    }
}
