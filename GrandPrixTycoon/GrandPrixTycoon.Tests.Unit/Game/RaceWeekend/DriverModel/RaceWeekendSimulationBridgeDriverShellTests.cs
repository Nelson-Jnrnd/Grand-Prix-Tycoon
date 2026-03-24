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
    public void BuildInternal_ExposesBroaderProjectionAndOwnerDiagnosticsWithoutChangingPublicSurface()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var entrants = new[]
        {
            DriverSimulationTestData.CreateEntrant(driverPageId: 44, driverName: "Subject"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Front Rival"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Rear Rival"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 47, driverName: "Pack Rival")
        };
        var context = DriverSimulationTestData.CreateContext(entrants);

        var artifact = bridge.BuildInternal(context);
        var subjectKey = Step8SessionProjectionModel.BuildEntrantKey(entrants[0]);
        var ownerDiagnostics = artifact.RaceDiagnostics.OwnerDiagnostics[subjectKey];

        Assert.Equal(4, artifact.PublicResult.Entrants.Count);
        Assert.True(ownerDiagnostics.StartupContext.NearbyEntrantKeys.Count >= 2);
        Assert.True(ownerDiagnostics.StartupContext.NearbyFieldContext.PackCompression >= 0d);
        Assert.True(ownerDiagnostics.Windows.Count == context.TrackProfile.Minisectors.Count);
        Assert.Contains(ownerDiagnostics.Windows, trace => trace.NearbyEntrantKeys.Count >= 1);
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
    public void Build_WetQualifyingDoesNotContaminateRaceWhenRaceIsDry()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector());
        var entrant = DriverSimulationTestData.CreateEntrant();
        var dryBaseline = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext([entrant])).Entrants);
        var wetRaceBaseline = Assert.Single(
            bridge.Build(
                DriverSimulationTestData.CreateContext(
                    [entrant],
                    new WeekendWeatherTruth(
                        24681,
                        new Dictionary<SessionType, SessionWeatherTruth>
                        {
                            [SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                            [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.70d, 0.18d, 0.76d)
                        }))).Entrants);

        var weekendWeatherTruth = new WeekendWeatherTruth(
            13579,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Wet, 0.70d, 0.18d, 0.76d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Dry, 0d, 0d, 1d)
            });

        var sessionProfile = Assert.Single(
            bridge.Build(DriverSimulationTestData.CreateContext([entrant], weekendWeatherTruth)).Entrants);

        Assert.True(
            sessionProfile.SessionPace.QualifyingPace < dryBaseline.SessionPace.QualifyingPace,
            "Wet qualifying must produce lower qualifying pace than dry baseline.");
        Assert.Equal(
            SurfaceStateClass.Dry,
            sessionProfile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceStateClass);
        Assert.Equal(
            0d,
            sessionProfile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction);
        Assert.True(
            sessionProfile.SessionPace.RacePace > wetRaceBaseline.SessionPace.RacePace,
            "Dry-race weather truth must still outperform a genuinely wet race even when qualifying was wet.");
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
