using System.Windows.Media;
using System.Windows.Media.Imaging;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class RasterImportReviewStateTests
{
    private readonly RasterImportReviewState _reviewState = new(
        new RasterImageProcessingService(),
        new RasterCenterlineExtractionService(),
        new TrackGeometryRasterExtractionValidator(),
        new TrackGeometryImportPointSimplifier(),
        new RasterImportCleanupService(),
        new RasterImportSmoothingService());

    [Fact]
    public void RemoveSelectedRange_RemovesInteriorSegmentAndResequencesPoints()
    {
        var preview = BuildOpenPreviewState();

        var updated = _reviewState.RemoveSelectedRange(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            1,
            3,
            null,
            "Fixture",
            null,
            "Removed a spur.",
            4200d);

        Assert.False(updated.ImportResult.IsClosedLoop);
        Assert.True(updated.ImportResult.Points.Count < preview.ImportResult.Points.Count);
        Assert.Equal(
            Enumerable.Range(1, updated.ImportResult.Points.Count).ToArray(),
            updated.ImportResult.Points.Select(point => point.Sequence).ToArray());
        Assert.DoesNotContain(updated.ImportResult.Issues, issue => issue.Code == "Raster.Points.Order");
    }

    [Fact]
    public void InsertPointAtSegment_InsertsPointIntoOpenScaffold()
    {
        var preview = BuildOpenPreviewState();

        var updated = _reviewState.InsertPointAtSegment(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            1,
            new TrackGeometryImportPoint { Sequence = 3, X = 32d, Y = 12d },
            null,
            "Fixture",
            null,
            "Inserted point.",
            4200d);

        Assert.False(updated.ImportResult.IsClosedLoop);
        Assert.Equal(preview.ImportResult.Points.Count + 1, updated.ImportResult.Points.Count);
        Assert.Equal(32d, updated.ImportResult.Points[2].X, 6);
        Assert.Equal(12d, updated.ImportResult.Points[2].Y, 6);
    }

    [Fact]
    public void InsertPointAtSegment_PreservesClosedLoopDuplicate()
    {
        var preview = BuildClosedPreviewState();

        var updated = _reviewState.InsertPointAtSegment(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png"
            },
            preview,
            1,
            new TrackGeometryImportPoint { Sequence = 3, X = 35d, Y = 10d },
            null,
            "Fixture",
            null,
            "Inserted point.",
            4200d);

        Assert.True(updated.ImportResult.IsClosedLoop);
        Assert.Equal(preview.ImportResult.Points.Count + 1, updated.ImportResult.Points.Count);
        Assert.Equal(updated.ImportResult.Points[0].X, updated.ImportResult.Points[^1].X, 6);
        Assert.Equal(updated.ImportResult.Points[0].Y, updated.ImportResult.Points[^1].Y, 6);
        Assert.DoesNotContain(updated.ImportResult.Issues, issue => issue.Code == "Raster.Loop.Open");
    }

    [Fact]
    public void MovePoint_UpdatesSelectedPointWithoutChangingCount()
    {
        var preview = BuildOpenPreviewState();

        var updated = _reviewState.MovePoint(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            2,
            new TrackGeometryImportPoint { Sequence = 3, X = 41d, Y = 18d },
            null,
            "Fixture",
            null,
            "Moved point.",
            4200d);

        Assert.Equal(preview.ImportResult.Points.Count, updated.ImportResult.Points.Count);
        Assert.Equal(41d, updated.ImportResult.Points[2].X, 6);
        Assert.Equal(18d, updated.ImportResult.Points[2].Y, 6);
    }

    [Fact]
    public void PreviewMovePoint_KeepsFullPointListDuringDrag()
    {
        var preview = BuildSimplificationSensitiveOpenPreviewState();

        var dragPreview = _reviewState.PreviewMovePoint(
            preview,
            3,
            new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 0.2d });

        var finalized = _reviewState.MovePoint(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            3,
            new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 0.2d },
            null,
            "Fixture",
            null,
            "Dragged point.",
            4200d);

        Assert.Equal(preview.ImportResult.Points.Count, dragPreview.ImportResult.Points.Count);
        Assert.True(finalized.ImportResult.Points.Count <= dragPreview.ImportResult.Points.Count);
        Assert.Equal(30d, dragPreview.ImportResult.Points[3].X, 6);
        Assert.Equal(0.2d, dragPreview.ImportResult.Points[3].Y, 6);
    }

    [Fact]
    public void PreviewMovePoint_OnClosedLoopTerminalDuplicateUpdatesStartPoint()
    {
        var preview = BuildClosedPreviewState();

        var updated = _reviewState.PreviewMovePoint(
            preview,
            preview.ImportResult.Points.Count - 1,
            new TrackGeometryImportPoint { Sequence = preview.ImportResult.Points.Count, X = 8d, Y = 9d });

        Assert.True(updated.ImportResult.IsClosedLoop);
        Assert.Equal(8d, updated.ImportResult.Points[0].X, 6);
        Assert.Equal(9d, updated.ImportResult.Points[0].Y, 6);
        Assert.Equal(updated.ImportResult.Points[0].X, updated.ImportResult.Points[^1].X, 6);
        Assert.Equal(updated.ImportResult.Points[0].Y, updated.ImportResult.Points[^1].Y, 6);
    }

    [Fact]
    public void PreviewSmoothPoints_PreservesPointCountSequenceAndReducesNoisyStraightDeviation()
    {
        var preview = BuildNoisyStraightPreviewState();

        var smoothed = _reviewState.PreviewSmoothPoints(preview, 0.6d);

        Assert.Equal(preview.ImportResult.Points.Count, smoothed.ImportResult.Points.Count);
        Assert.Equal(
            Enumerable.Range(1, smoothed.ImportResult.Points.Count).ToArray(),
            smoothed.ImportResult.Points.Select(point => point.Sequence).ToArray());
        Assert.True(Math.Abs(smoothed.ImportResult.Points[1].Y) < Math.Abs(preview.ImportResult.Points[1].Y));
        Assert.True(Math.Abs(smoothed.ImportResult.Points[2].Y) < Math.Abs(preview.ImportResult.Points[2].Y));
        Assert.True(Math.Abs(smoothed.ImportResult.Points[3].Y) < Math.Abs(preview.ImportResult.Points[3].Y));
    }

    [Fact]
    public void PreviewSmoothPoints_ClosedLoopPreservesDuplicateClosure()
    {
        var preview = BuildClosedPreviewState();

        var smoothed = _reviewState.PreviewSmoothPoints(preview, 0.5d);

        Assert.True(smoothed.ImportResult.IsClosedLoop);
        Assert.Equal(preview.ImportResult.Points.Count, smoothed.ImportResult.Points.Count);
        Assert.Equal(smoothed.ImportResult.Points[0].X, smoothed.ImportResult.Points[^1].X, 6);
        Assert.Equal(smoothed.ImportResult.Points[0].Y, smoothed.ImportResult.Points[^1].Y, 6);
    }

    [Fact]
    public void ApplySmoothedPoints_CommitsSmoothedGeometryWithoutDroppingPoints()
    {
        var preview = BuildNoisyStraightPreviewState();
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "fixture.png",
            AllowOpenScaffold = true
        };

        var updated = _reviewState.ApplySmoothedPoints(
            request,
            preview,
            0.75d,
            null,
            "Fixture",
            null,
            "Applied smoothing.",
            4200d);

        Assert.Equal(preview.ImportResult.Points.Count, updated.ImportResult.Points.Count);
        Assert.Equal(preview.ImportResult.Points[0].X, updated.ImportResult.Points[0].X, 6);
        Assert.Equal(preview.ImportResult.Points[^1].X, updated.ImportResult.Points[^1].X, 6);
        Assert.True(Math.Abs(updated.ImportResult.Points[1].Y) < Math.Abs(preview.ImportResult.Points[1].Y));
        Assert.DoesNotContain(updated.ImportResult.Issues, issue => issue.Severity == TrackLayoutIssueSeverity.Error);
    }

    [Fact]
    public void DeleteSelectedPoints_RemovesPreviewSelectionAndResequences()
    {
        var preview = BuildOpenPreviewState();

        var updated = _reviewState.DeleteSelectedPoints(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            [1, 2],
            null,
            "Fixture",
            null,
            "Deleted points.",
            4200d);

        Assert.Equal(preview.ImportResult.Points.Count - 2, updated.ImportResult.Points.Count);
        Assert.Equal(
            Enumerable.Range(1, updated.ImportResult.Points.Count).ToArray(),
            updated.ImportResult.Points.Select(point => point.Sequence).ToArray());
    }

    [Fact]
    public void DeleteTailToNearestEndpoint_TrimsOpenScaffoldWithoutClosingIt()
    {
        var preview = BuildOpenPreviewState();

        var updated = _reviewState.DeleteTailToNearestEndpoint(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            1,
            null,
            "Fixture",
            null,
            "Trimmed tail.",
            4200d);

        Assert.False(updated.ImportResult.IsClosedLoop);
        Assert.True(updated.ImportResult.Points.Count < preview.ImportResult.Points.Count);
        Assert.Equal(1, updated.ImportResult.Points[0].Sequence);
    }

    [Fact]
    public void CloseLoop_ClosesOpenPreviewAndClearsOpenLoopError()
    {
        var preview = BuildOpenPreviewState();
        var request = new TrackGeometryRasterImportRequest
        {
            SourcePath = "fixture.png",
            AllowOpenScaffold = false
        };

        var updated = _reviewState.CloseLoop(
            request,
            preview,
            null,
            "Fixture",
            null,
            "Closed loop.",
            4200d);

        Assert.True(updated.ImportResult.IsClosedLoop);
        Assert.Equal(updated.ImportResult.Points[0].X, updated.ImportResult.Points[^1].X, 6);
        Assert.Equal(updated.ImportResult.Points[0].Y, updated.ImportResult.Points[^1].Y, 6);
        Assert.DoesNotContain(updated.ImportResult.Issues, issue => issue.Code == "Raster.Loop.Open");
    }

    [Fact]
    public void MovePoint_AvoidsUnsafeSimplificationCollapse()
    {
        var preview = BuildSimplificationSensitiveOpenPreviewState();

        var updated = _reviewState.MovePoint(
            new TrackGeometryRasterImportRequest
            {
                SourcePath = "fixture.png",
                AllowOpenScaffold = true
            },
            preview,
            3,
            new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 0.2d },
            null,
            "Fixture",
            null,
            "Dragged point.",
            4200d);

        Assert.True(updated.ImportResult.Points.Count >= TrackGeometryImportPointSimplifier.MinimumOpenPathPointFloor);
        Assert.DoesNotContain(updated.ImportResult.Issues, issue => issue.Code == "Raster.Simplification.Aggressive");
    }

    [Fact]
    public void ResolveInsertSegmentStartIndex_AppendsToEndForOpenScaffoldWithoutSelection()
    {
        var index = RasterImportWindow.ResolveInsertSegmentStartIndex(
            BuildOpenPreviewState().ImportResult.Points,
            [],
            isClosedLoop: false);

        Assert.Equal(4, index);
    }

    [Fact]
    public void ResolveInsertSegmentStartIndex_InsertsAfterSelectedPoint()
    {
        var index = RasterImportWindow.ResolveInsertSegmentStartIndex(
            BuildOpenPreviewState().ImportResult.Points,
            [2],
            isClosedLoop: false);

        Assert.Equal(2, index);
    }

    [Fact]
    public void ResolveInsertSegmentStartIndex_AppendsBeforeClosureDuplicateForClosedLoopWithoutSelection()
    {
        var index = RasterImportWindow.ResolveInsertSegmentStartIndex(
            BuildClosedPreviewState().ImportResult.Points,
            [],
            isClosedLoop: true);

        Assert.Equal(4, index);
    }

    [Fact]
    public void ResolveInsertSegmentStartIndex_TreatsClosedLoopTerminalDuplicateAsLastEditablePoint()
    {
        var closedPoints = BuildClosedPreviewState().ImportResult.Points;
        var index = RasterImportWindow.ResolveInsertSegmentStartIndex(
            closedPoints,
            [closedPoints.Count - 1],
            isClosedLoop: true);

        Assert.Equal(4, index);
    }

    private static RasterImportPreviewState BuildClosedPreviewState()
    {
        var open = BuildOpenPreviewState();
        return new RasterImportPreviewState(
            open.ProcessedImage,
            open.Candidate with
            {
                IsClosedLoop = true,
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 5d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 25d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 40d, Y = 15d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 35d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 15d, Y = 45d },
                    new TrackGeometryImportPoint { Sequence = 6, X = 5d, Y = 5d }
                ]
            },
            open.ImportResult with
            {
                IsClosedLoop = true,
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 5d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 25d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 40d, Y = 15d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 35d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 15d, Y = 45d },
                    new TrackGeometryImportPoint { Sequence = 6, X = 5d, Y = 5d }
                ],
                Issues = []
            });
    }

    private static RasterImportPreviewState BuildOpenPreviewState()
    {
        var bitmap = BitmapSource.Create(
            4,
            4,
            96d,
            96d,
            PixelFormats.Bgra32,
            null,
            new byte[4 * 4 * 4],
            4 * 4);
        bitmap.Freeze();

        return new RasterImportPreviewState(
            new RasterProcessedImage(bitmap, new bool[4, 4], TrackGeometryRasterForegroundPolarity.Auto, false, 0d, 4, 4),
            new RasterCenterlineCandidate(
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 5d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 25d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 40d, Y = 15d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 35d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 15d, Y = 45d }
                ],
                false,
                new TrackGeometryRasterExtractionDiagnostics(),
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.Open", "Open fixture.")]),
            new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.RasterExtracted,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 5d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 25d, Y = 5d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 40d, Y = 15d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 35d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 15d, Y = 45d }
                ],
                Issues = [new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Loop.Open", "Open fixture.")]
            });
    }

    private static RasterImportPreviewState BuildSimplificationSensitiveOpenPreviewState()
    {
        var bitmap = BitmapSource.Create(
            4,
            4,
            96d,
            96d,
            PixelFormats.Bgra32,
            null,
            new byte[4 * 4 * 4],
            4 * 4);
        bitmap.Freeze();

        var points =
        new[]
        {
            new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
            new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 0d },
            new TrackGeometryImportPoint { Sequence = 3, X = 20d, Y = 0d },
            new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 0d },
            new TrackGeometryImportPoint { Sequence = 5, X = 40d, Y = 0d }
        };

        return new RasterImportPreviewState(
            new RasterProcessedImage(bitmap, new bool[4, 4], TrackGeometryRasterForegroundPolarity.Auto, false, 0d, 4, 4),
            new RasterCenterlineCandidate(
                points,
                false,
                new TrackGeometryRasterExtractionDiagnostics(),
                []),
            new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.RasterExtracted,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                Points = points,
                Issues = []
            });
    }

    private static RasterImportPreviewState BuildNoisyStraightPreviewState()
    {
        var bitmap = BitmapSource.Create(
            4,
            4,
            96d,
            96d,
            PixelFormats.Bgra32,
            null,
            new byte[4 * 4 * 4],
            4 * 4);
        bitmap.Freeze();

        var points =
        new[]
        {
            new TrackGeometryImportPoint { Sequence = 1, X = 0d, Y = 0d },
            new TrackGeometryImportPoint { Sequence = 2, X = 10d, Y = 3d },
            new TrackGeometryImportPoint { Sequence = 3, X = 20d, Y = -2d },
            new TrackGeometryImportPoint { Sequence = 4, X = 30d, Y = 2d },
            new TrackGeometryImportPoint { Sequence = 5, X = 40d, Y = 0d }
        };

        return new RasterImportPreviewState(
            new RasterProcessedImage(bitmap, new bool[4, 4], TrackGeometryRasterForegroundPolarity.Auto, false, 0d, 4, 4),
            new RasterCenterlineCandidate(
                points,
                false,
                new TrackGeometryRasterExtractionDiagnostics(),
                []),
            new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.RasterExtracted,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                Points = points,
                Issues = []
            });
    }
}
