using SkiaSharp;

/// <summary>Decodes a bounded still image and stores only re-encoded pixels, never the source file.</summary>
public sealed class PhotoEncoder
{
    public const int MaxBytes = 8 * 1024 * 1024;
    private const int MaxPixels = 25_000_000;
    private const int LongEdge = 2000;

    public CatalogPhoto Encode(IFormFile file)
    {
        if (file.Length is <= 0 or > MaxBytes)
            throw new InvalidDataException("Размер каждой фотографии должен быть от 1 байта до 8 МБ.");

        using var stream = file.OpenReadStream();
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)
            || codec.FrameCount > 1 || (long)codec.Info.Width * codec.Info.Height > MaxPixels
            || Math.Max(codec.Info.Width, codec.Info.Height) > 10000)
            throw new InvalidDataException("Нужно статичное изображение JPEG, PNG или WebP до 25 Мп и 10 000 пикселей по стороне.");

        var info = codec.Info;
        using var bitmap = new SKBitmap(info.Width, info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("Не удалось прочитать фотографию целиком.");

        var scale = Math.Min(1f, (float)LongEdge / Math.Max(info.Width, info.Height));
        var width = Math.Max(1, (int)Math.Round(info.Width * scale));
        var height = Math.Max(1, (int)Math.Round(info.Height * scale));
        var rotate = (int)codec.EncodedOrigin >= 5;
        using var output = new SKBitmap(rotate ? height : width, rotate ? width : height);
        using var canvas = new SKCanvas(output);
        canvas.Clear(SKColors.Transparent);
        // Apply the camera orientation before dropping EXIF metadata.
        canvas.Translate(output.Width / 2f, output.Height / 2f);
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.RotateDegrees(-90); break;
        }
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, SKRect.Create(-width / 2f, -height / 2f, width, height),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        using var data = output.Encode(SKEncodedImageFormat.Webp, 88);
        return new CatalogPhoto { Data = data?.ToArray() ?? throw new InvalidDataException("Ошибка обработки фото.") };
    }
}
