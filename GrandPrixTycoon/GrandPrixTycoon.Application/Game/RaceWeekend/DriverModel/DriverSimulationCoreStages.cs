using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public sealed class DeterministicSharedDriverDerivationStage : ISharedDriverDerivationStage
{
    private readonly DryModelTuning _tuning;

    public DeterministicSharedDriverDerivationStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicSharedDriverDerivationStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.DryModel;
    }

    public DriverDerivedOutputs Derive(DriverDerivationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var balanceInteraction = DriverSimulationDeterministicDryModel.BuildBalanceInteractionOutputs(input);
        var tireInteraction = DriverSimulationDeterministicDryModel.BuildTireInteractionOutputs(input, balanceInteraction, _tuning);
        var phaseExecution = DriverSimulationDeterministicDryModel.BuildPhaseExecutionOutputs(
            input,
            balanceInteraction,
            tireInteraction,
            _tuning);
        var mistakeExposure = DriverSimulationDeterministicDryModel.BuildMistakeExposureOutputs(
            input,
            phaseExecution,
            balanceInteraction,
            tireInteraction,
            _tuning);
        var racecraftBase = DriverSimulationDeterministicDryModel.BuildRacecraftBaseOutputs(
            input,
            phaseExecution,
            balanceInteraction,
            tireInteraction,
            _tuning);

        return new DriverDerivedOutputs(
            phaseExecution,
            mistakeExposure,
            tireInteraction,
            balanceInteraction,
            racecraftBase);
    }
}

public sealed class DeterministicWetWeatherResolutionStage : IWetWeatherResolutionStage
{
    private readonly WetModelTuning _tuning;

    public DeterministicWetWeatherResolutionStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicWetWeatherResolutionStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.WetModel;
    }

    public WetWeatherBehaviorOutput Resolve(DriverDerivationInput input, DriverDerivedOutputs runtimeAdjustedOutputs)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(runtimeAdjustedOutputs);

        return DriverSimulationDeterministicWetModel.Resolve(input, runtimeAdjustedOutputs, _tuning);
    }
}

public sealed class DeterministicTireInputAssemblyStage : ITireInputAssemblyStage
{
    private readonly DryModelTuning _tuning;

    public DeterministicTireInputAssemblyStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicTireInputAssemblyStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.DryModel;
    }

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

        var effectiveMassKg = _tuning.TireAssemblyBaseMassKg;
        var (brakeDemand, lateralDemand, tractionDemand) = ResolveDemandChannels(
            input.MinisectorContext.Phase,
            input.MinisectorContext.SpeedClass);
        var activeSetupMismatch = DriverSimulationDeterministicDryModel.ResolveSetupMismatch(
            input.SetupBalanceState,
            input.MinisectorContext.Phase);
        var balanceTolerance = DriverSimulationDeterministicDryModel.ResolveBalanceTolerance(
            finalDerivedOutputs,
            input.MinisectorContext.Phase);
        var sessionSetupBurden = DriverSimulationDeterministicDryModel.ResolveSetupSessionBurden(
            input.SetupBalanceState,
            input.MinisectorContext.Phase);
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var setupStress = Math.Clamp(
            (activeSetupMismatch * (1d - balanceTolerance)) +
            (sessionSetupBurden * _tuning.SetupStressBurdenWeight) +
            ((1d - setupConfidence) * _tuning.SetupStressConfidenceWeight),
            0d,
            0.98d);
        var issuePressure = DriverSimulationDeterministicDryModel.ResolveVehicleIssuePressure(
            input.VehiclePerformanceState,
            request.Minisector.ReliabilityStress,
            DriverSimulationDeterministicDryModel.NormalizeDriverRating(finalDerivedOutputs.RacecraftBase.IssueManagementQuality));
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        issuePressure = Math.Clamp(issuePressure + (issueBurden * _tuning.IssuePressureBurdenWeight), 0d, 1d);
        var issueConservatism = Math.Clamp(input.DrivingIntentContext.IssueManagementConservatism, 0d, 1d);
        var wetAmplification = DriverSimulationDeterministicDryModel.ResolveWetPhaseAmplification(
            wetWeatherBehaviorOutput,
            input.MinisectorContext.Phase);

        brakeDemand = ApplyDemandAdjustment(
            brakeDemand,
            input.MinisectorContext.Phase == MinisectorPhase.Entry ? setupStress : setupStress * 0.45d,
            input.MinisectorContext.Phase == MinisectorPhase.Entry ? issuePressure : issuePressure * 0.55d,
            issueConservatism,
            _tuning.DemandExpansionWeightEntry,
            _tuning.DemandCompressionWeightEntry);
        lateralDemand = ApplyDemandAdjustment(
            lateralDemand,
            input.MinisectorContext.Phase == MinisectorPhase.Apex ? setupStress : setupStress * 0.55d,
            issuePressure * 0.45d,
            issueConservatism * 0.70d,
            _tuning.DemandExpansionWeightApex,
            _tuning.DemandCompressionWeightApex);
        tractionDemand = ApplyDemandAdjustment(
            tractionDemand,
            input.MinisectorContext.Phase == MinisectorPhase.Exit ? setupStress : setupStress * 0.40d,
            issuePressure,
            issueConservatism,
            _tuning.DemandExpansionWeightExit,
            _tuning.DemandCompressionWeightExit);

        var (frontAxleLoadN, rearAxleLoadN) = ResolveAxleLoads(
            effectiveMassKg + input.LapContext.FuelMassKg,
            brakeDemand,
            tractionDemand,
            input.MinisectorContext.Phase);

        var loadBias = input.MinisectorContext.Phase switch
        {
            MinisectorPhase.Entry => (setupStress * _tuning.EntryLoadBiasSetupWeight) + (issuePressure * _tuning.EntryLoadBiasIssueWeight),
            MinisectorPhase.Exit => -(setupStress * _tuning.ExitLoadBiasSetupWeight) - (issuePressure * _tuning.ExitLoadBiasIssueWeight),
            _ => 0d
        };
        var totalLoadN = frontAxleLoadN + rearAxleLoadN;
        frontAxleLoadN = Math.Clamp(frontAxleLoadN + (totalLoadN * loadBias), totalLoadN * 0.40d, totalLoadN * 0.60d);
        rearAxleLoadN = totalLoadN - frontAxleLoadN;

        var entrySlipDemand = Math.Clamp(
            finalDerivedOutputs.TireInteraction.EntrySlipDemand *
            wetWeatherBehaviorOutput.TireInterface.EntrySlipModifier *
            (1d + (setupStress * 0.20d) + (sessionSetupBurden * 0.08d) + (issuePressure * 0.12d) + (wetAmplification * 0.06d)),
            _tuning.DriverSlipMin,
            _tuning.DriverSlipMax);
        var apexScrubDemand = Math.Clamp(
            finalDerivedOutputs.TireInteraction.ApexScrubDemand *
            wetWeatherBehaviorOutput.TireInterface.ApexScrubModifier *
            (1d + (setupStress * 0.18d) + (sessionSetupBurden * 0.08d) + (issuePressure * 0.10d) + (wetAmplification * 0.05d)),
            _tuning.DriverSlipMin,
            1.18d);
        var exitTractionSlipDemand = Math.Clamp(
            finalDerivedOutputs.TireInteraction.ExitTractionSlipDemand *
            wetWeatherBehaviorOutput.TireInterface.ExitTractionSlipModifier *
            (1d + (setupStress * 0.22d) + (sessionSetupBurden * 0.10d) + (issuePressure * 0.14d) + (wetAmplification * 0.08d)),
            _tuning.DriverSlipMin,
            _tuning.DriverSlipMax);
        var conditionAdaptationQuality = Math.Clamp(
            finalDerivedOutputs.TireInteraction.ConditionAdaptationQuality -
            (setupStress * _tuning.ConditionAdaptationSetupPenaltyWeight) -
            (issuePressure * _tuning.ConditionAdaptationIssuePenaltyWeight) +
            (sessionSetupBurden * _tuning.ConditionAdaptationSetupReliefWeight),
            0.10d,
            0.98d);
        var preservationIntent = Math.Clamp(
            input.DrivingIntentContext.PreservationIntent +
            (issuePressure * issueConservatism * _tuning.PreservationIssueWeight) +
            (sessionSetupBurden * _tuning.PreservationSetupWeight),
            0d,
            1d);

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
                entrySlipDemand,
                apexScrubDemand,
                exitTractionSlipDemand,
                conditionAdaptationQuality,
                preservationIntent));
    }

    private double ApplyDemandAdjustment(
        double baseDemand,
        double setupStress,
        double issuePressure,
        double issueConservatism,
        double expansionWeight,
        double compressionWeight)
    {
        var expanded = baseDemand * (1d + (setupStress * expansionWeight) + (issuePressure * (expansionWeight * 0.75d)));
        var compressed = 1d - (issuePressure * (compressionWeight + (issueConservatism * compressionWeight)));
        return Math.Clamp(expanded * compressed, _tuning.DemandClampMin, _tuning.DemandClampMax);
    }

    private (double BrakeDemand, double LateralDemand, double TractionDemand) ResolveDemandChannels(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass)
    {
        var speedBias = speedClass switch
        {
            MinisectorSpeedClass.Low => _tuning.DemandSpeedBiasLow,
            MinisectorSpeedClass.Medium => _tuning.DemandSpeedBiasMedium,
            _ => _tuning.DemandSpeedBiasHigh
        };

        return phase switch
        {
            MinisectorPhase.Entry => (Math.Clamp(_tuning.EntryBrakeDemandBase * speedBias, 0d, 1d), Math.Clamp(_tuning.EntryLateralDemandBase * speedBias, 0d, 1d), _tuning.EntryTractionDemandBase),
            MinisectorPhase.Apex => (_tuning.ApexBrakeDemandBase, Math.Clamp(_tuning.ApexLateralDemandBase * speedBias, 0d, 1d), _tuning.ApexTractionDemandBase),
            MinisectorPhase.Exit => (_tuning.ExitBrakeDemandBase, Math.Clamp(_tuning.ExitLateralDemandBase * speedBias, 0d, 1d), speedClass switch
            {
                MinisectorSpeedClass.Low => _tuning.ExitTractionDemandLow,
                MinisectorSpeedClass.Medium => _tuning.ExitTractionDemandMedium,
                _ => _tuning.ExitTractionDemandHigh
            }),
            _ => (_tuning.StraightBrakeDemandBase, _tuning.StraightLateralDemandBase, speedClass switch
            {
                MinisectorSpeedClass.Low => _tuning.StraightTractionDemandLow,
                MinisectorSpeedClass.Medium => _tuning.StraightTractionDemandMedium,
                _ => _tuning.StraightTractionDemandHigh
            })
        };
    }

    private (double FrontAxleLoadN, double RearAxleLoadN) ResolveAxleLoads(
        double effectiveMassKg,
        double brakeDemand,
        double tractionDemand,
        MinisectorPhase phase)
    {
        var totalLoadN = effectiveMassKg * 9.81d;
        var frontShare = phase switch
        {
            MinisectorPhase.Entry => _tuning.FrontShareEntryBase + (brakeDemand * _tuning.FrontShareEntryBrakeWeight),
            MinisectorPhase.Apex => _tuning.FrontShareApex,
            MinisectorPhase.Exit => _tuning.FrontShareExitBase - (tractionDemand * _tuning.FrontShareExitTractionWeight),
            _ => _tuning.FrontShareStraightBase - (tractionDemand * _tuning.FrontShareStraightTractionWeight)
        };

        frontShare = Math.Clamp(frontShare, _tuning.FrontShareMin, _tuning.FrontShareMax);
        return (totalLoadN * frontShare, totalLoadN * (1d - frontShare));
    }
}

