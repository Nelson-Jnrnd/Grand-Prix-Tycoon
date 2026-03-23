using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

// Placeholder stages keep the update order executable without encoding later balancing logic.
public sealed class PlaceholderSharedDriverDerivationStage : ISharedDriverDerivationStage
{
    public DriverDerivedOutputs Derive(DriverDerivationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var balanceInteraction = DriverSimulationDeterministicDryModel.BuildBalanceInteractionOutputs(input);
        var tireInteraction = DriverSimulationDeterministicDryModel.BuildTireInteractionOutputs(input, balanceInteraction);
        var phaseExecution = DriverSimulationDeterministicDryModel.BuildPhaseExecutionOutputs(
            input,
            balanceInteraction,
            tireInteraction);
        var mistakeExposure = DriverSimulationDeterministicDryModel.BuildMistakeExposureOutputs(
            input,
            phaseExecution,
            balanceInteraction,
            tireInteraction);
        var racecraftBase = DriverSimulationDeterministicDryModel.BuildRacecraftBaseOutputs(
            input,
            phaseExecution,
            balanceInteraction,
            tireInteraction);

        return new DriverDerivedOutputs(
            phaseExecution,
            mistakeExposure,
            tireInteraction,
            balanceInteraction,
            racecraftBase);
    }
}

public sealed class PlaceholderMentalRuntimeInfluenceStage : IMentalRuntimeInfluenceStage
{
    public MentalRuntimeInfluenceOutputs Resolve(DriverDerivationInput input, DriverDerivedOutputs sharedDerivedOutputs)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(sharedDerivedOutputs);

        return DriverSimulationPlaceholderDefaults.BuildNeutralMentalRuntimeInfluenceOutputs();
    }
}

public sealed class PlaceholderWetWeatherResolutionStage : IWetWeatherResolutionStage
{
    public WetWeatherBehaviorOutput Resolve(DriverDerivationInput input, DriverDerivedOutputs runtimeAdjustedOutputs)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(runtimeAdjustedOutputs);

        return new WetWeatherBehaviorOutput(
            new WeatherGripContext(
                WetApplicabilityFactor: 0d,
                GripLossEntry: 0d,
                GripLossApex: 0d,
                GripLossExit: 0d,
                StandingWaterExposureEntry: 0d,
                StandingWaterExposureApex: 0d,
                StandingWaterExposureExit: 0d,
                VisibilityConstraintFactor: 1.0,
                GripVolatilityFactor: 1.0,
                OffLinePunishmentFactor: 1.0,
                LineAdvantageFactor: 1.0,
                SurfaceTrustPenaltyFactor: 1.0),
            new WetAdjustedDriverOutputs(
                runtimeAdjustedOutputs.PhaseExecution,
                runtimeAdjustedOutputs.MistakeExposure,
                runtimeAdjustedOutputs.TireInteraction,
                runtimeAdjustedOutputs.BalanceInteraction,
                runtimeAdjustedOutputs.RacecraftBase),
            new WetTireInterfaceOutputs(1.0, 1.0, 1.0, 1.0),
            new WetMentalHooks(0d, 0d, 0d, 0d),
            new WetRacecraftContext(1.0, 1.0, 1.0, 1.0, 1.0));
    }
}

public sealed class PlaceholderTireInputAssemblyStage : ITireInputAssemblyStage
{
    public TireModelInput Assemble(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);

        var effectiveMassKg = 798d;
        var (brakeDemand, lateralDemand, tractionDemand) = ResolveDemandChannels(
            input.MinisectorContext.Phase,
            input.MinisectorContext.SpeedClass);
        var (frontAxleLoadN, rearAxleLoadN) = ResolveAxleLoads(
            effectiveMassKg + input.LapContext.FuelMassKg,
            brakeDemand,
            tractionDemand,
            input.MinisectorContext.Phase);

