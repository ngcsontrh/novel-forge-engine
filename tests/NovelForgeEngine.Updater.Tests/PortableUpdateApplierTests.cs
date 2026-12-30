using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using NovelForgeEngine.Updater;

namespace NovelForgeEngine.Updater.Tests;

public sealed class PortableUpdateApplierTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        $"NovelForgeEngine-UpdaterTests-{Guid.NewGuid():N}");

    public PortableUpdateApplierTests()
    {
        _ = Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void ApplyPackage_Zip_ExtractsAndOverwritesFilesInTargetDirectory()
    {
        string targetDir = Path.Combine(_tempRoot, "target-zip");
        _ = Directory.CreateDirectory(targetDir);
        File.WriteAllText(Path.Combine(targetDir, "NovelForgeEngine.Desktop.exe"), "old-binary");

        string zipPath = Path.Combine(_tempRoot, "update.zip");
        using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteZipEntry(archive, "NovelForgeEngine.Desktop.exe", "new-binary");
            WriteZipEntry(archive, "sidecar/NovelForgeEngine.Cli.exe", "cli-binary");
        }

        PortableUpdateApplier.ApplyPackage(zipPath, targetDir);

        Assert.Equal("new-binary", File.ReadAllText(Path.Combine(targetDir, "NovelForgeEngine.Desktop.exe")));
        Assert.Equal("cli-binary", File.ReadAllText(Path.Combine(targetDir, "sidecar", "NovelForgeEngine.Cli.exe")));
    }

    [Fact]
    public void ApplyPackage_TarGz_ExtractsAndOverwritesFilesInTargetDirectory()
    {
        string targetDir = Path.Combine(_tempRoot, "target-tgz");
        _ = Directory.CreateDirectory(targetDir);
        File.WriteAllText(Path.Combine(targetDir, "NovelForgeEngine.Desktop"), "old-binary");

        string tarGzPath = Path.Combine(_tempRoot, "update.tar.gz");
        using (var fileStream = File.Create(tarGzPath))
        using (var gzipStream = new GZipStream(fileStream, CompressionMode.Compress))
        using (var tarWriter = new TarWriter(gzipStream))
        {
            WriteTarEntry(tarWriter, "./NovelForgeEngine.Desktop", "new-binary", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            WriteTarEntry(tarWriter, "./sidecar/NovelForgeEngine.Cli", "cli-binary", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        PortableUpdateApplier.ApplyPackage(tarGzPath, targetDir);

        string desktopPath = Path.Combine(targetDir, "NovelForgeEngine.Desktop");
        string cliPath = Path.Combine(targetDir, "sidecar", "NovelForgeEngine.Cli");
        Assert.Equal("new-binary", File.ReadAllText(desktopPath));
        Assert.Equal("cli-binary", File.ReadAllText(cliPath));

        if (!OperatingSystem.IsWindows())
        {
            Assert.True(File.GetUnixFileMode(desktopPath).HasFlag(UnixFileMode.UserExecute));
            Assert.True(File.GetUnixFileMode(cliPath).HasFlag(UnixFileMode.UserExecute));
        }
    }

    [Fact]
    public void ApplyPackage_Zip_RejectsZipSlipEntryOutsideTargetDirectory()
    {
        string targetDir = Path.Combine(_tempRoot, "target-slip-zip");
        _ = Directory.CreateDirectory(targetDir);

        string zipPath = Path.Combine(_tempRoot, "malicious.zip");
        using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteZipEntry(archive, "../escaped.txt", "evil");
        }

        _ = Assert.Throws<InvalidDataException>(() => PortableUpdateApplier.ApplyPackage(zipPath, targetDir));
        Assert.False(File.Exists(Path.Combine(_tempRoot, "escaped.txt")));
    }

    [Fact]
    public void ApplyPackage_TarGz_RejectsTarSlipEntryOutsideTargetDirectory()
    {
        string targetDir = Path.Combine(_tempRoot, "target-slip-tgz");
        _ = Directory.CreateDirectory(targetDir);

        string tarGzPath = Path.Combine(_tempRoot, "malicious.tar.gz");
        using (var fileStream = File.Create(tarGzPath))
        using (var gzipStream = new GZipStream(fileStream, CompressionMode.Compress))
        using (var tarWriter = new TarWriter(gzipStream))
        {
            WriteTarEntry(tarWriter, "../escaped-tar.txt", "evil", UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        _ = Assert.Throws<InvalidDataException>(() => PortableUpdateApplier.ApplyPackage(tarGzPath, targetDir));
        Assert.False(File.Exists(Path.Combine(_tempRoot, "escaped-tar.txt")));
    }

    [Fact]
    public void ApplyPackage_UnsupportedExtension_ThrowsNotSupportedException()
    {
        string targetDir = Path.Combine(_tempRoot, "target-unsupported");
        string pkgPath = Path.Combine(_tempRoot, "update.bin");
        File.WriteAllText(pkgPath, "data");

        _ = Assert.Throws<NotSupportedException>(() => PortableUpdateApplier.ApplyPackage(pkgPath, targetDir));
    }

    [Fact]
    public void ApplyPackage_MissingPackage_ThrowsFileNotFoundException()
    {
        string targetDir = Path.Combine(_tempRoot, "target-missing");
        string missingZip = Path.Combine(_tempRoot, "does-not-exist.zip");

        _ = Assert.Throws<FileNotFoundException>(() => PortableUpdateApplier.ApplyPackage(missingZip, targetDir));
    }

    [Fact]
    public void WaitForProcessExit_ZeroOrNonExistentPid_ReturnsTrueImmediately()
    {
        Assert.True(PortableUpdateApplier.WaitForProcessExit(0, TimeSpan.FromMilliseconds(50)));
        Assert.True(PortableUpdateApplier.WaitForProcessExit(int.MaxValue, TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public void CleanupBestEffort_DeletesDirectoryAndFiles()
    {
        string stagingDir = Path.Combine(_tempRoot, "staging");
        _ = Directory.CreateDirectory(stagingDir);
        File.WriteAllText(Path.Combine(stagingDir, "temp.zip"), "zip");

        PortableUpdateApplier.CleanupBestEffort(stagingDir);

        Assert.False(Directory.Exists(stagingDir));
    }

    public void Dispose()
    {
        PortableUpdateApplier.CleanupBestEffort(_tempRoot);
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private static void WriteTarEntry(TarWriter writer, string entryName, string content, UnixFileMode mode)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        var entry = new PaxTarEntry(TarEntryType.RegularFile, entryName)
        {
            Mode = mode,
            DataStream = new MemoryStream(bytes)
        };
        writer.WriteEntry(entry);
    }
}
