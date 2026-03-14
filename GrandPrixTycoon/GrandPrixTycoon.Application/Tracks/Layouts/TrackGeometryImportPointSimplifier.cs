namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackGeometryImportPointSimplifier : ITrackGeometryImportPointSimplifier
{
    public const int MinimumClosedLoopPointFloor = 8;
    public const int MinimumOpenPathPointFloor = 4;

    public IReadOnlyList<TrackGeometryImportPoint> Simplify(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop,
        double tolerance,
        int maxPointCount)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count <= 2)
            return points
                .Select((point, index) => point with { Sequence = index + 1 })
                .ToList();

        var ordered = points
            .OrderBy(x => x.Sequence)
            .ToList();
        var working = isClosedLoop && SamePoint(ordered[0], ordered[^1])
            ? ordered.Take(ordered.Count - 1).ToList()
            : ordered;

        var minimumPointFloor = isClosedLoop ? MinimumClosedLoopPointFloor : MinimumOpenPathPointFloor;
        if (working.Count <= minimumPointFloor)
        {
            return CloseAndResequence(working, isClosedLoop);
        }

        var simplified = DouglasPeucker(working, Math.Max(0.25d, tolerance));
        if (simplified.Count < minimumPointFloor)
        {
            simplified = working.Count <= maxPointCount
                ? working
                : working
                    .Where((_, index) => index % Math.Max(1, (int)Math.Floor(working.Count / (double)minimumPointFloor)) == 0)
                    .ToList();
        }

        if (simplified.Count > maxPointCount)
        {
            var stride = Math.Max(1, (int)Math.Ceiling(simplified.Count / (double)maxPointCount));
            simplified = simplified
                .Where((_, index) => index % stride == 0)
                .ToList();

            if (!SamePoint(simplified[^1], working[^1]))
                simplified.Add(working[^1]);
        }

        return CloseAndResequence(simplified, isClosedLoop);
    }

    private static IReadOnlyList<TrackGeometryImportPoint> CloseAndResequence(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop)
    {
        var finalized = points.ToList();
        if (isClosedLoop && finalized.Count > 0 && !SamePoint(finalized[0], finalized[^1]))
            finalized.Add(finalized[0] with { Sequence = finalized.Count + 1 });

        return finalized
            .Select((point, index) => point with { Sequence = index + 1 })
            .ToList();
    }

    private static List<TrackGeometryImportPoint> DouglasPeucker(
        IReadOnlyList<TrackGeometryImportPoint> points,
        double tolerance)
    {
        if (points.Count <= 2)
            return points.ToList();

        var keep = new bool[points.Count];
        keep[0] = true;
        keep[^1] = true;
        SimplifySection(points, 0, points.Count - 1, tolerance, keep);

        var simplified = new List<TrackGeometryImportPoint>();
        for (var i = 0; i < points.Count; i++)
        {
            if (keep[i])
                simplified.Add(points[i]);
        }

        return simplified;
    }

    private static void SimplifySection(
        IReadOnlyList<TrackGeometryImportPoint> points,
        int firstIndex,
        int lastIndex,
        double tolerance,
        bool[] keep)
    {
        var maxDistance = 0d;
        var maxIndex = -1;
        for (var i = firstIndex + 1; i < lastIndex; i++)
        {
            var distance = PerpendicularDistance(points[i], points[firstIndex], points[lastIndex]);
            if (distance > maxDistance)
            {
                maxDistance = distance;
                maxIndex = i;
            }
        }

        if (maxIndex < 0 || maxDistance <= tolerance)
            return;

        keep[maxIndex] = true;
        SimplifySection(points, firstIndex, maxIndex, tolerance, keep);
        SimplifySection(points, maxIndex, lastIndex, tolerance, keep);
    }

    private static double PerpendicularDistance(
        TrackGeometryImportPoint point,
        TrackGeometryImportPoint lineStart,
        TrackGeometryImportPoint lineEnd)
    {
        var dx = lineEnd.X - lineStart.X;
        var dy = lineEnd.Y - lineStart.Y;
        if (Math.Abs(dx) < double.Epsilon && Math.Abs(dy) < double.Epsilon)
            return Distance(point, lineStart);

        var numerator = Math.Abs((dy * point.X) - (dx * point.Y) + (lineEnd.X * lineStart.Y) - (lineEnd.Y * lineStart.X));
        var denominator = Math.Sqrt((dx * dx) + (dy * dy));
        return numerator / denominator;
    }

    private static double Distance(TrackGeometryImportPoint left, TrackGeometryImportPoint right)
    {
        var dx = left.X - right.X;
        var dy = left.Y - right.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static bool SamePoint(TrackGeometryImportPoint left, TrackGeometryImportPoint right) =>
        Math.Abs(left.X - right.X) < 0.0001d && Math.Abs(left.Y - right.Y) < 0.0001d;
}
