using System.Windows.Media;
using System.Windows.Media.Imaging;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class RasterImportReviewStateTests
{
    private readonly RasterImportReviewState _reviewState = new(
        new RasterImageProcessingService(),
        new RasterCenterlineExtractionService(),
        new TrackGeometryRasterExtractionValidator(),
        new TrackGeometryImportPointSimplifier(),
        new RasterImportCleanupService());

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
            new RasterProcessedImage(bitmap, new bool[4, 4], 4, 4),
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
}
