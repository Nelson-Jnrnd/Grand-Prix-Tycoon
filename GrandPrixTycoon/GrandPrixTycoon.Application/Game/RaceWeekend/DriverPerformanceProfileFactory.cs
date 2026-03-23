using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
{
    public DriverSimulationFoundation Create(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile,
        EntryDriverInfo driver,
        int? teamId,
        string teamName,
        CarSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(weekend);
        ArgumentNullException.ThrowIfNull(trackProfile);
        ArgumentNullException.ThrowIfNull(seriesProfile);
        ArgumentNullException.ThrowIfNull(snapshot);

        // Deterministic placeholder until later driver-model batches replace seeded scaffolding.
        var key = $"{gameId:N}:{weekend.RaceId}:{seriesSlug}:{teamId}:{driver.PageId}:{driver.DriverName}";
        var paceProfile = new DriverPaceProfile(
            EntryExecutionBaseline: StableRandom.Range(42, 84, key, "entry"),
            ApexExecutionBaseline: StableRandom.Range(42, 84, key, "apex"),
            ExitExecutionBaseline: StableRandom.Range(42, 84, key, "exit"),
            StraightExecutionBaseline: StableRandom.Range(42, 84, key, "straight"));

        var profileTruth = new DriverProfileTruth(
            paceProfile,
            new DriverExecutionDescriptorProfile(
                ConsistencyBaseline: StableRandom.Range(40, 86, key, "consistency"),
                AdaptationBaseline: StableRandom.Range(40, 82, key, "adaptation"),
                RecoveryBaseline: StableRandom.Range(38, 80, key, "recovery")),
            new DriverMentalDescriptorProfile(
                ComposureBaseline: StableRandom.Range(40, 84, key, "composure"),
                DisciplineBaseline: StableRandom.Range(38, 82, key, "discipline"),
                CooperationBaseline: StableRandom.Range(42, 80, key, "cooperation"),
                PressureToleranceBaseline: StableRandom.Range(40, 84, key, "pressure")),
            new DriverSensitivityProfile(
                EntryBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "entry-balance"),
                ApexBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "apex-balance"),
                ExitBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "exit-balance"),
                UndersteerComfortBias: StableRandom.Range(0.25, 0.75, key, "understeer"),
                OversteerComfortBias: StableRandom.Range(0.25, 0.75, key, "oversteer"),
                TirePreservationTendency: StableRandom.Range(0.25, 0.75, key, "tire-preservation"),
                WetDiscomfortSensitivity: StableRandom.Range(0.25, 0.75, key, "wet-discomfort")));

        var dynamicState = new DriverDynamicState(
            new ConfidenceState(55d, 0d, 50d, 0d),
            new MoraleState(55d, 0d, 55d, 55d),
            new PressureState(45d, 0d, 0d),
            new FormState(50d, 0d),
            new AvailabilityState(10d, 10d));

        var familiarityState = new DriverFamiliarityState(
            new CarFamiliarityState(60d, 60d, 55d),
            new TeamFamiliarityState(60d, 58d, 58d),
            new TrackFamiliarityState(weekend.TrackId, 55d, 55d));

        var relationships = new Dictionary<RelationshipTargetKey, DirectionalRelationshipRecord>
        {
            [new RelationshipTargetKey($"{teamId ?? 0}:race-engineer", RelationshipTargetRole.RaceEngineer, "weekend")] =
                new(Trust: 55d, Respect: 55d, CommunicationQuality: 55d, ObedienceAlignment: 55d, Resentment: 0d, SupportFeeling: 55d, Stability: 55d)
        };

        var modelRoot = new DriverModelRoot(
            new DriverIdentity(driver.PageId, driver.DriverName, teamId, teamName),
            profileTruth,
            dynamicState,
            familiarityState,
            new DriverRelationshipState(relationships));

        var beliefState = DriverSimulationPlaceholderDefaults.BuildBeliefStateFromTruth(profileTruth);
        var reliabilitySeed = BuildVehiclePerformanceState(
            gameId,
            weekend,
            driver,
            teamId,
            snapshot,
            trackProfile,
            seriesProfile);
        var setupSeed = BuildSetupBalanceState(
            gameId,
            weekend,
            driver,
            teamId,
            snapshot,
            profileTruth,
            trackProfile,
            seriesProfile);
        var compound = DriverSimulationPlaceholderDefaults.BuildNeutralTireCompound();

        return new DriverSimulationFoundation(
            modelRoot,
            beliefState,
            DriverSimulationPlaceholderDefaults.BuildNeutralTireState(compoundId: compound.CompoundId),
            new DriverExternalContextRefs(
                TireCompoundDefinition: compound,
                VehiclePerformanceState: reliabilitySeed,
                SetupBalanceState: setupSeed,
                // Authoritative session weather is projected later from weekend truth during shell assembly.
                WeatherTrackState: DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState(),
                SessionContext: DriverSimulationPlaceholderDefaults.BuildNeutralSessionContext(
                    $"{seriesSlug} Weekend",
                    weekend.TrackId,
                    weekend.TrackName),
                DrivingIntentContext: DriverSimulationPlaceholderDefaults.BuildNeutralDrivingIntent()));
    }

    private static SetupBalanceState BuildSetupBalanceState(
        Guid gameId,
        RaceWeekendContext weekend,
        EntryDriverInfo driver,
        int? teamId,
        CarSnapshot snapshot,
        DriverProfileTruth profileTruth,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile)
    {
        var keyPrefix = $"{gameId:N}:{weekend.RaceId}:{driver.PageId}:{teamId}:{seriesProfile.SeriesSlug}";
        var setupWindow = ScaleAttribute(snapshot, CarAttribute.SetupWindow);
        var adaptation = NormalizeRating(profileTruth.ExecutionDescriptors.AdaptationBaseline);
        var consistency = NormalizeRating(profileTruth.ExecutionDescriptors.ConsistencyBaseline);
        var trackFamiliarity = 0.55d;

        var entryDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Entry)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass));
        var apexDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Apex)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass));
        var exitDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Exit)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass));

        var understeerBias = Math.Clamp(profileTruth.Sensitivities.UndersteerComfortBias - 0.5d, -0.25d, 0.25d);
        var oversteerBias = Math.Clamp(profileTruth.Sensitivities.OversteerComfortBias - 0.5d, -0.25d, 0.25d);
        var balanceComfortSpread = oversteerBias - understeerBias;
        var setupStability = Math.Clamp(
            0.92d +
            ((setupWindow - 0.5d) * 0.10d) +
            ((adaptation - 0.5d) * 0.06d),
            0.90d,
            1.08d);

        var globalExtraction = Math.Clamp(
            setupStability +
            ((consistency - 0.5d) * 0.03d) +
            ((trackFamiliarity - 0.5d) * 0.02d) -
            ((entryDemand + apexDemand + exitDemand) * 0.012d),
            0.92d,
            1.08d);

        var setupConsistency = Math.Clamp(
            0.94d +
            ((setupWindow - 0.5d) * 0.08d) +
            ((consistency - 0.5d) * 0.08d) -
            ((seriesProfile.SetupInfluence - 0.75d) * 0.04d),
            0.92d,
            1.08d);

        var entryMismatch = ResolvePhaseMismatch(
            baseDemand: entryDemand,
            sensitivity: profileTruth.Sensitivities.EntryBalanceSensitivity,
            bias: -balanceComfortSpread,
            randomBias: StableRandom.Range(-0.08d, 0.08d, keyPrefix, "setup-entry"));
        var apexMismatch = ResolvePhaseMismatch(
            baseDemand: apexDemand,
            sensitivity: profileTruth.Sensitivities.ApexBalanceSensitivity,
            bias: (understeerBias + oversteerBias) * 0.5d,
            randomBias: StableRandom.Range(-0.08d, 0.08d, keyPrefix, "setup-apex"));
        var exitMismatch = ResolvePhaseMismatch(
            baseDemand: exitDemand,
            sensitivity: profileTruth.Sensitivities.ExitBalanceSensitivity,
            bias: balanceComfortSpread,
            randomBias: StableRandom.Range(-0.08d, 0.08d, keyPrefix, "setup-exit"));

        var minisectorOffsets = trackProfile.Minisectors
            .GroupBy(static x => new MinisectorKey(x.Phase, x.SpeedClass))
            .ToDictionary(
                static x => x.Key,
                x =>
                {
                    var demand = x.Sum(y => y.Weight * ResolveSpeedWeight(y.SpeedClass));
                    var randomOffset = StableRandom.Range(-1.4d, 1.4d, keyPrefix, $"setup-offset-{x.Key.Phase}-{x.Key.SpeedClass}");
                    var setupOffset = ((setupWindow - 0.5d) * 3.0d) - (demand * 1.8d) + randomOffset;
                    return Math.Clamp(setupOffset, -3.5d, 3.5d);
                });

        return new SetupBalanceState(
            GlobalExtraction: globalExtraction,
            Consistency: setupConsistency,
            EntryBalanceMismatch: entryMismatch,
            ApexBalanceMismatch: apexMismatch,
            ExitBalanceMismatch: exitMismatch,
            MinisectorOffsets: minisectorOffsets);
    }

    private static VehiclePerformanceState BuildVehiclePerformanceState(
        Guid gameId,
        RaceWeekendContext weekend,
        EntryDriverInfo driver,
        int? teamId,
        CarSnapshot snapshot,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile)
    {
        var keyPrefix = $"{gameId:N}:{weekend.RaceId}:{driver.PageId}:{teamId}:{seriesProfile.SeriesSlug}";
        var reliabilityRating = (snapshot.ReliabilityRating + ResolveAttribute(snapshot, CarAttribute.Reliability)) / 2d;
        var reliability = NormalizeRating(reliabilityRating);
        var trackReliabilityStress = trackProfile.Minisectors.Sum(x => x.Weight * x.ReliabilityStress);
        var trackSeverity = Math.Clamp(trackReliabilityStress * (0.85d + (seriesProfile.ReliabilityInfluence * 0.30d)), 0d, 0.22d);

        var reliabilityBuffer = Math.Clamp(
            0.84d +
            (reliability * 0.22d) -
            (trackSeverity * 0.18d),
            0.78d,
            1.08d);
        var deratingResistance = Math.Clamp(
            0.82d +
            (reliability * 0.18d) -
            (trackSeverity * 0.12d),
            0.76d,
            1.05d);
        var failureResistance = Math.Clamp(
            0.80d +
            (reliability * 0.20d) -
            (trackSeverity * 0.14d),
            0.74d,
            1.04d);

        var deterministicIssueLoad = Math.Clamp(
            trackSeverity +
            ((1d - reliability) * 0.22d) +
            StableRandom.Range(0d, 0.08d, keyPrefix, "issue-load"),
            0d,
            0.34d);
        var hasActiveIssue = deterministicIssueLoad >= 0.18d;
        var issueSeverity = hasActiveIssue
            ? Math.Clamp((deterministicIssueLoad - 0.12d) / 0.22d, 0.12d, 0.88d)
            : 0d;

        return new VehiclePerformanceState(
            ReliabilityBuffer: reliabilityBuffer,
            DeratingResistance: deratingResistance,
            FailureResistance: failureResistance,
            HasActiveIssue: hasActiveIssue,
            IssueSeverity: issueSeverity);
    }

    private static double ResolvePhaseMismatch(
        double baseDemand,
        double sensitivity,
        double bias,
        double randomBias)
    {
        var mismatch = ((baseDemand - 0.18d) * 0.52d) + ((sensitivity - 0.5d) * 0.40d) + (bias * 0.55d) + randomBias;
        return Math.Clamp(mismatch, -0.85d, 0.85d);
    }

    private static double ResolveSpeedWeight(MinisectorSpeedClass speedClass) =>
        speedClass switch
        {
            MinisectorSpeedClass.Low => 0.95d,
            MinisectorSpeedClass.Medium => 1.00d,
            _ => 1.12d
        };

    private static double ScaleAttribute(CarSnapshot snapshot, CarAttribute attribute) =>
        NormalizeRating(ResolveAttribute(snapshot, attribute));

    private static double NormalizeRating(double value) =>
        (Math.Clamp(value, 1d, 99d) - 1d) / 98d;

    private static double ResolveAttribute(CarSnapshot snapshot, CarAttribute attribute) =>
        snapshot.Attributes.TryGetValue(attribute, out var value)
            ? value
            : 50d;
}
