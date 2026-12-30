using SkiaSharp;

namespace NovelForgeEngine.Desktop.Services.Export;

/// <summary>
/// Scales and compresses cover images to E-Ink-friendly JPEG assets using SkiaSharp,
/// ported from <c>novel-forge</c>'s <c>cover.ts</c>.
/// </summary>
internal static class EpubCoverProcessor
{
    /// <summary>
    /// Standard Kindle/KDP portrait cover width-to-height ratio (1 : 1.6 = 0.625).
    /// </summary>
    public const double KindleAspectRatio = 1.0 / 1.6;

    /// <summary>
    /// Computes cover dimensions constrained within <paramref name="maxWidth"/> and <paramref name="maxHeight"/>
    /// while preserving aspect ratio and never upscaling.
    /// </summary>
    /// <param name="width">Original image width in pixels.</param>
    /// <param name="height">Original image height in pixels.</param>
    /// <param name="maxWidth">Maximum allowed width in pixels.</param>
    /// <param name="maxHeight">Optional maximum height in pixels (defaults to <c>round(maxWidth * 1.6)</c>).</param>
    public static (int Width, int Height) FitCoverDimensions(
        int width,
        int height,
        int maxWidth,
        int? maxHeight = null)
    {
        if (width <= 0 || height <= 0)
            return (0, 0);

        int effectiveMaxHeight = maxHeight ?? (int)Math.Round(maxWidth * 1.6, MidpointRounding.AwayFromZero);
        double scale = Math.Min(1.0, Math.Min((double)maxWidth / width, (double)effectiveMaxHeight / height));
        return (
            Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.AwayFromZero)),
            Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.AwayFromZero)));
    }

    /// <summary>
    /// Computes the centered crop rectangle that trims an image to the Kindle 1:1.6 aspect ratio.
    /// </summary>
    /// <param name="width">Original image width in pixels.</param>
    /// <param name="height">Original image height in pixels.</param>
    public static (int X, int Y, int Width, int Height) ComputeKindleCropRect(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return (0, 0, 0, 0);

        if ((double)width / height > KindleAspectRatio)
        {
            int cropHeight = height;
            int cropWidth = Math.Clamp(
                (int)Math.Round(height * KindleAspectRatio, MidpointRounding.AwayFromZero),
                1,
                width);
            int x = (width - cropWidth) / 2;
            return (x, 0, cropWidth, cropHeight);
        }
        else
        {
            int cropWidth = width;
            int cropHeight = Math.Clamp(
                (int)Math.Round(width / KindleAspectRatio, MidpointRounding.AwayFromZero),
                1,
                height);
            int y = (height - cropHeight) / 2;
            return (0, y, cropWidth, cropHeight);
        }
    }

    /// <summary>
    /// Center-crops an image to the Kindle 1:1.6 aspect ratio and encodes it as JPEG.
    /// Skips re-encoding when the image already matches 1:1.6 within tolerance.
    /// </summary>
    /// <param name="rawBytes">Original cover image bytes.</param>
    /// <param name="jpegQuality">JPEG quality percentage (clamped to 30–100).</param>
    public static CroppedCoverResult? CropToKindleAspectRatio(byte[]? rawBytes, int jpegQuality = 92)
    {
        if (rawBytes is null || rawBytes.Length == 0)
            return null;

        try
        {
            using var decoded = SKBitmap.Decode(rawBytes);
            if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
                return null;

            double currentRatio = (double)decoded.Width / decoded.Height;
            if (Math.Abs(currentRatio - KindleAspectRatio) < 0.005)
                return new CroppedCoverResult(rawBytes, decoded.Width, decoded.Height, WasModified: false);

            var (x, y, cropWidth, cropHeight) = ComputeKindleCropRect(decoded.Width, decoded.Height);
            if (cropWidth <= 0 || cropHeight <= 0)
                return null;

            var imageInfo = new SKImageInfo(cropWidth, cropHeight, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var surface = SKSurface.Create(imageInfo);
            if (surface is null)
                return null;

            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);

            using var sourceImage = SKImage.FromBitmap(decoded);
            var srcRect = new SKRect(x, y, x + cropWidth, y + cropHeight);
            var dstRect = new SKRect(0, 0, cropWidth, cropHeight);
            canvas.DrawImage(sourceImage, srcRect, dstRect, new SKSamplingOptions(SKFilterMode.Linear));

            using var snapshot = surface.Snapshot();
            using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, Math.Clamp(jpegQuality, 30, 100));
            if (encoded is null)
                return null;

            byte[] croppedBytes = encoded.ToArray();
            if (croppedBytes.Length == 0)
                return null;

            return new CroppedCoverResult(croppedBytes, cropWidth, cropHeight, WasModified: true);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Detects the MIME type and file extension from image magic bytes.
    /// </summary>
    /// <param name="data">Raw image bytes.</param>
    public static (string MediaType, string Extension) DetectImageFormat(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 8
            && data[0] == 0x89
            && data[1] == 0x50
            && data[2] == 0x4E
            && data[3] == 0x47
            && data[4] == 0x0D
            && data[5] == 0x0A
            && data[6] == 0x1A
            && data[7] == 0x0A)
        {
            return ("image/png", "png");
        }

        if (data.Length >= 6
            && data[0] == 0x47
            && data[1] == 0x49
            && data[2] == 0x46
            && data[3] == 0x38)
        {
            return ("image/gif", "gif");
        }

        if (data.Length >= 12
            && data[0] == 0x52
            && data[1] == 0x49
            && data[2] == 0x46
            && data[3] == 0x46
            && data[8] == 0x57
            && data[9] == 0x45
            && data[10] == 0x42
            && data[11] == 0x50)
        {
            return ("image/webp", "webp");
        }

        return ("image/jpeg", "jpg");
    }

    /// <summary>
    /// Prepares the cover asset according to export options (optionally resizing and compressing to JPEG).
    /// </summary>
    /// <param name="rawBytes">Original cover bytes, or <see langword="null"/> if absent.</param>
    /// <param name="options">Normalized export options.</param>
    /// <returns>Cover asset to embed, or <see langword="null"/> when omitted or unavailable.</returns>
    public static CoverAsset? PrepareCover(byte[]? rawBytes, EpubExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IncludeCover || rawBytes is null || rawBytes.Length == 0)
            return null;

        var (mediaType, extension) = DetectImageFormat(rawBytes);
        var original = new CoverAsset(rawBytes, extension, mediaType);

        if (!options.CompressCover)
            return original;

        var compressed = CompressToJpeg(original, options.CoverMaxWidth, options.CoverQuality);
        return compressed ?? original;
    }

    private static CoverAsset? CompressToJpeg(CoverAsset original, int maxWidth, int quality)
    {
        try
        {
            using var decoded = SKBitmap.Decode(original.Data);
            if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
                return null;

            var (targetWidth, targetHeight) = FitCoverDimensions(decoded.Width, decoded.Height, maxWidth);
            if (targetWidth <= 0 || targetHeight <= 0)
                return null;

            var imageInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var surface = SKSurface.Create(imageInfo);
            if (surface is null)
                return null;

            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);

            var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
            using var sourceImage = SKImage.FromBitmap(decoded);
            canvas.DrawImage(sourceImage, new SKRect(0, 0, targetWidth, targetHeight), sampling);

            using var snapshot = surface.Snapshot();
            using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, Math.Clamp(quality, 30, 95));
            if (encoded is null)
                return null;

            byte[] compressedBytes = encoded.ToArray();
            if (compressedBytes.Length == 0)
                return null;

            bool isJpegOriginal = string.Equals(original.MediaType, "image/jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(original.MediaType, "image/jpg", StringComparison.OrdinalIgnoreCase);

            if (isJpegOriginal && compressedBytes.Length >= original.Data.Length)
                return original;

            return new CoverAsset(compressedBytes, "jpg", "image/jpeg");
        }
        catch
        {
            return null;
        }
    }
}
