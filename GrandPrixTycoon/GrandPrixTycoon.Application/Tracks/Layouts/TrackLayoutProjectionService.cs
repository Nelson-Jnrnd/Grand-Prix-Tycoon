namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutProjectionService : ITrackLayoutProjectionService
{
    private static readonly double[] DefaultFractions = [0d, 0.25d, 0.5d, 0.75d, 1d];

    public TrackLayoutProjectionPoint Project(TrackLayoutDocument document, double lapDistanceMeters)
    {
        ArgumentNullException.ThrowIfNull(document);

        var points = document.Geometry.Points.OrderBy(x => x.Sequence).ToList();
        if (points.Count == 0)
            return new TrackLayoutProjectionPoint(0.5d, 0.5d, 0d, 0d);

        if (points.Count == 1)
            return new TrackLayoutProjectionPoint(points[0].X, points[0].Y, 0d, 0d);

        var lapLength = Math.Max(document.LapLengthMeters, points[^1].DistanceMeters);
        if (lapLength <= 0d)
            lapLength = points[^1].DistanceMeters > 0d ? points[^1].DistanceMeters : 1d;

        var normalizedLapDistance = PositiveModulo(lapDistanceMeters, lapLength);
        var geometryDistance = PositiveModulo(document.StartFinishDistanceMeters + normalizedLapDistance, lapLength);

        for (var i = 1; i < points.Count; i++)
        {
            var start = points[i - 1];
            var end = points[i];
            if (geometryDistance > end.DistanceMeters && i < points.Count - 1)
                continue;

            var segmentLength = Math.Max(end.DistanceMeters - start.DistanceMeters, 0.000001d);
            var t = Math.Clamp((geometryDistance - start.DistanceMeters) / segmentLength, 0d, 1d);
            return new TrackLayoutProjectionPoint(
                Lerp(start.X, end.X, t),
                Lerp(start.Y, end.Y, t),
                geometryDistance,
                normalizedLapDistance);
        }

        var last = points[^1];
        return new TrackLayoutProjectionPoint(last.X, last.Y, geometryDistance, normalizedLapDistance);
    }

    public IReadOnlyList<TrackLayoutProjectionPoint> CreateSampleProjectionPoints(
        TrackLayoutDocument document,
        IReadOnlyList<double>? fractions = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var sourceFractions = fractions is { Count: > 0 } ? fractions : DefaultFractions;
        return sourceFractions
            .Select(fraction => Project(document, Math.Max(document.LapLengthMeters, 0d) * Math.Clamp(fraction, 0d, 1d)))
            .ToList();
    }

    private static double PositiveModulo(double value, double modulus)
    {
        if (modulus <= 0d)
            return 0d;

        var result = value % modulus;
        return result < 0d ? result + modulus : result;
    }

    private static double Lerp(double start, double end, double t) => start + ((end - start) * t);
}
