namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record WeatherGripContext(
    double WetApplicabilityFactor,
    double GripLossEntry,
    double GripLossApex,
    double GripLossExit,
    double StandingWaterExposureEntry,
    double StandingWaterExposureApex,
    double StandingWaterExposureExit,
    double VisibilityConstraintFactor,
    double GripVolatilityFactor,
    double OffLinePunishmentFactor,
    double LineAdvantageFactor,
    double SurfaceTrustPenaltyFactor);

public sealed record WetAdjustedDriverOutputs(
    PhaseExecutionOutputs PhaseExecution,
    MistakeExposureOutputs MistakeExposure,
    TireInteractionOutputs TireInteraction,
    BalanceInteractionOutputs BalanceInteraction,
    RacecraftBaseOutputs RacecraftBase)
{
    public DriverDerivedOutputs ToDriverDerivedOutputs() =>
        new(
            PhaseExecution,
            MistakeExposure,
            TireInteraction,
            BalanceInteraction,
            RacecraftBase);
}

public sealed record WetTireInterfaceOutputs(
    double EntrySlipModifier,
    double ApexScrubModifier,
    double ExitTractionSlipModifier,
    double SupportLossFactor);

public sealed record WetMentalHooks(
    double ConfidenceStrainSignal,
    double PressureIncreaseSignal,
    double AdaptationReliefSignal,
    double VisibilityStressSignal);

public sealed record WetRacecraftContext(
    double BrakingWindowCompressionFactor,
    double LineDeviationPenaltyFactor,
    double VisibilityCommitmentPenalty,
    double OvertakeWindowCompressionFactor,
    double RestartInstabilityFactor);

public sealed record WetWeatherBehaviorOutput(
    WeatherGripContext WeatherGripContext,
    WetAdjustedDriverOutputs AdjustedDriverOutputs,
    WetTireInterfaceOutputs TireInterface,
    WetMentalHooks MentalHooks,
    WetRacecraftContext RacecraftContext);

