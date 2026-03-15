namespace GrandPrixTycoon.Application.Tracks.Layouts;

internal static class TrackLayoutGeometrySelfIntersectionDetector
{
    private const double Epsilon = 0.0000001d;

    public static bool HasSelfCrossing(IReadOnlyList<TrackLayoutPoint> points, bool isClosedLoop) =>
        HasSelfCrossing(points, isClosedLoop, static point => point.X, static point => point.Y);

    public static bool HasSelfCrossing(IReadOnlyList<TrackGeometryImportPoint> points, bool isClosedLoop) =>
        HasSelfCrossing(points, isClosedLoop, static point => point.X, static point => point.Y);

    private static bool HasSelfCrossing<T>(
        IReadOnlyList<T> sourcePoints,
        bool isClosedLoop,
        Func<T, double> getX,
        Func<T, double> getY)
    {
        if (sourcePoints.Count < 2)
            return false;

        var points = sourcePoints
            .Select(point => new GeometryPoint(getX(point), getY(point)))
            .ToList();

        if (isClosedLoop && points.Count > 1 && SamePoint(points[0], points[^1]))
            points.RemoveAt(points.Count - 1);

        var rawSegmentCount = isClosedLoop ? points.Count : points.Count - 1;
        if (rawSegmentCount < 2)
            return false;

        var segments = new List<GeometrySegment>(rawSegmentCount);
        for (var i = 0; i < rawSegmentCount; i++)
        {
            var start = points[i];
            var end = points[(i + 1) % points.Count];
            if (SamePoint(start, end))
                continue;

            segments.Add(new GeometrySegment(start, end, i));
        }

        if (segments.Count < 2)
            return false;

        for (var i = 0; i < segments.Count; i++)
        {
            var a = segments[i];
            for (var j = i + 1; j < segments.Count; j++)
            {
                var b = segments[j];
                if (AreAdjacent(a.RawIndex, b.RawIndex, rawSegmentCount, isClosedLoop))
                    continue;

                if (SegmentsProperlyIntersect(a.Start, a.End, b.Start, b.End))
                    return true;
            }
        }

        return false;
    }

    private static bool AreAdjacent(int leftIndex, int rightIndex, int segmentCount, bool isClosedLoop)
    {
        if (Math.Abs(leftIndex - rightIndex) <= 1)
            return true;

        return isClosedLoop && leftIndex == 0 && rightIndex == segmentCount - 1;
    }

    private static bool SegmentsProperlyIntersect(
        GeometryPoint p1,
        GeometryPoint p2,
        GeometryPoint q1,
        GeometryPoint q2)
    {
        var o1 = OrientationSign(p1, p2, q1);
        var o2 = OrientationSign(p1, p2, q2);
        var o3 = OrientationSign(q1, q2, p1);
        var o4 = OrientationSign(q1, q2, p2);

        return o1 != 0 &&
               o2 != 0 &&
               o3 != 0 &&
               o4 != 0 &&
               o1 != o2 &&
               o3 != o4;
    }

    private static int OrientationSign(GeometryPoint a, GeometryPoint b, GeometryPoint c)
    {
        var orientation = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        return orientation switch
        {
            > Epsilon => 1,
            < -Epsilon => -1,
            _ => 0
        };
    }

    private static bool SamePoint(GeometryPoint left, GeometryPoint right) =>
        Math.Abs(left.X - right.X) <= Epsilon &&
        Math.Abs(left.Y - right.Y) <= Epsilon;

    private readonly record struct GeometryPoint(double X, double Y);

    private readonly record struct GeometrySegment(GeometryPoint Start, GeometryPoint End, int RawIndex);
}
