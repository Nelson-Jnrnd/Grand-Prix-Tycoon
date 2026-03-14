using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackLayoutNormalizerTests
{
    [Fact]
    public void Normalize_RecomputesDistancesAndFitsCoordinates()
    {
        var document = TrackLayoutTestData.CreateValidDocument() with
        {
            LapLengthMeters = 4200,
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = "Raw",
                IsClosedLoop = true,
                Points =
                [
                    new TrackLayoutPoint { Sequence = 5, X = 10, Y = 10, DistanceMeters = 0 },
                    new TrackLayoutPoint { Sequence = 6, X = 50, Y = 10, DistanceMeters = 0 },
                    new TrackLayoutPoint { Sequence = 7, X = 50, Y = 10, DistanceMeters = 0 },
                    new TrackLayoutPoint { Sequence = 8, X = 50, Y = 60, DistanceMeters = 0 }
                ]
            }
        };

        var normalized = new TrackLayoutNormalizer().Normalize(document);

        Assert.Equal(TrackLayoutSchema.CoordinateSpaceNormalized2D, normalized.Geometry.CoordinateSpace);
        Assert.All(normalized.Geometry.Points, point =>
        {
            Assert.InRange(point.X, 0d, 1d);
            Assert.InRange(point.Y, 0d, 1d);
        });
        Assert.Equal(1, normalized.Geometry.Points[0].Sequence);
        Assert.Equal(0d, normalized.Geometry.Points[0].DistanceMeters, 3);
        Assert.Equal(4200d, normalized.Geometry.Points[^1].DistanceMeters, 3);
        Assert.True(normalized.Geometry.Points.Count >= 4);
    }
}
