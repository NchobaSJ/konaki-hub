using SkiaSharp;

namespace Konaki.Marketplace.Infrastructure;

public sealed class PhotoProcessor
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public const int RequestBytes = MaxBytes + 64 * 1024;
    private readonly SemaphoreSlim workers = new(2);

    public async Task<(byte[] Full, byte[] Thumbnail)> ProcessAsync(Stream source, string contentType, CancellationToken cancellation)
    {
        await workers.WaitAsync(cancellation);
        try
        {
            using var data = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(buffer, cancellation)) != 0)
            {
                if (data.Length + read > MaxBytes) throw new InvalidDataException("The image exceeds 10 MB.");
                data.Write(buffer, 0, read);
            }
            return Decode(data.ToArray(), contentType);
        }
        finally { workers.Release(); }
    }

    private static (byte[] Full, byte[] Thumbnail) Decode(byte[] bytes, string contentType)
    {
        if (!SignatureMatches(bytes, contentType))
            throw new InvalidDataException("Upload a JPEG, PNG or WebP image with the matching content type.");
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width is <= 0 or > 6000 || codec.Info.Height is <= 0 or > 6000
            || (long)codec.Info.Width * codec.Info.Height > 16_000_000 || codec.FrameCount > 1)
            throw new InvalidDataException("Upload a static image with no more than 16 megapixels and dimensions up to 6000 pixels.");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("The image is truncated or unreadable.");
        return (Encode(bitmap, codec.EncodedOrigin, 1600, 85), Encode(bitmap, codec.EncodedOrigin, 360, 78));
    }

    private static bool SignatureMatches(ReadOnlySpan<byte> bytes, string contentType) => contentType switch
    {
        "image/jpeg" => bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff }),
        "image/png" => bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
        "image/webp" => bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8),
        _ => false,
    };

    private static byte[] Encode(SKBitmap bitmap, SKEncodedOrigin orientation, int edge, int quality)
    {
        var transform = orientation switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, bitmap.Width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, bitmap.Width, 0, -1, bitmap.Height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, bitmap.Height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, bitmap.Height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, bitmap.Height, -1, 0, bitmap.Width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, bitmap.Width, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        var swap = orientation is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swap ? bitmap.Height : bitmap.Width;
        var height = swap ? bitmap.Width : bitmap.Height;
        var scale = Math.Min(1f, (float)edge / Math.Max(width, height));
        using var surface = SKSurface.Create(new SKImageInfo(Math.Max(1, (int)Math.Ceiling(width * scale)),
            Math.Max(1, (int)Math.Ceiling(height * scale)), SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface is null) throw new InvalidDataException("The image could not be resized.");
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.Scale(scale);
        surface.Canvas.Concat(transform);
        using var image = SKImage.FromBitmap(bitmap);
        surface.Canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        using var encoded = surface.Snapshot();
        using var output = encoded.Encode(SKEncodedImageFormat.Webp, quality);
        return output?.ToArray() ?? throw new InvalidDataException("The image could not be encoded.");
    }
}
