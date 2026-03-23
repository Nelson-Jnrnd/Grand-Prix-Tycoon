using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend;

public sealed class WeekendWeatherTruthResolverTests
{
    private readonly DeterministicWeekendWeatherTruthResolver _resolver = new();

    [Fact]
    public void Resolve_SameWeekendInputIsDeterministic()
    {
        var weekend = DriverModel.DriverSimulationTestData.CreateWeekend();
        var gameId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        var first = _resolver.Resolve(gameId, weekend, "f1");
        var second = _resolver.Resolve(gameId, weekend, "f1");

        Assert.Equal(first.WeekendSeed, second.WeekendSeed);
        Assert.Equal(first.SessionTruthByType, second.SessionTruthByType);
    }

    [Fact]
    public void Resolve_QualifyingAndFeatureRaceCanDifferWithinSameWeekend()
    {
        var weekend = DriverModel.DriverSimulationTestData.CreateWeekend();

        var result = _resolver.Resolve(
            Guid.Parse("44444444-4444-4444-4444-444444444444"),
            weekend,
            "f1");

        var qualifying = Assert.Contains(SessionType.Qualifying, result.SessionTruthByType);
        var featureRace = Assert.Contains(SessionType.FeatureRace, result.SessionTruthByType);

        Assert.NotEqual(qualifying, featureRace);
    }

    // Surface state classification boundary tests.
    // These target DeterministicWeekendWeatherTruthResolver.ResolveSurfaceStateClass directly
    // so any drift in the threshold constants is caught immediately, independent of seeded randomness.
    [Theory]
    [InlineData(0.00d, 0.00d, SurfaceStateClass.Dry)]          // well below Damp threshold
    [InlineData(0.07d, 0.00d, SurfaceStateClass.Dry)]          // just below 0.08 Damp lower boundary
    [InlineData(0.08d, 0.00d, SurfaceStateClass.Damp)]         // at 0.08 Damp lower boundary
    [InlineData(0.33d, 0.00d, SurfaceStateClass.Damp)]         // just below 0.34 Wet lower boundary
    [InlineData(0.34d, 0.00d, SurfaceStateClass.Wet)]          // at 0.34 Wet lower boundary
    [InlineData(0.71d, 0.00d, SurfaceStateClass.Wet)]          // just below 0.72 StandingWater wetness boundary
    [InlineData(0.72d, 0.00d, SurfaceStateClass.StandingWater)] // at 0.72 StandingWater wetness boundary
    [InlineData(0.50d, 0.21d, SurfaceStateClass.Wet)]          // standing water just below 0.22 threshold
    [InlineData(0.50d, 0.22d, SurfaceStateClass.StandingWater)] // at 0.22 StandingWater standing-water boundary
    public void ResolveSurfaceStateClass_ClassifiesAtBoundaries(
        double wetness,
        double standingWater,
        SurfaceStateClass expected)
    {
        var result = DeterministicWeekendWeatherTruthResolver.ResolveSurfaceStateClass(wetness, standingWater);

        Assert.Equal(expected, result);
    }
}
