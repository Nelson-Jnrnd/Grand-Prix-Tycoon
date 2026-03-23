using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class RaceWeekendSimulationBridgeDriverShellTests
{
    [Fact]
    public void Build_UsesDriverShellAndReturnsDeterministicProfiles()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var entrant = DriverSimulationTestData.CreateEntrant();
        var context = DriverSimulationTestData.CreateContext(entrant);

        var first = bridge.Build(context);
        var second = bridge.Build(context);
        var firstProfile = Assert.Single(first.Entrants);
        var secondProfile = Assert.Single(second.Entrants);

        Assert.Equal(firstProfile.SessionPace.QualifyingPace, secondProfile.SessionPace.QualifyingPace);
        Assert.Equal(firstProfile.EffectivePerformance, secondProfile.EffectivePerformance);
        Assert.True(firstProfile.Entrant.DriverFoundation.TireState.DistanceKmOnSet > entrant.DriverFoundation.TireState.DistanceKmOnSet);
        Assert.Equal(
            entrant.DriverFoundation.Driver.ProfileTruth,
            firstProfile.Entrant.DriverFoundation.Driver.ProfileTruth);
        Assert.NotNull(firstProfile.Entrant.DriverFoundation);
    }

    [Fact]
    public void Build_ProjectsWeekendWeatherTruthThroughSessionLocalShellRuns()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector());
        var entrant = DriverSimulationTestData.CreateEntrant();
        var dryProfile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext([entrant])).Entrants);
        var weekendWeatherTruth = new WeekendWeatherTruth(
            24680,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.70d, 0.18d, 0.76d)
            });

        var weatherProfile = Assert.Single(
            bridge.Build(DriverSimulationTestData.CreateContext([entrant], weekendWeatherTruth)).Entrants);

        Assert.Equal(dryProfile.SessionPace.QualifyingPace, weatherProfile.SessionPace.QualifyingPace);
        Assert.True(weatherProfile.SessionPace.RacePace < dryProfile.SessionPace.RacePace);
        Assert.Equal(SurfaceStateClass.Wet, weatherProfile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceStateClass);
        Assert.Equal(0.70d, weatherProfile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction);
    }

    [Fact]
    public void Build_MissingWeekendWeatherTruthFallsBackToDryBaseline()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector());
        var entrant = DriverSimulationTestData.CreateEntrant();

        var profile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext([entrant], weekendWeatherTruth: null)).Entrants);

        Assert.Equal(
            DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState(),
            profile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState);
    }
}
