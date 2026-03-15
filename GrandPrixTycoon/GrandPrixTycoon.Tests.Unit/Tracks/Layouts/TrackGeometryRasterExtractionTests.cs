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
        var template = new (double X, double Y)[]
        {
            (0d, 0d),
            (10d, 10d),
            (0d, 10d),
            (10d, 0d)
        };
        var densePoints = Enumerable.Range(0, 620)
            .Select(index => new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = template[index % template.Length].X,
                Y = template[index % template.Length].Y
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

    [Fact]
    public void Validate_DoesNotWarnForExplicitlyClosedSimpleLoop()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "simple-loop.png"
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = true,
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 3, X = 10d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 4, X = 0d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 5, X = 0d, Y = 0d }
            ]
        };

        var validation = _validator.Validate(request, result);

        Assert.DoesNotContain(validation.Issues, x => x.Code == "Raster.Geometry.SelfCrossing");
    }

    [Fact]
    public void Validate_SurfacesGapBridgeAndHeavyPruningWarnings()
    {
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "bridge.png"
        };
        var result = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = true,
            RasterDiagnostics = new TrackGeometryRasterExtractionDiagnostics
            {
                GapAutoBridged = true,
                GapBridgeDistance = 2d,
                PrunedLeafPathCount = 3,
                PrunedPixelCount = 24
            },
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 0d },
                new TrackGeometryImportPoint { Sequence = 3, X = 10d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 4, X = 0d, Y = 10d },
                new TrackGeometryImportPoint { Sequence = 5, X = 0d, Y = 0d }
            ]
        };

        var validation = _validator.Validate(request, result);

        Assert.Contains(validation.Issues, x => x.Code == "Raster.Geometry.GapBridged");
        Assert.Contains(validation.Issues, x => x.Code == "Raster.Geometry.HeavyPruning");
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

        AssertClosedCandidate(candidate, minimumPointCount: 8);
    }

    [Fact]
    public void Extract_SingleStrokeAutoClosesSmallGap()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildBrokenLoopBitmap(TrackGeometryRasterExtractionMode.SingleStroke), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.SingleStroke,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 8d, Y = 8d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.True(candidate.Diagnostics.GapAutoBridged);
    }

    [Fact]
    public void Extract_TrackBandAutoClosesSmallGap()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildBrokenLoopBitmap(TrackGeometryRasterExtractionMode.TrackBand), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.TrackBand,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 8d, Y = 8d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.True(candidate.Diagnostics.GapAutoBridged || candidate.IsClosedLoop, Describe(candidate));
    }

    [Theory]
    [InlineData(TrackGeometryRasterExtractionMode.SingleStroke)]
    [InlineData(TrackGeometryRasterExtractionMode.TrackBand)]
    public void Extract_PrunesShortSpurAndKeepsClosedLoop(TrackGeometryRasterExtractionMode mode)
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildLoopWithSpurBitmap(mode), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            mode,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 8d, Y = 8d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.True(candidate.Diagnostics.PrunedLeafPathCount > 0);
    }

    [Fact]
    public void Extract_TrackBandHandlesNoisyBand()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildNoisyTrackBandBitmap(), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.TrackBand,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 8d, Y = 8d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
    }

    [Fact]
    public void Extract_LeavesGenuinelyFragmentedInputOpen()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildFragmentedBitmap(), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.SingleStroke,
            TrackGeometryImportLoopDirection.Auto,
            null);

        Assert.False(candidate.IsClosedLoop);
        Assert.Contains(candidate.Issues, x => x.Code == "Raster.Component.Open");
    }

    [Fact]
    public void Extract_AutoModeHandlesTransparentBackgroundWithoutChoosingCanvasBounds()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(
            BuildTransparentLoopBitmap(),
            new TrackGeometryRasterPreprocessOptions
            {
                ForegroundPolarity = TrackGeometryRasterForegroundPolarity.Auto
            });

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.Auto,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 40d, Y = 20d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.True(candidate.Diagnostics.AlphaMaskApplied);
        Assert.InRange(candidate.Diagnostics.TransparentPixelRatio, 0.10d, 1d);
        Assert.True(candidate.Diagnostics.SelectedComponentBorderTouchRatio < 0.18d, Describe(candidate));
    }

    [Fact]
    public void Extract_AutoModeRejectsBorderDominantDarkBackgroundCandidate()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(
            BuildDarkBackgroundTrackBitmap(),
            new TrackGeometryRasterPreprocessOptions
            {
                ForegroundPolarity = TrackGeometryRasterForegroundPolarity.Auto,
                Threshold = 0.45d
            });

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.Auto,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 80d, Y = 24d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.Equal(TrackGeometryRasterExtractionFamily.TrackBandMedialAxis, candidate.Diagnostics.ExtractionFamily);
        Assert.True(candidate.Diagnostics.MedialAxisPixelCount > 0, Describe(candidate));
        Assert.True(candidate.Diagnostics.MeanLocalRadius > 0d, Describe(candidate));
        Assert.True(candidate.Diagnostics.DominantCycleScore > 0d, Describe(candidate));
        Assert.True(candidate.Diagnostics.SelectedComponentBoundingBoxCoverage < 0.92d, Describe(candidate));
        Assert.True(candidate.Diagnostics.SelectedComponentBorderTouchRatio < 0.18d, Describe(candidate));
    }

    [Fact]
    public void Extract_TrackBandVariableWidthPreservesRadiusDiagnostics()
    {
        var processor = new RasterImageProcessingService();
        var extractor = new RasterCenterlineExtractionService();
        var processed = processor.Process(BuildVariableWidthTrackBandBitmap(), new TrackGeometryRasterPreprocessOptions());

        var candidate = extractor.Extract(
            processed,
            TrackGeometryRasterExtractionMode.TrackBand,
            TrackGeometryImportLoopDirection.Clockwise,
            new TrackGeometryImportStartFinishHint { X = 70d, Y = 24d });

        AssertClosedCandidate(candidate, minimumPointCount: 8);
        Assert.Equal(TrackGeometryRasterExtractionFamily.TrackBandMedialAxis, candidate.Diagnostics.ExtractionFamily);
        Assert.True(candidate.Diagnostics.MaxLocalRadius > candidate.Diagnostics.MinLocalRadius, Describe(candidate));
        Assert.True(candidate.Diagnostics.FinalResampledPointCount >= 8, Describe(candidate));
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

    private static BitmapSource BuildTransparentLoopBitmap()
    {
        const int width = 64;
        const int height = 48;
        var pixels = new byte[width * height * 4];

        DrawRectangleStroke(pixels, width, height, 12, 10, 36, 22, 2, r: 0, g: 0, b: 0, a: 255);
        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildDarkBackgroundTrackBitmap()
    {
        const int width = 120;
        const int height = 64;
        var pixels = new byte[width * height * 4];
        FillColor(pixels, 24, 24, 24, 255);

        DrawRectangleStroke(pixels, width, height, 8, 8, width - 16, height - 16, 2, r: 0, g: 0, b: 0, a: 255);
        DrawRectangleStroke(pixels, width, height, 16, 14, 88, 36, 8, r: 70, g: 70, b: 70, a: 255);
        DrawRectangleStroke(pixels, width, height, 14, 12, 92, 40, 2, r: 255, g: 150, b: 0, a: 255);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildVariableWidthTrackBandBitmap()
    {
        const int width = 120;
        const int height = 64;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        DrawRectangleStroke(pixels, width, height, 18, 12, 84, 40, 10);
        DrawRectangleStroke(pixels, width, height, 62, 10, 40, 44, 16);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildBrokenLoopBitmap(TrackGeometryRasterExtractionMode mode)
    {
        const int width = 40;
        const int height = 40;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        DrawRectangleStroke(pixels, width, height, 8, 8, 24, 20, mode == TrackGeometryRasterExtractionMode.TrackBand ? 4 : 1);
        ClearPixels(pixels, width, 19, 8, 2, mode == TrackGeometryRasterExtractionMode.TrackBand ? 4 : 1);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildLoopWithSpurBitmap(TrackGeometryRasterExtractionMode mode)
    {
        const int width = 40;
        const int height = 40;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        DrawRectangleStroke(pixels, width, height, 8, 8, 24, 20, mode == TrackGeometryRasterExtractionMode.TrackBand ? 4 : 1);
        DrawVerticalStroke(pixels, width, height, 20, 8, 7, mode == TrackGeometryRasterExtractionMode.TrackBand ? 3 : 1);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildNoisyTrackBandBitmap()
    {
        const int width = 40;
        const int height = 40;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        DrawRectangleStroke(pixels, width, height, 8, 8, 24, 20, 4);
        SetBlackPixel(pixels, width, height, 7, 7);
        SetBlackPixel(pixels, width, height, 8, 7);
        SetBlackPixel(pixels, width, height, 31, 27);
        SetBlackPixel(pixels, width, height, 32, 27);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static BitmapSource BuildFragmentedBitmap()
    {
        const int width = 40;
        const int height = 40;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        DrawHorizontalStroke(pixels, width, height, 6, 10, 8, 1);
        DrawVerticalStroke(pixels, width, height, 28, 20, 8, 1);

        return BitmapSource.Create(width, height, 96d, 96d, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    private static void DrawRectangleStroke(byte[] pixels, int width, int height, int left, int top, int rectWidth, int rectHeight, int thickness, byte r = 0, byte g = 0, byte b = 0, byte a = 255)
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

                SetPixel(pixels, width, height, x, y, r, g, b, a);
            }
        }
    }

    private static void DrawHorizontalStroke(byte[] pixels, int width, int height, int left, int top, int length, int thickness)
    {
        for (var y = top; y < top + thickness; y++)
        {
            for (var x = left; x < left + length; x++)
                SetBlackPixel(pixels, width, height, x, y);
        }
    }

    private static void DrawVerticalStroke(byte[] pixels, int width, int height, int left, int top, int length, int thickness)
    {
        for (var y = top; y < top + length; y++)
        {
            for (var x = left; x < left + thickness; x++)
                SetBlackPixel(pixels, width, height, x, y);
        }
    }

    private static void ClearPixels(byte[] pixels, int width, int left, int top, int length, int thickness)
    {
        for (var y = top; y < top + thickness; y++)
        {
            for (var x = left; x < left + length; x++)
            {
                var index = ((y * width) + x) * 4;
                pixels[index] = 255;
                pixels[index + 1] = 255;
                pixels[index + 2] = 255;
                pixels[index + 3] = 255;
            }
        }
    }

    private static void AssertClosedCandidate(RasterCenterlineCandidate candidate, int minimumPointCount)
    {
        Assert.True(candidate.Points.Count >= minimumPointCount, Describe(candidate));
        Assert.True(candidate.IsClosedLoop, Describe(candidate));

        var dx = candidate.Points[0].X - candidate.Points[^1].X;
        var dy = candidate.Points[0].Y - candidate.Points[^1].Y;
        Assert.InRange(Math.Sqrt((dx * dx) + (dy * dy)), 0d, 0.01d);

        var interiorPoints = candidate.Points
            .Skip(1)
            .Take(candidate.Points.Count - 2)
            .Select(point => (point.X, point.Y))
            .ToList();
        Assert.Equal(interiorPoints.Count, interiorPoints.Distinct().Count());
    }

    private static string Describe(RasterCenterlineCandidate candidate) =>
        $"closed={candidate.IsClosedLoop}, points={candidate.Points.Count}, " +
        $"initBranches={candidate.Diagnostics.InitialBranchNodeCount}, initEndpoints={candidate.Diagnostics.InitialEndpointCount}, " +
        $"finalBranches={candidate.Diagnostics.FinalBranchNodeCount}, finalEndpoints={candidate.Diagnostics.FinalEndpointCount}, " +
        $"pruned={candidate.Diagnostics.PrunedLeafPathCount}/{candidate.Diagnostics.PrunedPixelCount}, " +
        $"bridged={candidate.Diagnostics.GapAutoBridged}, bridgeDist={candidate.Diagnostics.GapBridgeDistance}, " +
        $"issues=[{string.Join(", ", candidate.Issues.Select(x => x.Code))}]";

    private static void SetBlackPixel(byte[] pixels, int width, int height, int x, int y)
        => SetPixel(pixels, width, height, x, y, 0, 0, 0, 255);

    private static void SetPixel(byte[] pixels, int width, int height, int x, int y, byte r, byte g, byte b, byte a)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
            return;

        var index = ((y * width) + x) * 4;
        pixels[index] = b;
        pixels[index + 1] = g;
        pixels[index + 2] = r;
        pixels[index + 3] = a;
    }

    private static void FillColor(byte[] pixels, byte r, byte g, byte b, byte a)
    {
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = b;
            pixels[index + 1] = g;
            pixels[index + 2] = r;
            pixels[index + 3] = a;
        }
    }
}
