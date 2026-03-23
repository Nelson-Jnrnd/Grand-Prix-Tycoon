namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record TireCompoundDefinition(
    string CompoundId,
    TireCategory TireCategory,
    double BaseGripScalar,
    double DurabilityScalar,
    double ThermalResponseScalar,
    double CoolingResponseScalar,
    double IdealSurfaceTempMinC,
    double IdealSurfaceTempMaxC,
    double IdealCarcassTempMinC,
    double IdealCarcassTempMaxC,
    double WearRateBasePerKm,
    double GrainingSensitivity,
    double BlisteringSensitivity,
    double PickupSensitivity,
    double WetSurfaceToleranceScalar,
    double StandingWaterToleranceScalar);

public sealed record AxleTireState(
    double WearFraction,
    double SurfaceTemperatureC,
    double CarcassTemperatureC,
    double GrainingFraction,
    double BlisteringFraction,
    double PickupFraction,
    double FlatspotFraction,
    double ConditionLossFraction);

public sealed record TireSetState(
    string TireSetId,
    string CompoundId,
    TireCategory TireCategory,
    int HeatCycleCount,
    int LapsOnSet,
    double DistanceKmOnSet,
    bool IsMounted,
    bool IsNewSet,
    AxleTireState FrontAxle,
    AxleTireState RearAxle);

public sealed record DriverTireInteractionInput(
    double EntrySlipDemand,
    double ApexScrubDemand,
    double ExitTractionSlipDemand,
    double ConditionAdaptationQuality,
    double PreservationIntent);

public sealed record TireModelInput(
    TireSetState CurrentState,
    TireCompoundDefinition Compound,
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    double MinisectorLengthMeters,
    double DeltaTimeSeconds,
    int LapNumber,
    double AmbientTempC,
    double TrackTempC,
    double TrackRubberFraction,
    double SurfaceWetnessFraction,
    double StandingWaterFraction,
    double CarMassKg,
    double FuelMassKg,
    double FrontAxleLoadN,
    double RearAxleLoadN,
    double BrakeDemandFraction,
    double LateralDemandFraction,
    double TractionDemandFraction,
    DriverTireInteractionInput DriverInteractionInput);

public sealed record AxleTireDerivedState(
    double SupportFactor,
    double StabilityExposure,
    double SurfaceTemperatureC,
    double CarcassTemperatureC,
    double WearFraction,
    double ConditionLossFraction);

public sealed record TireTelemetrySnapshot(
    double FrontSurfaceTemperatureC,
    double RearSurfaceTemperatureC,
    double FrontWearFraction,
    double RearWearFraction);

public sealed record TireModelOutput(
    TireSetState UpdatedState,
    AxleTireDerivedState FrontAxle,
    AxleTireDerivedState RearAxle,
    double EntrySupportFactor,
    double ApexSupportFactor,
    double ExitSupportFactor,
    double StabilityExposureFactor,
    TireTelemetrySnapshot Telemetry);

