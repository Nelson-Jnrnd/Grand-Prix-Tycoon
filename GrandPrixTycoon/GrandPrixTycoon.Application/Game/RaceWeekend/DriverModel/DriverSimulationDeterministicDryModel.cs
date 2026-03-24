using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

internal static class DriverSimulationDeterministicDryModel
{
    internal sealed record AxleStressProfile(double Front, double Rear);

    private const double RatingMin = 1d;
    private const double RatingMax = 99d;

    public static PhaseExecutionOutputs BuildPhaseExecutionOutputs(
        DriverDerivationInput input,
        BalanceInteractionOutputs balanceInteraction,
        TireInteractionOutputs tireInteraction,
        DryModelTuning? tuning = null)
    {
        _ = tuning;
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var form = NormalizeRating(input.DynamicState.FormState.FormLevel);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var trackFamiliarity = NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity);
        var carFamiliarity = NormalizeRating(input.FamiliarityState.CarFamiliarityState.CarFamiliarity);
        var teamFamiliarity = NormalizeRating(input.FamiliarityState.TeamFamiliarityState.TeamFamiliarity);
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var tireConditionStrain = ResolveOverallTireConditionStrain(input.TireSetState, input.TireCompoundDefinition);

        return new PhaseExecutionOutputs(
            EntryExecutionQuality: ResolveExecutionQuality(
                input.ProfileTruth.PaceProfile.EntryExecutionBaseline,
                MinisectorPhase.Entry,
                input,
                balanceInteraction.EntryBalanceMismatchTolerance,
                tireInteraction.ConditionAdaptationQuality,
                tireConditionStrain,
                confidence,
                form,
                pressure,
                pressureTolerance,
                trackFamiliarity,
                carFamiliarity,
                teamFamiliarity,
                adaptation),
            ApexExecutionQuality: ResolveExecutionQuality(
                input.ProfileTruth.PaceProfile.ApexExecutionBaseline,
                MinisectorPhase.Apex,
                input,
                balanceInteraction.ApexBalanceMismatchTolerance,
                tireInteraction.ConditionAdaptationQuality,
                tireConditionStrain,
                confidence,
                form,
                pressure,
                pressureTolerance,
                trackFamiliarity,
                carFamiliarity,
                teamFamiliarity,
                adaptation),
            ExitExecutionQuality: ResolveExecutionQuality(
                input.ProfileTruth.PaceProfile.ExitExecutionBaseline,
                MinisectorPhase.Exit,
                input,
                balanceInteraction.ExitBalanceMismatchTolerance,
                tireInteraction.ConditionAdaptationQuality,
                tireConditionStrain,
                confidence,
                form,
                pressure,
                pressureTolerance,
                trackFamiliarity,
                carFamiliarity,
                teamFamiliarity,
                adaptation),
            StraightExecutionQuality: ResolveExecutionQuality(
                input.ProfileTruth.PaceProfile.StraightExecutionBaseline,
                MinisectorPhase.Straight,
                input,
                Average(
                    balanceInteraction.EntryBalanceMismatchTolerance,
                    balanceInteraction.ApexBalanceMismatchTolerance,
                    balanceInteraction.ExitBalanceMismatchTolerance),
                tireInteraction.ConditionAdaptationQuality,
                tireConditionStrain,
                confidence,
                form,
                pressure,
                pressureTolerance,
                trackFamiliarity,
                carFamiliarity,
                teamFamiliarity,
                adaptation));
    }

    public static BalanceInteractionOutputs BuildBalanceInteractionOutputs(DriverDerivationInput input)
    {
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var trackFamiliarity = NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity);
        var setupConfidence = ResolveSetupConfidence(input.SetupBalanceState);

        return new BalanceInteractionOutputs(
            EntryBalanceMismatchTolerance: ResolveBalanceTolerance(
                input.ProfileTruth.Sensitivities.EntryBalanceSensitivity,
                input.SetupBalanceState.EntryBalanceMismatch,
                ResolveSpeedSeverity(input.MinisectorContext.SpeedClass),
                adaptation,
                composure,
                confidence,
                trackFamiliarity,
                setupConfidence,
                ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry)),
            ApexBalanceMismatchTolerance: ResolveBalanceTolerance(
                input.ProfileTruth.Sensitivities.ApexBalanceSensitivity,
                input.SetupBalanceState.ApexBalanceMismatch,
                ResolveSpeedSeverity(input.MinisectorContext.SpeedClass),
                adaptation,
                composure,
                confidence,
                trackFamiliarity,
                setupConfidence,
                ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex)),
            ExitBalanceMismatchTolerance: ResolveBalanceTolerance(
                input.ProfileTruth.Sensitivities.ExitBalanceSensitivity,
                input.SetupBalanceState.ExitBalanceMismatch,
                ResolveSpeedSeverity(input.MinisectorContext.SpeedClass),
                adaptation,
                composure,
                confidence,
                trackFamiliarity,
                setupConfidence,
                ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit)));
    }

    public static TireInteractionOutputs BuildTireInteractionOutputs(
        DriverDerivationInput input,
        BalanceInteractionOutputs balanceInteraction,
        DryModelTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.DryModel;
        var preservationTendency = Clamp01(input.ProfileTruth.Sensitivities.TirePreservationTendency);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var trackFamiliarity = NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity);
        var carFamiliarity = NormalizeRating(input.FamiliarityState.CarFamiliarityState.CarFamiliarity);
        var tireConditionStrain = ResolveOverallTireConditionStrain(input.TireSetState, input.TireCompoundDefinition);
        var activeAbility = ResolveActiveAbility(input);
        var riskBias = Clamp01(0.5d + ((input.DrivingIntentContext.RiskLevel - 0.5d) * 0.7d));
        var attackBias = Clamp01(0.5d + ((input.DrivingIntentContext.AttackIntent - 0.5d) * 0.7d));
        var preservationIntentBias = Clamp01(0.5d + ((input.DrivingIntentContext.PreservationIntent - 0.5d) * 0.7d));
        var speedSeverity = ResolveSpeedSeverity(input.MinisectorContext.SpeedClass);
        var phaseSetupBurden = ResolveSetupSessionBurden(input.SetupBalanceState, input.MinisectorContext.Phase);
        var setupConfidence = ResolveSetupConfidence(input.SetupBalanceState);

        var adaptationQuality = Math.Clamp(
            0.34d +
            (adaptation * 0.32d) +
            (confidence * 0.12d) +
            (trackFamiliarity * 0.10d) +
            (carFamiliarity * 0.08d) +
            (activeAbility * 0.08d) -
            (phaseSetupBurden * tuning.ConditionAdaptationIssuePenaltyWeight) +
            (setupConfidence * tuning.ConditionAdaptationSetupReliefWeight) -
            (tireConditionStrain * 0.18d),
            0.18d,
            0.96d);

        var sharedDemandBias =
            0.27d +
            ((1d - preservationTendency) * 0.18d) +
           ((riskBias - 0.5d) * 0.18d) +
           ((attackBias - 0.5d) * 0.12d) -
           ((preservationIntentBias - 0.5d) * 0.16d) +
           ((1d - activeAbility) * 0.08d) +
           (phaseSetupBurden * tuning.ConditionAdaptationIssuePenaltyWeight) -
           (setupConfidence * 0.04d) +
           ((1d - adaptationQuality) * 0.08d) +
           (speedSeverity * 0.06d);

        var entryDemand = Math.Clamp(
            sharedDemandBias +
            (ResolveMismatchSeverity(input.SetupBalanceState.EntryBalanceMismatch) * (1d - balanceInteraction.EntryBalanceMismatchTolerance) * 0.35d) +
            (ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Entry) * 0.10d),
            0.08d,
            0.98d);

        var apexDemand = Math.Clamp(
            sharedDemandBias +
            0.03d +
            (ResolveMismatchSeverity(input.SetupBalanceState.ApexBalanceMismatch) * (1d - balanceInteraction.ApexBalanceMismatchTolerance) * 0.32d) +
            (ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Apex) * 0.10d),
            0.08d,
            0.98d);

        var exitDemand = Math.Clamp(
            sharedDemandBias +
            0.05d +
            (ResolveMismatchSeverity(input.SetupBalanceState.ExitBalanceMismatch) * (1d - balanceInteraction.ExitBalanceMismatchTolerance) * 0.38d) +
            (ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Exit) * 0.10d),
            0.08d,
            0.98d);

        return new TireInteractionOutputs(
            EntrySlipDemand: entryDemand,
            ApexScrubDemand: apexDemand,
            ExitTractionSlipDemand: exitDemand,
            ConditionAdaptationQuality: adaptationQuality);
    }

    public static MistakeExposureOutputs BuildMistakeExposureOutputs(
        DriverDerivationInput input,
        PhaseExecutionOutputs phaseExecution,
        BalanceInteractionOutputs balanceInteraction,
        TireInteractionOutputs tireInteraction,
        DryModelTuning? tuning = null)
    {
        _ = tuning;
        var consistency = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline);
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var discipline = NormalizeRating(input.ProfileTruth.MentalDescriptors.DisciplineBaseline);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var speedSeverity = ResolveSpeedSeverity(input.MinisectorContext.SpeedClass);
        var tireConditionStrain = ResolveOverallTireConditionStrain(input.TireSetState, input.TireCompoundDefinition);

        return new MistakeExposureOutputs(
            SmallMistakeTendencyEntry: ResolveSmallMistakeTendency(
                phaseExecution.EntryExecutionQuality,
                Clamp01(ResolveMismatchSeverity(input.SetupBalanceState.EntryBalanceMismatch) + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry) * 0.24d)),
                Math.Clamp(balanceInteraction.EntryBalanceMismatchTolerance - (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry) * 0.08d), 0.05d, 0.95d),
                tireInteraction.EntrySlipDemand + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.06d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry) * 0.08d),
                Math.Clamp(pressure + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.08d), 0d, 1d),
                confidence,
                consistency,
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Entry)),
            SmallMistakeTendencyApex: ResolveSmallMistakeTendency(
                phaseExecution.ApexExecutionQuality,
                Clamp01(ResolveMismatchSeverity(input.SetupBalanceState.ApexBalanceMismatch) + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex) * 0.24d)),
                Math.Clamp(balanceInteraction.ApexBalanceMismatchTolerance - (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex) * 0.08d), 0.05d, 0.95d),
                tireInteraction.ApexScrubDemand + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.05d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex) * 0.08d),
                Math.Clamp(pressure + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.08d), 0d, 1d),
                confidence,
                consistency,
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Apex)),
            SmallMistakeTendencyExit: ResolveSmallMistakeTendency(
                phaseExecution.ExitExecutionQuality,
                Clamp01(ResolveMismatchSeverity(input.SetupBalanceState.ExitBalanceMismatch) + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 0.24d)),
                Math.Clamp(balanceInteraction.ExitBalanceMismatchTolerance - (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 0.08d), 0.05d, 0.95d),
                tireInteraction.ExitTractionSlipDemand + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.08d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 0.08d),
                Math.Clamp(pressure + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.08d), 0d, 1d),
                confidence,
                consistency,
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Exit)),
            SmallMistakeTendencyStraight: ResolveSmallMistakeTendency(
                phaseExecution.StraightExecutionQuality,
                Clamp01(ResolveMismatchSeverity(Average(
                    input.SetupBalanceState.EntryBalanceMismatch,
                    input.SetupBalanceState.ApexBalanceMismatch,
                    input.SetupBalanceState.ExitBalanceMismatch) * 0.35d) +
                    (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Straight) * 0.18d)),
                Math.Clamp(Average(
                    balanceInteraction.EntryBalanceMismatchTolerance,
                    balanceInteraction.ApexBalanceMismatchTolerance,
                    balanceInteraction.ExitBalanceMismatchTolerance) - (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Straight) * 0.06d), 0.05d, 0.95d),
                Average(
                    tireInteraction.EntrySlipDemand,
                    tireInteraction.ApexScrubDemand,
                    tireInteraction.ExitTractionSlipDemand) * 0.45d + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.05d),
                (tireConditionStrain * 0.75d) + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Straight) * 0.05d),
                Math.Clamp(pressure + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.06d), 0d, 1d),
                confidence,
                consistency,
                speedSeverity * 0.85d,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Straight)),
            LargeMistakeEscalationEntry: ResolveLargeMistakeEscalation(
                phaseExecution.EntryExecutionQuality,
                composure,
                discipline,
                Math.Clamp(pressure + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry) * 0.08d) + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.10d), 0d, 1d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry) * 0.06d),
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Entry)),
            LargeMistakeEscalationApex: ResolveLargeMistakeEscalation(
                phaseExecution.ApexExecutionQuality,
                composure,
                discipline,
                Math.Clamp(pressure + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex) * 0.08d) + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.10d), 0d, 1d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex) * 0.06d),
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Apex)),
            LargeMistakeEscalationExit: ResolveLargeMistakeEscalation(
                phaseExecution.ExitExecutionQuality,
                composure,
                discipline,
                Math.Clamp(pressure + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 0.08d) + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.10d), 0d, 1d),
                tireConditionStrain + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 0.06d),
                speedSeverity,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Exit)),
            LargeMistakeEscalationStraight: ResolveLargeMistakeEscalation(
                phaseExecution.StraightExecutionQuality,
                composure,
                discipline,
                Math.Clamp(pressure + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Straight) * 0.06d) + (ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext) * 0.08d), 0d, 1d),
                (tireConditionStrain * 0.7d) + (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Straight) * 0.05d),
                speedSeverity * 0.85d,
                ResolvePhaseFocus(input.MinisectorContext.Phase, MinisectorPhase.Straight)));
    }

    public static RacecraftBaseOutputs BuildRacecraftBaseOutputs(
        DriverDerivationInput input,
        PhaseExecutionOutputs phaseExecution,
        BalanceInteractionOutputs balanceInteraction,
        TireInteractionOutputs tireInteraction,
        DryModelTuning? tuning = null)
    {
        _ = tuning;
        var recovery = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var consistency = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline);
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var discipline = NormalizeRating(input.ProfileTruth.MentalDescriptors.DisciplineBaseline);
        var cooperation = NormalizeRating(input.ProfileTruth.MentalDescriptors.CooperationBaseline);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var trackFamiliarity = NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity);
        var communicationRhythm = NormalizeRating(input.FamiliarityState.TeamFamiliarityState.EngineerCommunicationRhythm);
        var supportFeeling = ResolveSupportFeeling(input.RelationshipState);
        var speedSeverity = ResolveSpeedSeverity(input.MinisectorContext.SpeedClass);
        var setupConfidence = ResolveSetupConfidence(input.SetupBalanceState);
        var setupBurden = Average(
            ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Entry),
            ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Apex),
            ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit));
        var issueBurden = ResolveIssueContextBurden(input.VehiclePerformanceState, input.DrivingIntentContext);

        return new RacecraftBaseOutputs(
            StartReactionQuality: ClampRating(
                44d +
                (recovery * 16d) +
                (confidence * 8d) +
                (pressureTolerance * 10d) -
                (pressure * 7d)),
            RestartReactionQuality: ClampRating(
                43d +
                (recovery * 14d) +
                (composure * 10d) +
                (pressureTolerance * 10d) -
                (pressure * 6d)),
            TrafficAdaptationQuality: ClampRating(
                42d +
                (adaptation * 15d) +
                (cooperation * 10d) +
                (trackFamiliarity * 8d) +
                (tireInteraction.ConditionAdaptationQuality * 10d) +
                (setupConfidence * 4d) -
                (setupBurden * 6d) -
                (issueBurden * 4d)),
            AttackDecisionQuality: ClampRating(
                41d +
                (NormalizeRating(phaseExecution.ExitExecutionQuality) * 14d) +
                (discipline * 8d) +
                (pressureTolerance * 8d) +
                ((1d - pressure) * 4d) +
                ((input.DrivingIntentContext.AttackIntent - 0.5d) * 8d) -
                (speedSeverity * 3d) +
                (setupConfidence * 5d) -
                (ResolveSetupSessionBurden(input.SetupBalanceState, MinisectorPhase.Exit) * 8d) -
                (issueBurden * 8d)),
            DefenseStabilityQuality: ClampRating(
                43d +
                (consistency * 10d) +
                (composure * 11d) +
                (NormalizeRating(phaseExecution.EntryExecutionQuality) * 8d) +
                (Average(
                    balanceInteraction.EntryBalanceMismatchTolerance,
                    balanceInteraction.ApexBalanceMismatchTolerance,
                    balanceInteraction.ExitBalanceMismatchTolerance) * 8d) +
                (setupConfidence * 3d) -
                (setupBurden * 6d) -
                (issueBurden * 5d)),
            IssueManagementQuality: ClampRating(
                42d +
                (adaptation * 12d) +
                (discipline * 8d) +
                (communicationRhythm * 6d) +
                (supportFeeling * 6d) +
                ((1d - pressure) * 4d) +
                (setupConfidence * 3d) -
                (setupBurden * 3d) -
                (issueBurden * 4d) +
                (input.DrivingIntentContext.IssueManagementConservatism * 4d)));
    }

    public static double ResolveSupportFactor(MinisectorPhase phase, TireModelOutput tireModelOutput) =>
        phase switch
        {
            MinisectorPhase.Entry => tireModelOutput.EntrySupportFactor,
            MinisectorPhase.Apex => tireModelOutput.ApexSupportFactor,
            MinisectorPhase.Exit => tireModelOutput.ExitSupportFactor,
            _ => Average(
                tireModelOutput.EntrySupportFactor,
                tireModelOutput.ApexSupportFactor,
                tireModelOutput.ExitSupportFactor)
        };

    public static double ResolveBalanceTolerance(DriverDerivedOutputs outputs, MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => outputs.BalanceInteraction.EntryBalanceMismatchTolerance,
            MinisectorPhase.Apex => outputs.BalanceInteraction.ApexBalanceMismatchTolerance,
            MinisectorPhase.Exit => outputs.BalanceInteraction.ExitBalanceMismatchTolerance,
            _ => Average(
                outputs.BalanceInteraction.EntryBalanceMismatchTolerance,
                outputs.BalanceInteraction.ApexBalanceMismatchTolerance,
                outputs.BalanceInteraction.ExitBalanceMismatchTolerance)
        };

    public static double NormalizeDriverRating(double value) => NormalizeRating(value);

    public static double ResolveSetupMismatch(SetupBalanceState setupBalanceState, MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => ResolveMismatchSeverity(setupBalanceState.EntryBalanceMismatch),
            MinisectorPhase.Apex => ResolveMismatchSeverity(setupBalanceState.ApexBalanceMismatch),
            MinisectorPhase.Exit => ResolveMismatchSeverity(setupBalanceState.ExitBalanceMismatch),
            _ => ResolveMismatchSeverity(Average(
                setupBalanceState.EntryBalanceMismatch,
                setupBalanceState.ApexBalanceMismatch,
                setupBalanceState.ExitBalanceMismatch) * 0.35d)
        };

    public static double ResolveWetPhaseAmplification(
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => wetWeatherBehaviorOutput.WeatherGripContext.GripLossEntry +
                                     (wetWeatherBehaviorOutput.WeatherGripContext.StandingWaterExposureEntry * 0.60d),
            MinisectorPhase.Apex => wetWeatherBehaviorOutput.WeatherGripContext.GripLossApex +
                                    (wetWeatherBehaviorOutput.WeatherGripContext.StandingWaterExposureApex * 0.45d),
            MinisectorPhase.Exit => wetWeatherBehaviorOutput.WeatherGripContext.GripLossExit +
                                    (wetWeatherBehaviorOutput.WeatherGripContext.StandingWaterExposureExit * 0.50d),
            _ => (wetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor * 0.60d) +
                 ((1d - wetWeatherBehaviorOutput.WeatherGripContext.VisibilityConstraintFactor) * 0.40d)
        };

    public static double ResolveVehicleIssuePressure(
        VehiclePerformanceState vehiclePerformanceState,
        double minisectorReliabilityStress,
        double issueManagementQuality)
    {
        var baseReliabilityExposure = Clamp01(1d - vehiclePerformanceState.ReliabilityBuffer);
        var deratingExposure = Clamp01(1d - vehiclePerformanceState.DeratingResistance);
        var activeIssueSeverity = vehiclePerformanceState.HasActiveIssue
            ? Math.Clamp(vehiclePerformanceState.IssueSeverity, 0d, 1d)
            : 0d;
        var issueManagement = Clamp01(issueManagementQuality);

        return Math.Clamp(
            (baseReliabilityExposure * (0.30d + (minisectorReliabilityStress * 0.60d))) +
            (deratingExposure * 0.12d) +
            (activeIssueSeverity * (0.42d + (minisectorReliabilityStress * 0.82d))) +
            (Math.Max(0d, activeIssueSeverity - baseReliabilityExposure) * 0.10d) -
            (issueManagement * 0.16d),
            0d,
            0.98d);
    }

    public static AxleStressProfile BuildAxleStressProfile(TireModelInput input)
    {
        var effectiveMassKg = Math.Max(input.CarMassKg + input.FuelMassKg, 650d);
        var frontLoadRatio = Math.Clamp(input.FrontAxleLoadN / Math.Max(input.FrontAxleLoadN + input.RearAxleLoadN, 1d), 0.40d, 0.60d);
        var rearLoadRatio = Math.Clamp(1d - frontLoadRatio, 0.40d, 0.60d);
        var distanceFactor = Math.Clamp(input.MinisectorLengthMeters / 220d, 0.55d, 1.60d);
        var timeFactor = Math.Clamp(input.DeltaTimeSeconds / 4d, 0.55d, 1.50d);
        var speedFactor = input.SpeedClass switch
        {
            MinisectorSpeedClass.Low => 0.94d,
            MinisectorSpeedClass.Medium => 1.00d,
            _ => 1.09d
        };

        var adaptationWasteFactor = 1.10d - (input.DriverInteractionInput.ConditionAdaptationQuality * 0.18d);
        var preservationFactor = 1.00d - ((input.DriverInteractionInput.PreservationIntent - 0.5d) * 0.22d);
        var massFactor = Math.Clamp(effectiveMassKg / 815d, 0.92d, 1.12d);

        var stressScalar = distanceFactor * timeFactor * speedFactor * adaptationWasteFactor * preservationFactor * massFactor;

        var profile = input.Phase switch
        {
            MinisectorPhase.Entry => new AxleStressProfile(
                Front: (input.BrakeDemandFraction * 0.62d) +
                       (input.DriverInteractionInput.EntrySlipDemand * 0.30d) +
                       (input.LateralDemandFraction * 0.18d),
                Rear: (input.BrakeDemandFraction * 0.16d) +
                      (input.DriverInteractionInput.EntrySlipDemand * 0.08d) +
                      (input.LateralDemandFraction * 0.12d)),
            MinisectorPhase.Apex => new AxleStressProfile(
                Front: (input.LateralDemandFraction * 0.38d) +
                       (input.DriverInteractionInput.ApexScrubDemand * 0.22d) +
                       (input.BrakeDemandFraction * 0.06d),
                Rear: (input.LateralDemandFraction * 0.42d) +
                      (input.DriverInteractionInput.ApexScrubDemand * 0.24d) +
                      (input.TractionDemandFraction * 0.10d)),
            MinisectorPhase.Exit => new AxleStressProfile(
                Front: (input.TractionDemandFraction * 0.14d) +
                       (input.DriverInteractionInput.ApexScrubDemand * 0.05d) +
                       (input.LateralDemandFraction * 0.08d),
                Rear: (input.TractionDemandFraction * 0.48d) +
                      (input.DriverInteractionInput.ExitTractionSlipDemand * 0.30d) +
                      (input.LateralDemandFraction * 0.12d)),
            _ => new AxleStressProfile(
                Front: (input.BrakeDemandFraction * 0.05d) +
                       (input.LateralDemandFraction * 0.04d) +
                       (input.DriverInteractionInput.EntrySlipDemand * 0.02d),
                Rear: (input.TractionDemandFraction * 0.09d) +
                      (input.LateralDemandFraction * 0.03d) +
                      (input.DriverInteractionInput.ExitTractionSlipDemand * 0.04d))
        };

        return new AxleStressProfile(
            Front: Math.Max(0.01d, profile.Front * stressScalar * (0.90d + (frontLoadRatio * 0.24d))),
            Rear: Math.Max(0.01d, profile.Rear * stressScalar * (0.90d + (rearLoadRatio * 0.24d))));
    }

    public static AxleTireState UpdateAxleState(
        AxleTireState current,
        TireCompoundDefinition compound,
        TireModelInput input,
        double stress,
        bool isFrontAxle)
    {
        var distanceKm = input.MinisectorLengthMeters / 1000d;
        var surfaceTarget = input.AmbientTempC + ((input.TrackTempC - input.AmbientTempC) * 0.65d);
        var carcassTarget = input.AmbientTempC + ((input.TrackTempC - input.AmbientTempC) * 0.48d);
        var phaseCoolingBonus = input.Phase == MinisectorPhase.Straight ? 0.12d : 0d;
        var wetCoolingBonus = Math.Clamp(input.SurfaceWetnessFraction * 0.18d, 0d, 0.18d);

        var surfaceHeating = stress * compound.ThermalResponseScalar * (14d + (ResolveSpeedSeverity(input.SpeedClass) * 6d));
        var carcassHeating = stress * compound.ThermalResponseScalar * (7d + (ResolveSpeedSeverity(input.SpeedClass) * 4d));
        var surfaceCooling = (current.SurfaceTemperatureC - surfaceTarget) * (0.06d + (compound.CoolingResponseScalar * 0.02d) + phaseCoolingBonus + wetCoolingBonus);
        var carcassCooling = (current.CarcassTemperatureC - carcassTarget) * (0.035d + (compound.CoolingResponseScalar * 0.015d) + (phaseCoolingBonus * 0.5d));

        var updatedSurface = Clamp(current.SurfaceTemperatureC + surfaceHeating - surfaceCooling, 30d, 180d);
        var updatedCarcass = Clamp(current.CarcassTemperatureC + carcassHeating - carcassCooling, 30d, 160d);

        var tempOverload = ResolveThermalWindowPenalty(updatedSurface, compound.IdealSurfaceTempMinC, compound.IdealSurfaceTempMaxC) +
                           ResolveThermalWindowPenalty(updatedCarcass, compound.IdealCarcassTempMinC, compound.IdealCarcassTempMaxC);
        var coldStress = Math.Max(0d, compound.IdealSurfaceTempMinC - updatedSurface) / 40d;
        var wearDelta = compound.WearRateBasePerKm *
                        distanceKm *
                        stress *
                        (1.04d + tempOverload * 0.55d) /
                        Math.Max(compound.DurabilityScalar, 0.2d);

        var grainingDelta = coldStress * stress * compound.GrainingSensitivity * 0.015d;
        var blisteringDelta = tempOverload * stress * compound.BlisteringSensitivity * 0.012d;
        var pickupDelta = Math.Max(0d, current.ConditionLossFraction - 0.15d) * stress * compound.PickupSensitivity * 0.0035d;
        var flatspotDelta = isFrontAxle && input.Phase == MinisectorPhase.Entry
            ? input.BrakeDemandFraction * input.DriverInteractionInput.EntrySlipDemand * 0.010d
            : 0d;

        var wear = Clamp01(current.WearFraction + wearDelta);
        var graining = Clamp01(Math.Max(current.GrainingFraction * 0.997d, 0d) + grainingDelta);
        var blistering = Clamp01(current.BlisteringFraction + blisteringDelta);
        var pickup = Clamp01(Math.Max(current.PickupFraction * (input.Phase == MinisectorPhase.Straight ? 0.985d : 0.996d), 0d) + pickupDelta);
        var flatspot = Clamp01(current.FlatspotFraction + flatspotDelta);
        var conditionLoss = Clamp01(
            (wear * 0.48d) +
            (graining * 0.16d) +
            (blistering * 0.18d) +
            (pickup * 0.08d) +
            (flatspot * 0.10d));

        return current with
        {
            WearFraction = wear,
            SurfaceTemperatureC = updatedSurface,
            CarcassTemperatureC = updatedCarcass,
            GrainingFraction = graining,
            BlisteringFraction = blistering,
            PickupFraction = pickup,
            FlatspotFraction = flatspot,
            ConditionLossFraction = conditionLoss
        };
    }

    public static AxleTireDerivedState BuildAxleDerivedState(
        AxleTireState state,
        TireCompoundDefinition compound,
        double stress)
    {
        var thermalPenalty =
            ResolveThermalWindowPenalty(state.SurfaceTemperatureC, compound.IdealSurfaceTempMinC, compound.IdealSurfaceTempMaxC) * 0.55d +
            ResolveThermalWindowPenalty(state.CarcassTemperatureC, compound.IdealCarcassTempMinC, compound.IdealCarcassTempMaxC) * 0.45d;
        var thermalGripFactor = Clamp(1.02d - (thermalPenalty * 0.38d), 0.78d, 1.02d);
        var wearGripFactor = Clamp(1.01d - (state.WearFraction * 0.24d), 0.78d, 1.01d);
        var conditionGripFactor = Clamp(1.00d - (state.ConditionLossFraction * 0.34d), 0.72d, 1.00d);
        var supportFactor = Clamp(compound.BaseGripScalar * thermalGripFactor * wearGripFactor * conditionGripFactor, 0.68d, 1.04d);
        var instability = 1.0d +
                          (thermalPenalty * 0.22d) +
                          (state.ConditionLossFraction * 0.18d) +
                          (stress * 0.08d);

        return new AxleTireDerivedState(
            SupportFactor: supportFactor,
            StabilityExposure: Clamp(instability, 0.92d, 1.45d),
            SurfaceTemperatureC: state.SurfaceTemperatureC,
            CarcassTemperatureC: state.CarcassTemperatureC,
            WearFraction: state.WearFraction,
            ConditionLossFraction: state.ConditionLossFraction);
    }

    public static double BuildEntrySupportFactor(AxleTireDerivedState front, AxleTireDerivedState rear) =>
        Clamp((front.SupportFactor * 0.64d) + (rear.SupportFactor * 0.36d) - (front.ConditionLossFraction * 0.05d), 0.66d, 1.04d);

    public static double BuildApexSupportFactor(AxleTireDerivedState front, AxleTireDerivedState rear) =>
        Clamp((front.SupportFactor * 0.52d) + (rear.SupportFactor * 0.48d), 0.66d, 1.04d);

    public static double BuildExitSupportFactor(AxleTireDerivedState front, AxleTireDerivedState rear) =>
        Clamp((front.SupportFactor * 0.36d) + (rear.SupportFactor * 0.64d) - (rear.ConditionLossFraction * 0.05d), 0.66d, 1.04d);

    public static double BuildStabilityExposureFactor(AxleTireDerivedState front, AxleTireDerivedState rear)
    {
        var supportMismatch = Math.Abs(front.SupportFactor - rear.SupportFactor);
        return Clamp(
            ((front.StabilityExposure * 0.52d) + (rear.StabilityExposure * 0.48d)) + (supportMismatch * 0.20d),
            0.92d,
            1.52d);
    }

    private static double ResolveExecutionQuality(
        double baseRating,
        MinisectorPhase outputPhase,
        DriverDerivationInput input,
        double balanceTolerance,
        double conditionAdaptationQuality,
        double tireConditionStrain,
        double confidence,
        double form,
        double pressure,
        double pressureTolerance,
        double trackFamiliarity,
        double carFamiliarity,
        double teamFamiliarity,
        double adaptation)
    {
        var activePhaseFocus = ResolvePhaseFocus(input.MinisectorContext.Phase, outputPhase);
        var phaseMismatch = ResolveSetupMismatch(input.SetupBalanceState, outputPhase);
        var sessionSetupBurden = ResolveSetupSessionBurden(input.SetupBalanceState, outputPhase);
        var setupConfidence = ResolveSetupConfidence(input.SetupBalanceState);
        var speedSeverity = ResolveSpeedSeverity(input.MinisectorContext.SpeedClass);
        var speedPressure = ResolveSpeedExecutionPenalty(outputPhase, input.MinisectorContext.SpeedClass);
        var familiarityBlend = outputPhase switch
        {
            MinisectorPhase.Entry => Average(trackFamiliarity, carFamiliarity),
            MinisectorPhase.Apex => Average(trackFamiliarity, carFamiliarity),
            MinisectorPhase.Exit => Average(carFamiliarity, teamFamiliarity),
            _ => Average(trackFamiliarity, teamFamiliarity)
        };

        var contextFactor =
            ScaleFromNormalized(confidence, 0.965d, 1.035d) *
            ScaleFromNormalized(form, 0.97d, 1.03d) *
            ScaleFromNormalized(familiarityBlend, 0.975d, 1.04d) *
            ScaleFromNormalized(pressureTolerance, 0.98d, 1.02d) *
            (1.02d - (pressure * (0.03d + speedPressure))) *
            (1.0d - (phaseMismatch * (1d - balanceTolerance) * (0.10d + (activePhaseFocus * 0.08d)))) *
            (1.0d - (sessionSetupBurden * (0.04d + (activePhaseFocus * 0.04d)))) *
            (0.96d + (setupConfidence * 0.06d)) *
            (1.0d - (tireConditionStrain * (1d - conditionAdaptationQuality) * 0.05d)) *
            (1.0d - (speedSeverity * (1d - adaptation) * 0.025d));

        return ClampRating(baseRating * contextFactor);
    }

    private static double ResolveBalanceTolerance(
        double sensitivity,
        double mismatch,
        double speedSeverity,
        double adaptation,
        double composure,
        double confidence,
        double trackFamiliarity,
        double setupConfidence,
        double sessionSetupBurden)
    {
        var normalizedSensitivity = Clamp01((sensitivity - 0.15d) / 0.75d);
        var mismatchSeverity = ResolveMismatchSeverity(mismatch);
        return Math.Clamp(
            0.34d +
            ((1d - normalizedSensitivity) * 0.28d) +
            (adaptation * 0.14d) +
            (composure * 0.10d) +
            (confidence * 0.08d) +
            (trackFamiliarity * 0.08d) -
            (sessionSetupBurden * 0.10d) -
            (mismatchSeverity * 0.16d) -
            (speedSeverity * 0.07d) +
            (setupConfidence * 0.06d),
            0.14d,
            0.94d);
    }

    public static double ResolveSetupConfidence(SetupBalanceState setupBalanceState)
    {
        var mismatchLoad = Average(
            ResolveMismatchSeverity(setupBalanceState.EntryBalanceMismatch),
            ResolveMismatchSeverity(setupBalanceState.ApexBalanceMismatch),
            ResolveMismatchSeverity(setupBalanceState.ExitBalanceMismatch));
        var extractionPenalty = Math.Max(0d, 1d - Math.Clamp(setupBalanceState.GlobalExtraction, 0.75d, 1.15d)) / 0.25d;
        var consistencyPenalty = Math.Max(0d, 1d - Math.Clamp(setupBalanceState.Consistency, 0.75d, 1.15d)) / 0.25d;

        return Math.Clamp(
            1d -
            ((mismatchLoad * 0.58d) + (extractionPenalty * 0.24d) + (consistencyPenalty * 0.18d)),
            0d,
            1d);
    }

    public static double ResolveSetupSessionBurden(
        SetupBalanceState setupBalanceState,
        MinisectorPhase phase)
    {
        var mismatchSeverity = phase switch
        {
            MinisectorPhase.Entry => ResolveMismatchSeverity(setupBalanceState.EntryBalanceMismatch),
            MinisectorPhase.Apex => ResolveMismatchSeverity(setupBalanceState.ApexBalanceMismatch),
            MinisectorPhase.Exit => ResolveMismatchSeverity(setupBalanceState.ExitBalanceMismatch),
            _ => Average(
                ResolveMismatchSeverity(setupBalanceState.EntryBalanceMismatch),
                ResolveMismatchSeverity(setupBalanceState.ApexBalanceMismatch),
                ResolveMismatchSeverity(setupBalanceState.ExitBalanceMismatch))
        };

        return Math.Clamp(
            (mismatchSeverity * 0.68d) +
            ((1d - Math.Clamp(setupBalanceState.GlobalExtraction, 0d, 1.20d)) * 0.18d) +
            ((1d - Math.Clamp(setupBalanceState.Consistency, 0d, 1.20d)) * 0.14d),
            0d,
            1d);
    }

    public static double ResolveIssueContextBurden(
        VehiclePerformanceState vehiclePerformanceState,
        DriverDrivingIntentContext drivingIntentContext)
    {
        var severity = vehiclePerformanceState.HasActiveIssue
            ? Math.Clamp(vehiclePerformanceState.IssueSeverity, 0d, 1d)
            : 0d;

        return Math.Clamp(
            (severity * 0.55d) +
            ((1d - vehiclePerformanceState.ReliabilityBuffer) * 0.20d) +
            ((1d - vehiclePerformanceState.DeratingResistance) * 0.10d) +
            (drivingIntentContext.IssueManagementConservatism * 0.10d) +
            (drivingIntentContext.PreservationIntent * 0.05d),
            0d,
            1d);
    }

    private static double ResolveSmallMistakeTendency(
        double phaseExecutionQuality,
        double mismatchSeverity,
        double tolerance,
        double tireDemand,
        double tireConditionStrain,
        double pressure,
        double confidence,
        double consistency,
        double speedSeverity,
        double activePhaseFocus)
    {
        var executionDeficit = 1d - NormalizeRating(phaseExecutionQuality);
        return Math.Clamp(
            0.08d +
            (executionDeficit * 0.24d) +
            (mismatchSeverity * (1d - tolerance) * 0.22d) +
            (tireDemand * 0.12d) +
            (tireConditionStrain * 0.10d) +
            (pressure * 0.12d) +
            ((1d - confidence) * 0.06d) +
            ((1d - consistency) * 0.10d) +
            (speedSeverity * 0.06d) +
            (activePhaseFocus * 0.05d),
            0.02d,
            0.96d);
    }

    private static double ResolveLargeMistakeEscalation(
        double phaseExecutionQuality,
        double composure,
        double discipline,
        double pressure,
        double tireConditionStrain,
        double speedSeverity,
        double activePhaseFocus)
    {
        var executionDeficit = 1d - NormalizeRating(phaseExecutionQuality);
        return Math.Clamp(
            0.03d +
            (executionDeficit * 0.14d) +
            ((1d - composure) * 0.16d) +
            ((1d - discipline) * 0.11d) +
            (pressure * 0.10d) +
            (tireConditionStrain * 0.08d) +
            (speedSeverity * 0.08d) +
            (activePhaseFocus * 0.04d),
            0.01d,
            0.82d);
    }

    private static double ResolveActiveAbility(DriverDerivationInput input) =>
        input.MinisectorContext.Phase switch
        {
            MinisectorPhase.Entry => NormalizeRating(input.ProfileTruth.PaceProfile.EntryExecutionBaseline),
            MinisectorPhase.Apex => NormalizeRating(input.ProfileTruth.PaceProfile.ApexExecutionBaseline),
            MinisectorPhase.Exit => NormalizeRating(input.ProfileTruth.PaceProfile.ExitExecutionBaseline),
            _ => NormalizeRating(input.ProfileTruth.PaceProfile.StraightExecutionBaseline)
        };

    private static double ResolveSupportFeeling(DriverRelationshipState relationshipState)
    {
        if (relationshipState.Relationships.Count == 0)
            return 0.5d;

        return Clamp01(relationshipState.Relationships.Values.Average(x => x.SupportFeeling) / 99d);
    }

    private static double ResolveOverallTireConditionStrain(TireSetState tireSetState, TireCompoundDefinition compound)
    {
        var frontStrain = ResolveAxleConditionStrain(tireSetState.FrontAxle, compound);
        var rearStrain = ResolveAxleConditionStrain(tireSetState.RearAxle, compound);
        return Clamp01((frontStrain * 0.5d) + (rearStrain * 0.5d));
    }

    private static double ResolveAxleConditionStrain(AxleTireState axle, TireCompoundDefinition compound)
    {
        var surfacePenalty = ResolveThermalWindowPenalty(axle.SurfaceTemperatureC, compound.IdealSurfaceTempMinC, compound.IdealSurfaceTempMaxC);
        var carcassPenalty = ResolveThermalWindowPenalty(axle.CarcassTemperatureC, compound.IdealCarcassTempMinC, compound.IdealCarcassTempMaxC);

        return Clamp01(
            (axle.WearFraction * 0.40d) +
            (axle.ConditionLossFraction * 0.28d) +
            (axle.GrainingFraction * 0.10d) +
            (axle.BlisteringFraction * 0.12d) +
            (axle.FlatspotFraction * 0.05d) +
            (surfacePenalty * 0.03d) +
            (carcassPenalty * 0.02d));
    }

    private static double ResolveThermalWindowPenalty(double value, double idealMin, double idealMax)
    {
        if (value < idealMin)
            return Clamp01((idealMin - value) / 45d);

        if (value > idealMax)
            return Clamp01((value - idealMax) / 40d);

        return 0d;
    }

    private static double ResolvePhaseFocus(MinisectorPhase currentPhase, MinisectorPhase outputPhase) =>
        currentPhase == outputPhase ? 1d : 0.32d;

    private static double ResolveSpeedExecutionPenalty(MinisectorPhase phase, MinisectorSpeedClass speedClass) =>
        (phase, speedClass) switch
        {
            (MinisectorPhase.Entry, MinisectorSpeedClass.High) => 0.04d,
            (MinisectorPhase.Apex, MinisectorSpeedClass.High) => 0.035d,
            (MinisectorPhase.Exit, MinisectorSpeedClass.Low) => 0.028d,
            (_, MinisectorSpeedClass.Low) => 0.015d,
            (_, MinisectorSpeedClass.Medium) => 0.022d,
            _ => 0.030d
        };

    private static double ResolveSpeedSeverity(MinisectorSpeedClass speedClass) =>
        speedClass switch
        {
            MinisectorSpeedClass.Low => 0.32d,
            MinisectorSpeedClass.Medium => 0.56d,
            _ => 0.82d
        };

    private static double ResolveMismatchSeverity(double mismatch) => Clamp01(Math.Abs(mismatch));

    private static double NormalizeRating(double value) => Clamp01((Math.Clamp(value, RatingMin, RatingMax) - RatingMin) / (RatingMax - RatingMin));

    private static double ScaleFromNormalized(double value, double min, double max) => min + (Clamp01(value) * (max - min));

    private static double ClampRating(double value) => Clamp(value, 25d, 99d);

    private static double Average(params double[] values) => values.Length == 0 ? 0d : values.Average();

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

    private static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
}
