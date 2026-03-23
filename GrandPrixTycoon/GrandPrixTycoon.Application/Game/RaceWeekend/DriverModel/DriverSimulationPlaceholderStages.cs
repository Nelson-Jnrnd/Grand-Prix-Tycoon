using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

// Placeholder stages keep the update order executable without encoding later balancing logic.
public sealed class PlaceholderSharedDriverDerivationStage : ISharedDriverDerivationStage
{
    public DriverDerivedOutputs Derive(DriverDerivationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var confidenceFactor = ScaleFactor(input.DynamicState.ConfidenceState.ConfidenceLevel, 0.97, 1.03);
        var trackFamiliarityFactor = ScaleFactor(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity, 0.97, 1.03);
        var teamFamiliarityFactor = ScaleFactor(input.FamiliarityState.TeamFamiliarityState.TeamFamiliarity, 0.98, 1.02);
        var pressureFactor = ScaleFactor(input.DynamicState.PressureState.PressureLoad, 1.02, 0.98);

        var phaseExecution = new PhaseExecutionOutputs(
            input.ProfileTruth.PaceProfile.EntryExecutionBaseline * confidenceFactor * trackFamiliarityFactor,
            input.ProfileTruth.PaceProfile.ApexExecutionBaseline * confidenceFactor * trackFamiliarityFactor,
            input.ProfileTruth.PaceProfile.ExitExecutionBaseline * confidenceFactor * teamFamiliarityFactor,
            input.ProfileTruth.PaceProfile.StraightExecutionBaseline * confidenceFactor * pressureFactor);

        var consistencyInverse = ScaleFactor(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline, 0.12, 0.03);
        var composureInverse = ScaleFactor(input.ProfileTruth.MentalDescriptors.ComposureBaseline, 0.08, 0.02);

        var mistakeExposure = new MistakeExposureOutputs(
            SmallMistakeTendencyEntry: consistencyInverse,
            SmallMistakeTendencyApex: consistencyInverse * 1.02,
            SmallMistakeTendencyExit: consistencyInverse * 0.98,
            SmallMistakeTendencyStraight: consistencyInverse * 0.95,
            LargeMistakeEscalationEntry: composureInverse,
            LargeMistakeEscalationApex: composureInverse * 1.03,
            LargeMistakeEscalationExit: composureInverse * 0.97,
            LargeMistakeEscalationStraight: composureInverse * 0.92);

        var tireInteraction = new TireInteractionOutputs(
            EntrySlipDemand: 0.45 + ((1d - input.ProfileTruth.Sensitivities.TirePreservationTendency) * 0.15),
            ApexScrubDemand: 0.45 + ((1d - input.ProfileTruth.Sensitivities.TirePreservationTendency) * 0.12),
            ExitTractionSlipDemand: 0.45 + ((1d - input.ProfileTruth.Sensitivities.TirePreservationTendency) * 0.18),
            ConditionAdaptationQuality: ScaleFactor(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline, 0.95, 1.05));

        var balanceInteraction = new BalanceInteractionOutputs(
            EntryBalanceMismatchTolerance: 1.0 - (input.ProfileTruth.Sensitivities.EntryBalanceSensitivity * 0.25),
            ApexBalanceMismatchTolerance: 1.0 - (input.ProfileTruth.Sensitivities.ApexBalanceSensitivity * 0.25),
            ExitBalanceMismatchTolerance: 1.0 - (input.ProfileTruth.Sensitivities.ExitBalanceSensitivity * 0.25));

        var racecraftBase = new RacecraftBaseOutputs(
            StartReactionQuality: Average(
                input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline,
                input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline),
            RestartReactionQuality: Average(
                input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline,
                input.ProfileTruth.MentalDescriptors.ComposureBaseline),
            TrafficAdaptationQuality: Average(
                input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline,
                input.ProfileTruth.MentalDescriptors.CooperationBaseline),
            AttackDecisionQuality: Average(
                input.ProfileTruth.PaceProfile.ExitExecutionBaseline,
                input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline),
            DefenseStabilityQuality: Average(
                input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline,
                input.ProfileTruth.MentalDescriptors.DisciplineBaseline),
            IssueManagementQuality: Average(
                input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline,
                input.ProfileTruth.MentalDescriptors.DisciplineBaseline));

        return new DriverDerivedOutputs(
            phaseExecution,
            mistakeExposure,
            tireInteraction,
            balanceInteraction,
            racecraftBase);
    }

    private static double Average(double left, double right) => (left + right) / 2d;

