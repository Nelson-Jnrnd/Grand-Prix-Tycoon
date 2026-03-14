using System.Windows.Media;
using System.Windows.Media.Imaging;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackGeometryRasterExtractionTests
{
    private readonly TrackGeometryRasterExtractionValidator _validator = new();

    [Fact]
    public void Validate_RejectsOpenScaffoldByDefault()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "test.png",
            AllowOpenScaffold = false
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = false,
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 0d }
            ]
        };

        var validation = _validator.Validate(request, result);

        Assert.True(validation.HasErrors);
        Assert.Contains(validation.Issues, x => x.Code == "Raster.Loop.Open");
    }

    [Fact]
    public void Validate_AllowsOpenScaffoldWhenExplicitlyEnabled()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "test.png",
            AllowOpenScaffold = true
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = false,
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 0d }
            ]
        };

        var validation = _validator.Validate(request, result);

        Assert.DoesNotContain(validation.Issues, x => x.Code == "Raster.Loop.Open");
    }

    [Fact]
    public void Validate_SurfacesDenseAndSelfCrossingWarnings()
    {
        var densePoints = Enumerable.Range(0, 620)
            .Select(index => new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = index % 2 == 0 ? index : index - 1,
                Y = index
            })
            .ToList();
        densePoints[^1] = densePoints[0] with { Sequence = densePoints.Count };

        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "dense.png"
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = true,
            Points = densePoints
        };

        var validation = _validator.Validate(request, result);

        Assert.Contains(validation.Issues, x => x.Code == "Raster.Points.Dense");
        Assert.Contains(validation.Issues, x => x.Code == "Raster.Geometry.SelfCrossing");
    }

    [Fact]
    public void Validate_SurfacesJaggedWarning()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "jagged.png"
        };
        var points = new List<TrackGeometryImportPoint>();
        for (var index = 0; index < 24; index++)
        {
            points.Add(new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = index,
                Y = index % 2 == 0 ? 0d : 10d
            });
        }

        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = false,
            Points = points
        };

        var validation = _validator.Validate(request, result);

        Assert.Contains(validation.Issues, x => x.Code == "Raster.Geometry.Jagged");
    }

    [Fact]
    public void Validate_SurfacesSelfCrossingWarning()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "crossing.png"
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = true,
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 3, X = 0d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 4, X = 10d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 5, X = 0d, Y = 0d }
            ]
        };

        var validation = _validator.Validate(request, result);

        Assert.Contains(validation.Issues, x => x.Code == "Raster.Geometry.SelfCrossing");
    }

    [Theory]
    [InlineData(TrackGeometryRasterExtractionMode.SingleStroke)]
    [InlineData(TrackGeometryRasterExtractionMode.TrackBand)]
    public void Extract_ProducesDeterministicCandidateFromSyntheticBitmap(TrackGeometryRasterExtractionMode mode)
    {
        var bitmap = BuildSyntheticLoopBitmap(mode);
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();

        var processed = processor.Process(bitmap, new TrackGeometryRasterPreprocessOptions
        {
            Threshold = 0.5d
        });

        var candidate = extractor.Extract(
            processed,
            mode,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 8d, Y = 8d });

        Assert.True(candidate.Points.Count >= 8);
        Assert.True(candidate.IsClosedLoop);
        var dx = candidate.Points[0].X - candidate.Points[^1].X;
        var dy = candidate.Points[0].Y - candidate.Points[^1].Y;
        Assert.InRange(Math.Sqrt((dx * dx) + (dy * dy)), 0d, 2d);
    }

    private static BitmapSource BuildSyntheticLoopBitmap(TrackGeometryRasterExtractionMode mode)
    {
        const int width = 40;
        const int height = 40;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        if (mode == TrackGeometryRasterExtractionMode.SingleStroke)
        {
            DrawRectangleStroke(pixels, width, height, 8, 8, 24, 20, 1);
        }
        else
        {
            DrawRectangleStroke(pixels, width, height, 8, 8, 24, 20, 4);
        }

        return BitmapSource.Create(
            width,
            height,
            96d,
            96d,
            PixelFormats.Bgra32,
            null,
            pixels,
            width * 4);
    }

    private static void DrawRectangleStroke(byte[] pixels, int width, int height, int left, int top, int rectWidth, int rectHeight, int thickness)
    {
        for (var y = top; y < top + rectHeight; y++)
        {
            for (var x = left; x < left + rectWidth; x++)
            {
                var onBorder =
                    x < left + thickness ||
                    x >= left + rectWidth - thickness ||
                    y < top + thickness ||
                    y >= top + rectHeight - thickness;

                if (!onBorder)
                    continue;

                SetBlackPixel(pixels, width, height, x, y);
            }
        }
    }

    private static void SetBlackPixel(byte[] pixels, int width, int height, int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
            return;

        var index = ((y * width) + x) * 4;
        pixels[index] = 0;
        pixels[index + 1] = 0;
        pixels[index + 2] = 0;
        pixels[index + 3] = 255;
    }
}
