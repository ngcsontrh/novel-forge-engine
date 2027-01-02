using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Dtos;

namespace NovelForgeEngine.Cli.Services;

/// <inheritdoc cref="IModelDownloadService" />
internal sealed partial class ModelDownloadService(
    HttpClient httpClient,
    ModelStorageOptions storageOptions,
    ILogger<ModelDownloadService> logger) : IModelDownloadService
{
    private const int BufferSize = 65536;
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(250);

    private static readonly string[] MarianOptimumRequiredFiles =
    [
        "encoder_model.onnx",
        "decoder_model.onnx",
        "decoder_with_past_model.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    private static readonly string[] Hachimi2RequiredFiles =
    [
        "encoder.onnx",
        "decoder.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    private static readonly HashSet<string> Hachimi2RootMetadataFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "config.json",
        "generation_config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    };

    private static readonly Dictionary<string, ModelPreset> Presets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["hachimi60"] = new(
            RepoId: "ngcsontrh/HachimiMT-60-QT-ONNX",
            RepoFolder: "HachimiMT-60-QT-ONNX",
            SupportedDtypes: new HashSet<string>(["fp32", "int8"], StringComparer.OrdinalIgnoreCase),
            RequiredFiles: MarianOptimumRequiredFiles,
            OnnxSubdirPrefix: null,
            RootMetadataFiles: null),
        ["hachimi40"] = new(
            RepoId: "ngcsontrh/HachimiMT-40-QT-ONNX",
            RepoFolder: "HachimiMT-40-QT-ONNX",
            SupportedDtypes: new HashSet<string>(["fp32", "int8"], StringComparer.OrdinalIgnoreCase),
            RequiredFiles: MarianOptimumRequiredFiles,
            OnnxSubdirPrefix: null,
            RootMetadataFiles: null),
        ["hachimi2-30"] = new(
            RepoId: "ngocdang83/Hachimi2-30-QT",
            RepoFolder: "Hachimi2-30-QT",
            SupportedDtypes: new HashSet<string>(["int8"], StringComparer.OrdinalIgnoreCase),
            RequiredFiles: Hachimi2RequiredFiles,
            OnnxSubdirPrefix: "onnx",
            RootMetadataFiles: Hachimi2RootMetadataFiles),
    };

    private readonly ConcurrentDictionary<string, byte> _activeDownloads = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether the specified <paramref name="model"/> preset and <paramref name="dtype"/> are supported for download.
    /// </summary>
    public static bool IsSupportedVariant(string model, string dtype) =>
        Presets.TryGetValue(model, out var preset) && preset.SupportedDtypes.Contains(dtype);

    /// <inheritdoc />
    public async Task<DownloadModelResultDto> DownloadAsync(
        string model,
        string dtype,
        string revision,
        string? hfToken,
        bool force,
        Action<DownloadProgressEventDto>? onProgress,
        CancellationToken cancellationToken)
    {
        string normalizedModel = model.Trim().ToLowerInvariant();
        string normalizedDtype = dtype.Trim().ToLowerInvariant();
        string normalizedRevision = string.IsNullOrWhiteSpace(revision) ? "main" : revision.Trim();

        if (!Presets.TryGetValue(normalizedModel, out var preset))
            throw new ArgumentException($"Unsupported model preset '{model}'. Expected 'hachimi60', 'hachimi40', or 'hachimi2-30'.", nameof(model));

        if (!preset.SupportedDtypes.Contains(normalizedDtype))
        {
            string allowed = string.Join(", ", preset.SupportedDtypes.Order(StringComparer.Ordinal));
            throw new ArgumentException($"Unsupported dtype '{dtype}' for model '{normalizedModel}'. Expected: {allowed}.", nameof(dtype));
        }

        string lockKey = $"{normalizedModel}:{normalizedDtype}";
        if (!_activeDownloads.TryAdd(lockKey, 0))
            throw new InvalidOperationException($"Model '{lockKey}' is already being downloaded.");

        string targetDir = Path.GetFullPath(Path.Combine(storageOptions.ModelsRoot, preset.RepoFolder, normalizedDtype));
        LogDownloadStarted(lockKey, preset.RepoId, normalizedRevision, targetDir);

        try
        {
            var files = await CollectPresetFilesAsync(preset, normalizedRevision, normalizedDtype, hfToken, cancellationToken);
            if (files.Count == 0)
                throw new InvalidOperationException($"No files found for '{preset.RepoId}' dtype '{normalizedDtype}' (revision '{normalizedRevision}').");

            Directory.CreateDirectory(targetDir);

            int downloadedFiles = 0;
            int skippedFiles = 0;
            int fileCount = files.Count;

            for (int i = 0; i < fileCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entry = files[i];
                int fileIndex = i + 1;
                string fileName = Path.GetFileName(entry.Path);
                string destPath = Path.Combine(targetDir, fileName);

                if (!force && File.Exists(destPath))
                {
                    long existingSize = new FileInfo(destPath).Length;
                    if (entry.Size <= 0 || existingSize == entry.Size)
                    {
                        skippedFiles++;
                        onProgress?.Invoke(new DownloadProgressEventDto(
                            Model: normalizedModel,
                            Dtype: normalizedDtype,
                            File: fileName,
                            FileIndex: fileIndex,
                            FileCount: fileCount,
                            DownloadedBytes: existingSize,
                            TotalBytes: entry.Size > 0 ? entry.Size : existingSize,
                            Percent: 100,
                            Skipped: true));
                        continue;
                    }
                }

                var downloadUri = BuildResolveUri(preset.RepoId, normalizedRevision, entry.Path);
                await DownloadFileStreamAsync(
                    downloadUri,
                    destPath,
                    normalizedModel,
                    normalizedDtype,
                    fileName,
                    fileIndex,
                    fileCount,
                    entry.Size,
                    hfToken,
                    onProgress,
                    cancellationToken);
                downloadedFiles++;
            }

            var missing = preset.RequiredFiles
                .Where(f => !File.Exists(Path.Combine(targetDir, f)))
                .ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException($"Download finished, but required model files are missing: {string.Join(", ", missing)}.");

            LogDownloadCompleted(lockKey, downloadedFiles, skippedFiles, targetDir);
            return new DownloadModelResultDto(normalizedModel, normalizedDtype, targetDir, downloadedFiles, skippedFiles);
        }
        catch (OperationCanceledException)
        {
            LogDownloadCancelled(lockKey);
            throw;
        }
        catch (Exception ex)
        {
            LogDownloadFailed(ex, lockKey);
            throw;
        }
        finally
        {
            _activeDownloads.TryRemove(lockKey, out _);
        }
    }

    private async Task<List<TreeFileEntry>> CollectPresetFilesAsync(
        ModelPreset preset,
        string revision,
        string dtype,
        string? hfToken,
        CancellationToken cancellationToken)
    {
        string graphSubdir = string.IsNullOrEmpty(preset.OnnxSubdirPrefix)
            ? dtype
            : $"{preset.OnnxSubdirPrefix}/{dtype}";

        var files = await FetchFileListAsync(preset.RepoId, revision, graphSubdir, hfToken, cancellationToken);

        if (preset.RootMetadataFiles is { Count: > 0 } wantedRoot)
        {
            var rootFiles = await FetchFileListAsync(preset.RepoId, revision, subdir: null, hfToken, cancellationToken);
            foreach (var entry in rootFiles)
            {
                string fileName = Path.GetFileName(entry.Path);
                if (wantedRoot.Contains(fileName))
                    files.Add(entry);
            }
        }

        return files;
    }

    private async Task<List<TreeFileEntry>> FetchFileListAsync(
        string repoId,
        string revision,
        string? subdir,
        string? hfToken,
        CancellationToken cancellationToken)
    {
        string treePath = string.IsNullOrEmpty(subdir)
            ? $"https://huggingface.co/api/models/{repoId}/tree/{Uri.EscapeDataString(revision)}"
            : $"https://huggingface.co/api/models/{repoId}/tree/{Uri.EscapeDataString(revision)}/{EscapePathSegments(subdir)}";

        var treeUri = new Uri(treePath);
        using var request = CreateRequest(treeUri, hfToken);
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            string label = string.IsNullOrEmpty(subdir) ? "root" : $"{subdir}/";
            throw new HttpRequestException(
                $"Failed to list '{label}' in '{repoId}' (HTTP {(int)response.StatusCode} {response.ReasonPhrase}).",
                inner: null,
                statusCode: response.StatusCode);
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);

        var files = new List<TreeFileEntry>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return files;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            if (!item.TryGetProperty("type", out var typeProp) ||
                !string.Equals(typeProp.GetString(), "file", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!item.TryGetProperty("path", out var pathProp))
                continue;

            string? path = pathProp.GetString();
            if (string.IsNullOrWhiteSpace(path))
                continue;

            long size = item.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out long parsedSize)
                ? parsedSize
                : 0;

            files.Add(new TreeFileEntry(path, size));
        }

        return files;
    }

    private async Task DownloadFileStreamAsync(
        Uri downloadUri,
        string destPath,
        string model,
        string dtype,
        string fileName,
        int fileIndex,
        int fileCount,
        long expectedSize,
        string? hfToken,
        Action<DownloadProgressEventDto>? onProgress,
        CancellationToken cancellationToken)
    {
        string partPath = destPath + ".part";
        TryDeleteFile(partPath);

        try
        {
            using var request = CreateRequest(downloadUri, hfToken);
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Failed to download '{fileName}' (HTTP {(int)response.StatusCode} {response.ReasonPhrase}).",
                    inner: null,
                    statusCode: response.StatusCode);
            }

            long totalBytes = response.Content.Headers.ContentLength ?? expectedSize;
            await using var inStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using (var outStream = new FileStream(
                partPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                useAsync: true))
            {
                byte[] buffer = new byte[BufferSize];
                long downloaded = 0;
                var stopwatch = Stopwatch.StartNew();
                bool lastReportedFinal = false;

                int read;
                while ((read = await inStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    await outStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    downloaded += read;

                    if (stopwatch.Elapsed >= ProgressInterval)
                    {
                        EmitProgress(onProgress, model, dtype, fileName, fileIndex, fileCount, downloaded, totalBytes);
                        stopwatch.Restart();
                        lastReportedFinal = totalBytes > 0 && downloaded >= totalBytes;
                    }
                }

                await outStream.FlushAsync(cancellationToken);

                if (!lastReportedFinal)
                {
                    long finalTotal = totalBytes > 0 ? totalBytes : downloaded;
                    onProgress?.Invoke(new DownloadProgressEventDto(
                        Model: model,
                        Dtype: dtype,
                        File: fileName,
                        FileIndex: fileIndex,
                        FileCount: fileCount,
                        DownloadedBytes: downloaded,
                        TotalBytes: finalTotal,
                        Percent: 100));
                }
            }

            File.Move(partPath, destPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(partPath);
            throw;
        }
    }

    private static void EmitProgress(
        Action<DownloadProgressEventDto>? onProgress,
        string model,
        string dtype,
        string fileName,
        int fileIndex,
        int fileCount,
        long downloaded,
        long totalBytes)
    {
        if (onProgress is null)
            return;

        int percent = totalBytes > 0
            ? (int)Math.Min(100, (downloaded * 100L) / totalBytes)
            : 0;

        onProgress(new DownloadProgressEventDto(
            Model: model,
            Dtype: dtype,
            File: fileName,
            FileIndex: fileIndex,
            FileCount: fileCount,
            DownloadedBytes: downloaded,
            TotalBytes: totalBytes,
            Percent: percent));
    }

    private static HttpRequestMessage CreateRequest(Uri uri, string? hfToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!string.IsNullOrWhiteSpace(hfToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", hfToken.Trim());
        return request;
    }

    private static Uri BuildResolveUri(string repoId, string revision, string relativePath) =>
        new($"https://huggingface.co/{repoId}/resolve/{Uri.EscapeDataString(revision)}/{EscapePathSegments(relativePath)}");

    private static string EscapePathSegments(string relativePath) =>
        string.Join(
            '/',
            relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
            // Best-effort temp file cleanup.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort temp file cleanup.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting model download '{ModelKey}' from '{RepoId}' (revision '{Revision}') to '{TargetDir}'.")]
    private partial void LogDownloadStarted(string modelKey, string repoId, string revision, string targetDir);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finished model download '{ModelKey}': {DownloadedFiles} downloaded, {SkippedFiles} skipped at '{TargetDir}'.")]
    private partial void LogDownloadCompleted(string modelKey, int downloadedFiles, int skippedFiles, string targetDir);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cancelled model download '{ModelKey}'.")]
    private partial void LogDownloadCancelled(string modelKey);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to download model '{ModelKey}'.")]
    private partial void LogDownloadFailed(Exception ex, string modelKey);

    private sealed record ModelPreset(
        string RepoId,
        string RepoFolder,
        HashSet<string> SupportedDtypes,
        string[] RequiredFiles,
        string? OnnxSubdirPrefix,
        HashSet<string>? RootMetadataFiles);

    private sealed record TreeFileEntry(string Path, long Size);
}
