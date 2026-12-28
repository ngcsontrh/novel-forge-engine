using System.Text;
using Microsoft.Extensions.Logging;
using OpenccNetLib;

namespace NovelForgeEngine.AI;

/// <inheritdoc cref="IDictionaryService" />
internal sealed partial class DictionaryService : IDictionaryService
{
    private readonly IReadOnlyList<string> _candidateDirectories;
    private readonly ILogger<DictionaryService>? _logger;
    private readonly Lock _sync = new();
    private readonly Lock _openccLock = new();
    private Opencc? _opencc;

    private DictionarySnapshot _snapshot = DictionarySnapshot.Unavailable;

    /// <summary>
    /// Initializes a new <see cref="DictionaryService"/> that scans the first existing directory
    /// from <paramref name="candidateDirectories"/> for <c>names*.txt</c> dictionary files.
    /// </summary>
    public DictionaryService(
        IReadOnlyList<string> candidateDirectories,
        ILogger<DictionaryService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(candidateDirectories);
        _candidateDirectories = candidateDirectories;
        _logger = logger;
    }

    /// <inheritdoc />
    public DictionaryStatus GetStatus()
    {
        var snapshot = GetOrReloadSnapshot();
        return new DictionaryStatus(snapshot.Available, snapshot.Matcher.EntryCount, snapshot.Files);
    }

    /// <inheritdoc />
    public IReadOnlyList<GlossaryEntry> ExtractMatches(string text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var snapshot = GetOrReloadSnapshot();
        if (!snapshot.Available || snapshot.Matcher.EntryCount == 0)
            return [];

        string normalizedText = ConvertT2S(text);
        return snapshot.Matcher.ExtractMatches(normalizedText);
    }

    private string ConvertT2S(string text)
    {
        lock (_openccLock)
        {
            _opencc ??= new Opencc();
            return _opencc.T2S(text);
        }
    }

    private DictionarySnapshot GetOrReloadSnapshot()
    {
        string? activeDirectory = ResolveActiveDirectory();
        if (activeDirectory is null)
        {
            lock (_sync)
            {
                if (_snapshot.Available)
                    _snapshot = DictionarySnapshot.Unavailable;
                return _snapshot;
            }
        }

        FileFingerprint[] fingerprints = ReadFingerprints(activeDirectory);

        lock (_sync)
        {
            if (_snapshot.Available &&
                string.Equals(_snapshot.Directory, activeDirectory, StringComparison.OrdinalIgnoreCase) &&
                FingerprintsMatch(_snapshot.Fingerprints, fingerprints))
            {
                return _snapshot;
            }

            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            var fileNames = new List<string>(fingerprints.Length);

            foreach (var fp in fingerprints)
            {
                try
                {
                    DictionaryMatcher.ParseLines(File.ReadLines(fp.FullPath, Encoding.UTF8), entries, ConvertT2S);
                    fileNames.Add(fp.FileName);
                }
                catch (IOException ex)
                {
                    if (_logger is not null)
                        LogFileReadError(_logger, fp.FullPath, ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    if (_logger is not null)
                        LogFileReadError(_logger, fp.FullPath, ex);
                }
            }

            var matcher = DictionaryMatcher.Build(entries);
            _snapshot = new DictionarySnapshot(
                Available: true,
                Directory: activeDirectory,
                Fingerprints: fingerprints,
                Files: fileNames,
                Matcher: matcher);

            if (_logger is not null)
                LogDictionaryLoaded(_logger, matcher.EntryCount, fileNames.Count, activeDirectory);

            return _snapshot;
        }
    }

    private string? ResolveActiveDirectory()
    {
        foreach (string dir in _candidateDirectories)
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                return dir;
        }

        return null;
    }

    private static FileFingerprint[] ReadFingerprints(string directory)
    {
        string[] paths;
        try
        {
            paths = Directory.GetFiles(directory, "names*.txt", new EnumerationOptions
            {
                MatchCasing = MatchCasing.CaseInsensitive,
                RecurseSubdirectories = false,
            });
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }

        Array.Sort(paths, StringComparer.OrdinalIgnoreCase);

        var result = new List<FileFingerprint>(paths.Length);
        foreach (string path in paths)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Exists)
                {
                    result.Add(new FileFingerprint(
                        info.FullName,
                        info.Name,
                        info.Length,
                        info.LastWriteTimeUtc.Ticks));
                }
            }
            catch (IOException)
            {
                // File may have been removed between enumeration and stat
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore unreadable files
            }
        }

        return [.. result];
    }

    private static bool FingerprintsMatch(FileFingerprint[] previous, FileFingerprint[] current)
    {
        if (previous.Length != current.Length)
            return false;

        for (int i = 0; i < previous.Length; i++)
        {
            if (previous[i] != current[i])
                return false;
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {EntryCount} dictionary entries from {FileCount} file(s) in '{Directory}'.")]
    private static partial void LogDictionaryLoaded(ILogger logger, int entryCount, int fileCount, string directory);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to read dictionary file '{FilePath}'.")]
    private static partial void LogFileReadError(ILogger logger, string filePath, Exception exception);

    private readonly record struct FileFingerprint(
        string FullPath,
        string FileName,
        long Length,
        long LastWriteUtcTicks);

    private sealed record DictionarySnapshot(
        bool Available,
        string? Directory,
        FileFingerprint[] Fingerprints,
        IReadOnlyList<string> Files,
        DictionaryMatcher Matcher)
    {
        public static DictionarySnapshot Unavailable { get; } = new(false, null, [], [], DictionaryMatcher.Empty);
    }
}
