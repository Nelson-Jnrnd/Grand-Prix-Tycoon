using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImageProcessingService
{
    public BitmapSource LoadSourceImage(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    public RasterProcessedImage Process(
        BitmapSource sourceImage,
        TrackGeometryRasterPreprocessOptions options)
    {
        ArgumentNullException.ThrowIfNull(sourceImage);
        ArgumentNullException.ThrowIfNull(options);

        var cropped = Crop(sourceImage, options);
        var rotated = Rotate(cropped, options.RotationDegrees);
        var normalized = EnsureBgra32(rotated);

        var width = normalized.PixelWidth;
        var height = normalized.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[stride * height];
        normalized.CopyPixels(pixels, stride, 0);

        var previewPixels = new byte[pixels.Length];
        var threshold = Math.Clamp(options.Threshold, 0.05d, 0.95d) * 255d;
        var brightness = Math.Clamp(options.BrightnessScale, 0.2d, 3d);
        var foregroundMask = new bool[height, width];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * stride) + (x * 4);
                var blue = pixels[index];
                var green = pixels[index + 1];
                var red = pixels[index + 2];
                var grayscale = ((red * 0.299d) + (green * 0.587d) + (blue * 0.114d)) * brightness;
                if (options.InvertColors)
                    grayscale = 255d - grayscale;

                grayscale = Math.Clamp(grayscale, 0d, 255d);
                var isForeground = grayscale <= threshold;
                foregroundMask[y, x] = isForeground;

                var preview = isForeground ? (byte)0 : (byte)255;
                previewPixels[index] = preview;
                previewPixels[index + 1] = preview;
                previewPixels[index + 2] = preview;
                previewPixels[index + 3] = 255;
            }
        }

        var previewImage = BitmapSource.Create(
            width,
            height,
            96d,
            96d,
            PixelFormats.Bgra32,
            null,
            previewPixels,
            stride);
        previewImage.Freeze();

        return new RasterProcessedImage(previewImage, foregroundMask, width, height);
    }

    private static BitmapSource Crop(BitmapSource sourceImage, TrackGeometryRasterPreprocessOptions options)
    {
        var left = Math.Clamp(options.CropLeft, 0, Math.Max(0, sourceImage.PixelWidth - 1));
        var top = Math.Clamp(options.CropTop, 0, Math.Max(0, sourceImage.PixelHeight - 1));
        var maxWidth = sourceImage.PixelWidth - left;
        var maxHeight = sourceImage.PixelHeight - top;
        var width = options.CropWidth is > 0 ? Math.Min(options.CropWidth.Value, maxWidth) : maxWidth;
        var height = options.CropHeight is > 0 ? Math.Min(options.CropHeight.Value, maxHeight) : maxHeight;
        var rect = new Int32Rect(left, top, Math.Max(1, width), Math.Max(1, height));
        var cropped = new CroppedBitmap(sourceImage, rect);
        cropped.Freeze();
        return cropped;
    }

    private static BitmapSource Rotate(BitmapSource sourceImage, double rotationDegrees)
    {
        var normalized = NormalizeRightAngle(rotationDegrees);
        if (Math.Abs(normalized) < double.Epsilon)
            return sourceImage;

        var transformed = new TransformedBitmap(sourceImage, new RotateTransform(normalized));
        transformed.Freeze();
        return transformed;
    }

    private static BitmapSource EnsureBgra32(BitmapSource sourceImage)
    {
        if (sourceImage.Format == PixelFormats.Bgra32)
            return sourceImage;

        var converted = new FormatConvertedBitmap(sourceImage, PixelFormats.Bgra32, null, 0d);
        converted.Freeze();
        return converted;
    }

    private static double NormalizeRightAngle(double rotationDegrees)
    {
        var normalized = rotationDegrees % 360d;
        if (normalized < 0d)
            normalized += 360d;

        return normalized switch
        {
            >= 315d or < 45d => 0d,
            < 135d => 90d,
            < 225d => 180d,
            _ => 270d
        };
    }
}
