namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackGeometryRasterExtractionValidator : ITrackGeometryRasterExtractionValidator
{
    public TrackGeometryRasterExtractionValidationResult Validate(
        TrackGeometryRasterImportRequest request,
        TrackGeometryImportResult result)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(result);

        var issues = new List<TrackLayoutIssue>();
        var points = result.Points
            .OrderBy(x => x.Sequence)
            .ToList();

        if (points.Count < 2)
        {
            issues.Add(Error(
                "Raster.Points.Count",
                "Raster extraction must produce at least two ordered points.",
                nameof(result.Points)));
            return new TrackGeometryRasterExtractionValidationResult(issues);
        }

        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            {
                issues.Add(Error(
                    "Raster.Points.Numeric",
                    "Raster extraction produced non-finite point coordinates.",
                    $"Points[{i}]"));
            }

            if (i > 0 && points[i - 1].Sequence >= point.Sequence)
            {
                issues.Add(Error(
                    "Raster.Points.Order",
                    "Raster extraction points must be in strictly increasing sequence order.",
                    $"Points[{i}].Sequence"));
            }
        }

        if (!request.AllowOpenScaffold && !result.IsClosedLoop)
        {
            issues.Add(Error(
                "Raster.Loop.Open",
                "Raster extraction did not produce a usable loop. Enable open-scaffold acceptance only for manual cleanup workflows.",
                nameof(result.IsClosedLoop)));
        }

        if (points.Count > 600)
        {
            issues.Add(Warning(
                "Raster.Points.Dense",
                "Raster extraction produced a dense centerline and may need simplification before authoring review.",
                nameof(result.Points)));
        }

        if (HasJaggedGeometry(points))
        {
            issues.Add(Warning(
                "Raster.Geometry.Jagged",
                "Raster extraction appears jagged or noisy and may need cleanup.",
                nameof(result.Points)));
        }

        if (TrackLayoutGeometrySelfIntersectionDetector.HasSelfCrossing(points, result.IsClosedLoop))
        {
            issues.Add(Warning(
                "Raster.Geometry.SelfCrossing",
                "Raster extraction appears to self-cross. Review the imported loop before accepting it.",
                nameof(result.Points)));
        }

        if (LooksBranchLike(points, result.IsClosedLoop))
        {
            issues.Add(Warning(
                "Raster.Geometry.BranchLike",
                "Raster extraction shows repeated interior coordinates that may indicate branch or spur artifacts.",
                nameof(result.Points)));
        }

        if (result.RasterDiagnostics?.GapAutoBridged == true)
        {
            var distanceMessage = result.RasterDiagnostics.GapBridgeDistance is { } distance
                ? $" A gap of {distance:0.0}px was bridged automatically."
                : string.Empty;
            issues.Add(Warning(
                "Raster.Geometry.GapBridged",
                $"Raster extraction required automatic loop repair.{distanceMessage}",
                nameof(result.RasterDiagnostics)));
        }

        if (result.RasterDiagnostics is { PrunedLeafPathCount: > 2 } ||
            result.RasterDiagnostics is { PrunedPixelCount: > 18 })
        {
            issues.Add(Warning(
                "Raster.Geometry.HeavyPruning",
                "Raster extraction required heavy spur pruning and should be reviewed before acceptance.",
                nameof(result.RasterDiagnostics)));
        }

        if (result.RasterDiagnostics is { SelectedComponentBorderTouchRatio: >= 0.18d })
        {
            issues.Add(Warning(
                "Raster.Component.BorderTouch",
                "Raster extraction selected a component with heavy border contact; verify that the image frame/background was not chosen.",
                nameof(result.RasterDiagnostics)));
        }

        if (result.RasterDiagnostics is { SelectedComponentBoundingBoxCoverage: >= 0.92d })
        {
            issues.Add(Warning(
                "Raster.Component.FrameLike",
                "Raster extraction selected a component that spans almost the full image bounds and may represent the background/frame.",
                nameof(result.RasterDiagnostics)));
        }

        return new TrackGeometryRasterExtractionValidationResult(issues);
    }

    private static bool HasJaggedGeometry(IReadOnlyList<TrackGeometryImportPoint> points)
    {
        if (points.Count < 4)
            return false;

        var sharpTurns = 0;
        var samples = 0;
        for (var i = 1; i < points.Count - 1; i++)
        {
            var ax = points[i].X - points[i - 1].X;
            var ay = points[i].Y - points[i - 1].Y;
            var bx = points[i + 1].X - points[i].X;
            var by = points[i + 1].Y - points[i].Y;
            var magA = Math.Sqrt((ax * ax) + (ay * ay));
            var magB = Math.Sqrt((bx * bx) + (by * by));
            if (magA < 0.0001d || magB < 0.0001d)
                continue;

            samples++;
            var cosine = ((ax * bx) + (ay * by)) / (magA * magB);
            if (cosine < -0.4d)
                sharpTurns++;
        }

        return samples >= 8 && sharpTurns >= Math.Max(4, samples / 4);
    }

    private static bool LooksBranchLike(IReadOnlyList<TrackGeometryImportPoint> points, bool isClosedLoop)
    {
        var duplicates = new HashSet<(int X, int Y)>();
        for (var i = 0; i < points.Count; i++)
        {
            if (isClosedLoop && (i == 0 || i == points.Count - 1))
                continue;

            var key = ((int)Math.Round(points[i].X), (int)Math.Round(points[i].Y));
            if (!duplicates.Add(key))
                return true;
        }

        return false;
    }

    private static TrackLayoutIssue Error(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Error, code, message, path);

    private static TrackLayoutIssue Warning(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Warning, code, message, path);
}