        return new TireModelInput(
            CurrentState: input.TireSetState,
            Compound: input.TireCompoundDefinition,
            Phase: input.MinisectorContext.Phase,
            SpeedClass: input.MinisectorContext.SpeedClass,
            MinisectorLengthMeters: request.MinisectorLengthMeters,
            DeltaTimeSeconds: request.NominalDeltaTimeSeconds,
            LapNumber: input.LapContext.LapNumber,
            AmbientTempC: input.WeatherTrackState.AmbientTempC,
            TrackTempC: input.WeatherTrackState.TrackTempC,
            TrackRubberFraction: input.WeatherTrackState.TrackRubberFraction,
            SurfaceWetnessFraction: input.WeatherTrackState.SurfaceWetnessFraction,
            StandingWaterFraction: input.WeatherTrackState.StandingWaterFraction,
            CarMassKg: effectiveMassKg,
            FuelMassKg: input.LapContext.FuelMassKg,
            FrontAxleLoadN: frontAxleLoadN,
            RearAxleLoadN: rearAxleLoadN,
            BrakeDemandFraction: brakeDemand,
            LateralDemandFraction: lateralDemand,
            TractionDemandFraction: tractionDemand,
            DriverInteractionInput: new DriverTireInteractionInput(
                finalDerivedOutputs.TireInteraction.EntrySlipDemand * wetWeatherBehaviorOutput.TireInterface.EntrySlipModifier,
                finalDerivedOutputs.TireInteraction.ApexScrubDemand * wetWeatherBehaviorOutput.TireInterface.ApexScrubModifier,
                finalDerivedOutputs.TireInteraction.ExitTractionSlipDemand * wetWeatherBehaviorOutput.TireInterface.ExitTractionSlipModifier,
                finalDerivedOutputs.TireInteraction.ConditionAdaptationQuality,
                input.DrivingIntentContext.PreservationIntent));
    }

    private static (double BrakeDemand, double LateralDemand, double TractionDemand) ResolveDemandChannels(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass)
    {
        var speedBias = speedClass switch
        {
            MinisectorSpeedClass.Low => 0.90d,
            MinisectorSpeedClass.Medium => 1.00d,
            _ => 1.08d
        };

        return phase switch
        {
            MinisectorPhase.Entry => (Math.Clamp(0.74d * speedBias, 0d, 1d), Math.Clamp(0.22d * speedBias, 0d, 1d), 0.08d),
            MinisectorPhase.Apex => (0.18d, Math.Clamp(0.58d * speedBias, 0d, 1d), 0.14d),
            MinisectorPhase.Exit => (0.06d, Math.Clamp(0.26d * speedBias, 0d, 1d), speedClass == MinisectorSpeedClass.Low ? 0.82d : speedClass == MinisectorSpeedClass.Medium ? 0.70d : 0.58d),
            _ => (0.02d, 0.10d, speedClass == MinisectorSpeedClass.Low ? 0.48d : speedClass == MinisectorSpeedClass.Medium ? 0.40d : 0.34d)
        };
    }

    private static (double FrontAxleLoadN, double RearAxleLoadN) ResolveAxleLoads(
        double effectiveMassKg,
        double brakeDemand,
        double tractionDemand,
        MinisectorPhase phase)
    {
        var totalLoadN = effectiveMassKg * 9.81d;
        var frontShare = phase switch
        {
            MinisectorPhase.Entry => 0.52d + (brakeDemand * 0.08d),
            MinisectorPhase.Apex => 0.50d,
            MinisectorPhase.Exit => 0.48d - (tractionDemand * 0.05d),
            _ => 0.49d - (tractionDemand * 0.03d)
        };

        frontShare = Math.Clamp(frontShare, 0.42d, 0.58d);
        return (totalLoadN * frontShare, totalLoadN * (1d - frontShare));
    }
}

public sealed class PlaceholderTireModelStage : ITireModelStage
{
    public TireModelOutput Update(TireModelInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var stress = DriverSimulationDeterministicDryModel.BuildAxleStressProfile(input);
        var updatedFront = DriverSimulationDeterministicDryModel.UpdateAxleState(
            input.CurrentState.FrontAxle,
            input.Compound,
            input,
            stress.Front,
            isFrontAxle: true);
        var updatedRear = DriverSimulationDeterministicDryModel.UpdateAxleState(
            input.CurrentState.RearAxle,
            input.Compound,
            input,
            stress.Rear,
            isFrontAxle: false);

        var updatedState = input.CurrentState with
        {
            DistanceKmOnSet = input.CurrentState.DistanceKmOnSet + (input.MinisectorLengthMeters / 1000d),
            LapsOnSet = Math.Max(input.CurrentState.LapsOnSet, input.LapNumber),
            IsNewSet = false,
            FrontAxle = updatedFront,
            RearAxle = updatedRear
        };

        var frontAxle = DriverSimulationDeterministicDryModel.BuildAxleDerivedState(
            updatedState.FrontAxle,
            input.Compound,
            stress.Front);
        var rearAxle = DriverSimulationDeterministicDryModel.BuildAxleDerivedState(
            updatedState.RearAxle,
            input.Compound,
            stress.Rear);

        var entrySupport = DriverSimulationDeterministicDryModel.BuildEntrySupportFactor(frontAxle, rearAxle);
        var apexSupport = DriverSimulationDeterministicDryModel.BuildApexSupportFactor(frontAxle, rearAxle);
        var exitSupport = DriverSimulationDeterministicDryModel.BuildExitSupportFactor(frontAxle, rearAxle);
        var stabilityExposure = DriverSimulationDeterministicDryModel.BuildStabilityExposureFactor(frontAxle, rearAxle);

        return new TireModelOutput(
            UpdatedState: updatedState,
            FrontAxle: frontAxle,
            RearAxle: rearAxle,
            EntrySupportFactor: entrySupport,
            ApexSupportFactor: apexSupport,
            ExitSupportFactor: exitSupport,
            StabilityExposureFactor: stabilityExposure,
            Telemetry: new TireTelemetrySnapshot(
                FrontSurfaceTemperatureC: updatedState.FrontAxle.SurfaceTemperatureC,
                RearSurfaceTemperatureC: updatedState.RearAxle.SurfaceTemperatureC,
                FrontWearFraction: updatedState.FrontAxle.WearFraction,
                RearWearFraction: updatedState.RearAxle.WearFraction));
    }
}

