namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutNormalizer : ITrackLayoutNormalizer
{
    private const double DuplicateTolerance = 0.000001d;

    public TrackLayoutDocument Normalize(TrackLayoutDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var sourcePoints = document.Geometry?.Points ?? [];
        var cleaned = RemoveDuplicateConsecutivePoints(sourcePoints);

        if (cleaned.Count == 0)
            cleaned = [new TrackLayoutPoint { Sequence = 1, X = 0.5, Y = 0.5, DistanceMeters = 0d }];

        if (document.Geometry.IsClosedLoop)
            cleaned = EnsureClosedLoop(cleaned);

        var normalized = NormalizeCoordinates(cleaned);
        var sequenced = RecalculateDistances(normalized, Math.Max(document.LapLengthMeters, 0d));

        var minisectors = (document.Minisectors ?? [])
            .OrderBy(x => x.Sequence)
            .Select((x, index) => x with { Sequence = index + 1 })
            .ToList();

        var markers = document.Markers?
            .OrderBy(x => x.Sequence)
            .Select((x, index) => x with { Sequence = index + 1 })
            .ToList();

        return document with
        {
            LayoutId = TrackLayoutWorkspaceService.BuildLayoutId(document.TrackId, document.VariantSlug),
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = document.Geometry.IsClosedLoop,
                Points = sequenced
            },
            Minisectors = minisectors,
            Markers = markers
        };
    }

    private static List<TrackLayoutPoint> RemoveDuplicateConsecutivePoints(IReadOnlyList<TrackLayoutPoint> source)
    {
        var points = new List<TrackLayoutPoint>();
        TrackLayoutPoint? previous = null;
        foreach (var point in source.OrderBy(x => x.Sequence))
        {
            if (previous is not null &&
                Math.Abs(point.X - previous.X) < DuplicateTolerance &&
                Math.Abs(point.Y - previous.Y) < DuplicateTolerance)
            {
                continue;
            }

            points.Add(point);
            previous = point;
        }

        return points;
    }

    private static List<TrackLayoutPoint> EnsureClosedLoop(List<TrackLayoutPoint> points)
    {
        if (points.Count < 2)
            return points;

        var first = points[0];
        var last = points[^1];
        if (Math.Abs(first.X - last.X) < DuplicateTolerance &&
            Math.Abs(first.Y - last.Y) < DuplicateTolerance)
        {
            return points;
        }

        return
        [
            .. points,
            new TrackLayoutPoint { Sequence = points.Count + 1, X = first.X, Y = first.Y, DistanceMeters = 0d }
        ];
    }

    private static List<TrackLayoutPoint> NormalizeCoordinates(List<TrackLayoutPoint> points)
    {
        var minX = points.Min(x => x.X);
        var maxX = points.Max(x => x.X);
        var minY = points.Min(x => x.Y);
        var maxY = points.Max(x => x.Y);

        var width = maxX - minX;
        var height = maxY - minY;
        var span = Math.Max(width, height);
        if (span <= 0d)
            span = 1d;

        var xOffset = (span - width) / 2d;
        var yOffset = (span - height) / 2d;

        return points
            .Select(x => new TrackLayoutPoint
            {
                X = Clamp01(((x.X - minX) + xOffset) / span),
                Y = Clamp01(((x.Y - minY) + yOffset) / span),
                DistanceMeters = x.DistanceMeters
            })
            .ToList();
    }

    private static IReadOnlyList<TrackLayoutPoint> RecalculateDistances(
        IReadOnlyList<TrackLayoutPoint> points,
        double lapLengthMeters)
    {
        if (points.Count == 0)
            return [];

        var segmentLengths = new List<double>();
        var total = 0d;
        for (var i = 1; i < points.Count; i++)
        {
            var dx = points[i].X - points[i - 1].X;
            var dy = points[i].Y - points[i - 1].Y;
            var segment = Math.Sqrt((dx * dx) + (dy * dy));
            segmentLengths.Add(segment);
            total += segment;
        }

        var safeLapLength = lapLengthMeters > 0d ? lapLengthMeters : total;
        var cumulative = 0d;
        var result = new List<TrackLayoutPoint>
        {
            points[0] with { Sequence = 1, DistanceMeters = 0d }
        };

        for (var i = 1; i < points.Count; i++)
        {
            var weight = total > 0d ? segmentLengths[i - 1] / total : (1d / Math.Max(points.Count - 1, 1));
            cumulative += safeLapLength * weight;
            if (i == points.Count - 1)
                cumulative = safeLapLength;

            result.Add(points[i] with
            {
                Sequence = i + 1,
                DistanceMeters = cumulative
            });
        }

        return result;
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);
}
