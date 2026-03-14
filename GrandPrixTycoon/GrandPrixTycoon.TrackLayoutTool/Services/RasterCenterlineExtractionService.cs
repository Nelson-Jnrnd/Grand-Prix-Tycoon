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
    private const double Sqrt2 = 1.41421356237d;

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

        var candidate = effectiveMode == TrackGeometryRasterExtractionMode.TrackBand
            ? ExtractTrackBandCandidate(processedImage)
            : ExtractSingleStrokeCandidate(processedImage, effectiveMode);

        if (candidate.OrderedPoints.Count < 2)
        {
            return new RasterCenterlineCandidate(
                [],
                false,
                candidate.Diagnostics with
                {
                    CandidateComponentCount = Math.Max(1, candidate.Diagnostics.CandidateComponentCount),
                    AlphaMaskApplied = processedImage.AlphaMaskApplied,
                    TransparentPixelRatio = processedImage.TransparentPixelRatio,
                    AppliedForegroundPolarity = processedImage.AppliedForegroundPolarity
                },
                [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Invalid", "The extracted centerline candidate was too fragmented to order into a path.")]);
        }

        var ordered = candidate.IsClosedLoop
            ? RotateClosedLoopToHint(candidate.OrderedPoints, startFinishHint)
            : candidate.OrderedPoints;
        ordered = ApplyPreferredDirection(ordered, candidate.IsClosedLoop, preferredLoopDirection);
        ordered = NormalizeOrderedPoints(ordered, candidate.IsClosedLoop);
        var outputPoints = EnsureMinimumResolutionOutput(ordered, candidate.IsClosedLoop, minimumPointCount: candidate.IsClosedLoop ? 12 : 6);

        var diagnostics = candidate.Diagnostics with
        {
            CandidateComponentCount = Math.Max(1, candidate.Diagnostics.CandidateComponentCount),
            AlphaMaskApplied = processedImage.AlphaMaskApplied,
            TransparentPixelRatio = processedImage.TransparentPixelRatio,
            AppliedForegroundPolarity = processedImage.AppliedForegroundPolarity,
            FinalResampledPointCount = outputPoints.Count
        };

        var issues = BuildIssues(candidate, diagnostics);
        return new RasterCenterlineCandidate(
            outputPoints.Select((p, i) => new TrackGeometryImportPoint { Sequence = i + 1, X = p.X, Y = p.Y }).ToList(),
            candidate.IsClosedLoop,
            diagnostics,
            issues);
    }

    private static IReadOnlyList<TrackLayoutIssue> BuildIssues(CandidateAnalysis candidate, TrackGeometryRasterExtractionDiagnostics diagnostics)
    {
        var issues = candidate.Issues.ToList();
        if (diagnostics.InitialBranchNodeCount > 0)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.Branching", "The extracted component contained branch-like pixels; review the candidate carefully."));
        if (diagnostics.GapAutoBridged)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.GapBridged", diagnostics.GapBridgeDistance is { } d ? $"The extracted loop required automatic gap repair. A gap of {d:0.0}px was auto-bridged." : "The extracted loop required automatic gap repair."));
        if (diagnostics.PrunedLeafPathCount > 0)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.Pruned", $"Removed {diagnostics.PrunedLeafPathCount} short spur path(s) ({diagnostics.PrunedPixelCount} px total) before loop extraction."));
        if (!candidate.IsClosedLoop)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.Open", "The extracted path is open or fragmented and may require manual cleanup."));
        if (diagnostics.SelectedComponentBorderTouchRatio >= 0.18d)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.BorderTouch", "The selected candidate touches the image border heavily and may still include background or frame artifacts."));
        if (diagnostics.SelectedComponentBoundingBoxCoverage >= FullFrameCoverageThreshold)
            issues.Add(new TrackLayoutIssue(TrackLayoutIssueSeverity.Warning, "Raster.Component.FrameLike", "The selected candidate spans almost the whole image bounds and may be frame-like rather than a track loop."));
        return issues.DistinctBy(x => (x.Code, x.Message, x.Path)).ToList();
    }

    private static CandidateAnalysis ExtractSingleStrokeCandidate(RasterProcessedImage processedImage, TrackGeometryRasterExtractionMode extractionMode)
    {
        var baseMask = extractionMode == TrackGeometryRasterExtractionMode.TrackBand ? PrepareTrackBandMask(processedImage.ForegroundMask) : PrepareSingleStrokeMask(processedImage.ForegroundMask);
        var components = FindComponents(baseMask)
            .Select(component => AnalyzeStrokeComponent(component, extractionMode, processedImage.Width, processedImage.Height))
            .Where(candidate => candidate is not null)
            .Select(candidate => candidate!)
            .ToList();

        if (components.Count == 0)
        {
            return new CandidateAnalysis([], false, new TrackGeometryRasterExtractionDiagnostics { ExtractionFamily = TrackGeometryRasterExtractionFamily.SingleStroke }, [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Missing", "No usable centerline candidate could be extracted from the processed raster image.")]);
        }

        var best = components.OrderByDescending(Score).First();
        return best with { Diagnostics = best.Diagnostics with { CandidateComponentCount = components.Count, ExtractionFamily = TrackGeometryRasterExtractionFamily.SingleStroke } };
    }

    private static CandidateAnalysis ExtractTrackBandCandidate(RasterProcessedImage processedImage)
    {
        var cleanedMask = PrepareTrackBandMask(processedImage.ForegroundMask);
        var analyses = FindComponents(cleanedMask)
            .Where(component => component.Count >= 12)
            .Select(component => AnalyzeTrackBandComponent(component, processedImage.Width, processedImage.Height))
            .Where(candidate => candidate is not null)
            .Select(candidate => candidate!)
            .ToList();

        if (analyses.Count == 0)
        {
            return new CandidateAnalysis([], false, new TrackGeometryRasterExtractionDiagnostics { ExtractionFamily = TrackGeometryRasterExtractionFamily.TrackBandMedialAxis }, [new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Component.Invalid", "A track-band component was found, but no usable medial-axis loop could be extracted.")]);
        }

        var best = analyses.OrderByDescending(x => x.Diagnostics.DominantCycleScore).ThenByDescending(Score).First();
        return best with { Diagnostics = best.Diagnostics with { CandidateComponentCount = analyses.Count, ExtractionFamily = TrackGeometryRasterExtractionFamily.TrackBandMedialAxis } };
    }

    private static CandidateAnalysis? AnalyzeStrokeComponent(HashSet<(int X, int Y)> component, TrackGeometryRasterExtractionMode extractionMode, int imageWidth, int imageHeight)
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
        var gapRepair = TryRepairSmallGap(pruned, extractionMode == TrackGeometryRasterExtractionMode.TrackBand ? TrackBandGapThreshold : SingleStrokeGapThreshold);
        var cycleCore = BuildCycleCore(pruned);
        var finalGraph = cycleCore.Count >= 3 ? cycleCore : pruned;
        var finalBranchNodeCount = CountNodesByDegree(finalGraph, minimumDegree: 3);
        var finalEndpointCount = CountNodesByDegree(finalGraph, maximumDegree: 1);
        var isClosedLoop = cycleCore.Count >= 3 || (finalBranchNodeCount == 0 && finalEndpointCount == 0 && finalGraph.Count >= 3);
        var ordered = isClosedLoop ? ExtractClosedLoop(finalGraph, null) : ExtractOpenPath(finalGraph);
        if (!isClosedLoop && finalBranchNodeCount == 0 && finalEndpointCount == 2 && ordered.Count >= 3 && ShouldForceCloseNearLoop(ordered, extractionMode))
        {
            ordered.Add(ordered[0]);
            isClosedLoop = true;
        }

        return new CandidateAnalysis(
            ordered,
            isClosedLoop,
            new TrackGeometryRasterExtractionDiagnostics
            {
                ExtractionFamily = TrackGeometryRasterExtractionFamily.SingleStroke,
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
                RawExtractedPointCount = ordered.Count,
                DominantCycleScore = ScoreLoopGeometry(ordered, isClosedLoop, Enumerable.Repeat(1d, Math.Max(1, ordered.Count)).ToList(), borderTouchRatio)
            },
            []);
    }

    private static CandidateAnalysis? AnalyzeTrackBandComponent(HashSet<(int X, int Y)> component, int imageWidth, int imageHeight)
    {
        var bounds = ComputeBounds(component);
        var borderTouchCount = CountBorderTouches(component, imageWidth, imageHeight);
        var borderTouchRatio = component.Count == 0 ? 0d : borderTouchCount / (double)component.Count;
        var boundingBoxCoverage = (bounds.Width * bounds.Height) / (double)Math.Max(1, imageWidth * imageHeight);
        var componentMask = BuildMask(component, imageWidth, imageHeight);
        var distanceField = ComputeDistanceField(componentMask);
        var skeletonMask = Skeletonize(componentMask);
        var ridgeMask = BuildMedialRidgeMask(componentMask, distanceField);
        var fusedMask = FuseMedialRidgeWithSkeleton(componentMask, skeletonMask, ridgeMask, distanceField);
        var medialPixels = FindLargestComponent(fusedMask);
        if (medialPixels.Count < 4)
            medialPixels = FindLargestComponent(skeletonMask);
        if (medialPixels.Count < 4)
            return null;

        var graph = BuildGraph(medialPixels);
        var initialBranchNodeCount = CountNodesByDegree(graph, minimumDegree: 3);
        var initialEndpointCount = CountNodesByDegree(graph, maximumDegree: 1);
        var pruned = CloneGraph(graph);
        var pruning = PruneShortLeafPaths(pruned, SpurLengthThreshold);
        var radiusPrunedBranchCount = PruneBranchesByRadius(pruned, distanceField);
        var gapRepair = TryRepairSmallGap(pruned, TrackBandGapThreshold);
        var cycleCore = BuildCycleCore(pruned);
        var finalGraph = cycleCore.Count >= 3 ? LargestConnectedSubgraph(cycleCore) : pruned;
        var finalBranchNodeCount = CountNodesByDegree(finalGraph, minimumDegree: 3);
        var finalEndpointCount = CountNodesByDegree(finalGraph, maximumDegree: 1);
        var isClosedLoop = cycleCore.Count >= 3 || (finalBranchNodeCount == 0 && finalEndpointCount == 0 && finalGraph.Count >= 3);
        var orderedPixels = isClosedLoop ? ExtractClosedLoop(finalGraph, distanceField) : ExtractOpenPath(finalGraph);
        if (!isClosedLoop && finalBranchNodeCount == 0 && finalEndpointCount == 2 && orderedPixels.Count >= 3 && ShouldForceCloseNearLoop(orderedPixels, TrackGeometryRasterExtractionMode.TrackBand))
        {
            orderedPixels.Add(orderedPixels[0]);
            isClosedLoop = true;
        }

        var resampled = ResampleAndSmooth(orderedPixels, isClosedLoop, distanceField, out var radii);
        var meanRadius = radii.Count == 0 ? 0d : radii.Average();
        var minRadius = radii.Count == 0 ? 0d : radii.Min();
        var maxRadius = radii.Count == 0 ? 0d : radii.Max();
        var cycleScore = ScoreLoopGeometry(resampled, isClosedLoop, radii, borderTouchRatio);

        return new CandidateAnalysis(
            resampled,
            isClosedLoop,
            new TrackGeometryRasterExtractionDiagnostics
            {
                ExtractionFamily = TrackGeometryRasterExtractionFamily.TrackBandMedialAxis,
                InitialComponentCount = component.Count,
                MedialAxisPixelCount = medialPixels.Count,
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
                RadiusAwarePrunedBranchCount = radiusPrunedBranchCount,
                GapAutoBridged = gapRepair.Bridged,
                GapBridgeDistance = gapRepair.Distance,
                RawExtractedPointCount = orderedPixels.Count,
                MeanLocalRadius = meanRadius,
                MinLocalRadius = minRadius,
                MaxLocalRadius = maxRadius,
                DominantCycleScore = cycleScore
            },
            []);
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
        var dominant = FindLargestComponent(closed);
        if (dominant.Count == 0)
            return closed;

        var componentMask = BuildMask(dominant, mask.GetLength(1), mask.GetLength(0));
        return CloseMask(componentMask, radius: 1);
    }

    private static TrackGeometryRasterExtractionMode InferExtractionMode(bool[,] mask)
    {
        var component = FindLargestComponent(mask);
        if (component.Count == 0)
            return TrackGeometryRasterExtractionMode.TrackBand;

        var bounds = ComputeBounds(component);
        var area = Math.Max(1, bounds.Width * bounds.Height);
        var density = component.Count / (double)area;
        var coverage = area / (double)Math.Max(1, mask.GetLength(0) * mask.GetLength(1));
        return density <= 0.08d && coverage <= 0.15d
            ? TrackGeometryRasterExtractionMode.SingleStroke
            : TrackGeometryRasterExtractionMode.TrackBand;
    }

    private static double[,] ComputeDistanceField(bool[,] mask)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var distances = new double[height, width];
        const double infinity = 1_000_000d;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            distances[y, x] = mask[y, x] ? infinity : 0d;

        ApplyChamferForwardPass(mask, distances, width, height);
        ApplyChamferBackwardPass(mask, distances, width, height);
        ApplyChamferForwardPass(mask, distances, width, height);
        ApplyChamferBackwardPass(mask, distances, width, height);
        return distances;
    }

    private static void ApplyChamferForwardPass(bool[,] mask, double[,] distances, int width, int height)
    {
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (!mask[y, x])
                continue;

            var best = distances[y, x];
            if (x > 0) best = Math.Min(best, distances[y, x - 1] + 1d);
            if (y > 0) best = Math.Min(best, distances[y - 1, x] + 1d);
            if (x > 0 && y > 0) best = Math.Min(best, distances[y - 1, x - 1] + Sqrt2);
            if (x < width - 1 && y > 0) best = Math.Min(best, distances[y - 1, x + 1] + Sqrt2);
            distances[y, x] = best;
        }
    }

    private static void ApplyChamferBackwardPass(bool[,] mask, double[,] distances, int width, int height)
    {
        for (var y = height - 1; y >= 0; y--)
        for (var x = width - 1; x >= 0; x--)
        {
            if (!mask[y, x])
                continue;

            var best = distances[y, x];
            if (x < width - 1) best = Math.Min(best, distances[y, x + 1] + 1d);
            if (y < height - 1) best = Math.Min(best, distances[y + 1, x] + 1d);
            if (x < width - 1 && y < height - 1) best = Math.Min(best, distances[y + 1, x + 1] + Sqrt2);
            if (x > 0 && y < height - 1) best = Math.Min(best, distances[y + 1, x - 1] + Sqrt2);
            distances[y, x] = best;
        }
    }

    private static bool[,] BuildMedialRidgeMask(bool[,] mask, double[,] distanceField)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var ridgeMask = new bool[height, width];

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (!mask[y, x] || distanceField[y, x] < 1.5d)
                continue;

            var higherNeighbors = 0;
            var almostEqualNeighbors = 0;
            foreach (var neighbor in EnumerateNeighbors(x, y))
            {
                if (neighbor.X < 0 || neighbor.Y < 0 || neighbor.X >= width || neighbor.Y >= height || !mask[neighbor.Y, neighbor.X])
                    continue;

                var neighborDistance = distanceField[neighbor.Y, neighbor.X];
                if (neighborDistance > distanceField[y, x] + 0.15d) higherNeighbors++;
                else if (Math.Abs(neighborDistance - distanceField[y, x]) <= 0.15d) almostEqualNeighbors++;
            }

            if (higherNeighbors == 0 && almostEqualNeighbors <= 4)
                ridgeMask[y, x] = true;
        }

        return ridgeMask;
    }

    private static bool[,] FuseMedialRidgeWithSkeleton(bool[,] componentMask, bool[,] skeletonMask, bool[,] ridgeMask, double[,] distanceField)
    {
        var height = componentMask.GetLength(0);
        var width = componentMask.GetLength(1);
        var fused = new bool[height, width];
        var expandedRidge = Dilate(ridgeMask, radius: 1);
        var ridgePixels = FindComponents(ridgeMask).SelectMany(component => component).ToList();
        var ridgeMeanDistance = ridgePixels.Count == 0 ? 0d : ridgePixels.Average(point => distanceField[point.Y, point.X]);

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            if (componentMask[y, x] && skeletonMask[y, x] && (expandedRidge[y, x] || distanceField[y, x] >= ridgeMeanDistance * 0.75d))
                fused[y, x] = true;

        return fused;
    }

    private static int PruneBranchesByRadius(Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, double[,] distanceField)
    {
        var prunedBranchCount = 0;
        var changed = true;
        while (changed)
        {
            changed = false;
            var leaves = graph.Where(pair => pair.Value.Count <= 1).Select(pair => pair.Key).ToList();
            foreach (var leaf in leaves)
            {
                if (!graph.ContainsKey(leaf) || graph[leaf].Count != 1)
                    continue;

                var path = TraceLeafPath(graph, leaf);
                if (path.Count == 0)
                    continue;

                var radiusAverage = path.Select(node => distanceField[node.Y, node.X]).DefaultIfEmpty(0d).Average();
                if (path.Count > Math.Max(4d, radiusAverage * 2.4d))
                    continue;

                var terminal = path[^1];
                if (!graph.TryGetValue(terminal, out var neighbors) || neighbors.Count <= 2)
                    continue;

                foreach (var node in path)
                    RemoveNode(graph, node);

                prunedBranchCount++;
                changed = true;
            }
        }

        return prunedBranchCount;
    }

    private static List<(int X, int Y)> ExtractClosedLoop(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, double[,]? distanceField)
    {
        if (graph.Count == 0)
            return [];

        var start = graph.Keys
            .OrderByDescending(point => distanceField?[point.Y, point.X] ?? 0d)
            .ThenBy(point => point.Y)
            .ThenBy(point => point.X)
            .First();

        var ordered = new List<(int X, int Y)> { start };
        (int X, int Y)? previous = null;
        var current = start;

        while (true)
        {
            var next = graph[current]
                .Where(candidate => previous is null || candidate != previous.Value)
                .OrderByDescending(candidate => distanceField?[candidate.Y, candidate.X] ?? 0d)
                .ThenBy(candidate => AnglePenalty(previous, current, candidate))
                .ThenBy(candidate => candidate.Y)
                .ThenBy(candidate => candidate.X)
                .FirstOrDefault();

            if (next == default)
                break;
            if (next == start)
            {
                ordered.Add(start);
                break;
            }
            if (ordered.Contains(next))
                break;

            ordered.Add(next);
            previous = current;
            current = next;
            if (ordered.Count > graph.Count + 2)
                break;
        }

        if (ordered.Count >= 2 && ordered[^1] != ordered[0])
            ordered.Add(ordered[0]);
        return ordered;
    }

    private static double AnglePenalty((int X, int Y)? previous, (int X, int Y) current, (int X, int Y) candidate)
    {
        if (previous is null)
            return 0d;

        var ax = current.X - previous.Value.X;
        var ay = current.Y - previous.Value.Y;
        var bx = candidate.X - current.X;
        var by = candidate.Y - current.Y;
        var magA = Math.Sqrt((ax * ax) + (ay * ay));
        var magB = Math.Sqrt((bx * bx) + (by * by));
        if (magA < 0.0001d || magB < 0.0001d)
            return 0d;

        var cosine = ((ax * bx) + (ay * by)) / (magA * magB);
        return 1d - cosine;
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> LargestConnectedSubgraph(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        var components = new List<HashSet<(int X, int Y)>>();
        var visited = new HashSet<(int X, int Y)>();
        foreach (var node in graph.Keys)
        {
            if (!visited.Add(node))
                continue;

            var component = new HashSet<(int X, int Y)>();
            var queue = new Queue<(int X, int Y)>();
            queue.Enqueue(node);
            component.Add(node);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var neighbor in graph[current])
                {
                    if (!visited.Add(neighbor))
                        continue;
                    component.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }

            components.Add(component);
        }

        var largest = components.OrderByDescending(component => component.Count).FirstOrDefault() ?? [];
        return graph
            .Where(pair => largest.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => new HashSet<(int X, int Y)>(pair.Value.Where(largest.Contains)));
    }

    private static List<(int X, int Y)> ExtractOpenPath(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        if (graph.Count == 0)
            return [];

        var endpoints = graph.Where(pair => pair.Value.Count <= 1).Select(pair => pair.Key).ToList();
        var start = endpoints.Count > 0 ? endpoints.OrderBy(point => point.Y).ThenBy(point => point.X).First() : graph.Keys.OrderBy(point => point.Y).ThenBy(point => point.X).First();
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

    private static List<(int X, int Y)> RotateClosedLoopToHint(List<(int X, int Y)> ordered, TrackGeometryImportStartFinishHint? startFinishHint)
    {
        if (startFinishHint is null || ordered.Count < 4)
            return ordered;

        var loop = ordered[^1] == ordered[0] ? ordered.Take(ordered.Count - 1).ToList() : ordered.ToList();
        if (loop.Count == 0)
            return ordered;

        var startIndex = loop.Select((point, index) => new { point, index, distance = DistanceSquared(point, startFinishHint) }).OrderBy(entry => entry.distance).ThenBy(entry => entry.point.Y).ThenBy(entry => entry.point.X).First().index;
        var rotated = loop.Skip(startIndex).Concat(loop.Take(startIndex)).ToList();
        rotated.Add(rotated[0]);
        return rotated;
    }

    private static bool ShouldForceCloseNearLoop(IReadOnlyList<(int X, int Y)> ordered, TrackGeometryRasterExtractionMode extractionMode)
    {
        if (ordered.Count < 3)
            return false;

        var threshold = extractionMode == TrackGeometryRasterExtractionMode.TrackBand ? TrackBandGapThreshold * 2d : SingleStrokeGapThreshold;
        return Math.Sqrt(DistanceSquared(ordered[0], ordered[^1])) <= threshold;
    }

    private static List<(int X, int Y)> ApplyPreferredDirection(List<(int X, int Y)> ordered, bool isClosedLoop, TrackGeometryImportLoopDirection preferredLoopDirection)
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
        var loop = isClosedLoop && ordered[^1] == ordered[0] ? ordered.Take(ordered.Count - 1) : ordered.AsEnumerable();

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

    private static List<(double X, double Y)> EnsureMinimumResolutionOutput(List<(int X, int Y)> ordered, bool isClosedLoop, int minimumPointCount)
    {
        var source = isClosedLoop && ordered.Count > 1 && ordered[^1] == ordered[0]
            ? ordered.Take(ordered.Count - 1).ToList()
            : ordered.ToList();
        if (source.Count < 2)
            return source.Select(point => ((double)point.X, (double)point.Y)).ToList();

        var expanded = new List<(double X, double Y)>();
        var segmentCount = isClosedLoop ? source.Count : source.Count - 1;
        var targetCount = Math.Max(minimumPointCount, source.Count);
        for (var i = 0; i < segmentCount; i++)
        {
            var current = source[i];
            var next = source[(i + 1) % source.Count];
            expanded.Add((current.X, current.Y));
            var steps = Math.Max(1, (int)Math.Ceiling(targetCount / (double)Math.Max(1, segmentCount)) - 1);
            for (var stepIndex = 1; stepIndex <= steps; stepIndex++)
            {
                var t = stepIndex / (double)(steps + 1);
                var point = (current.X + ((next.X - current.X) * t), current.Y + ((next.Y - current.Y) * t));
                if (Distance(expanded[^1], point) > 0.05d)
                    expanded.Add(point);
            }
        }

        if (isClosedLoop && expanded.Count > 0)
            expanded.Add(expanded[0]);
        return expanded;
    }

    private static List<(int X, int Y)> ResampleAndSmooth(IReadOnlyList<(int X, int Y)> orderedPixels, bool isClosedLoop, double[,] distanceField, out List<double> resampledRadii)
    {
        resampledRadii = [];
        if (orderedPixels.Count < 2)
            return orderedPixels.ToList();

        var points = orderedPixels.Select(point => (X: (double)point.X, Y: (double)point.Y)).ToList();
        var radii = orderedPixels.Select(point => distanceField[point.Y, point.X]).ToList();
        if (isClosedLoop && points[^1] != points[0])
        {
            points.Add(points[0]);
            radii.Add(radii[0]);
        }

        var cumulative = new List<double> { 0d };
        for (var i = 1; i < points.Count; i++)
            cumulative.Add(cumulative[^1] + Distance(points[i - 1], points[i]));

        var totalLength = cumulative[^1];
        if (totalLength < 1d)
        {
            resampledRadii = radii;
            return orderedPixels.ToList();
        }

        var meanRadius = radii.DefaultIfEmpty(2d).Average();
        var step = Math.Clamp(meanRadius * 0.45d, 0.75d, 2.5d);
        var sampleCount = Math.Max(16, (int)Math.Ceiling(totalLength / step));
        var resampled = new List<(int X, int Y)>();
        resampledRadii = new List<double>();

        for (var sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            var targetDistance = isClosedLoop ? (sampleIndex / (double)sampleCount) * totalLength : (sampleIndex / (double)Math.Max(1, sampleCount - 1)) * totalLength;
            var segmentIndex = cumulative.FindLastIndex(value => value <= targetDistance);
            segmentIndex = Math.Clamp(segmentIndex, 0, cumulative.Count - 2);
            var segmentLength = Math.Max(0.0001d, cumulative[segmentIndex + 1] - cumulative[segmentIndex]);
            var t = (targetDistance - cumulative[segmentIndex]) / segmentLength;
            var start = points[segmentIndex];
            var end = points[segmentIndex + 1];
            var x = start.X + ((end.X - start.X) * t);
            var y = start.Y + ((end.Y - start.Y) * t);
            var radius = radii[segmentIndex] + ((radii[Math.Min(segmentIndex + 1, radii.Count - 1)] - radii[segmentIndex]) * t);
            resampled.Add(((int)Math.Round(x), (int)Math.Round(y)));
            resampledRadii.Add(radius);
        }

        var smoothed = SmoothOrderedLoop(resampled, isClosedLoop);
        resampledRadii = smoothed.Select(point => distanceField[Math.Clamp(point.Y, 0, distanceField.GetLength(0) - 1), Math.Clamp(point.X, 0, distanceField.GetLength(1) - 1)]).ToList();
        return NormalizeOrderedPoints(smoothed, isClosedLoop);
    }

    private static List<(int X, int Y)> SmoothOrderedLoop(IReadOnlyList<(int X, int Y)> points, bool isClosedLoop)
    {
        if (points.Count < 5)
            return points.ToList();

        var smoothed = new List<(int X, int Y)>(points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            if (!isClosedLoop && (i == 0 || i == points.Count - 1))
            {
                smoothed.Add(points[i]);
                continue;
            }

            var previous = points[(i - 1 + points.Count) % points.Count];
            var current = points[i];
            var next = points[(i + 1) % points.Count];
            smoothed.Add(((int)Math.Round((previous.X + (current.X * 2d) + next.X) / 4d), (int)Math.Round((previous.Y + (current.Y * 2d) + next.Y) / 4d)));
        }

        return smoothed;
    }

    private static double ScoreLoopGeometry(IReadOnlyList<(int X, int Y)> ordered, bool isClosedLoop, IReadOnlyList<double> radii, double borderTouchRatio)
    {
        if (!isClosedLoop || ordered.Count < 4)
            return ordered.Count - (borderTouchRatio * 100d);

        var loop = ordered[^1] == ordered[0] ? ordered.Take(ordered.Count - 1).ToList() : ordered.ToList();
        if (loop.Count < 3)
            return 0d;

        var area = 0d;
        for (var i = 0; i < loop.Count; i++)
        {
            var current = loop[i];
            var next = loop[(i + 1) % loop.Count];
            area += (current.X * next.Y) - (next.X * current.Y);
        }

        area = Math.Abs(area) / 2d;
        var meanRadius = radii.Count == 0 ? 0d : radii.Average();
        var radiusVariance = radii.Count == 0 ? 0d : radii.Sum(radius => Math.Pow(radius - meanRadius, 2d)) / radii.Count;
        return area + (meanRadius * 40d) + (loop.Count * 3d) - (radiusVariance * 10d) - (borderTouchRatio * 500d);
    }

    private static List<HashSet<(int X, int Y)>> FindComponents(bool[,] mask)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var visited = new bool[height, width];
        var components = new List<HashSet<(int X, int Y)>>();

        for (var y = 0; y < height; y++)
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

        return components;
    }

    private static HashSet<(int X, int Y)> FindLargestComponent(bool[,] mask) => FindComponents(mask).OrderByDescending(component => component.Count).FirstOrDefault() ?? [];
    private static bool[,] BuildMask(HashSet<(int X, int Y)> component, int width, int height) { var mask = new bool[height, width]; foreach (var point in component) mask[point.Y, point.X] = true; return mask; }
    private static RasterPreviewRect ComputeBounds(HashSet<(int X, int Y)> component) { var minX = component.Min(point => point.X); var maxX = component.Max(point => point.X); var minY = component.Min(point => point.Y); var maxY = component.Max(point => point.Y); return new RasterPreviewRect(minX, minY, (maxX - minX) + 1, (maxY - minY) + 1); }
    private static int CountBorderTouches(HashSet<(int X, int Y)> component, int width, int height) => component.Count(point => point.X == 0 || point.Y == 0 || point.X == width - 1 || point.Y == height - 1);
    private static bool[,] CloseMask(bool[,] mask, int radius) { var dilated = Dilate(mask, radius); return Erode(dilated, radius); }

    private static bool[,] Dilate(bool[,] mask, int radius)
    {
        var height = mask.GetLength(0);
        var width = mask.GetLength(1);
        var result = new bool[height, width];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (!mask[y, x])
                continue;
            for (var yOffset = -radius; yOffset <= radius; yOffset++)
            for (var xOffset = -radius; xOffset <= radius; xOffset++)
            {
                var targetX = x + xOffset;
                var targetY = y + yOffset;
                if (targetX < 0 || targetY < 0 || targetX >= width || targetY >= height)
                    continue;
                result[targetY, targetX] = true;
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
        for (var x = 0; x < width; x++)
        {
            if (!mask[y, x])
                continue;
            var keep = true;
            for (var yOffset = -radius; yOffset <= radius && keep; yOffset++)
            for (var xOffset = -radius; xOffset <= radius; xOffset++)
            {
                var targetX = x + xOffset;
                var targetY = y + yOffset;
                if (targetX < 0 || targetY < 0 || targetX >= width || targetY >= height || !mask[targetY, targetX]) { keep = false; break; }
            }
            result[y, x] = keep;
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
            for (var x = 1; x < width - 1; x++)
                if (working[y, x] && ShouldRemovePixel(working, x, y, true))
                    toRemove.Add((x, y));

            if (toRemove.Count > 0)
            {
                changed = true;
                foreach (var pixel in toRemove) working[pixel.Y, pixel.X] = false;
            }

            toRemove.Clear();
            for (var y = 1; y < height - 1; y++)
            for (var x = 1; x < width - 1; x++)
                if (working[y, x] && ShouldRemovePixel(working, x, y, false))
                    toRemove.Add((x, y));

            if (toRemove.Count > 0)
            {
                changed = true;
                foreach (var pixel in toRemove) working[pixel.Y, pixel.X] = false;
            }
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
        return firstSubIteration ? !(p2 && p4 && p6) && !(p4 && p6 && p8) : !(p2 && p4 && p8) && !(p2 && p6 && p8);
    }

    private static int CountTrue(params bool[] values) => values.Count(value => value);
    private static int CountTransitions(params bool[] values) { var transitions = 0; for (var i = 0; i < values.Length; i++) if (!values[i] && values[(i + 1) % values.Length]) transitions++; return transitions; }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> BuildGraph(HashSet<(int X, int Y)> component)
    {
        var graph = component.ToDictionary(point => point, _ => new HashSet<(int X, int Y)>());
        foreach (var point in component)
        {
            var cardinalNeighbors = EnumerateCardinalNeighbors(point.X, point.Y).Where(component.Contains).ToList();
            var selectedNeighbors = cardinalNeighbors.Count > 0 ? cardinalNeighbors : EnumerateDiagonalNeighbors(point.X, point.Y).Where(component.Contains).ToList();
            foreach (var neighbor in selectedNeighbors) { graph[point].Add(neighbor); graph[neighbor].Add(point); }
        }
        return graph;
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> CloneGraph(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph) => graph.ToDictionary(pair => pair.Key, pair => new HashSet<(int X, int Y)>(pair.Value));
    private static int CountNodesByDegree(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, int? minimumDegree = null, int? maximumDegree = null) => graph.Count(pair => { var degree = pair.Value.Count; return (minimumDegree is null || degree >= minimumDegree.Value) && (maximumDegree is null || degree <= maximumDegree.Value); });
    private static void RemoveNode(Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, (int X, int Y) node) { if (!graph.TryGetValue(node, out var neighbors)) return; foreach (var neighbor in neighbors.ToList()) graph[neighbor].Remove(node); graph.Remove(node); }

    private static PruningResult PruneShortLeafPaths(Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, int maxLeafLength)
    {
        var prunedLeafPathCount = 0;
        var prunedPixelCount = 0;
        var changed = true;
        while (changed)
        {
            changed = false;
            var leaves = graph.Where(pair => pair.Value.Count <= 1).Select(pair => pair.Key).ToList();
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
                foreach (var node in path) RemoveNode(graph, node);
                prunedLeafPathCount++;
                prunedPixelCount += path.Count;
                changed = true;
            }
        }
        return new PruningResult(prunedLeafPathCount, prunedPixelCount);
    }

    private static List<(int X, int Y)> TraceLeafPath(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, (int X, int Y) leaf)
    {
        var path = new List<(int X, int Y)>();
        (int X, int Y)? previous = null;
        var current = leaf;
        while (true)
        {
            if (!graph.ContainsKey(current))
                break;
            path.Add(current);
            var neighbors = graph[current].Where(neighbor => previous is null || neighbor != previous.Value).ToList();
            if (neighbors.Count != 1)
                break;
            previous = current;
            current = neighbors[0];
        }
        return path;
    }

    private static GapRepairResult TryRepairSmallGap(Dictionary<(int X, int Y), HashSet<(int X, int Y)>> graph, double maxDistance)
    {
        var endpoints = graph.Where(pair => pair.Value.Count <= 1).Select(pair => pair.Key).ToList();
        if (endpoints.Count is < 2 or > MaxCandidateEndpointsForAutoBridge)
            return new GapRepairResult(false, null);

        double? bestDistance = null;
        ((int X, int Y) Left, (int X, int Y) Right)? bestPair = null;
        for (var i = 0; i < endpoints.Count; i++)
        for (var j = i + 1; j < endpoints.Count; j++)
        {
            var distance = Math.Sqrt(DistanceSquared(endpoints[i], endpoints[j]));
            if (bestDistance is not null && distance >= bestDistance.Value)
                continue;
            bestDistance = distance;
            bestPair = (endpoints[i], endpoints[j]);
        }

        if (bestPair is null || bestDistance is null || bestDistance.Value > maxDistance)
            return new GapRepairResult(false, bestDistance);

        graph[bestPair.Value.Left].Add(bestPair.Value.Right);
        graph[bestPair.Value.Right].Add(bestPair.Value.Left);
        return new GapRepairResult(true, bestDistance.Value);
    }

    private static Dictionary<(int X, int Y), HashSet<(int X, int Y)>> BuildCycleCore(IReadOnlyDictionary<(int X, int Y), HashSet<(int X, int Y)>> graph)
    {
        var core = CloneGraph(graph);
        var queue = new Queue<(int X, int Y)>(core.Where(pair => pair.Value.Count < 2).Select(pair => pair.Key));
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

    private static IEnumerable<(int X, int Y)> EnumerateNeighbors(int x, int y) { for (var yOffset = -1; yOffset <= 1; yOffset++) for (var xOffset = -1; xOffset <= 1; xOffset++) if (xOffset != 0 || yOffset != 0) yield return (x + xOffset, y + yOffset); }
    private static IEnumerable<(int X, int Y)> EnumerateCardinalNeighbors(int x, int y) { yield return (x, y - 1); yield return (x + 1, y); yield return (x, y + 1); yield return (x - 1, y); }
    private static IEnumerable<(int X, int Y)> EnumerateDiagonalNeighbors(int x, int y) { yield return (x - 1, y - 1); yield return (x + 1, y - 1); yield return (x + 1, y + 1); yield return (x - 1, y + 1); }
    private static double Score(CandidateAnalysis candidate) { var d = candidate.Diagnostics; return candidate.OrderedPoints.Count + (candidate.IsClosedLoop ? 10000d : 0d) + d.DominantCycleScore - (d.SelectedComponentBorderTouchRatio * BorderTouchPenalty) - (d.SelectedComponentBoundingBoxCoverage * CanvasCoveragePenalty) - (d.FinalEndpointCount * 500d) - (d.FinalBranchNodeCount * 500d) - (d.PrunedPixelCount * 0.1d) - (d.SelectedComponentBoundingBoxCoverage >= FullFrameCoverageThreshold ? 5000d : 0d); }
    private static double Distance((double X, double Y) left, (double X, double Y) right) { var dx = left.X - right.X; var dy = left.Y - right.Y; return Math.Sqrt((dx * dx) + (dy * dy)); }
    private static double DistanceSquared((int X, int Y) left, (int X, int Y) right) { var dx = left.X - right.X; var dy = left.Y - right.Y; return (dx * dx) + (dy * dy); }
    private static double DistanceSquared((int X, int Y) point, TrackGeometryImportStartFinishHint? hint) { if (hint is null) return 0d; var dx = point.X - hint.X; var dy = point.Y - hint.Y; return (dx * dx) + (dy * dy); }

    private sealed record CandidateAnalysis(List<(int X, int Y)> OrderedPoints, bool IsClosedLoop, TrackGeometryRasterExtractionDiagnostics Diagnostics, IReadOnlyList<TrackLayoutIssue> Issues);
    private sealed record PruningResult(int PrunedLeafPathCount, int PrunedPixelCount);
    private sealed record GapRepairResult(bool Bridged, double? Distance);
}
