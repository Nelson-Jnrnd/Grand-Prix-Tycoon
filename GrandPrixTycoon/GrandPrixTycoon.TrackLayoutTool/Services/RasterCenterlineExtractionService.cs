using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterCenterlineExtractionService
{
    public RasterCenterlineCandidate Extract(
        RasterProcessedImage processedImage,
        TrackGeometryRasterExtractionMode extractionMode,
        TrackGeometryImportLoopDirection preferredLoopDirection,
        TrackGeometryImportStartFinishHint? startFinishHint)
    {
        ArgumentNullException.ThrowIfNull(processedImage);

        var workingMask = (bool[,])processedImage.ForegroundMask.Clone();
        var skeleton = extractionMode == TrackGeometryRasterExtractionMode.TrackBand
            ? Skeletonize(workingMask)
            : Skeletonize(workingMask);

        var component = FindLargestComponent(skeleton);
        if (component.Count == 0)
        {
            return new RasterCenterlineCandidate(
                [],
                false,
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Missing", "No usable centerline candidate could be extracted from the processed raster image.")]);
        }

        var adjacency = BuildAdjacency(component);
        var branchNodes = adjacency.Count(x => x.Value.Count > 2);
        var endpoints = adjacency
            .Where(x => x.Value.Count <= 1)
            .Select(x => x.Key)
            .ToList();
        var isClosedLoop = endpoints.Count == 0 && branchNodes == 0;

        var ordered = OrderComponentPoints(adjacency, endpoints, isClosedLoop, startFinishHint);
        if (ordered.Count < 2)
        {
            return new RasterCenterlineCandidate(
                [],
                false,
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Invalid", "The extracted centerline candidate was too fragmented to order into a path.")]);
        }

        ordered = ApplyPreferredDirection(ordered, isClosedLoop, preferredLoopDirection);
        var issues = new List<TrackLayoutIssue>();
        if (branchNodes > 0)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.Branching",
                "The dominant extracted component still contains branch-like pixels; review the candidate carefully."));
        }

        if (!isClosedLoop && endpoints.Count != 2)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.Open",
                "The extracted path is open or fragmented and may require manual cleanup."));
        }

        return new RasterCenterlineCandidate(
            ordered.Select((point, index) => new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = point.X,
                Y = point.Y
            }).ToList(),
            isClosedLoop,
            issues);
    }

    private static bool[,] Skeletonize(bool[,] mask)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var working = (bool[,])mask.Clone();
        var changed = true;

        while (changed)
        {
            changed = false;
            var toRemove = new List<(int X, int Y)>();
            for (var y = 1; y < height - 1; y++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    if (!working[y, x] || !ShouldRemovePixel(working, x, y, firstSubIteration: true))
                        continue;

                    toRemove.Add((x, y));
                }
            }

            if (toRemove.Count > 0)
            {
                changed = true;
                foreach (var pixel in toRemove)
                    working[pixel.Y, pixel.X] = false;
            }

            toRemove.Clear();
            for (var y = 1; y < height - 1; y++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    if (!working[y, x] || !ShouldRemovePixel(working, x, y, firstSubIteration: false))
                        continue;

                    toRemove.Add((x, y));
                }
            }

            if (toRemove.Count <= 0)
                continue;

            changed = true;
            foreach (var pixel in toRemove)
                working[pixel.Y, pixel.X] = false;
        }

        return working;
    }

    private static bool ShouldRemovePixel(bool[,] mask, int x, int y, bool firstSubIteration)
    {
        var p2 = mask[y - 1, x];
        var p3 = mask[y - 1, x + 1];
        var p4 = mask[y, x + 1];
        var p5 = mask[y + 1, x + 1];
        var p6 = mask[y + 1, x];
        var p7 = mask[y + 1, x - 1];
        var p8 = mask[y, x - 1];
        var p9 = mask[y - 1, x - 1];

        var neighbors = CountTrue(p2, p3, p4, p5, p6, p7, p8, p9);
        if (neighbors is < 2 or > 6)
            return false;

        var transitions = CountTransitions(p2, p3, p4, p5, p6, p7, p8, p9);
        if (transitions != 1)
            return false;

        return firstSubIteration
            ? !(p2 && p4 && p6) && !(p4 && p6 && p8)
            : !(p2 && p4 && p8) && !(p2 && p6 && p8);
    }

    private static int CountTrue(params bool[] values) => values.Count(value => value);

    private static int CountTransitions(params bool[] values)
    {
        var transitions = 0;
        for (var i = 0; i < values.Length; i++)
        {
            var current = values[i];
            var next = values[(i + 1) % values.Length];
            if (!current && next)
                transitions++;
        }

        return transitions;
    }

    private static HashSet<(int X, int Y)> FindLargestComponent(bool[,] mask)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var visited = new bool[height, width];
        HashSet<(int X, int Y)> best = [];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!mask[y, x] || visited[y, x])
                    continue;

                var component = new HashSet<(int X, int Y)>();
                var queue = new Queue<(int X, int Y)>();
                queue.Enqueue((x, y));
                visited[y, x] = true;

                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    component.Add(current);
                    foreach (var neighbor in EnumerateNeighbors(current.X, current.Y))
                    {
                        if (neighbor.X < 0 || neighbor.Y < 0 || neighbor.X >= width || neighbor.Y >= height)
                            continue;

                        if (!mask[neighbor.Y, neighbor.X] || visited[neighbor.Y, neighbor.X])
                            continue;

                        visited[neighbor.Y, neighbor.X] = true;
                        queue.Enqueue(neighbor);
                    }
                }

                if (component.Count > best.Count)
                    best = component;
            }
        }

        return best;
    }

    private static Dictionary<(int X, int Y), List<(int X, int Y)>> BuildAdjacency(HashSet<(int X, int Y)> component)
    {
        var adjacency = new Dictionary<(int X, int Y), List<(int X, int Y)>>();
        foreach (var point in component)
        {
            var cardinalNeighbors = EnumerateCardinalNeighbors(point.X, point.Y)
                .Where(component.Contains)
                .ToList();
            adjacency[point] = cardinalNeighbors.Count > 0
                ? cardinalNeighbors
                : EnumerateDiagonalNeighbors(point.X, point.Y)
                    .Where(component.Contains)
                    .ToList();
        }

        return adjacency;
    }

    private static List<(int X, int Y)> OrderComponentPoints(
        IReadOnlyDictionary<(int X, int Y), List<(int X, int Y)>> adjacency,
        IReadOnlyList<(int X, int Y)> endpoints,
        bool isClosedLoop,
        TrackGeometryImportStartFinishHint? startFinishHint)
    {
        var start = SelectStartNode(adjacency.Keys, endpoints, startFinishHint, isClosedLoop);
        var ordered = new List<(int X, int Y)> { start };
        var visitedEdges = new HashSet<((int X, int Y) Left, (int X, int Y) Right)>();
        (int X, int Y)? previous = null;
        var current = start;
        var maxSteps = adjacency.Count + 4;

        for (var step = 0; step < maxSteps; step++)
        {
            var next = adjacency[current]
                .Where(candidate => previous is null || candidate != previous.Value)
                .OrderBy(candidate => DistanceSquared(candidate, startFinishHint))
                .FirstOrDefault();

            if (next == default && adjacency[current].Count > 0)
                next = adjacency[current][0];

            if (next == default)
                break;

            var edge = NormalizeEdge(current, next);
            if (!visitedEdges.Add(edge))
            {
                if (isClosedLoop)
                    ordered.Add(next);

                break;
            }

            ordered.Add(next);
            previous = current;
            current = next;

            if (!isClosedLoop && endpoints.Contains(current) && current != start)
                break;
        }

        return ordered;
    }

    private static (int X, int Y) SelectStartNode(
        IEnumerable<(int X, int Y)> candidates,
        IReadOnlyList<(int X, int Y)> endpoints,
        TrackGeometryImportStartFinishHint? hint,
        bool isClosedLoop)
    {
        var pool = !isClosedLoop && endpoints.Count > 0 ? endpoints : candidates.ToList();
        if (hint is null)
            return pool.OrderBy(point => point.Y).ThenBy(point => point.X).First();

        return pool
            .OrderBy(point => DistanceSquared(point, hint))
            .ThenBy(point => point.Y)
            .ThenBy(point => point.X)
            .First();
    }

    private static List<(int X, int Y)> ApplyPreferredDirection(
        List<(int X, int Y)> ordered,
        bool isClosedLoop,
        TrackGeometryImportLoopDirection preferredLoopDirection)
    {
        if (!isClosedLoop || preferredLoopDirection == TrackGeometryImportLoopDirection.Auto || ordered.Count < 4)
            return ordered;

        var area = 0d;
        for (var i = 0; i < ordered.Count - 1; i++)
            area += (ordered[i].X * ordered[i + 1].Y) - (ordered[i + 1].X * ordered[i].Y);

        var isClockwise = area > 0d;
        if ((preferredLoopDirection == TrackGeometryImportLoopDirection.Clockwise && isClockwise) ||
            (preferredLoopDirection == TrackGeometryImportLoopDirection.CounterClockwise && !isClockwise))
        {
            return ordered;
        }

        var reversed = ordered.Take(ordered.Count - 1).Reverse().ToList();
        reversed.Add(reversed[0]);
        return reversed;
    }

    private static IEnumerable<(int X, int Y)> EnumerateNeighbors(int x, int y)
    {
        for (var yOffset = -1; yOffset <= 1; yOffset++)
        {
            for (var xOffset = -1; xOffset <= 1; xOffset++)
            {
                if (xOffset == 0 && yOffset == 0)
                    continue;

                yield return (x + xOffset, y + yOffset);
            }
        }
    }

    private static IEnumerable<(int X, int Y)> EnumerateCardinalNeighbors(int x, int y)
    {
        yield return (x, y - 1);
        yield return (x + 1, y);
        yield return (x, y + 1);
        yield return (x - 1, y);
    }

    private static IEnumerable<(int X, int Y)> EnumerateDiagonalNeighbors(int x, int y)
    {
        yield return (x - 1, y - 1);
        yield return (x + 1, y - 1);
        yield return (x + 1, y + 1);
        yield return (x - 1, y + 1);
    }

    private static ((int X, int Y) Left, (int X, int Y) Right) NormalizeEdge((int X, int Y) left, (int X, int Y) right) =>
        left.CompareTo(right) <= 0 ? (left, right) : (right, left);

    private static double DistanceSquared((int X, int Y) point, TrackGeometryImportStartFinishHint? hint)
    {
        if (hint is null)
            return 0d;

        var dx = point.X - hint.X;
        var dy = point.Y - hint.Y;
        return (dx * dx) + (dy * dy);
    }
}
