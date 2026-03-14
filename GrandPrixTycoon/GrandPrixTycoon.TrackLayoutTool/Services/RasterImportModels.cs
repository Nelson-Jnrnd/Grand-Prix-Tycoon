using System.Windows;
using System.Windows.Media.Imaging;
using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed record RasterProcessedImage(
    BitmapSource PreviewImage,
    bool[,] ForegroundMask,
    TrackGeometryRasterForegroundPolarity AppliedForegroundPolarity,
    bool AlphaMaskApplied,
    double TransparentPixelRatio,
    int Width,
    int Height);

public sealed record RasterCenterlineCandidate(
    IReadOnlyList<TrackGeometryImportPoint> Points,
    bool IsClosedLoop,
    TrackGeometryRasterExtractionDiagnostics Diagnostics,
    IReadOnlyList<TrackLayoutIssue> Issues);

public sealed record RasterImportPreviewState(
    RasterProcessedImage ProcessedImage,
    RasterCenterlineCandidate Candidate,
    TrackGeometryImportResult ImportResult);

public sealed record RasterPreviewPoint(
    double X,
    double Y);

public sealed record RasterPreviewRect(
    int Left,
    int Top,
    int Width,
    int Height)
{
    public static RasterPreviewRect Full(int width, int height) =>
        new(0, 0, Math.Max(1, width), Math.Max(1, height));

    public Int32Rect ToInt32Rect() =>
        new(Left, Top, Math.Max(1, Width), Math.Max(1, Height));
}
