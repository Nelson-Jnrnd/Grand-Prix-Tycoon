using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public static class DriverSimulationNeutralDefaults
{
    public const double EstimatedLapLengthMeters = 5000d;
    public const double EstimatedLapTimeSeconds = 90d;

    public static TireCompoundDefinition BuildNeutralTireCompound(string compoundId = "placeholder-neutral-slick") =>
        new(
            compoundId,
            TireCategory.Slick,
            BaseGripScalar: 1.0,
            DurabilityScalar: 1.0,
            ThermalResponseScalar: 1.02,
            CoolingResponseScalar: 1.00,
            IdealSurfaceTempMinC: 88d,
            IdealSurfaceTempMaxC: 108d,
            IdealCarcassTempMinC: 78d,
            IdealCarcassTempMaxC: 96d,
            WearRateBasePerKm: 0.0018d,
            GrainingSensitivity: 0.75d,
            BlisteringSensitivity: 0.70d,
            PickupSensitivity: 0.35d,
            WetSurfaceToleranceScalar: 0.5,
            StandingWaterToleranceScalar: 0.2);

    public static AxleTireState BuildNeutralAxleTireState() =>
        new(
            WearFraction: 0d,
            SurfaceTemperatureC: 92d,
            CarcassTemperatureC: 84d,
            GrainingFraction: 0d,
            BlisteringFraction: 0d,
            PickupFraction: 0d,
            FlatspotFraction: 0d,
            ConditionLossFraction: 0d);

    public static TireSetState BuildNeutralTireState(
        string tireSetId = "placeholder-tire-set",
        string compoundId = "placeholder-neutral-slick") =>
        new(
            tireSetId,
            compoundId,
            TireCategory.Slick,
            HeatCycleCount: 0,
            LapsOnSet: 0,
            DistanceKmOnSet: 0d,
            IsMounted: true,
            IsNewSet: true,
            FrontAxle: BuildNeutralAxleTireState(),
            RearAxle: BuildNeutralAxleTireState());

    public static SetupBalanceState BuildNeutralSetupBalanceState(
        IReadOnlyDictionary<MinisectorKey, double>? minisectorOffsets = null) =>
        new(
            GlobalExtraction: 1.0,
            Consistency: 1.0,
            EntryBalanceMismatch: 0d,
            ApexBalanceMismatch: 0d,
            ExitBalanceMismatch: 0d,
            MinisectorOffsets: minisectorOffsets);

    public static VehiclePerformanceState BuildNeutralVehiclePerformanceState(
        double reliabilityBuffer = 1.0,
        double deratingResistance = 1.0,
        double failureResistance = 1.0) =>
        new(
            ReliabilityBuffer: reliabilityBuffer,
            DeratingResistance: deratingResistance,
            FailureResistance: failureResistance);

    public static WeatherTrackState BuildNeutralWeatherTrackState() =>
        new(
            AmbientTempC: 24d,
            TrackTempC: 32d,
            TrackRubberFraction: 0.5,
            SurfaceWetnessFraction: 0d,
            StandingWaterFraction: 0d,
            VisibilityFraction: 1.0,
            SurfaceStateClass: SurfaceStateClass.Dry);

    public static SessionContext BuildNeutralSessionContext(
        string sessionName,
        int? trackId,
        string? trackName) =>
        new(
            SessionDrivingMode.Race,
            sessionName,
            trackId,
            trackName);

    public static DriverDrivingIntentContext BuildNeutralDrivingIntent() =>
        new(
            AttackIntent: 0.5,
            PreservationIntent: 0.5,
            RiskLevel: 0.5,
            IssueManagementConservatism: 0.5);

    public static DriverBeliefEstimateState BuildBeliefEstimateStateFromTruth(DriverProfileTruth profileTruth) =>
        new(
            EstimatedEntryExecution: profileTruth.PaceProfile.EntryExecutionBaseline,
            EstimatedApexExecution: profileTruth.PaceProfile.ApexExecutionBaseline,
            EstimatedExitExecution: profileTruth.PaceProfile.ExitExecutionBaseline,
            EstimatedStraightExecution: profileTruth.PaceProfile.StraightExecutionBaseline,
            EstimatedConsistency: profileTruth.ExecutionDescriptors.ConsistencyBaseline,
            EstimatedBalanceSensitivity: (
                profileTruth.Sensitivities.EntryBalanceSensitivity +
                profileTruth.Sensitivities.ApexBalanceSensitivity +
                profileTruth.Sensitivities.ExitBalanceSensitivity) / 3d,
            EstimatedConfidenceRead: 50d,
            EstimateConfidence: 0.75d);

    public static MentalRuntimeInfluenceOutputs BuildNeutralMentalRuntimeInfluenceOutputs() =>
        new(
            DeliveryRealizationFactor: 1.0,
            AdaptationTrustFactor: 1.0,
            MistakeEscalationModifier: 1.0,
            RiskCompressionFactor: 1.0,
            PressureExecutionModifier: 1.0,
            RecoveryMomentumFactor: 1.0);

    public static DriverDerivedOutputs BuildNeutralDerivedOutputs() =>
        new(
            new PhaseExecutionOutputs(55d, 55d, 55d, 55d),
            new MistakeExposureOutputs(0.05d, 0.05d, 0.05d, 0.05d, 0.02d, 0.02d, 0.02d, 0.02d),
            new TireInteractionOutputs(0.5d, 0.5d, 0.5d, 0.9d),
            new BalanceInteractionOutputs(1d, 1d, 1d),
            new RacecraftBaseOutputs(55d, 55d, 55d, 55d, 55d, 55d));

    public static MentalPerformanceSummary BuildNeutralMentalPerformanceSummary() =>
        new(0d, 0d, 0d, 0d, 0d, 0d, 0d);

    public static CompetitivePressureContext BuildNeutralCompetitivePressureContext() =>
        new(0d, 0d, 0d, 0d, 0d, 0d);

    public static MentalCadenceContext BuildNeutralMentalCadenceContext() =>
        new(
            MentalCadenceBoundary.MinisectorSample,
            SessionSequence: 0,
            LapNumber: 1,
            MinisectorIndex: 0,
            IsFinalMinisectorOfLap: false,
            IsSessionBoundary: false,
            IsWeekendBoundary: false);

    public static RacecraftEventResolutionOutput BuildNoRacecraftResolution() =>
        new(
            RacecraftEventType.TrafficInteraction,
            RacecraftOutcomeState.NoResolution,
            new RacecraftTimingConsequences(0d, 0d, 0d),
            new RacecraftPositionConsequences(0, PassCompleted: false, PositionMaintained: true, SideBySideContinues: false),
            new RacecraftStabilityConsequences(0d, 1d),
            new RacecraftMentalHooks(0d, 0d, 0d, 0d, 0d, 0d, 0d),
            ActorAdvantageSignal: 0d,
            OpponentAdvantageSignal: 0d,
            EventIntensity: 0d,
            EventFailedCleanly: false,
            EventCausedMistakeExposureSpike: false,
            EventRequestsStateWriteBack: false);

    public static MentalStateTransitionOutput BuildNeutralMentalTransitionOutput(
        DriverDynamicState dynamicState,
        DriverRelationshipState relationshipState) =>
        new(
            dynamicState,
            relationshipState,
            BuildNeutralMentalRuntimeInfluenceOutputs(),
            new CooperationAndObedienceOutputs(1.0, 1.0, 1.0),
            new MentalTransitionSignalSet(0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d),
            new MentalCommitTrace(
                BuildNeutralMentalCadenceContext(),
                AppliedImmediateCommit: false,
                AppliedBoundaryCommit: false,
                LapSummary: null,
                SessionSummary: null,
                WeekendSummary: null));
}
