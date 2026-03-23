using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;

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
}
