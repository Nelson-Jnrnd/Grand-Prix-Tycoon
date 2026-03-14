using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterCenterlineExtractionService
{
    private const int SpurLengthThreshold = 10;
    private const double SingleStrokeGapThreshold = 3d;
    private const double TrackBandGapThreshold = 6d;
    private const int MaxCandidateEndpointsForAutoBridge = 6;
    private const double BorderTouchPenalty = 2500d;
    private const double CanvasCoveragePenalty = 3500d;
    private const double FullFrameCoverageThreshold = 0.92d;

    public RasterCenterlineCandidate Extract(
        RasterProcessedImage processedImage,
        TrackGeometryRasterExtractionMode extractionMode,
        TrackGeometryImportLoopDirection preferredLoopDirection,
        TrackGeometryImportStartFinishHint? startFinishHint)
    {
        ArgumentNullException.ThrowIfNull(processedImage);

        var effectiveMode = extractionMode == TrackGeometryRasterExtractionMode.Auto
            ? InferExtractionMode(processedImage.ForegroundMask)
            : extractionMode;

        var baseMask = effectiveMode == TrackGeometryRasterExtractionMode.TrackBand
            ? PrepareTrackBandMask(processedImage.ForegroundMask)
            : PrepareSingleStrokeMask(processedImage.ForegroundMask);

        var components = FindComponents(baseMask)
            .Select(component => AnalyzeComponent(component, effectiveMode, processedImage.Width, processedImage.Height))
            .Where(candidate => candidate is not null)
            .Select(candidate => candidate!)
            .ToList();

        if (components.Count == 0)
        {
            return new RasterCenterlineCandidate(
                [],
                false,
                new TrackGeometryRasterExtractionDiagnostics(),
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Missing", "No usable centerline candidate could be extracted from the processed raster image.")]);
        }

        var best = SelectBestCandidate(components);
        if (best.OrderedPoints.Count < 2)
        {
            return new RasterCenterlineCandidate(
                [],
                false,
                best.Diagnostics,
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Invalid", "The extracted centerline candidate was too fragmented to order into a path.")]);
        }

        var bestDiagnostics = best.Diagnostics with
        {
            CandidateComponentCount = components.Count,
            AlphaMaskApplied = processedImage.AlphaMaskApplied,
            TransparentPixelRatio = processedImage.TransparentPixelRatio,
            AppliedForegroundPolarity = processedImage.AppliedForegroundPolarity
        };

        var ordered = best.IsClosedLoop
            ? RotateClosedLoopToHint(best.OrderedPoints, startFinishHint)
            : best.OrderedPoints;
        ordered = ApplyPreferredDirection(ordered, best.IsClosedLoop, preferredLoopDirection);
        ordered = NormalizeOrderedPoints(ordered, best.IsClosedLoop);
        if (best.IsClosedLoop && ordered.Count > 0 && ordered[^1] != ordered[0])
            ordered.Add(ordered[0]);

        var issues = new List<TrackLayoutIssue>();
        if (best.Diagnostics.InitialBranchNodeCount > 0)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.Branching",
                "The extracted component contained branch-like pixels; review the candidate carefully."));
        }

        if (best.Diagnostics.GapAutoBridged)
        {
            var bridgeDistance = best.Diagnostics.GapBridgeDistance is { } distance
                ? $" A gap of {distance:0.0}px was auto-bridged."
                : string.Empty;
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.GapBridged",
                $"The extracted loop required automatic gap repair.{bridgeDistance}"));
        }

        if (best.Diagnostics.PrunedLeafPathCount > 0)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.Pruned",
                $"Removed {best.Diagnostics.PrunedLeafPathCount} short spur path(s) ({best.Diagnostics.PrunedPixelCount} px total) before loop extraction."));
        }

        if (!best.IsClosedLoop)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.Open",
                "The extracted path is open or fragmented and may require manual cleanup."));
        }

        if (best.Diagnostics.SelectedComponentBorderTouchRatio >= 0.18d)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.BorderTouch",
                "The selected candidate touches the image border heavily and may still include background or frame artifacts."));
        }

        if (best.Diagnostics.SelectedComponentBoundingBoxCoverage >= FullFrameCoverageThreshold)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Component.FrameLike",
                "The selected candidate spans almost the whole image bounds and may be frame-like rather than a track loop."));
        }

        return new RasterCenterlineCandidate(
            ordered.Select((point, index) => new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = point.X,
                Y = point.Y
            }).ToList(),
            best.IsClosedLoop,
            bestDiagnostics,
            issues);
    }

    private static bool[,] PrepareSingleStrokeMask(bool[,] mask)
    {
        var component = FindLargestComponent(mask);
        if (component.Count == 0)
            return mask;

        var bounds = ComputeBounds(component);
        var area = Math.Max(1, bounds.Width * bounds.Height);
        var density = component.Count / (double)area;
        return density <= 0.18d ? BuildMask(component, mask.GetLength(1), mask.GetLength(0)) : Skeletonize(mask);
    }

    private static bool[,] PrepareTrackBandMask(bool[,] mask)
    {
        var closed = CloseMask(mask, radius: 2);
        return Skeletonize(closed);
    }

    private static CandidateAnalysis? AnalyzeComponent(
        HashSet<(int X, int Y)> component,
        TrackGeometryRasterExtractionMode extractionMode,
        int imageWidth,
        int imageHeight)
    {
        if (component.Count < 2)
            return null;

        var bounds = ComputeBounds(component);
        var borderTouchCount = CountBorderTouches(component, imageWidth, imageHeight);
        var borderTouchRatio = component.Count == 0 ? 0d : borderTouchCount / (double)component.Count;
        var boundingBoxCoverage = (bounds.Width * bounds.Height) / (double)Math.Max(1, imageWidth * imageHeight);
        var graph = BuildGraph(component);
        var initialBranchNodeCount = CountNodesByDegree(graph, minimumDegree: 3);
        var initialEndpointCount = CountNodesByDegree(graph, maximumDegree: 1);

        var pruned = CloneGraph(graph);
        var pruning = PruneShortLeafPaths(pruned, SpurLengthThreshold);
        var finalBranchNodeCount = CountNodesByDegree(pruned, minimumDegree: 3);
        var finalEndpointCount = CountNodesByDegree(pruned, maximumDegree: 1);

        var gapRepair = TryRepairSmallGap(
            pruned,
            extractionMode == TrackGeometryRasterExtractionMode.TrackBand
                ? TrackBandGapThreshold
                : SingleStrokeGapThreshold);

        var cycleCore = BuildCycleCore(pruned);
        var finalGraph = cycleCore.Count >= 3 ? cycleCore : pruned;
        finalBranchNodeCount = CountNodesByDegree(finalGraph, minimumDegree: 3);
        finalEndpointCount = CountNodesByDegree(finalGraph, maximumDegree: 1);

        var isClosedLoop = cycleCore.Count >= 3
                           || (finalBranchNodeCount == 0 && finalEndpointCount == 0 && finalGraph.Count >= 3);
        var ordered = isClosedLoop
            ? ExtractClosedLoop(finalGraph)
            : ExtractOpenPath(finalGraph);

        if (!isClosedLoop &&
            finalBranchNodeCount == 0 &&
            finalEndpointCount == 2 &&
            ordered.Count >= 3 &&
            ShouldForceCloseNearLoop(ordered, extractionMode))
        {
            ordered.Add(ordered[0]);
            isClosedLoop = true;
        }

        return new CandidateAnalysis(
            ordered,
            isClosedLoop,
            new TrackGeometryRasterExtractionDiagnostics
            {
                InitialComponentCount = component.Count,
                SelectedComponentPixelCount = component.Count,
                SelectedComponentBorderTouchCount = borderTouchCount,
                SelectedComponentBorderTouchRatio = borderTouchRatio,
                SelectedComponentBoundingBoxCoverage = boundingBoxCoverage,
                InitialBranchNodeCount = initialBranchNodeCount,
                InitialEndpointCount = initialEndpointCount,
                FinalBranchNodeCount = finalBranchNodeCount,
                FinalEndpointCount = finalEndpointCount,
                PrunedLeafPathCount = pruning.PrunedLeafPathCount,
                PrunedPixelCount = pruning.PrunedPixelCount,
                GapAutoBridged = gapRepair.Bridged,
                GapBridgeDistance = gapRepair.Distance,
                RawExtractedPointCount = ordered.Count
            });
    }

    private static CandidateAnalysis SelectBestCandidate(IReadOnlyList<CandidateAnalysis> candidates) =>
        candidates
            .OrderByDescending(candidate => Score(candidate))
            .First();

    private static double Score(CandidateAnalysis candidate)
    {
        var count = candidate.OrderedPoints.Count;
        var diagnostics = candidate.Diagnostics;
        return count
               + (candidate.IsClosedLoop ? 10000d : 0d)
               - (diagnostics.SelectedComponentBorderTouchRatio * BorderTouchPenalty)
               - (diagnostics.SelectedComponentBoundingBoxCoverage * CanvasCoveragePenalty)
               - (diagnostics.FinalEndpointCount * 500d)
               - (diagnostics.FinalBranchNodeCount * 500d)
               - (diagnostics.PrunedPixelCount * 0.1d)
               - (diagnostics.SelectedComponentBoundingBoxCoverage >= FullFrameCoverageThreshold ? 5000d : 0d);
    }

    private static TrackGeometryRasterExtractionMode InferExtractionMode(bool[,] mask)
    {
        var component = FindLargestComponent(mask);
        if (component.Count == 0)
            return TrackGeometryRasterExtractionMode.TrackBand;

        var bounds = ComputeBounds(component);
        var area = Math.Max(1, bounds.Width * bounds.Height);
        var density = component.Count / (double)area;
        return density <= 0.14d
            ? TrackGeometryRasterExtractionMode.SingleStroke
            : TrackGeometryRasterExtractionMode.TrackBand;
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> BuildGraph(HashSet<(int X, int Y)> component)
    {
        var graph = component.ToDictionary(point => point, _ => new HashSet<(int X, int Y)>());
        foreach (var point in component)
        {
            var cardinalNeighbors = EnumerateCardinalNeighbors(point.X, point.Y)
                .Where(component.Contains)
                .ToList();
            var selectedNeighbors = cardinalNeighbors.Count > 0
                ? cardinalNeighbors
                : EnumerateDiagonalNeighbors(point.X, point.Y)
                    .Where(component.Contains)
                    .ToList();

            foreach (var neighbor in selectedNeighbors)
            {
                graph[point].Add(neighbor);
                graph[neighbor].Add(point);
            }
        }

        return graph;
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> CloneGraph(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph) =>
        graph.ToDictionary(
            pair => pair.Key,
            pair => new HashSet<(int X, int Y)>(pair.Value));

    private static PruningResult PruneShortLeafPaths(
        Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph,
        int maxLeafLength)
    {
        var prunedLeafPathCount = 0;
        var prunedPixelCount = 0;
        var changed = true;

        while (changed)
        {
            changed = false;
            var leaves = graph
                .Where(pair => pair.Value.Count <= 1)
                .Select(pair => pair.Key)
                .ToList();

            foreach (var leaf in leaves)
            {
                if (!graph.ContainsKey(leaf) || graph[leaf].Count != 1)
                    continue;

                var path = TraceLeafPath(graph, leaf);
                if (path.Count == 0 || path.Count > maxLeafLength)
                    continue;

                var terminal = path[^1];
                if (!graph.TryGetValue(terminal, out var neighbors) || neighbors.Count <= 2)
                    continue;

                foreach (var node in path)
                    RemoveNode(graph, node);

                prunedLeafPathCount++;
                prunedPixelCount += path.Count;
                changed = true;
            }
        }

        return new PruningResult(prunedLeafPathCount, prunedPixelCount);
    }

    private static List<(int X, int Y)> TraceLeafPath(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph,
        (int X, int Y) leaf)
    {
        var path = new List<(int X, int Y)>();
        (int X, int Y)? previous = null;
        var current = leaf;

        while (true)
        {
            if (!graph.ContainsKey(current))
                break;

            path.Add(current);
            var neighbors = graph[current]
                .Where(neighbor => previous is null || neighbor != previous.Value)
                .ToList();

            if (neighbors.Count != 1)
                break;

            previous = current;
            current = neighbors[0];
        }

        return path;
    }

    private static GapRepairResult TryRepairSmallGap(
        Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph,
        double maxDistance)
    {
        var endpoints = graph
            .Where(pair => pair.Value.Count <= 1)
            .Select(pair => pair.Key)
            .ToList();

        if (endpoints.Count is < 2 or > MaxCandidateEndpointsForAutoBridge)
            return new GapRepairResult(false, null);

        double? bestDistance = null;
        ((int X, int Y) Left, (int X, int Y) Right)? bestPair = null;
        for (var i = 0; i < endpoints.Count; i++)
        {
            for (var j = i + 1; j < endpoints.Count; j++)
            {
                var distance = Math.Sqrt(DistanceSquared(endpoints[i], endpoints[j]));
                if (bestDistance is not null && distance >= bestDistance.Value)
                    continue;

                bestDistance = distance;
                bestPair = (endpoints[i], endpoints[j]);
            }
        }

        if (bestPair is null || bestDistance is null || bestDistance.Value > maxDistance)
            return new GapRepairResult(false, bestDistance);

        graph[bestPair.Value.Left].Add(bestPair.Value.Right);
        graph[bestPair.Value.Right].Add(bestPair.Value.Left);
        return new GapRepairResult(true, bestDistance.Value);
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> BuildCycleCore(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        var core = CloneGraph(graph);
        var queue = new Queue<(int X, int Y)>(core
            .Where(pair => pair.Value.Count < 2)
            .Select(pair => pair.Key));

        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (!core.TryGetValue(node, out var neighbors))
                continue;

            foreach (var neighbor in neighbors.ToList())
            {
                if (!core.TryGetValue(neighbor, out var neighborSet))
                    continue;

                neighborSet.Remove(node);
                if (neighborSet.Count == 1)
                    queue.Enqueue(neighbor);
            }

            core.Remove(node);
        }

        return core;
    }

    private static List<(int X, int Y)> ExtractClosedLoop(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        if (graph.Count == 0)
            return [];

        var start = graph.Keys.OrderBy(point => point.Y).ThenBy(point => point.X).First();
        var firstNeighbor = graph[start]
            .OrderBy(point => point.Y)
            .ThenBy(point => point.X)
            .FirstOrDefault();

        if (firstNeighbor == default)
            return [start];

        var ordered = new List<(int X, int Y)> { start };
        var previous = start;
        var current = firstNeighbor;
        var visited = new HashSet<((int X, int Y) Left, (int X, int Y) Right)>();

        while (true)
        {
            ordered.Add(current);
            var edge = NormalizeEdge(previous, current);
            if (!visited.Add(edge))
                break;

            var nextNeighbors = graph[current]
                .Where(candidate => candidate != previous)
                .OrderBy(point => point.Y)
                .ThenBy(point => point.X)
                .ToList();

            if (nextNeighbors.Count == 0)
                break;

            var next = nextNeighbors[0];
            previous = current;
            current = next;

            if (current == start)
            {
                ordered.Add(start);
                break;
            }

            if (ordered.Count > graph.Count + 2)
                break;
        }

        if (ordered.Count >= 2 && ordered[^1] != ordered[0])
            ordered.Add(ordered[0]);

        return ordered;
    }

    private static List<(int X, int Y)> ExtractOpenPath(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        if (graph.Count == 0)
            return [];

        var endpoints = graph
            .Where(pair => pair.Value.Count <= 1)
            .Select(pair => pair.Key)
            .ToList();
        var start = endpoints.Count > 0
            ? endpoints.OrderBy(point => point.Y).ThenBy(point => point.X).First()
            : graph.Keys.OrderBy(point => point.Y).ThenBy(point => point.X).First();

        var ordered = new List<(int X, int Y)> { start };
        var visitedNodes = new HashSet<(int X, int Y)> { start };
        (int X, int Y)? previous = null;
        var current = start;

        while (true)
        {
            var next = graph[current]
                .Where(candidate => previous is null || candidate != previous.Value)
                .OrderByDescending(candidate => graph[candidate].Count)
                .ThenBy(point => point.Y)
                .ThenBy(point => point.X)
                .FirstOrDefault();

            if (next == default || visitedNodes.Contains(next))
                break;

            ordered.Add(next);
            visitedNodes.Add(next);
            previous = current;
            current = next;
        }

        return ordered;
    }

    private static List<(int X, int Y)> RotateClosedLoopToHint(
        List<(int X, int Y)> ordered,
        TrackGeometryImportStartFinishHint? startFinishHint)
    {
        if (startFinishHint is null || ordered.Count < 4)
            return ordered;

        var loop = ordered[^1] == ordered[0]
            ? ordered.Take(ordered.Count - 1).ToList()
            : ordered.ToList();
        if (loop.Count == 0)
            return ordered;

        var startIndex = loop
            .Select((point, index) => new { point, index, distance = DistanceSquared(point, startFinishHint) })
            .OrderBy(entry => entry.distance)
            .ThenBy(entry => entry.point.Y)
            .ThenBy(entry => entry.point.X)
            .First()
            .index;

        var rotated = loop.Skip(startIndex)
            .Concat(loop.Take(startIndex))
            .ToList();
        rotated.Add(rotated[0]);
        return rotated;
    }

    private static bool ShouldForceCloseNearLoop(
        IReadOnlyList<(int X, int Y)> ordered,
        TrackGeometryRasterExtractionMode extractionMode)
    {
        if (ordered.Count < 3)
            return false;

        var threshold = extractionMode == TrackGeometryRasterExtractionMode.TrackBand
            ? TrackBandGapThreshold * 2d
            : SingleStrokeGapThreshold;
        var distance = Math.Sqrt(DistanceSquared(ordered[0], ordered[^1]));
        return distance <= threshold;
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

    private static List<(int X, int Y)> NormalizeOrderedPoints(List<(int X, int Y)> ordered, bool isClosedLoop)
    {
        if (ordered.Count <= 2)
            return ordered;

        var normalized = new List<(int X, int Y)>();
        var seen = new HashSet<(int X, int Y)>();
        var loop = isClosedLoop && ordered[^1] == ordered[0]
            ? ordered.Take(ordered.Count - 1)
            : ordered.AsEnumerable();

        foreach (var point in loop)
        {
            if (normalized.Count > 0 && normalized[^1] == point)
                continue;

            if (!seen.Add(point))
                continue;

            normalized.Add(point);
        }

        if (isClosedLoop && normalized.Count > 0)
            normalized.Add(normalized[0]);

        return normalized;
    }

    private static List<HashSet<(int X, int Y)>> FindComponents(bool[,] mask)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var visited = new bool[height, width];
        var components = new List<HashSet<(int X, int Y)>>();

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

                components.Add(component);
            }
        }

        return components;
    }

    private static HashSet<(int X, int Y)> FindLargestComponent(bool[,] mask) =>
        FindComponents(mask)
            .OrderByDescending(component => component.Count)
            .FirstOrDefault()
        ?? [];

    private static bool[,] BuildMask(HashSet<(int X, int Y)> component, int width, int height)
    {
        var mask = new bool[height, width];
        foreach (var point in component)
            mask[point.Y, point.X] = true;

        return mask;
    }

    private static RasterPreviewRect ComputeBounds(HashSet<(int X, int Y)> component)
    {
        var minX = component.Min(point => point.X);
        var maxX = component.Max(point => point.X);
        var minY = component.Min(point => point.Y);
        var maxY = component.Max(point => point.Y);
        return new RasterPreviewRect(minX, minY, (maxX - minX) + 1, (maxY - minY) + 1);
    }

    private static int CountBorderTouches(HashSet<(int X, int Y)> component, int width, int height) =>
        component.Count(point =>
            point.X == 0 ||
            point.Y == 0 ||
            point.X == width - 1 ||
            point.Y == height - 1);

    private static bool[,] CloseMask(bool[,] mask, int radius)
    {
        var dilated = Dilate(mask, radius);
        return Erode(dilated, radius);
    }

    private static bool[,] Dilate(bool[,] mask, int radius)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var result = new bool[height, width];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!mask[y, x])
                    continue;

                for (var yOffset = -radius; yOffset <= radius; yOffset++)
                {
                    for (var xOffset = -radius; xOffset <= radius; xOffset++)
                    {
                        var targetX = x + xOffset;
                        var targetY = y + yOffset;
                        if (targetX < 0 || targetY < 0 || targetX >= width || targetY >= height)
                            continue;

                        result[targetY, targetX] = true;
                    }
                }
            }
        }

        return result;
    }

    private static bool[,] Erode(bool[,] mask, int radius)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var result = new bool[height, width];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!mask[y, x])
                    continue;

                var keep = true;
                for (var yOffset = -radius; yOffset <= radius && keep; yOffset++)
                {
                    for (var xOffset = -radius; xOffset <= radius; xOffset++)
                    {
                        var targetX = x + xOffset;
                        var targetY = y + yOffset;
                        if (targetX < 0 || targetY < 0 || targetX >= width || targetY >= height || !mask[targetY, targetX])
                        {
                            keep = false;
                            break;
                        }
                    }
                }

                result[y, x] = keep;
            }
        }

        return result;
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

    private static int CountNodesByDegree(
        IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph,
        int? minimumDegree = null,
        int? maximumDegree = null) =>
        graph.Count(pair =>
        {
            var degree = pair.Value.Count;
            return (minimumDegree is null || degree >= minimumDegree.Value)
                   && (maximumDegree is null || degree <= maximumDegree.Value);
        });

    private static void RemoveNode(
        Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph,
        (int X, int Y) node)
    {
        if (!graph.TryGetValue(node, out var neighbors))
            return;

        foreach (var neighbor in neighbors.ToList())
            graph[neighbor].Remove(node);

        graph.Remove(node);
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

    private static double DistanceSquared((int X, int Y) left, (int X, int Y) right)
    {
        var dx = left.X - right.X;
        var dy = left.Y - right.Y;
        return (dx * dx) + (dy * dy);
    }

    private static double DistanceSquared((int X, int Y) point, TrackGeometryImportStartFinishHint? hint)
    {
        if (hint is null)
            return 0d;

        var dx = point.X - hint.X;
        var dy = point.Y - hint.Y;
        return (dx * dx) + (dy * dy);
    }

    private sealed record CandidateAnalysis(
        List<(int X, int Y)> OrderedPoints,
        bool IsClosedLoop,
        TrackGeometryRasterExtractionDiagnostics Diagnostics);

    private sealed record PruningResult(
        int PrunedLeafPathCount,
        int PrunedPixelCount);

    private sealed record GapRepairResult(
        bool Bridged,
        double? Distance);
}