    private static double ScaleFactor(double value, double min, double max)
    {
        var normalized = Math.Clamp(value, 1d, 99d);
        return min + (((normalized - 1d) / 98d) * (max - min));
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
            CarMassKg: 800d,
            FuelMassKg: input.LapContext.FuelMassKg,
            FrontAxleLoadN: 4200d,
            RearAxleLoadN: 4600d,
            BrakeDemandFraction: ResolveBrakeDemand(input.MinisectorContext.Phase),
            LateralDemandFraction: ResolveLateralDemand(input.MinisectorContext.SpeedClass),
            TractionDemandFraction: ResolveTractionDemand(input.MinisectorContext.Phase),
            DriverInteractionInput: new DriverTireInteractionInput(
                finalDerivedOutputs.TireInteraction.EntrySlipDemand * wetWeatherBehaviorOutput.TireInterface.EntrySlipModifier,
                finalDerivedOutputs.TireInteraction.ApexScrubDemand * wetWeatherBehaviorOutput.TireInterface.ApexScrubModifier,
                finalDerivedOutputs.TireInteraction.ExitTractionSlipDemand * wetWeatherBehaviorOutput.TireInterface.ExitTractionSlipModifier,
                finalDerivedOutputs.TireInteraction.ConditionAdaptationQuality,
                input.DrivingIntentContext.PreservationIntent));
    }

    private static double ResolveBrakeDemand(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => 0.75,
            MinisectorPhase.Apex => 0.20,
            MinisectorPhase.Exit => 0.05,
            _ => 0.0
        };

    private static double ResolveLateralDemand(MinisectorSpeedClass speedClass) =>
        speedClass switch
        {
            MinisectorSpeedClass.Low => 0.55,
            MinisectorSpeedClass.Medium => 0.70,
            _ => 0.82
        };

    private static double ResolveTractionDemand(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Exit => 0.80,
            MinisectorPhase.Straight => 0.30,
            _ => 0.15
        };
}

public sealed class PlaceholderTireModelStage : ITireModelStage
{
    public TireModelOutput Update(TireModelInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var updatedState = input.CurrentState with
        {
            DistanceKmOnSet = input.CurrentState.DistanceKmOnSet + (input.MinisectorLengthMeters / 1000d),
            LapsOnSet = Math.Max(input.CurrentState.LapsOnSet, input.LapNumber),
            IsNewSet = false
        };

        var frontAxle = new AxleTireDerivedState(
            SupportFactor: 1.0,
            StabilityExposure: 1.0,
            SurfaceTemperatureC: updatedState.FrontAxle.SurfaceTemperatureC,
            CarcassTemperatureC: updatedState.FrontAxle.CarcassTemperatureC,
            WearFraction: updatedState.FrontAxle.WearFraction,
            ConditionLossFraction: updatedState.FrontAxle.ConditionLossFraction);

        var rearAxle = new AxleTireDerivedState(
            SupportFactor: 1.0,
            StabilityExposure: 1.0,
            SurfaceTemperatureC: updatedState.RearAxle.SurfaceTemperatureC,
            CarcassTemperatureC: updatedState.RearAxle.CarcassTemperatureC,
            WearFraction: updatedState.RearAxle.WearFraction,
            ConditionLossFraction: updatedState.RearAxle.ConditionLossFraction);

        return new TireModelOutput(
            UpdatedState: updatedState,
            FrontAxle: frontAxle,
            RearAxle: rearAxle,
            EntrySupportFactor: 1.0,
            ApexSupportFactor: 1.0,
            ExitSupportFactor: 1.0,
            StabilityExposureFactor: 1.0,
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
        var setupExtraction = Math.Clamp(input.SetupBalanceState.GlobalExtraction + setupOffset, 0.88, 1.12);
        var consistencyRetention = Math.Clamp(
            input.SetupBalanceState.Consistency *
            ScaleFactor(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline, 0.96, 1.04),
            0.92,
            1.08);

        var tireRetentionFactor = Math.Clamp(
            ResolveSupportFactor(request.Minisector.Phase, tireModelOutput) *
            wetWeatherBehaviorOutput.TireInterface.SupportLossFactor,
            0.90,
            1.10);

        var reliabilityBuffer = (
            input.VehiclePerformanceState.ReliabilityBuffer +
            input.VehiclePerformanceState.DeratingResistance +
            input.VehiclePerformanceState.FailureResistance) / 3d;

        var activeExecution = finalDerivedOutputs.ActivePhaseExecutionQuality(request.Minisector.Phase);
        var localPaceScore = activeExecution *
                             setupExtraction *
                             tireRetentionFactor *
                             mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                             mentalRuntimeInfluenceOutputs.PressureExecutionModifier;

        var mistakeExposureFactor = Math.Clamp(
            (finalDerivedOutputs.ActivePhaseSmallMistakeTendency(request.Minisector.Phase) *
             mentalRuntimeInfluenceOutputs.MistakeEscalationModifier) +
            finalDerivedOutputs.ActivePhaseLargeMistakeEscalation(request.Minisector.Phase),
            0d,
            1d);

        return new DriverBaselinePerformanceOutput(
            FinalDerivedOutputs: finalDerivedOutputs,
            ActivePhaseExecutionQuality: activeExecution,
            LocalPaceScore: localPaceScore,
            MistakeExposureFactor: mistakeExposureFactor,
            SetupExtraction: setupExtraction,
            ConsistencyRetention: consistencyRetention,
            TireRetentionFactor: tireRetentionFactor,
            ReliabilityBuffer: reliabilityBuffer);
    }

    private static double ScaleFactor(double value, double min, double max)
    {
        var normalized = Math.Clamp(value, 1d, 99d);
        return min + (((normalized - 1d) / 98d) * (max - min));
    }

    private static double ResolveSupportFactor(MinisectorPhase phase, TireModelOutput tireModelOutput) =>
        phase switch
        {
            MinisectorPhase.Entry => tireModelOutput.EntrySupportFactor,
            MinisectorPhase.Apex => tireModelOutput.ApexSupportFactor,
            MinisectorPhase.Exit => tireModelOutput.ExitSupportFactor,
            _ => (tireModelOutput.EntrySupportFactor + tireModelOutput.ApexSupportFactor + tireModelOutput.ExitSupportFactor) / 3d
        };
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
