using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

internal static class DriverSimulationDeterministicWetModel
{
    private const double RatingMin = 1d;
    private const double RatingMax = 99d;

    public static WetWeatherBehaviorOutput Resolve(
        DriverDerivationInput input,
        DriverDerivedOutputs runtimeAdjustedOutputs,
        WetModelTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.WetModel;
        var weatherGripContext = BuildWeatherGripContext(input, tuning);
        if (weatherGripContext.WetApplicabilityFactor <= 0.0001d)
        {
            return new WetWeatherBehaviorOutput(
                weatherGripContext,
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

        var wetAdaptationQuality = ResolveWetAdaptationQuality(input, tuning);
        var adjustedDriverOutputs = BuildAdjustedOutputs(
            input,
            runtimeAdjustedOutputs,
            weatherGripContext,
            wetAdaptationQuality,
            tuning);
        var tireInterface = BuildTireInterface(input, weatherGripContext, wetAdaptationQuality, tuning);
        var mentalHooks = BuildMentalHooks(input, weatherGripContext, wetAdaptationQuality);
        var racecraftContext = BuildRacecraftContext(weatherGripContext);

        return new WetWeatherBehaviorOutput(
            weatherGripContext,
            adjustedDriverOutputs,
            tireInterface,
            mentalHooks,
            racecraftContext);
    }

    private static WeatherGripContext BuildWeatherGripContext(DriverDerivationInput input, WetModelTuning tuning)
    {
        var wetness = Clamp01(input.WeatherTrackState.SurfaceWetnessFraction);
        var standingWater = Clamp01(input.WeatherTrackState.StandingWaterFraction);
        var visibilityDeficit = Clamp01(1d - input.WeatherTrackState.VisibilityFraction);
        var speedSeverity = ResolveSpeedSeverity(input.MinisectorContext.SpeedClass, tuning);
        var stateFloor = input.WeatherTrackState.SurfaceStateClass switch
        {
            SurfaceStateClass.Damp => tuning.DampStateFloor,
            SurfaceStateClass.Wet => tuning.WetStateFloor,
            SurfaceStateClass.StandingWater => tuning.StandingWaterStateFloor,
            _ => 0d
        };

        var wetApplicability = Clamp01(Math.Max(
            stateFloor,
            (wetness * tuning.WetApplicabilityWetnessWeight) + (standingWater * tuning.WetApplicabilityStandingWaterWeight) + (visibilityDeficit * tuning.WetApplicabilityVisibilityWeight)));

        var entryGripLoss = Clamp01((wetApplicability * (tuning.GripLossEntryBase + (speedSeverity * tuning.GripLossEntrySpeedWeight))) + (standingWater * tuning.GripLossEntryStandingWaterWeight));
        var apexGripLoss = Clamp01((wetApplicability * (tuning.GripLossApexBase + (speedSeverity * tuning.GripLossApexSpeedWeight))) + (standingWater * tuning.GripLossApexStandingWaterWeight));
        var exitGripLoss = Clamp01((wetApplicability * (tuning.GripLossExitBase + ((1d - speedSeverity) * tuning.GripLossExitSpeedWeight))) + (standingWater * tuning.GripLossExitStandingWaterWeight));

        var entryStandingWater = Clamp01((standingWater * 0.85d) + (speedSeverity * wetApplicability * 0.16d));
        var apexStandingWater = Clamp01((standingWater * 0.70d) + (wetApplicability * 0.12d));
        var exitStandingWater = Clamp01((standingWater * 0.75d) + ((1d - speedSeverity) * wetApplicability * 0.14d));

        var surfaceTrustPenaltyFactor = Clamp(
            1d - (wetApplicability * 0.16d) - (standingWater * 0.08d) - (visibilityDeficit * 0.05d),
            0.68d,
            1.0d);
        var visibilityConstraintFactor = Clamp(1d - (visibilityDeficit * 0.24d), 0.76d, 1.0d);
        var gripVolatilityFactor = Clamp(1d + (wetApplicability * 0.16d) + (standingWater * 0.20d), 1.0d, 1.50d);
        var offLinePunishmentFactor = Clamp(1d + (wetApplicability * 0.12d) + (standingWater * 0.14d), 1.0d, 1.40d);
        var lineAdvantageFactor = Clamp(1d + (wetApplicability * 0.10d) + (standingWater * 0.08d), 1.0d, 1.32d);

        return new WeatherGripContext(
            WetApplicabilityFactor: wetApplicability,
            GripLossEntry: entryGripLoss,
            GripLossApex: apexGripLoss,
            GripLossExit: exitGripLoss,
            StandingWaterExposureEntry: entryStandingWater,
            StandingWaterExposureApex: apexStandingWater,
            StandingWaterExposureExit: exitStandingWater,
            VisibilityConstraintFactor: visibilityConstraintFactor,
            GripVolatilityFactor: gripVolatilityFactor,
            OffLinePunishmentFactor: offLinePunishmentFactor,
            LineAdvantageFactor: lineAdvantageFactor,
            SurfaceTrustPenaltyFactor: surfaceTrustPenaltyFactor);
    }

    private static WetAdjustedDriverOutputs BuildAdjustedOutputs(
        DriverDerivationInput input,
        DriverDerivedOutputs runtimeAdjustedOutputs,
        WeatherGripContext weatherGripContext,
        double wetAdaptationQuality,
        WetModelTuning tuning)
    {
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var visibilityPenalty = 1d - weatherGripContext.VisibilityConstraintFactor;
        var trustPenalty = 1d - weatherGripContext.SurfaceTrustPenaltyFactor;
        var adaptationProtection = Clamp(
            0.88d + (wetAdaptationQuality * 0.12d) + (composure * 0.04d) + (confidence * 0.02d) - (pressure * 0.04d),
            0.82d,
            1.04d);

        var entryExecution = ScaleWetExecution(
            runtimeAdjustedOutputs.PhaseExecution.EntryExecutionQuality,
            weatherGripContext.GripLossEntry,
            weatherGripContext.StandingWaterExposureEntry,
            visibilityPenalty,
            trustPenalty,
            adaptationProtection,
            tuning);
        var apexExecution = ScaleWetExecution(
            runtimeAdjustedOutputs.PhaseExecution.ApexExecutionQuality,
            weatherGripContext.GripLossApex,
            weatherGripContext.StandingWaterExposureApex,
            visibilityPenalty * 0.60d,
            trustPenalty,
            adaptationProtection,
            tuning);
        var exitExecution = ScaleWetExecution(
            runtimeAdjustedOutputs.PhaseExecution.ExitExecutionQuality,
            weatherGripContext.GripLossExit,
            weatherGripContext.StandingWaterExposureExit,
            visibilityPenalty * 0.55d,
            trustPenalty,
            adaptationProtection,
            tuning);
        var straightExecution = ScaleWetExecution(
            runtimeAdjustedOutputs.PhaseExecution.StraightExecutionQuality,
            weatherGripContext.WetApplicabilityFactor * 0.14d,
            weatherGripContext.VisibilityConstraintFactor < 0.98d ? visibilityPenalty * 0.55d : 0d,
            visibilityPenalty,
            trustPenalty * 0.55d,
            Clamp(adaptationProtection + (pressureTolerance * 0.03d), 0.84d, 1.06d),
            tuning);

        var entryMismatchPenalty = (weatherGripContext.GripLossEntry * 0.12d) + (trustPenalty * 0.10d);
        var apexMismatchPenalty = (weatherGripContext.GripLossApex * 0.10d) + (trustPenalty * 0.08d);
        var exitMismatchPenalty = (weatherGripContext.GripLossExit * 0.12d) + (trustPenalty * 0.10d);

        var entryTolerance = Clamp(runtimeAdjustedOutputs.BalanceInteraction.EntryBalanceMismatchTolerance - entryMismatchPenalty, 0.12d, 0.94d);
        var apexTolerance = Clamp(runtimeAdjustedOutputs.BalanceInteraction.ApexBalanceMismatchTolerance - apexMismatchPenalty, 0.12d, 0.94d);
        var exitTolerance = Clamp(runtimeAdjustedOutputs.BalanceInteraction.ExitBalanceMismatchTolerance - exitMismatchPenalty, 0.12d, 0.94d);

        var volatilitySpike = ((weatherGripContext.GripVolatilityFactor - 1d) * 0.65d) + (visibilityPenalty * 0.30d);
        var entryMistake = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.SmallMistakeTendencyEntry,
            volatilitySpike + weatherGripContext.GripLossEntry + (weatherGripContext.StandingWaterExposureEntry * 0.55d),
            tuning);
        var apexMistake = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.SmallMistakeTendencyApex,
            volatilitySpike + weatherGripContext.GripLossApex + (weatherGripContext.StandingWaterExposureApex * 0.45d),
            tuning);
        var exitMistake = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.SmallMistakeTendencyExit,
            volatilitySpike + weatherGripContext.GripLossExit + (weatherGripContext.StandingWaterExposureExit * 0.52d),
            tuning);
        var straightMistake = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.SmallMistakeTendencyStraight,
            (volatilitySpike * 0.70d) + (visibilityPenalty * 0.45d),
            tuning);

        var entryEscalation = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.LargeMistakeEscalationEntry,
            (volatilitySpike * 0.55d) + weatherGripContext.StandingWaterExposureEntry + (weatherGripContext.GripLossEntry * 0.30d),
            tuning);
        var apexEscalation = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.LargeMistakeEscalationApex,
            (volatilitySpike * 0.45d) + weatherGripContext.StandingWaterExposureApex + (weatherGripContext.GripLossApex * 0.28d),
            tuning);
        var exitEscalation = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.LargeMistakeEscalationExit,
            (volatilitySpike * 0.50d) + weatherGripContext.StandingWaterExposureExit + (weatherGripContext.GripLossExit * 0.32d),
            tuning);
        var straightEscalation = ScaleMistakeExposure(
            runtimeAdjustedOutputs.MistakeExposure.LargeMistakeEscalationStraight,
            (volatilitySpike * 0.40d) + (visibilityPenalty * 0.35d),
            tuning);

        var wetDemandBias = Clamp01(
            weatherGripContext.WetApplicabilityFactor +
            ((1d - wetAdaptationQuality) * 0.55d) +
            (trustPenalty * 0.40d));
        var adaptationQuality = Clamp(
            runtimeAdjustedOutputs.TireInteraction.ConditionAdaptationQuality *
            Clamp(0.92d + (wetAdaptationQuality * 0.14d) - (visibilityPenalty * 0.04d), 0.82d, 1.06d),
            0.16d,
            0.98d);

        var entrySlipDemand = Clamp(runtimeAdjustedOutputs.TireInteraction.EntrySlipDemand * (1d + (wetDemandBias * 0.10d)), 0.05d, 1.10d);
        var apexScrubDemand = Clamp(runtimeAdjustedOutputs.TireInteraction.ApexScrubDemand * (1d + (wetDemandBias * 0.08d)), 0.05d, 1.08d);
        var exitSlipDemand = Clamp(runtimeAdjustedOutputs.TireInteraction.ExitTractionSlipDemand * (1d + (wetDemandBias * 0.12d)), 0.05d, 1.12d);

        var racecraftVisibilityPenalty = visibilityPenalty * 16d;
        var racecraftTrustPenalty = trustPenalty * 10d;
        var wetBasePenalty = weatherGripContext.WetApplicabilityFactor * 9d;

        return new WetAdjustedDriverOutputs(
            new PhaseExecutionOutputs(entryExecution, apexExecution, exitExecution, straightExecution),
            new MistakeExposureOutputs(
                entryMistake,
                apexMistake,
                exitMistake,
                straightMistake,
                entryEscalation,
                apexEscalation,
                exitEscalation,
                straightEscalation),
            new TireInteractionOutputs(
                entrySlipDemand,
                apexScrubDemand,
                exitSlipDemand,
                adaptationQuality),
            new BalanceInteractionOutputs(entryTolerance, apexTolerance, exitTolerance),
            new RacecraftBaseOutputs(
                StartReactionQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.StartReactionQuality - wetBasePenalty - racecraftVisibilityPenalty),
                RestartReactionQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.RestartReactionQuality - wetBasePenalty - racecraftVisibilityPenalty),
                TrafficAdaptationQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.TrafficAdaptationQuality - (wetBasePenalty * 0.75d) - (racecraftVisibilityPenalty * 0.80d)),
                AttackDecisionQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.AttackDecisionQuality - wetBasePenalty - racecraftVisibilityPenalty - racecraftTrustPenalty),
                DefenseStabilityQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.DefenseStabilityQuality - (wetBasePenalty * 0.85d) - racecraftTrustPenalty),
                IssueManagementQuality: ClampRating(runtimeAdjustedOutputs.RacecraftBase.IssueManagementQuality - (wetBasePenalty * 0.55d) - (racecraftTrustPenalty * 0.60d))));
    }

    private static WetTireInterfaceOutputs BuildTireInterface(
        DriverDerivationInput input,
        WeatherGripContext weatherGripContext,
        double wetAdaptationQuality,
        WetModelTuning tuning)
    {
        var visibilityPenalty = 1d - weatherGripContext.VisibilityConstraintFactor;
        var entrySlip = Clamp(
            1d +
            (weatherGripContext.GripLossEntry * 0.18d) +
            (weatherGripContext.StandingWaterExposureEntry * 0.12d) +
            (visibilityPenalty * 0.04d) -
            (wetAdaptationQuality * 0.08d),
            0.88d,
            1.42d);
        var apexScrub = Clamp(
            1d +
            (weatherGripContext.GripLossApex * 0.12d) +
            (weatherGripContext.StandingWaterExposureApex * 0.10d) -
            (wetAdaptationQuality * 0.06d),
            0.90d,
            1.32d);
        var exitSlip = Clamp(
            1d +
            (weatherGripContext.GripLossExit * 0.18d) +
            (weatherGripContext.StandingWaterExposureExit * 0.10d) -
            (wetAdaptationQuality * 0.07d),
            0.88d,
            1.45d);
        var supportLoss = Clamp(
            1d -
            (weatherGripContext.WetApplicabilityFactor * 0.08d) -
            (input.WeatherTrackState.StandingWaterFraction * 0.08d) +
            (wetAdaptationQuality * 0.03d),
            0.78d,
            1.0d);

        return new WetTireInterfaceOutputs(
            EntrySlipModifier: entrySlip,
            ApexScrubModifier: apexScrub,
            ExitTractionSlipModifier: exitSlip,
            SupportLossFactor: supportLoss);
    }

    private static WetMentalHooks BuildMentalHooks(
        DriverDerivationInput input,
        WeatherGripContext weatherGripContext,
        double wetAdaptationQuality)
    {
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var visibilityPenalty = 1d - weatherGripContext.VisibilityConstraintFactor;
        var volatility = weatherGripContext.GripVolatilityFactor - 1d;

        return new WetMentalHooks(
            ConfidenceStrainSignal: Clamp01(
                (weatherGripContext.WetApplicabilityFactor * 0.45d) +
                (visibilityPenalty * 0.30d) +
                (volatility * 0.30d) -
                (confidence * 0.18d) -
                (wetAdaptationQuality * 0.12d)),
            PressureIncreaseSignal: Clamp01(
                (weatherGripContext.WetApplicabilityFactor * 0.28d) +
                (visibilityPenalty * 0.26d) +
                (pressure * 0.20d)),
            AdaptationReliefSignal: Clamp01(
                (wetAdaptationQuality * 0.40d) +
                (confidence * 0.14d) -
                (visibilityPenalty * 0.12d)),
            VisibilityStressSignal: Clamp01((visibilityPenalty * 0.70d) + (weatherGripContext.WetApplicabilityFactor * 0.10d)));
    }

    private static WetRacecraftContext BuildRacecraftContext(WeatherGripContext weatherGripContext)
    {
        var visibilityPenalty = 1d - weatherGripContext.VisibilityConstraintFactor;

        return new WetRacecraftContext(
            BrakingWindowCompressionFactor: Clamp(1d + (weatherGripContext.GripLossEntry * 0.25d) + (weatherGripContext.StandingWaterExposureEntry * 0.18d), 1d, 1.40d),
            LineDeviationPenaltyFactor: Clamp(weatherGripContext.OffLinePunishmentFactor, 1d, 1.40d),
            VisibilityCommitmentPenalty: Clamp(1d + (visibilityPenalty * 0.55d), 1d, 1.35d),
            OvertakeWindowCompressionFactor: Clamp(1d + (weatherGripContext.WetApplicabilityFactor * 0.24d) + (visibilityPenalty * 0.25d), 1d, 1.40d),
            RestartInstabilityFactor: Clamp(1d + (weatherGripContext.GripLossEntry * 0.20d) + (visibilityPenalty * 0.28d), 1d, 1.38d));
    }

    private static double ResolveWetAdaptationQuality(DriverDerivationInput input, WetModelTuning tuning)
    {
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var trackFamiliarity = NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity);
        var wetDiscomfort = Clamp01(input.ProfileTruth.Sensitivities.WetDiscomfortSensitivity);
        var tireConditionStrain = ResolveTireConditionStrain(input.TireSetState);

        return Clamp01(
            tuning.WetAdaptationBase +
            (adaptation * tuning.WetAdaptationAdaptationWeight) +
            (composure * tuning.WetAdaptationComposureWeight) +
            (confidence * tuning.WetAdaptationConfidenceWeight) +
            (pressureTolerance * tuning.WetAdaptationPressureToleranceWeight) +
            (trackFamiliarity * tuning.WetAdaptationTrackFamiliarityWeight) -
            (pressure * tuning.WetAdaptationPressureWeight) -
            (wetDiscomfort * tuning.WetAdaptationDiscomfortWeight) -
            (tireConditionStrain * tuning.WetAdaptationTireStrainWeight));
    }

    private static double ResolveTireConditionStrain(TireSetState tireSetState)
    {
        static double ResolveAxle(AxleTireState axle) =>
            Clamp01(
                (axle.WearFraction * 0.42d) +
                (axle.ConditionLossFraction * 0.28d) +
                (axle.GrainingFraction * 0.12d) +
                (axle.BlisteringFraction * 0.10d) +
                (axle.FlatspotFraction * 0.08d));

        return Clamp01((ResolveAxle(tireSetState.FrontAxle) * 0.5d) + (ResolveAxle(tireSetState.RearAxle) * 0.5d));
    }

    private static double ScaleWetExecution(
        double currentRating,
        double gripLoss,
        double standingWater,
        double visibilityPenalty,
        double trustPenalty,
        double adaptationProtection,
        WetModelTuning tuning)
    {
        var multiplier = Clamp(
            1d -
            (gripLoss * tuning.ExecutionGripLossWeight) -
            (standingWater * tuning.ExecutionStandingWaterWeight) -
            (visibilityPenalty * tuning.ExecutionVisibilityWeight) -
            (trustPenalty * tuning.ExecutionTrustWeight),
            tuning.ExecutionMin,
            1d);

        return ClampRating(currentRating * multiplier * adaptationProtection);
    }

    private static double ScaleMistakeExposure(double current, double additiveSeverity, WetModelTuning tuning) =>
        Clamp(current * (1d + (additiveSeverity * tuning.WetMistakeScaleWeight)) + (additiveSeverity * tuning.WetMistakeAdditiveWeight), 0.01d, 0.99d);

    private static double ResolveSpeedSeverity(MinisectorSpeedClass speedClass, WetModelTuning tuning) =>
        speedClass switch
        {
            MinisectorSpeedClass.Low => tuning.LowSpeedSeverity,
            MinisectorSpeedClass.Medium => tuning.MediumSpeedSeverity,
            _ => tuning.HighSpeedSeverity
        };

    private static double NormalizeRating(double value) =>
        Clamp01((Math.Clamp(value, RatingMin, RatingMax) - RatingMin) / (RatingMax - RatingMin));

    private static double ClampRating(double value) => Clamp(value, 20d, 99d);

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

    private static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
}
