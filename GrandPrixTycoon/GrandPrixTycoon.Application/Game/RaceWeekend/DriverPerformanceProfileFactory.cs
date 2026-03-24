using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
{
    private readonly Step8DriverModelTuning _tuning;

    public DriverPerformanceProfileFactory()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DriverPerformanceProfileFactory(Step8DriverModelTuning tuning)
    {
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
    }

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
        var profileTuning = _tuning.ProfileSeeding;
        var defaults = profileTuning.DefaultDriverState;
        var paceProfile = new DriverPaceProfile(
            EntryExecutionBaseline: StableRandom.Range(profileTuning.PaceRange.Min, profileTuning.PaceRange.Max, key, "entry"),
            ApexExecutionBaseline: StableRandom.Range(profileTuning.PaceRange.Min, profileTuning.PaceRange.Max, key, "apex"),
            ExitExecutionBaseline: StableRandom.Range(profileTuning.PaceRange.Min, profileTuning.PaceRange.Max, key, "exit"),
            StraightExecutionBaseline: StableRandom.Range(profileTuning.PaceRange.Min, profileTuning.PaceRange.Max, key, "straight"));

        var profileTruth = new DriverProfileTruth(
            paceProfile,
            new DriverExecutionDescriptorProfile(
                ConsistencyBaseline: StableRandom.Range(profileTuning.ConsistencyRange.Min, profileTuning.ConsistencyRange.Max, key, "consistency"),
                AdaptationBaseline: StableRandom.Range(profileTuning.AdaptationRange.Min, profileTuning.AdaptationRange.Max, key, "adaptation"),
                RecoveryBaseline: StableRandom.Range(profileTuning.RecoveryRange.Min, profileTuning.RecoveryRange.Max, key, "recovery")),
            new DriverMentalDescriptorProfile(
                ComposureBaseline: StableRandom.Range(profileTuning.ComposureRange.Min, profileTuning.ComposureRange.Max, key, "composure"),
                DisciplineBaseline: StableRandom.Range(profileTuning.DisciplineRange.Min, profileTuning.DisciplineRange.Max, key, "discipline"),
                CooperationBaseline: StableRandom.Range(profileTuning.CooperationRange.Min, profileTuning.CooperationRange.Max, key, "cooperation"),
                PressureToleranceBaseline: StableRandom.Range(profileTuning.PressureToleranceRange.Min, profileTuning.PressureToleranceRange.Max, key, "pressure")),
            new DriverSensitivityProfile(
                EntryBalanceSensitivity: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "entry-balance"),
                ApexBalanceSensitivity: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "apex-balance"),
                ExitBalanceSensitivity: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "exit-balance"),
                UndersteerComfortBias: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "understeer"),
                OversteerComfortBias: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "oversteer"),
                TirePreservationTendency: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "tire-preservation"),
                WetDiscomfortSensitivity: StableRandom.Range(profileTuning.SensitivityRange.Min, profileTuning.SensitivityRange.Max, key, "wet-discomfort")));

        var dynamicState = new DriverDynamicState(
            new ConfidenceState(defaults.ConfidenceLevel, 0d, defaults.ConfidenceRecoveryBias, 0d),
            new MoraleState(defaults.MoraleLevel, 0d, defaults.TeamSatisfaction, defaults.RoleSecurityFeeling),
            new PressureState(defaults.PressureLoad, 0d, 0d),
            new FormState(defaults.FormLevel, 0d),
            new AvailabilityState(defaults.FatigueLevel, defaults.StressAccumulation));

        var familiarityState = new DriverFamiliarityState(
            new CarFamiliarityState(defaults.CarFamiliarity, defaults.PlatformFamiliarity, defaults.CurrentVehicleConfidence),
            new TeamFamiliarityState(defaults.TeamFamiliarity, defaults.EngineerCommunicationRhythm, defaults.OperationalTrust),
            new TrackFamiliarityState(weekend.TrackId, defaults.TrackFamiliarity, defaults.ReferenceConfidence));

        var relationships = new Dictionary<RelationshipTargetKey, DirectionalRelationshipRecord>
        {
            [new RelationshipTargetKey($"{teamId ?? 0}:race-engineer", RelationshipTargetRole.RaceEngineer, "weekend")] =
                new(
                    Trust: defaults.RelationshipTrust,
                    Respect: defaults.RelationshipRespect,
                    CommunicationQuality: defaults.RelationshipCommunicationQuality,
                    ObedienceAlignment: defaults.RelationshipObedienceAlignment,
                    Resentment: defaults.RelationshipResentment,
                    SupportFeeling: defaults.RelationshipSupportFeeling,
                    Stability: defaults.RelationshipStability)
        };

        var modelRoot = new DriverModelRoot(
            new DriverIdentity(driver.PageId, driver.DriverName, teamId, teamName),
            profileTruth,
            dynamicState,
            familiarityState,
            new DriverRelationshipState(relationships));

        var beliefState = DriverSimulationNeutralDefaults.BuildBeliefEstimateStateFromTruth(profileTruth) with
        {
            EstimatedConfidenceRead = defaults.BeliefConfidenceRead,
            EstimateConfidence = defaults.BeliefEstimateConfidence
        };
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
        var compound = DriverSimulationNeutralDefaults.BuildNeutralTireCompound();

        return new DriverSimulationFoundation(
            modelRoot,
            beliefState,
            DriverSimulationNeutralDefaults.BuildNeutralTireState(compoundId: compound.CompoundId),
            new DriverExternalContextRefs(
                TireCompoundDefinition: compound,
                VehiclePerformanceState: reliabilitySeed,
                SetupBalanceState: setupSeed,
                // Authoritative session weather is projected later from weekend truth during shell assembly.
                WeatherTrackState: DriverSimulationNeutralDefaults.BuildNeutralWeatherTrackState(),
                SessionContext: DriverSimulationNeutralDefaults.BuildNeutralSessionContext(
                    $"{seriesSlug} Weekend",
                    weekend.TrackId,
                    weekend.TrackName),
                DrivingIntentContext: DriverSimulationNeutralDefaults.BuildNeutralDrivingIntent()));
    }

    private SetupBalanceState BuildSetupBalanceState(
        Guid gameId,
        RaceWeekendContext weekend,
        EntryDriverInfo driver,
        int? teamId,
        CarSnapshot snapshot,
        DriverProfileTruth profileTruth,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile)
    {
        var tuning = _tuning.ProfileSeeding.Setup;
        var keyPrefix = $"{gameId:N}:{weekend.RaceId}:{driver.PageId}:{teamId}:{seriesProfile.SeriesSlug}";
        var setupWindow = ScaleAttribute(snapshot, CarAttribute.SetupWindow);
        var adaptation = NormalizeRating(profileTruth.ExecutionDescriptors.AdaptationBaseline);
        var consistency = NormalizeRating(profileTruth.ExecutionDescriptors.ConsistencyBaseline);
        var recovery = NormalizeRating(profileTruth.ExecutionDescriptors.RecoveryBaseline);
        var entryStability = ScaleAttribute(snapshot, CarAttribute.EntryStability);
        var mediumCornering = ScaleAttribute(snapshot, CarAttribute.MediumSpeedCornering);
        var highCornering = ScaleAttribute(snapshot, CarAttribute.HighSpeedCornering);
        var tireManagement = ScaleAttribute(snapshot, CarAttribute.TireManagement);
        var trackFamiliarity = Math.Clamp(
            tuning.TrackFamiliarityBase +
            ((adaptation - 0.5d) * tuning.TrackFamiliarityAdaptationWeight) +
            ((recovery - 0.5d) * tuning.TrackFamiliarityRecoveryWeight) +
            ((entryStability - 0.5d) * tuning.TrackFamiliarityEntryStabilityWeight) +
            ((setupWindow - 0.5d) * tuning.TrackFamiliaritySetupWindowWeight),
            tuning.TrackFamiliarityMin,
            tuning.TrackFamiliarityMax);

        var entryDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Entry)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass, tuning));
        var apexDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Apex)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass, tuning));
        var exitDemand = trackProfile.Minisectors
            .Where(static x => x.Phase == MinisectorPhase.Exit)
            .Sum(x => x.Weight * ResolveSpeedWeight(x.SpeedClass, tuning));

        var understeerBias = Math.Clamp(profileTruth.Sensitivities.UndersteerComfortBias - 0.5d, -0.25d, 0.25d);
        var oversteerBias = Math.Clamp(profileTruth.Sensitivities.OversteerComfortBias - 0.5d, -0.25d, 0.25d);
        var balanceComfortSpread = oversteerBias - understeerBias;
        var trackComplexity = Math.Clamp(
            (entryDemand * tuning.TrackComplexityEntryWeight) +
            (apexDemand * tuning.TrackComplexityApexWeight) +
            (exitDemand * tuning.TrackComplexityExitWeight),
            0d,
            0.70d);
        var demandImbalance = Math.Abs(entryDemand - exitDemand) + Math.Abs(apexDemand - Average(entryDemand, exitDemand));
        var carSupport = Average(entryStability, mediumCornering, highCornering, tireManagement);
        var setupStability = Math.Clamp(
            tuning.SetupStabilityBase +
            ((setupWindow - 0.5d) * tuning.SetupStabilityWindowWeight) +
            ((adaptation - 0.5d) * tuning.SetupStabilityAdaptationWeight) +
            ((carSupport - 0.5d) * tuning.SetupStabilityCarSupportWeight) -
            (trackComplexity * tuning.SetupStabilityTrackComplexityWeight),
            tuning.SetupStabilityMin,
            tuning.SetupStabilityMax);

        var globalExtraction = Math.Clamp(
            setupStability +
            ((consistency - 0.5d) * tuning.GlobalExtractionConsistencyWeight) +
            ((trackFamiliarity - 0.5d) * tuning.GlobalExtractionTrackFamiliarityWeight) +
            ((carSupport - 0.5d) * tuning.GlobalExtractionCarSupportWeight) -
            (trackComplexity * tuning.GlobalExtractionTrackComplexityWeight) -
            (demandImbalance * tuning.GlobalExtractionDemandImbalanceWeight),
            tuning.GlobalExtractionMin,
            tuning.GlobalExtractionMax);

        var setupConsistency = Math.Clamp(
            tuning.SetupConsistencyBase +
            ((setupWindow - 0.5d) * tuning.SetupConsistencyWindowWeight) +
            ((consistency - 0.5d) * tuning.SetupConsistencyDriverConsistencyWeight) +
            ((trackFamiliarity - 0.5d) * tuning.SetupConsistencyTrackFamiliarityWeight) -
            ((seriesProfile.SetupInfluence - 0.75d) * tuning.SetupConsistencySeriesInfluenceWeight) -
            (trackComplexity * tuning.SetupConsistencyTrackComplexityWeight),
            tuning.SetupConsistencyMin,
            tuning.SetupConsistencyMax);

        var entryCarFit = Average(entryStability, mediumCornering);
        var apexCarFit = Average(mediumCornering, highCornering);
        var exitCarFit = Average(tireManagement, highCornering);

        var entryMismatch = ResolvePhaseMismatch(
            baseDemand: entryDemand,
            sensitivity: profileTruth.Sensitivities.EntryBalanceSensitivity,
            bias: -balanceComfortSpread,
            carFitModifier: entryCarFit,
            familiarityModifier: trackFamiliarity,
            setupWindowModifier: setupWindow,
            randomBias: StableRandom.Range(tuning.PhaseMismatchRandomMin, tuning.PhaseMismatchRandomMax, keyPrefix, "setup-entry"),
            tuning);
        var apexMismatch = ResolvePhaseMismatch(
            baseDemand: apexDemand,
            sensitivity: profileTruth.Sensitivities.ApexBalanceSensitivity,
            bias: (understeerBias + oversteerBias) * 0.5d,
            carFitModifier: apexCarFit,
            familiarityModifier: trackFamiliarity,
            setupWindowModifier: setupWindow,
            randomBias: StableRandom.Range(tuning.PhaseMismatchRandomMin, tuning.PhaseMismatchRandomMax, keyPrefix, "setup-apex"),
            tuning);
        var exitMismatch = ResolvePhaseMismatch(
            baseDemand: exitDemand,
            sensitivity: profileTruth.Sensitivities.ExitBalanceSensitivity,
            bias: balanceComfortSpread,
            carFitModifier: exitCarFit,
            familiarityModifier: trackFamiliarity,
            setupWindowModifier: setupWindow,
            randomBias: StableRandom.Range(tuning.PhaseMismatchRandomMin, tuning.PhaseMismatchRandomMax, keyPrefix, "setup-exit"),
            tuning);

        var minisectorOffsets = trackProfile.Minisectors
            .GroupBy(static x => new MinisectorKey(x.Phase, x.SpeedClass))
            .ToDictionary(
                static x => x.Key,
                x =>
                {
                    var demand = x.Sum(y => y.Weight * ResolveSpeedWeight(y.SpeedClass, tuning));
                    var randomOffset = StableRandom.Range(tuning.MinisectorOffsetRandomMin, tuning.MinisectorOffsetRandomMax, keyPrefix, $"setup-offset-{x.Key.Phase}-{x.Key.SpeedClass}");
                    var phaseCarFit = ResolvePhaseCarFit(x.Key.Phase, entryCarFit, apexCarFit, exitCarFit);
                    var setupOffset =
                        ((setupWindow - 0.5d) * tuning.MinisectorOffsetWindowWeight) +
                        ((phaseCarFit - 0.5d) * tuning.MinisectorOffsetCarFitWeight) +
                        ((trackFamiliarity - 0.5d) * tuning.MinisectorOffsetTrackFamiliarityWeight) -
                        (demand * tuning.MinisectorOffsetDemandWeight) +
                        randomOffset;
                    return Math.Clamp(setupOffset, tuning.MinisectorOffsetMin, tuning.MinisectorOffsetMax);
                });

        return new SetupBalanceState(
            GlobalExtraction: globalExtraction,
            Consistency: setupConsistency,
            EntryBalanceMismatch: entryMismatch,
            ApexBalanceMismatch: apexMismatch,
            ExitBalanceMismatch: exitMismatch,
            MinisectorOffsets: minisectorOffsets);
    }

    private VehiclePerformanceState BuildVehiclePerformanceState(
        Guid gameId,
        RaceWeekendContext weekend,
        EntryDriverInfo driver,
        int? teamId,
        CarSnapshot snapshot,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile)
    {
        var tuning = _tuning.ProfileSeeding.Vehicle;
        var keyPrefix = $"{gameId:N}:{weekend.RaceId}:{driver.PageId}:{teamId}:{seriesProfile.SeriesSlug}";
        var reliabilityRating = (snapshot.ReliabilityRating + ResolveAttribute(snapshot, CarAttribute.Reliability)) / 2d;
        var reliability = NormalizeRating(reliabilityRating);
        var tireManagement = ScaleAttribute(snapshot, CarAttribute.TireManagement);
        var entryStability = ScaleAttribute(snapshot, CarAttribute.EntryStability);
        var powerOutput = ScaleAttribute(snapshot, CarAttribute.PowerOutput);
        var trackReliabilityStress = trackProfile.Minisectors.Sum(x => x.Weight * x.ReliabilityStress);
        var peakReliabilityStress = trackProfile.Minisectors.Max(x => x.ReliabilityStress);
        var operatingLoad = Average(powerOutput, entryStability, tireManagement);
        var serviceability = Average(reliability, tireManagement, entryStability);
        var trackSeverity = Math.Clamp(
            (trackReliabilityStress * (tuning.TrackSeverityReliabilityWeight + (seriesProfile.ReliabilityInfluence * tuning.TrackSeverityInfluenceWeight))) +
            (peakReliabilityStress * tuning.TrackSeverityPeakWeight) +
            (operatingLoad * tuning.TrackSeverityOperatingLoadWeight),
            0d,
            tuning.TrackSeverityMax);

        var reliabilityBuffer = Math.Clamp(
            tuning.ReliabilityBufferBase +
            (serviceability * tuning.ReliabilityBufferServiceabilityWeight) -
            (trackSeverity * tuning.ReliabilityBufferTrackSeverityWeight) -
            (operatingLoad * tuning.ReliabilityBufferOperatingLoadWeight),
            tuning.ReliabilityBufferMin,
            tuning.ReliabilityBufferMax);
        var deratingResistance = Math.Clamp(
            tuning.DeratingResistanceBase +
            (serviceability * tuning.DeratingResistanceServiceabilityWeight) -
            (trackSeverity * tuning.DeratingResistanceTrackSeverityWeight) -
            (powerOutput * tuning.DeratingResistancePowerWeight),
            tuning.DeratingResistanceMin,
            tuning.DeratingResistanceMax);
        var failureResistance = Math.Clamp(
            tuning.FailureResistanceBase +
            (serviceability * tuning.FailureResistanceServiceabilityWeight) -
            (trackSeverity * tuning.FailureResistanceTrackSeverityWeight) -
            (operatingLoad * tuning.FailureResistanceOperatingLoadWeight),
            tuning.FailureResistanceMin,
            tuning.FailureResistanceMax);

        var deterministicIssueLoad = Math.Clamp(
            trackSeverity +
            ((1d - serviceability) * tuning.DeterministicIssueServiceabilityWeight) +
            (operatingLoad * tuning.DeterministicIssueOperatingLoadWeight) +
            StableRandom.Range(tuning.DeterministicIssueRandomRange.Min, tuning.DeterministicIssueRandomRange.Max, keyPrefix, "issue-load"),
            0d,
            tuning.DeterministicIssueMax);
        var hasActiveIssue = deterministicIssueLoad >= tuning.ActiveIssueThreshold;
        var issueSeverity = hasActiveIssue
            ? Math.Clamp((deterministicIssueLoad - tuning.IssueSeverityFloorThreshold) / tuning.IssueSeverityScale, tuning.IssueSeverityMin, tuning.IssueSeverityMax)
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
        double carFitModifier,
        double familiarityModifier,
        double setupWindowModifier,
        double randomBias,
        SetupSeedTuning tuning)
    {
        var mismatch =
            ((baseDemand - tuning.PhaseMismatchDemandShift) * tuning.PhaseMismatchDemandWeight) +
            ((sensitivity - 0.5d) * tuning.PhaseMismatchSensitivityWeight) +
            (bias * tuning.PhaseMismatchBiasWeight) -
            ((carFitModifier - 0.5d) * tuning.PhaseMismatchCarFitWeight) -
            ((familiarityModifier - 0.5d) * tuning.PhaseMismatchFamiliarityWeight) -
            ((setupWindowModifier - 0.5d) * tuning.PhaseMismatchSetupWindowWeight) +
            randomBias;
        return Math.Clamp(mismatch, tuning.PhaseMismatchMin, tuning.PhaseMismatchMax);
    }

    private static double ResolvePhaseCarFit(
        MinisectorPhase phase,
        double entryCarFit,
        double apexCarFit,
        double exitCarFit) =>
        phase switch
        {
            MinisectorPhase.Entry => entryCarFit,
            MinisectorPhase.Apex => apexCarFit,
            MinisectorPhase.Exit => exitCarFit,
            _ => Average(entryCarFit, apexCarFit, exitCarFit)
        };

    private static double ResolveSpeedWeight(MinisectorSpeedClass speedClass, SetupSeedTuning tuning) =>
        speedClass switch
        {
            MinisectorSpeedClass.Low => tuning.LowSpeedWeight,
            MinisectorSpeedClass.Medium => tuning.MediumSpeedWeight,
            _ => tuning.HighSpeedWeight
        };

    private static double ScaleAttribute(CarSnapshot snapshot, CarAttribute attribute) =>
        NormalizeRating(ResolveAttribute(snapshot, attribute));

    private static double NormalizeRating(double value) =>
        (Math.Clamp(value, 1d, 99d) - 1d) / 98d;

    private static double Average(params double[] values) =>
        values.Length == 0 ? 0d : values.Average();

    private static double ResolveAttribute(CarSnapshot snapshot, CarAttribute attribute) =>
        snapshot.Attributes.TryGetValue(attribute, out var value)
            ? value
            : 50d;
}
