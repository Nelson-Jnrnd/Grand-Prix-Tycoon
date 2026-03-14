using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImportCleanupService
{
    public IReadOnlyList<TrackGeometryImportPoint> RemoveSelectedRange(
        IReadOnlyList<TrackGeometryImportPoint> points,
        int startIndex,
        int endIndex,
        bool isClosedLoop)
    {
        ArgumentNullException.ThrowIfNull(points);

        if (points.Count <= 2)
            return Resequence(points);

        var min = Math.Max(0, Math.Min(startIndex, endIndex));
        var max = Math.Min(points.Count - 1, Math.Max(startIndex, endIndex));
        if (min == max)
            return DeleteSelectedPoints(points, [min], isClosedLoop);

        var retained = new List<TrackGeometryImportPoint>();
        for (var index = 0; index < points.Count; index++)
        {
            if (index > min && index < max)
                continue;

            retained.Add(points[index]);
        }

        return NormalizeForLoopState(retained, isClosedLoop);
    }

    public IReadOnlyList<TrackGeometryImportPoint> DeleteSelectedPoints(
        IReadOnlyList<TrackGeometryImportPoint> points,
        IReadOnlyCollection<int> selectedIndexes,
        bool isClosedLoop)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(selectedIndexes);

        if (points.Count <= 2 || selectedIndexes.Count == 0)
            return Resequence(points);

        var selected = new HashSet<int>(selectedIndexes.Where(index => index >= 0 && index < points.Count));
        if (selected.Count == 0 || selected.Count >= points.Count - 1)
            return Resequence(points);

        var retained = points
            .Where((_, index) => !selected.Contains(index))
            .ToList();

        return NormalizeForLoopState(retained, isClosedLoop);
    }

    public IReadOnlyList<TrackGeometryImportPoint> DeleteTailToNearestEndpoint(
        IReadOnlyList<TrackGeometryImportPoint> points,
        int selectedIndex)
    {
        ArgumentNullException.ThrowIfNull(points);

        if (points.Count <= 2 || selectedIndex < 0 || selectedIndex >= points.Count)
            return Resequence(points);

        var removeFromStart = selectedIndex <= (points.Count - 1 - selectedIndex);
        var retained = removeFromStart
            ? points.Skip(selectedIndex).ToList()
            : points.Take(selectedIndex + 1).ToList();

        return Resequence(retained);
    }

    public (IReadOnlyList<TrackGeometryImportPoint> Points, bool IsClosedLoop) CloseLoop(
        IReadOnlyList<TrackGeometryImportPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        if (points.Count < 2)
            return (Resequence(points), false);

        var closed = points.ToList();
        if (!SameCoordinates(closed[0], closed[^1]))
        {
            closed.Add(new TrackGeometryImportPoint
            {
                Sequence = closed.Count + 1,
                X = closed[0].X,
                Y = closed[0].Y
            });
        }

        return (Resequence(closed), true);
    }

    private static IReadOnlyList<TrackGeometryImportPoint> NormalizeForLoopState(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop)
    {
        var normalized = points.ToList();
        if (!isClosedLoop)
            return Resequence(normalized);

        if (normalized.Count < 2)
            return Resequence(normalized);

        if (SameCoordinates(normalized[0], normalized[^1]))
        {
            return Resequence(normalized);
        }

        normalized.Add(new TrackGeometryImportPoint
        {
            Sequence = normalized.Count + 1,
            X = normalized[0].X,
            Y = normalized[0].Y
        });
        return Resequence(normalized);
    }

    private static IReadOnlyList<TrackGeometryImportPoint> Resequence(IReadOnlyList<TrackGeometryImportPoint> points) =>
        points.Select((point, index) => new TrackGeometryImportPoint
        {
            Sequence = index + 1,
            X = point.X,
            Y = point.Y
        }).ToList();

    private static bool SameCoordinates(TrackGeometryImportPoint left, TrackGeometryImportPoint right) =>
        Math.Abs(left.X - right.X) < 0.000001d &&
        Math.Abs(left.Y - right.Y) < 0.000001d;
}