public sealed class PlaceholderBaselineDriverPerformanceStage : IBaselineDriverPerformanceStage
{
    public DriverBaselinePerformanceOutput Resolve(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(mentalRuntimeInfluenceOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(tireModelOutput);

        var key = new MinisectorKey(request.Minisector.Phase, request.Minisector.SpeedClass);
        var setupOffset = input.SetupBalanceState.MinisectorOffsets?.GetValueOrDefault(key) ?? 0d;
        var setupMismatch = DriverSimulationDeterministicDryModel.ResolveSetupMismatch(
            input.SetupBalanceState,
            request.Minisector.Phase);
        var balanceTolerance = DriverSimulationDeterministicDryModel.ResolveBalanceTolerance(
            finalDerivedOutputs,
            request.Minisector.Phase);
        var setupExtraction = Math.Clamp(input.SetupBalanceState.GlobalExtraction + setupOffset, 0.88, 1.12);
        var consistencyRetention = Math.Clamp(
            input.SetupBalanceState.Consistency *
            ScaleFactor(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline, 0.96, 1.04),
            0.92,
            1.08);

        var tireRetentionFactor = Math.Clamp(
            DriverSimulationDeterministicDryModel.ResolveSupportFactor(request.Minisector.Phase, tireModelOutput) *
            wetWeatherBehaviorOutput.TireInterface.SupportLossFactor,
            0.84,
            1.08);

        var reliabilityBuffer = (
            input.VehiclePerformanceState.ReliabilityBuffer +
            input.VehiclePerformanceState.DeratingResistance +
            input.VehiclePerformanceState.FailureResistance) / 3d;

        var effectiveSetupFactor = Math.Clamp(
            setupExtraction - (setupMismatch * (1d - balanceTolerance) * 0.10d),
            0.84d,
            1.08d);
        var activeExecution = Math.Clamp(
            finalDerivedOutputs.ActivePhaseExecutionQuality(request.Minisector.Phase) *
            effectiveSetupFactor *
            tireRetentionFactor *
            (0.92d + (balanceTolerance * 0.12d)),
            20d,
            99d);
        var localPaceScore = activeExecution *
                             consistencyRetention *
                             mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                             mentalRuntimeInfluenceOutputs.PressureExecutionModifier;

        var mistakeExposureFactor = Math.Clamp(
            (finalDerivedOutputs.ActivePhaseSmallMistakeTendency(request.Minisector.Phase) *
             mentalRuntimeInfluenceOutputs.MistakeEscalationModifier) +
            finalDerivedOutputs.ActivePhaseLargeMistakeEscalation(request.Minisector.Phase) +
            ((tireModelOutput.StabilityExposureFactor - 1d) * 0.45d) +
            (setupMismatch * (1d - balanceTolerance) * 0.35d),
            0d,
            1d);

        return new DriverBaselinePerformanceOutput(
            FinalDerivedOutputs: finalDerivedOutputs,
            ActivePhaseExecutionQuality: activeExecution,
            LocalPaceScore: localPaceScore,
            MistakeExposureFactor: mistakeExposureFactor,
            SetupExtraction: effectiveSetupFactor,
            ConsistencyRetention: consistencyRetention,
            TireRetentionFactor: tireRetentionFactor,
            ReliabilityBuffer: reliabilityBuffer);
    }

    private static double ScaleFactor(double value, double min, double max)
    {
        var normalized = Math.Clamp(value, 1d, 99d);
        return min + (((normalized - 1d) / 98d) * (max - min));
    }
}

public sealed class PlaceholderRacecraftTriggerStage : IRacecraftTriggerStage
{
    public DriverRacecraftEvaluation Evaluate(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);

        return new DriverRacecraftEvaluation(DriverEventTriggerType.None, null);
    }
}

public sealed class PlaceholderRacecraftResolutionStage : IRacecraftResolutionStage
{
    public RacecraftEventResolutionOutput Resolve(
        DriverMinisectorExecutionRequest request,
        DriverRacecraftEvaluation racecraftEvaluation)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(racecraftEvaluation);

        return DriverSimulationPlaceholderDefaults.BuildNoRacecraftResolution();
    }
}

public sealed class PlaceholderImmediateDriverConsequenceStage : IImmediateDriverConsequenceStage
{
    public DriverImmediateConsequenceOutput Apply(
        DriverMinisectorExecutionRequest request,
        DriverDerivedOutputs finalDerivedOutputs,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(racecraftResolutionOutput);

        return new DriverImmediateConsequenceOutput(request.Entrant.DriverFoundation.PlayerBeliefState);
    }
}

public sealed class PlaceholderMentalTransitionStage : IMentalTransitionStage
{
    public MentalStateTransitionOutput Process(
        DriverMinisectorExecutionRequest request,
        DriverImmediateConsequenceOutput immediateConsequenceOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(immediateConsequenceOutput);
        ArgumentNullException.ThrowIfNull(racecraftResolutionOutput);

        return DriverSimulationPlaceholderDefaults.BuildNeutralMentalTransitionOutput(
            request.Entrant.DriverFoundation.Driver.DynamicState,
            request.Entrant.DriverFoundation.Driver.RelationshipState);
    }
}
