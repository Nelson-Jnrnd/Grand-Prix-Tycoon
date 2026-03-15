using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackLayoutValidationAndDerivationTests
{
    private readonly TrackLayoutValidator _validator = new(new StubTrackCatalog());
    private readonly TrackLayoutDemandProfileBuilder _builder = new();
    private readonly TrackLayoutProjectionService _projection = new();

    [Fact]
    public async Task ValidateAsync_ReportsHardFailures()
    {
        var document = TrackLayoutTestData.CreateValidDocument() with
        {
            TrackId = 0,
            LayoutId = "wrong-id",
            VariantSlug = "Bad Slug",
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = true,
                Points =
                [
                    new TrackLayoutPoint { Sequence = 1, X = -0.1, Y = 0.2, DistanceMeters = 10 },
                    new TrackLayoutPoint { Sequence = 2, X = 0.5, Y = 0.2, DistanceMeters = 10 }
                ]
            },
            Minisectors =
            [
                new TrackLayoutMinisector
                {
                    Sequence = 1,
                    Label = "Broken",
                    StartDistanceMeters = 100,
                    EndDistanceMeters = 50,
                    Phase = MinisectorPhase.Entry,
                    SpeedClass = MinisectorSpeedClass.Low,
                    TireStress = 2,
                    ReliabilityStress = -1,
                    EnergyRelevance = 1.5
                }
            ]
        };

        var result = await _validator.ValidateAsync(document);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, x => x.Code == "TrackId.Required");
        Assert.Contains(result.Issues, x => x.Code == "VariantSlug.Format");
        Assert.Contains(result.Issues, x => x.Code == "LayoutId.Mismatch");
        Assert.Contains(result.Issues, x => x.Code == "Geometry.Points.StartDistance");
        Assert.Contains(result.Issues, x => x.Code == "Geometry.Points.DistanceOrder");
        Assert.Contains(result.Issues, x => x.Code == "Geometry.Points.Bounds");
        Assert.Contains(result.Issues, x => x.Code == "Geometry.Points.LapLengthMismatch");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.Start");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.Length");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.End");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.TireStress");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.ReliabilityStress");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.EnergyRelevance");
    }

    [Fact]
    public async Task ValidateAsync_ReportsWarnings()
    {
        var document = TrackLayoutTestData.CreateValidDocument() with
        {
            Minisectors =
            [
                new TrackLayoutMinisector
                {
                    Sequence = 1,
                    Label = string.Empty,
                    StartDistanceMeters = 0,
                    EndDistanceMeters = 20,
                    Phase = MinisectorPhase.Straight,
                    SpeedClass = MinisectorSpeedClass.High,
                    TireStress = 0.2,
                    ReliabilityStress = 0.2,
                    EnergyRelevance = 0.2
                },
                new TrackLayoutMinisector
                {
                    Sequence = 2,
                    Label = string.Empty,
                    StartDistanceMeters = 20,
                    EndDistanceMeters = 2600,
                    Phase = MinisectorPhase.Straight,
                    SpeedClass = MinisectorSpeedClass.High,
                    TireStress = 0.2,
                    ReliabilityStress = 0.2,
                    EnergyRelevance = 0.2
                },
                new TrackLayoutMinisector
                {
                    Sequence = 3,
                    Label = string.Empty,
                    StartDistanceMeters = 2600,
                    EndDistanceMeters = 5000,
                    Phase = MinisectorPhase.Straight,
                    SpeedClass = MinisectorSpeedClass.High,
                    TireStress = 0.2,
                    ReliabilityStress = 0.2,
                    EnergyRelevance = 0.2
                }
            ]
        };

        var result = await _validator.ValidateAsync(document);

        Assert.True(result.HasWarnings);
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.Tiny");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.UnlabeledLongRange");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.RepeatedAdjacent");
        Assert.Contains(result.Issues, x => x.Code == "Minisectors.SemanticsDistribution");
    }

    [Fact]
    public async Task ValidateAsync_DoesNotWarnForExplicitlyClosedSimpleLoop()
    {
        var document = TrackLayoutTestData.CreateValidDocument();

        var result = await _validator.ValidateAsync(document);

        Assert.DoesNotContain(result.Issues, x => x.Code == "Geometry.SelfCrossing");
    }

    [Fact]
    public async Task ValidateAsync_DoesNotWarnForClosedLoopWithDuplicateConsecutivePoint()
    {
        var document = TrackLayoutTestData.CreateValidDocument() with
        {
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = true,
                Points =
                [
                    new TrackLayoutPoint { Sequence = 1, X = 0.1, Y = 0.1, DistanceMeters = 0d },
                    new TrackLayoutPoint { Sequence = 2, X = 0.9, Y = 0.1, DistanceMeters = 1000d },
                    new TrackLayoutPoint { Sequence = 3, X = 0.9, Y = 0.9, DistanceMeters = 2000d },
                    new TrackLayoutPoint { Sequence = 4, X = 0.9, Y = 0.9, DistanceMeters = 3000d },
                    new TrackLayoutPoint { Sequence = 5, X = 0.1, Y = 0.9, DistanceMeters = 4000d },
                    new TrackLayoutPoint { Sequence = 6, X = 0.1, Y = 0.1, DistanceMeters = 5000d }
                ]
            }
        };

        var result = await _validator.ValidateAsync(document);

        Assert.DoesNotContain(result.Issues, x => x.Code == "Geometry.SelfCrossing");
    }

    [Fact]
    public void Build_CreatesDemandSummariesFromMinisectorRanges()
    {
        var profile = _builder.Build(TrackLayoutTestData.CreateValidDocument());

        Assert.Equal(3, profile.Minisectors.Count);
        Assert.Contains(profile.DemandSummaries, x => x.Label == "Straight-Line" && x.Weight > 0.29 && x.Weight < 0.31);
        Assert.Contains(profile.DemandSummaries, x => x.Label == "High-Speed" && x.Weight > 0.29 && x.Weight < 0.31);
        Assert.Contains(profile.DemandSummaries, x => x.Label == "Tire Stress" && x.Weight > 0.4 && x.Weight < 0.6);
        Assert.Contains(profile.DemandSummaries, x => x.Label == "Reliability Stress" && x.Weight > 0.3 && x.Weight < 0.5);
    }

    [Fact]
    public void Project_UsesNonZeroStartFinishDistance()
    {
        var document = TrackLayoutTestData.CreateValidDocument();

        var projected = _projection.Project(document, 0d);
        var halfway = _projection.Project(document, 2500d);

        Assert.Equal(100d, projected.GeometryDistanceMeters, 3);
        Assert.NotEqual(projected.X, halfway.X);
        Assert.NotEqual(projected.Y, halfway.Y);
    }

    private sealed class StubTrackCatalog : ITrackCatalog
    {
        public Task<IReadOnlyList<Track>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Track>>([new(7, "Test Circuit", "UK", "Towcester")]);

        public Task<Track?> FindByIdAsync(int id, CancellationToken ct = default) =>
            Task.FromResult<Track?>(id == 7 ? new Track(7, "Test Circuit", "UK", "Towcester") : null);
    }
}
