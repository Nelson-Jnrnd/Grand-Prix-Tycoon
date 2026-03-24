using System.Text.Json;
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
            DriverSimulationNeutralDefaults.BuildNeutralWeatherTrackState(),
            profile.Entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState);
    }

    [Fact]
    public void BuildInternal_DefaultTuningMatchesExplicitShippedConfiguration()
    {
        var defaultBridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector());
        var shippedTuning = Step8DriverModelTuningJson.Parse(File.ReadAllText(GetShippedTuningPath()));
        var configuredBridge = new RaceWeekendSimulationBridge(
            new DriverSimulationPipeline(
                new DeterministicSharedDriverDerivationStage(shippedTuning),
                new DeterministicMentalRuntimeInfluenceStage(shippedTuning),
                new DeterministicWetWeatherResolutionStage(shippedTuning),
                new DeterministicTireInputAssemblyStage(shippedTuning),
                new DeterministicTireModelStage(),
                new DeterministicBaselineDriverPerformanceStage(shippedTuning),
                new DeterministicRacecraftTriggerStage(shippedTuning),
                new DeterministicRacecraftResolutionStage(shippedTuning),
                new DeterministicImmediateDriverConsequenceStage(shippedTuning),
                new DeterministicMentalTransitionStage(shippedTuning)),
            new SessionWeatherTrackStateProjector(),
            shippedTuning);
        var context = CreateRegressionContext();

        var defaultSnapshot = BuildArtifactSnapshot(defaultBridge.BuildInternal(context));
        var configuredSnapshot = BuildArtifactSnapshot(configuredBridge.BuildInternal(context));

        Assert.Equal(defaultSnapshot, configuredSnapshot);
    }

    [Fact]
    public void BuildInternal_ProducesStableRegressionSnapshot()
    {
        var snapshot = CreateCurrentRegressionSnapshot();

        Assert.Equal(
            NormalizeLineEndings(File.ReadAllText(GetBuildArtifactSnapshotPath())).TrimEnd(),
            NormalizeLineEndings(snapshot).TrimEnd());
    }

    internal static string CreateCurrentRegressionSnapshot()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector());
        return BuildArtifactSnapshot(bridge.BuildInternal(CreateRegressionContext()));
    }

    private static RaceWeekendSimulationContext CreateRegressionContext()
    {
        var entrants = new[]
        {
            DriverSimulationTestData.CreateEntrant(driverPageId: 44, driverName: "Subject"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Front Rival", teamId: 13, teamName: "Front Team"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Rear Rival", teamId: 14, teamName: "Rear Team"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 47, driverName: "Pack Rival", teamId: 15, teamName: "Pack Team")
        };
        var weather = new WeekendWeatherTruth(
            24680,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Damp, 0.28d, 0.04d, 0.88d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.72d, 0.18d, 0.74d)
            });

        return DriverSimulationTestData.CreateContext(entrants, weather);
    }

    private static string BuildArtifactSnapshot(Step8BridgeBuildArtifact artifact)
    {
        var subject = artifact.PublicResult.Entrants.Single(profile => profile.Entrant.DriverPageId == 44);
        var subjectKey = Step8SessionProjectionModel.BuildEntrantKey(subject.Entrant);
        var owner = artifact.RaceDiagnostics.OwnerDiagnostics[subjectKey];
        var snapshot = new
        {
            subjectKey,
            publicEntrants = artifact.PublicResult.Entrants
                .OrderBy(profile => profile.Entrant.DriverPageId)
                .Select(profile => new
                {
                    profile.Entrant.DriverPageId,
                    profile.Entrant.DriverName,
                    qualifyingPace = Round(profile.SessionPace.QualifyingPace),
                    racePace = Round(profile.SessionPace.RacePace),
                    deratingExposure = Round(profile.SessionPace.DeratingExposure),
                    failureExposure = Round(profile.SessionPace.FailureExposure),
                    entry = Round(profile.EffectivePerformance.EntryMedium),
                    apex = Round(profile.EffectivePerformance.ApexMedium),
                    exit = Round(profile.EffectivePerformance.ExitMedium),
                    setupExtraction = Round(profile.Modifiers.SetupExtraction),
                    racePaceRetention = Round(profile.Modifiers.RacePaceRetention),
                    reliabilityBuffer = Round(profile.Modifiers.ReliabilityBuffer),
                    explanation = profile.Explanation
                })
                .ToList(),
            qualifyingOrder = artifact.QualifyingDiagnostics.FieldSnapshot.OrderedEntrants
                .Select(entrant => new
                {
                    entrant.DriverName,
                    entrant.ProjectedPosition,
                    score = Round(entrant.ProjectionScore)
                })
                .ToList(),
            raceOrder = artifact.RaceDiagnostics.FieldSnapshot.OrderedEntrants
                .Select(entrant => new
                {
                    entrant.DriverName,
                    entrant.ProjectedPosition,
                    score = Round(entrant.ProjectionScore)
                })
                .ToList(),
            ownerStartup = new
            {
                owner.StartupContext.ProjectedPosition,
                owner.StartupContext.PrimaryAttackTargetKey,
                owner.StartupContext.PrimaryDefenseTargetKey,
                nearbyEntrantKeys = owner.StartupContext.NearbyEntrantKeys,
                gapToAttackWindowSeconds = Round(owner.StartupContext.GapToAttackWindowSeconds),
                gapToDefenseWindowSeconds = Round(owner.StartupContext.GapToDefenseWindowSeconds),
                startupBattleSeed = Round(owner.StartupContext.StartupBattleSeed),
                startupTrafficSeed = Round(owner.StartupContext.StartupTrafficSeed),
                startupIssueSeed = Round(owner.StartupContext.StartupIssueSeed),
                opportunityPressure = Round(owner.StartupContext.StartupOpportunityPressure),
                threatPressure = Round(owner.StartupContext.StartupThreatPressure)
            },
            raceWindows = owner.Windows
                .Take(3)
                .Select(window => new
                {
                    window.MinisectorIndex,
                    phase = window.Phase.ToString(),
                    speed = window.SpeedClass.ToString(),
                    requestedTriggerType = window.RequestedTriggerType.ToString(),
                    nearbyEntrantKeys = window.NearbyEntrantKeys,
                    trafficDensity = Round(window.TrafficDensity),
                    issuePressure = Round(window.IssuePressure),
                    opportunityPressure = Round(window.OpportunityPressure),
                    threatPressure = Round(window.ThreatPressure)
                })
                .ToList()
        };

        return JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
    }

    private static double Round(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

    private static string GetShippedTuningPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "GrandPrixTycoon.App", "Resources", "Raw", "data", "simulation", "step8-driver-model-tuning.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Unable to locate the shipped Step 8 driver-model tuning JSON resource.");
    }

    private static string GetBuildArtifactSnapshotPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "GrandPrixTycoon.Tests.Unit", "Game", "RaceWeekend", "DriverModel", "Fixtures", "step8-bridge-artifact-snapshot.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Unable to locate the Step 8 bridge artifact snapshot fixture.");
    }

    private static string NormalizeLineEndings(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal);
}