public sealed class DeterministicTireModelStage : ITireModelStage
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

        return new TireModelOutput(
            UpdatedState: updatedState,
            FrontAxle: frontAxle,
            RearAxle: rearAxle,
            EntrySupportFactor: DriverSimulationDeterministicDryModel.BuildEntrySupportFactor(frontAxle, rearAxle),
            ApexSupportFactor: DriverSimulationDeterministicDryModel.BuildApexSupportFactor(frontAxle, rearAxle),
            ExitSupportFactor: DriverSimulationDeterministicDryModel.BuildExitSupportFactor(frontAxle, rearAxle),
            StabilityExposureFactor: DriverSimulationDeterministicDryModel.BuildStabilityExposureFactor(frontAxle, rearAxle),
            Telemetry: new TireTelemetrySnapshot(
                FrontSurfaceTemperatureC: updatedState.FrontAxle.SurfaceTemperatureC,
                RearSurfaceTemperatureC: updatedState.RearAxle.SurfaceTemperatureC,
                FrontWearFraction: updatedState.FrontAxle.WearFraction,
                RearWearFraction: updatedState.RearAxle.WearFraction));
    }
}

public sealed class DeterministicBaselineDriverPerformanceStage : IBaselineDriverPerformanceStage
{
    private readonly DryModelTuning _tuning;

    public DeterministicBaselineDriverPerformanceStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicBaselineDriverPerformanceStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.DryModel;
    }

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
        var sessionSetupBurden = DriverSimulationDeterministicDryModel.ResolveSetupSessionBurden(
            input.SetupBalanceState,
            request.Minisector.Phase);
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var wetAmplification = DriverSimulationDeterministicDryModel.ResolveWetPhaseAmplification(
            wetWeatherBehaviorOutput,
            request.Minisector.Phase);
        var issueManagementQuality = DriverSimulationDeterministicDryModel.NormalizeDriverRating(
            finalDerivedOutputs.RacecraftBase.IssueManagementQuality);
        var issuePressure = DriverSimulationDeterministicDryModel.ResolveVehicleIssuePressure(
            input.VehiclePerformanceState,
            request.Minisector.ReliabilityStress,
            issueManagementQuality);
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        issuePressure = Math.Clamp(issuePressure + (issueBurden * _tuning.IssuePressureBurdenWeight), 0d, 1d);

        var setupExtraction = Math.Clamp(
            input.SetupBalanceState.GlobalExtraction +
            setupOffset +
            ((setupConfidence - 0.5d) * _tuning.SetupExtractionConfidenceWeight) -
            (sessionSetupBurden * _tuning.SetupExtractionBurdenWeight),
            _tuning.SetupExtractionMin,
            _tuning.SetupExtractionMax);
        var consistencyRetention = Math.Clamp(
            input.SetupBalanceState.Consistency *
            ScaleFactor(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline, _tuning.ConsistencyDriverMin, _tuning.ConsistencyDriverMax) *
            (1d - (sessionSetupBurden * _tuning.ConsistencySetupBurdenWeight)) *
            (1d - (issueBurden * _tuning.ConsistencyIssueBurdenWeight)),
            0.88d,
            1.08d);

        var tireRetentionFactor = Math.Clamp(
            DriverSimulationDeterministicDryModel.ResolveSupportFactor(request.Minisector.Phase, tireModelOutput) *
            wetWeatherBehaviorOutput.TireInterface.SupportLossFactor *
            (1d - (issuePressure * _tuning.TireRetentionIssueWeight)) *
            (1d - (sessionSetupBurden * _tuning.TireRetentionSetupWeight)),
            _tuning.TireRetentionMin,
            _tuning.TireRetentionMax);

        var baseReliabilityBuffer = (
            input.VehiclePerformanceState.ReliabilityBuffer +
            input.VehiclePerformanceState.DeratingResistance +
            input.VehiclePerformanceState.FailureResistance) / 3d;
        var reliabilityBuffer = Math.Clamp(
            baseReliabilityBuffer -
            (issuePressure * (_tuning.ReliabilityBaseIssueWeight + (request.Minisector.ReliabilityStress * _tuning.ReliabilityStressWeight))) -
            (issueBurden * _tuning.ReliabilityIssueBurdenWeight),
            _tuning.ReliabilityMin,
            _tuning.ReliabilityMax);

        var effectiveSetupFactor = Math.Clamp(
            setupExtraction -
            (setupMismatch * (1d - balanceTolerance) * (_tuning.EffectiveSetupMismatchBaseWeight + (wetAmplification * _tuning.EffectiveSetupMismatchWetWeight))) -
            (sessionSetupBurden * _tuning.EffectiveSetupBurdenWeight) +
            ((setupConfidence - 0.5d) * _tuning.EffectiveSetupConfidenceWeight) -
            (issuePressure * _tuning.EffectiveSetupIssueWeight),
            _tuning.EffectiveSetupMin,
            _tuning.EffectiveSetupMax);
        var issueExecutionPenalty = Math.Clamp(
            1d -
            (issuePressure * _tuning.IssueExecutionPressureWeight) -
            (issueBurden * _tuning.IssueExecutionBurdenWeight) -
            ((1d - issueManagementQuality) * issuePressure * _tuning.IssueExecutionManagementWeight),
            _tuning.IssueExecutionMin,
            _tuning.IssueExecutionMax);
        var wetTrustFactor = Math.Clamp(
            wetWeatherBehaviorOutput.WeatherGripContext.SurfaceTrustPenaltyFactor *
            wetWeatherBehaviorOutput.WeatherGripContext.VisibilityConstraintFactor,
            0.68d,
            1.0d);
        var activeExecution = Math.Clamp(
            finalDerivedOutputs.ActivePhaseExecutionQuality(request.Minisector.Phase) *
            effectiveSetupFactor *
            tireRetentionFactor *
            issueExecutionPenalty *
            wetTrustFactor *
            (0.92d + (balanceTolerance * 0.12d)),
            20d,
            99d);
        var localPaceScore = activeExecution *
            consistencyRetention *
            mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
            mentalRuntimeInfluenceOutputs.PressureExecutionModifier *
            issueExecutionPenalty *
            (1d - (sessionSetupBurden * 0.04d));

        var mistakeExposureFactor = Math.Clamp(
            (finalDerivedOutputs.ActivePhaseSmallMistakeTendency(request.Minisector.Phase) *
             mentalRuntimeInfluenceOutputs.MistakeEscalationModifier) +
            finalDerivedOutputs.ActivePhaseLargeMistakeEscalation(request.Minisector.Phase) +
            ((tireModelOutput.StabilityExposureFactor - 1d) * _tuning.MistakeExposureStabilityWeight) +
            (setupMismatch * (1d - balanceTolerance) * (_tuning.MistakeExposureSetupBaseWeight + (wetAmplification * _tuning.MistakeExposureSetupWetWeight))) +
            (sessionSetupBurden * _tuning.MistakeExposureSetupBurdenWeight) +
            (issuePressure * _tuning.MistakeExposureIssuePressureWeight) +
            (issueBurden * _tuning.MistakeExposureIssueBurdenWeight) +
            ((1d - wetTrustFactor) * _tuning.MistakeExposureWetTrustWeight),
            0d,
            _tuning.MistakeExposureMax);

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
