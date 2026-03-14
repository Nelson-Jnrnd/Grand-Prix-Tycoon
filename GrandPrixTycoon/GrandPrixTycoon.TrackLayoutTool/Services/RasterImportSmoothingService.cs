using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImportSmoothingService
{
    public IReadOnlyList<TrackGeometryImportPoint> Smooth(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop,
        double strength)
    {
        ArgumentNullException.ThrowIfNull(points);

        var clampedStrength = Math.Clamp(strength, 0d, 1d);
        if (points.Count == 0 || clampedStrength <= 0d)
            return ClonePoints(points);

        var workingPoints = isClosedLoop
            ? RemoveDuplicateTerminalPoint(points)
            : ClonePoints(points);

        if ((!isClosedLoop && workingPoints.Count < 3) || (isClosedLoop && workingPoints.Count < 3))
            return ResequenceAndCloseIfNeeded(workingPoints, isClosedLoop);

        var iterations = Math.Max(1, (int)Math.Ceiling(clampedStrength * 3d));
        var blend = clampedStrength / iterations;
        var smoothed = workingPoints;

        for (var iteration = 0; iteration < iterations; iteration++)
            smoothed = SmoothSinglePass(smoothed, isClosedLoop, blend);

        return ResequenceAndCloseIfNeeded(smoothed, isClosedLoop);
    }

    private static List<TrackGeometryImportPoint> SmoothSinglePass(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop,
        double blend)
    {
        var smoothed = new List<TrackGeometryImportPoint>(points.Count);
        for (var index = 0; index < points.Count; index++)
        {
            if (!isClosedLoop && (index == 0 || index == points.Count - 1))
            {
                smoothed.Add(ClonePoint(points[index], index + 1));
                continue;
            }

            var previousIndex = index == 0 ? points.Count - 1 : index - 1;
            var nextIndex = index == points.Count - 1 ? 0 : index + 1;
            var previous = points[previousIndex];
            var current = points[index];
            var next = points[nextIndex];

            var midpointX = (previous.X + next.X) / 2d;
            var midpointY = (previous.Y + next.Y) / 2d;
            var straightenedX = current.X + ((midpointX - current.X) * blend);
            var straightenedY = current.Y + ((midpointY - current.Y) * blend);

            smoothed.Add(new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = straightenedX,
                Y = straightenedY
            });
        }

        return smoothed;
    }

    private static List<TrackGeometryImportPoint> RemoveDuplicateTerminalPoint(IReadOnlyList<TrackGeometryImportPoint> points)
    {
        if (points.Count >= 2 &&
            AreEquivalent(points[0], points[^1]))
        {
            return points
                .Take(points.Count - 1)
                .Select((point, index) => ClonePoint(point, index + 1))
                .ToList();
        }

        return ClonePoints(points);
    }

    private static IReadOnlyList<TrackGeometryImportPoint> ResequenceAndCloseIfNeeded(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop)
    {
        var resequenced = points
            .Select((point, index) => ClonePoint(point, index + 1))
            .ToList();

        if (!isClosedLoop || resequenced.Count == 0)
            return resequenced;

        resequenced.Add(ClonePoint(resequenced[0], resequenced.Count + 1));
        return resequenced;
    }

    private static List<TrackGeometryImportPoint> ClonePoints(IReadOnlyList<TrackGeometryImportPoint> points) =>
        points
            .Select((point, index) => ClonePoint(point, index + 1))
            .ToList();

    private static TrackGeometryImportPoint ClonePoint(TrackGeometryImportPoint point, int sequence) =>
        new()
        {
            Sequence = sequence,
            X = point.X,
            Y = point.Y
        };

    private static bool AreEquivalent(TrackGeometryImportPoint left, TrackGeometryImportPoint right) =>
        Math.Abs(left.X - right.X) < 0.0001d &&
        Math.Abs(left.Y - right.Y) < 0.0001d;
}
