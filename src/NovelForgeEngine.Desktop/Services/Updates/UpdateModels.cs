using System.Globalization;

namespace NovelForgeEngine.Desktop.Services.Updates;

/// <summary>
/// Represents a parsed semantic version (supporting optional <c>desktop-v</c> or <c>v</c> prefix, 4th revision segment, and prerelease suffix).
/// </summary>
/// <param name="Major">Major version component.</param>
/// <param name="Minor">Minor version component.</param>
/// <param name="Patch">Patch version component.</param>
/// <param name="Revision">Optional fourth revision component.</param>
/// <param name="Prerelease">Optional prerelease label (without leading hyphen).</param>
internal readonly record struct ReleaseVersion(
    int Major,
    int Minor,
    int Patch,
    int Revision = 0,
    string? Prerelease = null)
    : IComparable<ReleaseVersion>
{
    /// <summary>
    /// Gets a value indicating whether this version carries a prerelease label.
    /// </summary>
    public bool IsPrerelease => !string.IsNullOrEmpty(Prerelease);

    /// <summary>
    /// Attempts to parse a release tag or version string into a <see cref="ReleaseVersion"/>.
    /// </summary>
    /// <param name="text">Version text such as <c>desktop-v1.2.3</c>, <c>v1.2.3-beta.1</c>, or <c>1.2.3.4</c>.</param>
    /// <param name="version">Parsed version when successful.</param>
    /// <returns><see langword="true"/> if parsing succeeded; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? text, out ReleaseVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.StartsWith("desktop-", StringComparison.OrdinalIgnoreCase))
        {
            span = span["desktop-".Length..];
        }

        if (span.Length > 0 && (span[0] == 'v' || span[0] == 'V'))
        {
            span = span[1..];
        }

        int buildMetadataIndex = span.IndexOf('+');
        if (buildMetadataIndex >= 0)
        {
            span = span[..buildMetadataIndex];
        }

        string? prerelease = null;
        int prereleaseIndex = span.IndexOf('-');
        if (prereleaseIndex >= 0)
        {
            prerelease = span[(prereleaseIndex + 1)..].ToString();
            span = span[..prereleaseIndex];
        }

        int firstDot = span.IndexOf('.');
        if (firstDot <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> remaining = span[(firstDot + 1)..];
        int secondDot = remaining.IndexOf('.');
        if (secondDot <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> majorSpan = span[..firstDot];
        ReadOnlySpan<char> minorSpan = remaining[..secondDot];
        ReadOnlySpan<char> patchAndRevision = remaining[(secondDot + 1)..];

        int revision = 0;
        int thirdDot = patchAndRevision.IndexOf('.');
        ReadOnlySpan<char> patchSpan;
        if (thirdDot >= 0)
        {
            patchSpan = patchAndRevision[..thirdDot];
            ReadOnlySpan<char> revisionSpan = patchAndRevision[(thirdDot + 1)..];
            if (revisionSpan.IsEmpty ||
                revisionSpan.Contains('.') ||
                !int.TryParse(revisionSpan, NumberStyles.None, CultureInfo.InvariantCulture, out revision))
            {
                return false;
            }
        }
        else
        {
            patchSpan = patchAndRevision;
        }

        if (!int.TryParse(majorSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int major) ||
            !int.TryParse(minorSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int minor) ||
            !int.TryParse(patchSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
        {
            return false;
        }

        version = new ReleaseVersion(
            major,
            minor,
            patch,
            revision,
            string.IsNullOrEmpty(prerelease) ? null : prerelease);
        return true;
    }

    /// <inheritdoc />
    public int CompareTo(ReleaseVersion other)
    {
        int majorCompare = Major.CompareTo(other.Major);
        if (majorCompare != 0)
        {
            return majorCompare;
        }

        int minorCompare = Minor.CompareTo(other.Minor);
        if (minorCompare != 0)
        {
            return minorCompare;
        }

        int patchCompare = Patch.CompareTo(other.Patch);
        if (patchCompare != 0)
        {
            return patchCompare;
        }

        int revisionCompare = Revision.CompareTo(other.Revision);
        if (revisionCompare != 0)
        {
            return revisionCompare;
        }

        if (IsPrerelease != other.IsPrerelease)
        {
            return IsPrerelease ? -1 : 1;
        }

        return string.Compare(Prerelease, other.Prerelease, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="left"/> is greater than <paramref name="right"/>.</summary>
    public static bool operator >(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) > 0;

    /// <summary>Returns <see langword="true"/> if <paramref name="left"/> is less than <paramref name="right"/>.</summary>
    public static bool operator <(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) < 0;

    /// <summary>Returns <see langword="true"/> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</summary>
    public static bool operator >=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) >= 0;

    /// <summary>Returns <see langword="true"/> if <paramref name="left"/> is less than or equal to <paramref name="right"/>.</summary>
    public static bool operator <=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) <= 0;

    /// <inheritdoc />
    public override string ToString()
    {
        string core = Revision > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}.{Revision}")
            : string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");

        return IsPrerelease ? $"{core}-{Prerelease}" : core;
    }
}

/// <summary>
/// Metadata for a matching GitHub Desktop release and its platform archive assets.
/// </summary>
/// <param name="TagName">GitHub release tag name (e.g., <c>desktop-v0.2.0</c>).</param>
/// <param name="Version">Parsed release version.</param>
/// <param name="ReleasePageUrl">Browser URL of the GitHub release page.</param>
/// <param name="PackageDownloadUrl">Download URL of the matching platform archive, if available.</param>
/// <param name="PackageAssetName">File name of the matching platform archive asset, if available.</param>
/// <param name="ChecksumsDownloadUrl">Download URL of <c>SHA256SUMS.txt</c>, if published with the release.</param>
internal sealed record UpdateReleaseInfo(
    string TagName,
    ReleaseVersion Version,
    Uri ReleasePageUrl,
    Uri? PackageDownloadUrl,
    string? PackageAssetName,
    Uri? ChecksumsDownloadUrl);

/// <summary>
/// Outcome of checking GitHub Releases for a newer Desktop version.
/// </summary>
/// <param name="IsUpdateAvailable"><see langword="true"/> when a newer release exists than <paramref name="CurrentVersion"/>.</param>
/// <param name="CurrentVersion">Version of the running Desktop application.</param>
/// <param name="LatestRelease">Latest matching Desktop release metadata, or <see langword="null"/> if none was found.</param>
internal sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    ReleaseVersion CurrentVersion,
    UpdateReleaseInfo? LatestRelease);
