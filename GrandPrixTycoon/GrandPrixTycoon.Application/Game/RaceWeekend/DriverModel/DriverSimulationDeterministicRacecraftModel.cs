using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

internal static class DriverSimulationDeterministicRacecraftModel
{
    public static DriverRacecraftEvaluation EvaluateTrigger(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput,
        RacecraftTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.Racecraft;
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(mentalRuntimeInfluenceOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(tireModelOutput);

        var eventContext = request.EventContext;
        if (eventContext is null || !eventContext.IsAuthorized)
        {
            return new DriverRacecraftEvaluation(DriverEventTriggerType.None, null);
        }

        var issueSeverity = eventContext.ActorIssueManagementContext.ActiveIssueManagement
            ? Math.Clamp(eventContext.ActorIssueManagementContext.IssueSeverity, 0d, 1d)
            : 0d;
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var setupBurden = DriverSimulationDeterministicDryModel.ResolveSetupSessionBurden(
            input.SetupBalanceState,
            input.MinisectorContext.Phase);
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        var tireSupport = DriverSimulationDeterministicDryModel.ResolveSupportFactor(input.MinisectorContext.Phase, tireModelOutput);
        var wetCompression = wetWeatherBehaviorOutput.RacecraftContext.OvertakeWindowCompressionFactor - 1d;
        var currentWindowQuality = Math.Clamp(
            0.46d +
            (mentalRuntimeInfluenceOutputs.RiskCompressionFactor * 0.18d) +
            (tireSupport * 0.18d) +
            (baselinePerformanceOutput.LocalPaceScore / 120d) -
            (wetCompression * 0.16d) -
            (issueSeverity * 0.18d) +
            (setupConfidence * 0.14d) -
            (setupBurden * 0.18d) -
            (issueBurden * 0.06d),
            0d,
            1.3d);
        var battleContext = eventContext.LocalBattleContext;
        var continuity = eventContext.ContinuityContext;
        var geometryOpen = battleContext.BrakingZoneOpportunity ||
                           battleContext.TractionZoneOpportunity ||
                           battleContext.SideBySideState ||
                           continuity.ContestedOrderPersists ||
                           continuity.SideBySideCarryover;
        var battleIntensity = Math.Clamp(
            (battleContext.OverlapFraction * 0.28d) +
            (Math.Abs(battleContext.RelativePaceDelta) * 0.20d) +
            (battleContext.CongestionSeverity * 0.20d) +
            (battleContext.LineCommitmentPressure * 0.16d) +
            (battleContext.DirtyAirSeverity * 0.16d) +
            (continuity.BattleIntensityCarryover * 0.22d) +
            (continuity.TrafficPressureCarryover * 0.10d),
            0d,
            1d);
        currentWindowQuality = Math.Clamp(
            currentWindowQuality +
            (continuity.BattleIntensityCarryover * 0.12d) -
            (continuity.IssueManagementPressureCarryover * 0.08d),
            0d,
            1.3d);

        var triggerType = request.RequestedTriggerType switch
        {
            DriverEventTriggerType.StartSequence when input.LapContext.IsStartLap && geometryOpen && currentWindowQuality >= tuning.TriggerStartWindowThreshold
                => DriverEventTriggerType.StartSequence,
            DriverEventTriggerType.RestartSequence when input.LapContext.IsRestartLap && geometryOpen && currentWindowQuality >= tuning.TriggerRestartWindowThreshold
                => DriverEventTriggerType.RestartSequence,
            DriverEventTriggerType.OvertakeAttempt when geometryOpen && currentWindowQuality >= (continuity.OngoingAttackWindow ? tuning.TriggerOvertakeContinuationThreshold : tuning.TriggerOvertakeWindowThreshold) &&
                                                      battleContext.RelativePaceDelta >= -0.03d &&
                                                      issueSeverity <= 0.86d &&
                                                      setupBurden <= 0.90d
                => DriverEventTriggerType.OvertakeAttempt,
            DriverEventTriggerType.DefenseResponse when geometryOpen && battleIntensity >= (continuity.OngoingDefenseWindow ? tuning.TriggerDefenseContinuationThreshold : tuning.TriggerDefenseThreshold)
                => DriverEventTriggerType.DefenseResponse,
            DriverEventTriggerType.TrafficInteraction when (battleContext.CongestionSeverity >= tuning.TriggerTrafficCongestionThreshold || continuity.TrafficPressureCarryover >= tuning.TriggerTrafficCarryoverThreshold) && currentWindowQuality >= tuning.TriggerTrafficWindowThreshold
                => DriverEventTriggerType.TrafficInteraction,
            DriverEventTriggerType.IssueManagement when issueSeverity >= tuning.TriggerIssueSeverityThreshold || issueBurden >= tuning.TriggerIssueBurdenThreshold
                => DriverEventTriggerType.IssueManagement,
            _ => DriverEventTriggerType.None
        };

        return triggerType == DriverEventTriggerType.None
            ? new DriverRacecraftEvaluation(DriverEventTriggerType.None, null)
            : new DriverRacecraftEvaluation(triggerType, eventContext);
    }

    public static RacecraftEventResolutionOutput ResolveEvent(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput,
        DriverRacecraftEvaluation racecraftEvaluation,
        RacecraftTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.Racecraft;
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(mentalRuntimeInfluenceOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(tireModelOutput);
        ArgumentNullException.ThrowIfNull(racecraftEvaluation);

        if (racecraftEvaluation.TriggerType == DriverEventTriggerType.None || racecraftEvaluation.EventContext is null)
        {
            return DriverSimulationNeutralDefaults.BuildNoRacecraftResolution();
        }

        var context = racecraftEvaluation.EventContext;
        var actorExecution = NormalizeRating(baselinePerformanceOutput.ActivePhaseExecutionQuality);
        var actorPace = NormalizeRating(baselinePerformanceOutput.LocalPaceScore);
        var attackQuality = NormalizeRating(baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.AttackDecisionQuality);
        var defenseQuality = NormalizeRating(baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.DefenseStabilityQuality);
        var trafficQuality = NormalizeRating(baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.TrafficAdaptationQuality);
        var issueManagementQuality = NormalizeRating(baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.IssueManagementQuality);
        var launchQuality = NormalizeRating(
            racecraftEvaluation.TriggerType == DriverEventTriggerType.RestartSequence
                ? baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.RestartReactionQuality
                : baselinePerformanceOutput.FinalDerivedOutputs.RacecraftBase.StartReactionQuality);
        var tireSupport = DriverSimulationDeterministicDryModel.ResolveSupportFactor(input.MinisectorContext.Phase, tireModelOutput);
        var stabilityHeadroom = Math.Clamp(1.18d - tireModelOutput.StabilityExposureFactor, 0d, 0.34d) / 0.34d;
        var wetPenalty = (wetWeatherBehaviorOutput.RacecraftContext.OvertakeWindowCompressionFactor - 1d) +
                         (wetWeatherBehaviorOutput.RacecraftContext.VisibilityCommitmentPenalty - 1d);
        var issueSeverity = context.ActorIssueManagementContext.ActiveIssueManagement
            ? Math.Clamp(context.ActorIssueManagementContext.IssueSeverity, 0d, 1d)
            : 0d;
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var setupBurden = DriverSimulationDeterministicDryModel.ResolveSetupSessionBurden(
            input.SetupBalanceState,
            input.MinisectorContext.Phase);
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        var continuity = context.ContinuityContext;
        var riskBudget = Math.Clamp(context.ActorIssueManagementContext.AllowedRiskBudgetFraction, 0d, 1d);
        var requiredConservatism = Math.Clamp(context.ActorIssueManagementContext.RequiredConservatismFraction, 0d, 1d);
        var battle = context.LocalBattleContext;
        var opponentResistance = Math.Clamp(
            (battle.OpponentDefenseQuality * 0.42d) +
            (battle.OpponentStabilityQuality * 0.20d) +
            (Math.Max(0d, -battle.RelativePaceDelta) * 0.14d) +
            (battle.LineCommitmentPressure * 0.12d) +
            (battle.OffLineRequirementSeverity * 0.12d),
            0d,
            1.1d);

        return racecraftEvaluation.TriggerType switch
        {
            DriverEventTriggerType.OvertakeAttempt => ResolveOvertake(
                actorExecution,
                actorPace,
                attackQuality,
                tireSupport,
                stabilityHeadroom,
                wetPenalty,
                issueSeverity,
                setupConfidence,
                setupBurden,
                issueBurden,
                riskBudget,
                requiredConservatism,
                mentalRuntimeInfluenceOutputs,
                opponentResistance,
                battle,
                continuity,
                tuning),
            DriverEventTriggerType.DefenseResponse => ResolveDefense(
                actorExecution,
                actorPace,
                defenseQuality,
                tireSupport,
                stabilityHeadroom,
                wetPenalty,
                issueSeverity,
                setupConfidence,
                setupBurden,
                issueBurden,
                mentalRuntimeInfluenceOutputs,
                battle,
                continuity,
                tuning),
            DriverEventTriggerType.StartSequence => ResolveStartOrRestart(
                RacecraftEventType.StartLaunch,
                launchQuality,
                actorExecution,
                tireSupport,
                wetWeatherBehaviorOutput.RacecraftContext.RestartInstabilityFactor - 1d,
                setupConfidence,
                setupBurden,
                battle,
                mentalRuntimeInfluenceOutputs,
                continuity,
                tuning),
            DriverEventTriggerType.RestartSequence => ResolveStartOrRestart(
                RacecraftEventType.RestartLaunch,
                launchQuality,
                actorExecution,
                tireSupport,
                wetWeatherBehaviorOutput.RacecraftContext.RestartInstabilityFactor - 1d,
                setupConfidence,
                setupBurden,
                battle,
                mentalRuntimeInfluenceOutputs,
                continuity,
                tuning),
            DriverEventTriggerType.IssueManagement => ResolveIssueManagement(
                actorExecution,
                issueManagementQuality,
                tireSupport,
                issueSeverity,
                setupConfidence,
                setupBurden,
                issueBurden,
                riskBudget,
                requiredConservatism,
                stabilityHeadroom,
                mentalRuntimeInfluenceOutputs,
                battle,
                continuity,
                tuning),
            _ => ResolveTraffic(
                actorExecution,
                actorPace,
                trafficQuality,
                tireSupport,
                wetPenalty,
                issueSeverity,
                battle,
                continuity,
                tuning)
        };
    }

    private static RacecraftEventResolutionOutput ResolveOvertake(
        double actorExecution,
        double actorPace,
        double attackQuality,
        double tireSupport,
        double stabilityHeadroom,
        double wetPenalty,
        double issueSeverity,
        double setupConfidence,
        double setupBurden,
        double issueBurden,
        double riskBudget,
        double requiredConservatism,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        double opponentResistance,
        LocalBattleContext battle,
        RacecraftContinuityContext continuity,
        RacecraftTuning tuning)
    {
        var commitment = Math.Clamp(
            (attackQuality * 0.28d) +
            (actorExecution * 0.18d) +
            (actorPace * 0.12d) +
            (tireSupport * 0.12d) +
            (stabilityHeadroom * 0.06d) +
            (Math.Max(0d, battle.RelativePaceDelta) * 0.14d) +
            (battle.OverlapFraction * 0.10d) +
            (Math.Clamp(battle.ApproachDeltaSpeedKph / 18d, 0d, 1d) * 0.08d) +
            (battle.SlipstreamAssistFactor * 0.06d) +
            (continuity.BattleIntensityCarryover * 0.08d) +
            (continuity.SideBySideCarryover ? 0.06d : 0d) +
            (mentalRuntimeInfluenceOutputs.RiskCompressionFactor * 0.10d) -
            (setupBurden * 0.14d) +
            (wetPenalty * 0.18d) -
            (battle.OffLineRequirementSeverity * 0.12d) -
            (battle.DirtyAirSeverity * 0.06d) -
            (issueSeverity * 0.16d) -
            (issueBurden * 0.08d) -
            (continuity.IssueManagementPressureCarryover * 0.10d) -
            (requiredConservatism * 0.16d) +
            (riskBudget * 0.06d) +
            (setupConfidence * 0.10d),
            0d,
            1.25d);
        var score = commitment - opponentResistance;
        var intensity = Math.Clamp(
            (battle.OverlapFraction * 0.35d) +
            (battle.LineCommitmentPressure * 0.22d) +
            (Math.Abs(score) * 0.24d) +
            (wetPenalty * 0.12d) +
            (battle.CongestionSeverity * 0.07d),
            0d,
            1d);
        var instabilityRisk = Math.Clamp(
            (battle.OffLineRequirementSeverity * 0.24d) +
            (battle.LineCommitmentPressure * 0.16d) +
            (wetPenalty * 0.18d) +
            ((1d - stabilityHeadroom) * 0.16d) +
            (issueSeverity * 0.12d) +
            ((mentalRuntimeInfluenceOutputs.MistakeEscalationModifier - 1d) * 0.32d),
            0d,
            1d);

        if (score >= tuning.OvertakeAdvantageThreshold)
        {
            return BuildOutput(
                RacecraftEventType.OvertakeAttempt,
                RacecraftOutcomeState.AdvantageActor,
                -0.18d - (score * 0.18d),
                0.04d + (score * 0.08d),
                -0.24d - (score * 0.18d),
                1,
                true,
                false,
                false,
                instabilityRisk * 0.18d,
                1d + (battle.OffLineRequirementSeverity * 0.04d),
                0.24d + (score * 0.20d),
                0d,
                intensity * 0.10d,
                0.20d,
                0.10d,
                0.14d,
                issueSeverity * 0.20d,
                score,
                0d,
                intensity,
                false,
                instabilityRisk >= 0.28d,
                true);
        }

        if (score >= tuning.OvertakeContinuationThreshold)
        {
            return BuildOutput(
                RacecraftEventType.OvertakeAttempt,
                RacecraftOutcomeState.NeutralContinuation,
                0.04d + ((0d - score) * 0.10d),
                -0.02d,
                -0.06d,
                0,
                false,
                !battle.SideBySideState,
                true,
                instabilityRisk * 0.24d,
                1d + (battle.OffLineRequirementSeverity * 0.08d),
                0.08d,
                0.02d,
                0.14d + (intensity * 0.10d),
                0d,
                0.01d,
                0d,
                issueSeverity * 0.24d,
                Math.Max(0d, score),
                Math.Max(0d, -score) * 0.4d,
                intensity,
                false,
                instabilityRisk >= 0.30d,
                true);
        }

        var cleanAbort = instabilityRisk < 0.40d && score > -0.22d;
        return BuildOutput(
            RacecraftEventType.OvertakeAttempt,
            cleanAbort ? RacecraftOutcomeState.CleanAbort : RacecraftOutcomeState.AdvantageOpponent,
            0.12d + (Math.Abs(score) * 0.16d),
            -0.04d - (Math.Abs(score) * 0.06d),
            0.08d + (Math.Abs(score) * 0.14d),
            0,
            false,
            true,
            false,
            instabilityRisk * (cleanAbort ? 0.18d : 0.34d),
            1d + (battle.OffLineRequirementSeverity * (cleanAbort ? 0.10d : 0.16d)),
            0d,
            cleanAbort ? 0.10d : 0.18d,
            0.12d + (intensity * 0.12d),
            cleanAbort ? 0.10d : 0d,
            cleanAbort ? -0.02d : -0.08d,
            cleanAbort ? 0.10d : 0d,
            issueSeverity * 0.26d,
            0d,
            Math.Abs(score),
            intensity,
            cleanAbort,
            !cleanAbort || instabilityRisk >= 0.32d,
            true);
    }

    private static RacecraftEventResolutionOutput ResolveDefense(
        double actorExecution,
        double actorPace,
        double defenseQuality,
        double tireSupport,
        double stabilityHeadroom,
        double wetPenalty,
        double issueSeverity,
        double setupConfidence,
        double setupBurden,
        double issueBurden,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        LocalBattleContext battle,
        RacecraftContinuityContext continuity,
        RacecraftTuning tuning)
    {
        var holdQuality = Math.Clamp(
            (defenseQuality * 0.30d) +
            (actorExecution * 0.16d) +
            (tireSupport * 0.12d) +
            (stabilityHeadroom * 0.10d) +
            ((1d - battle.OffLineRequirementSeverity) * 0.10d) +
            ((1d - battle.DirtyAirSeverity) * 0.05d) +
            (continuity.BattleIntensityCarryover * 0.08d) +
            (continuity.SideBySideCarryover ? 0.06d : 0d) +
            (mentalRuntimeInfluenceOutputs.PressureExecutionModifier * 0.10d) -
            (setupBurden * 0.12d) +
            (wetPenalty * 0.14d) -
            (issueSeverity * 0.14d) -
            (issueBurden * 0.06d) -
            (continuity.IssueManagementPressureCarryover * 0.08d) -
            (Math.Max(0d, battle.RelativePaceDelta) * 0.14d) +
            (setupConfidence * 0.08d),
            0d,
            1.2d);
        var attackerThreat = Math.Clamp(
            (battle.OpponentAttackQuality * 0.42d) +
            (Math.Max(0d, battle.RelativePaceDelta) * 0.24d) +
            (battle.OverlapFraction * 0.16d) +
            (Math.Clamp(battle.ApproachDeltaSpeedKph / 22d, 0d, 1d) * 0.10d) +
            (battle.SlipstreamAssistFactor * 0.08d),
            0d,
            1.15d);
        var score = holdQuality - attackerThreat;
        var intensity = Math.Clamp(
            (battle.OverlapFraction * 0.34d) +
            (battle.LineCommitmentPressure * 0.28d) +
            (Math.Abs(score) * 0.20d),
            0d,
            1d);

        if (score >= tuning.DefenseAdvantageThreshold)
        {
            return BuildOutput(
                RacecraftEventType.DefensiveResponse,
                RacecraftOutcomeState.AdvantageActor,
                0.02d + ((1d - actorPace) * 0.08d),
                -0.02d,
                0.10d + (score * 0.12d),
                0,
                false,
                true,
                false,
                intensity * 0.10d,
                1d + (battle.OffLineRequirementSeverity * 0.06d),
                0.12d,
                0d,
                0.08d + (intensity * 0.08d),
                0.12d,
                0.04d,
                0.10d,
                issueSeverity * 0.18d,
                score,
                0d,
                intensity,
                false,
                false,
                true);
        }

        if (score >= tuning.DefenseContinuationThreshold)
        {
            return BuildOutput(
                RacecraftEventType.DefensiveResponse,
                RacecraftOutcomeState.NeutralContinuation,
                0.06d,
                -0.03d,
                -0.02d,
                0,
                false,
                true,
                true,
                intensity * 0.18d,
                1d + (battle.OffLineRequirementSeverity * 0.09d),
                0.04d,
                0.03d,
                0.14d,
                0d,
                0d,
                0d,
                issueSeverity * 0.20d,
                Math.Max(0d, score),
                Math.Max(0d, -score),
                intensity,
                false,
                intensity >= 0.45d,
                true);
        }

        return BuildOutput(
            RacecraftEventType.DefensiveResponse,
            RacecraftOutcomeState.AdvantageOpponent,
            0.10d + (Math.Abs(score) * 0.12d),
            -0.06d,
            -0.16d - (Math.Abs(score) * 0.12d),
            -1,
            true,
            false,
            false,
            intensity * 0.24d,
            1d + (battle.OffLineRequirementSeverity * 0.14d),
            0d,
            0.14d,
            0.16d,
            0d,
            -0.06d,
            0d,
            issueSeverity * 0.22d,
            0d,
            Math.Abs(score),
            intensity,
            false,
            true,
            true);
    }

    private static RacecraftEventResolutionOutput ResolveStartOrRestart(
        RacecraftEventType eventType,
        double launchQuality,
        double actorExecution,
        double tireSupport,
        double restartInstabilityPenalty,
        double setupConfidence,
        double setupBurden,
        LocalBattleContext battle,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        RacecraftContinuityContext continuity,
        RacecraftTuning tuning)
    {
        var score = Math.Clamp(
            (launchQuality * 0.36d) +
            (actorExecution * 0.18d) +
            (tireSupport * 0.14d) +
            (setupConfidence * 0.10d) -
            (setupBurden * 0.10d) +
            (continuity.BattleIntensityCarryover * 0.08d) +
            (mentalRuntimeInfluenceOutputs.RiskCompressionFactor * 0.10d) -
            (battle.CongestionSeverity * 0.18d) -
            (restartInstabilityPenalty * 0.18d) -
            (battle.OffLineRequirementSeverity * 0.08d),
            0d,
            1.1d);

        if (score >= tuning.StartAdvantageThreshold)
        {
            return BuildOutput(
                eventType,
                RacecraftOutcomeState.AdvantageActor,
                -0.12d - ((score - 0.62d) * 0.24d),
                0.06d,
                -0.14d,
                1,
                true,
                false,
                false,
                battle.CongestionSeverity * 0.10d,
                1d,
                0.18d,
                0d,
                0.10d,
                0.16d,
                0.06d,
                0.10d,
                0d,
                score - 0.50d,
                0d,
                0.72d,
                false,
                false,
                true);
        }

        if (score >= tuning.StartContinuationThreshold)
        {
            return BuildOutput(
                eventType,
                RacecraftOutcomeState.NeutralContinuation,
                0.01d,
                0d,
                0d,
                0,
                false,
                true,
                false,
                battle.CongestionSeverity * 0.12d,
                1d,
                0.04d,
                0d,
                0.12d,
                0.04d,
                0.01d,
                0d,
                0d,
                0.04d,
                0d,
                0.68d,
                false,
                false,
                true);
        }

        return BuildOutput(
            eventType,
            RacecraftOutcomeState.AdvantageOpponent,
            0.08d + ((0.42d - score) * 0.24d),
            -0.06d,
            0.10d,
            -1,
            true,
            false,
            false,
            0.12d + (battle.CongestionSeverity * 0.16d),
            1d + (battle.OffLineRequirementSeverity * 0.10d),
            0d,
            0.14d,
            0.18d,
            0d,
            -0.05d,
            0d,
            0d,
            0d,
            0.16d,
            0.74d,
            false,
            true,
            true);
    }

    private static RacecraftEventResolutionOutput ResolveTraffic(
        double actorExecution,
        double actorPace,
        double trafficQuality,
        double tireSupport,
        double wetPenalty,
        double issueSeverity,
        LocalBattleContext battle,
        RacecraftContinuityContext continuity,
        RacecraftTuning tuning)
    {
        var score = Math.Clamp(
            (trafficQuality * 0.34d) +
            (actorExecution * 0.18d) +
            (actorPace * 0.12d) +
            (tireSupport * 0.10d) +
            (continuity.TrafficPressureCarryover * 0.12d) +
            (battle.SlipstreamAssistFactor * 0.05d) -
            (battle.CongestionSeverity * 0.24d) -
            (battle.DirtyAirSeverity * 0.12d) -
            (wetPenalty * 0.10d) -
            (issueSeverity * 0.10d),
            0d,
            1.1d);

        if (score >= tuning.TrafficAdvantageThreshold)
        {
            return BuildOutput(
                RacecraftEventType.TrafficInteraction,
                RacecraftOutcomeState.AdvantageActor,
                -0.03d,
                0.02d,
                -0.08d,
                0,
                false,
                true,
                false,
                battle.CongestionSeverity * 0.06d,
                1d,
                0.06d,
                0d,
                0.06d,
                0.08d,
                0.02d,
                0.08d,
                issueSeverity * 0.16d,
                score - 0.48d,
                0d,
                battle.CongestionSeverity,
                false,
                false,
                true);
        }

        if (score >= tuning.TrafficAbortThreshold)
        {
            return BuildOutput(
                RacecraftEventType.TrafficInteraction,
                RacecraftOutcomeState.CleanAbort,
                0.05d,
                -0.01d,
                0.02d,
                0,
                false,
                true,
                false,
                battle.CongestionSeverity * 0.08d,
                1d,
                0.02d,
                0d,
                0.04d,
                0.06d,
                0d,
                0.10d,
                issueSeverity * 0.18d,
                0.02d,
                0d,
                battle.CongestionSeverity,
                true,
                false,
                true);
        }

        return BuildOutput(
            RacecraftEventType.TrafficInteraction,
            RacecraftOutcomeState.AdvantageOpponent,
            0.12d + ((0.34d - score) * 0.16d),
            -0.04d,
            0.08d,
            0,
            false,
            true,
            false,
            0.10d + (battle.DirtyAirSeverity * 0.12d),
            1d + (battle.OffLineRequirementSeverity * 0.06d),
            0d,
            0.08d,
            0.10d,
            0d,
            -0.02d,
            0d,
            issueSeverity * 0.18d,
            0d,
            0.10d,
            battle.CongestionSeverity,
            false,
            true,
            true);
    }

    private static RacecraftEventResolutionOutput ResolveIssueManagement(
        double actorExecution,
        double issueManagementQuality,
        double tireSupport,
        double issueSeverity,
        double setupConfidence,
        double setupBurden,
        double issueBurden,
        double riskBudget,
        double requiredConservatism,
        double stabilityHeadroom,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        LocalBattleContext battle,
        RacecraftContinuityContext continuity,
        RacecraftTuning tuning)
    {
        var adaptationScore = Math.Clamp(
            (issueManagementQuality * 0.30d) +
            (actorExecution * 0.14d) +
            (tireSupport * 0.10d) +
            (stabilityHeadroom * 0.12d) +
            (continuity.IssueManagementPressureCarryover * 0.10d) +
            (requiredConservatism * 0.14d) +
            ((1d - battle.LineCommitmentPressure) * 0.08d) -
            (setupBurden * 0.08d) +
            (issueSeverity * 0.22d) -
            (issueBurden * 0.10d) -
            ((1d - riskBudget) * 0.10d) -
            ((mentalRuntimeInfluenceOutputs.MistakeEscalationModifier - 1d) * 0.18d) +
            (setupConfidence * 0.08d),
            0d,
            1.1d);

        if (adaptationScore >= tuning.IssueManagedThreshold)
        {
            return BuildOutput(
                RacecraftEventType.IssueManagementIntervention,
                RacecraftOutcomeState.CleanAbort,
                0.04d + (issueSeverity * 0.06d),
                -0.02d,
                0.04d,
                0,
                false,
                true,
                false,
                issueSeverity * 0.08d,
                1d,
                0.02d,
                0d,
                0.06d + (issueSeverity * 0.10d),
                0.10d,
                0d,
                0.12d,
                issueSeverity * 0.34d,
                0.04d,
                0d,
                issueSeverity,
                true,
                false,
                true);
        }

        if (adaptationScore >= tuning.IssueNeutralThreshold)
        {
            return BuildOutput(
                RacecraftEventType.IssueManagementIntervention,
                RacecraftOutcomeState.NeutralContinuation,
                0.08d + (issueSeverity * 0.08d),
                -0.03d,
                0.06d,
                0,
                false,
                true,
                false,
                issueSeverity * 0.12d,
                1d + (issueSeverity * 0.06d),
                0d,
                0.04d,
                0.10d + (issueSeverity * 0.10d),
                0.04d,
                -0.01d,
                0.04d,
                issueSeverity * 0.42d,
                0d,
                0.04d,
                issueSeverity,
                false,
                false,
                true);
        }

        return BuildOutput(
            RacecraftEventType.IssueManagementIntervention,
            RacecraftOutcomeState.EscalatedInstability,
            0.12d + (issueSeverity * 0.14d),
            -0.08d,
            0.10d,
            0,
            false,
            true,
            false,
            0.16d + (issueSeverity * 0.22d),
            1d + (issueSeverity * 0.14d),
            0d,
            0.16d,
            0.18d + (issueSeverity * 0.14d),
            0d,
            -0.06d,
            0d,
            issueSeverity * 0.55d,
            0d,
            0.08d,
            issueSeverity,
            false,
            true,
            true);
    }

    private static RacecraftEventResolutionOutput BuildOutput(
        RacecraftEventType eventType,
        RacecraftOutcomeState outcomeState,
        double timeDeltaSeconds,
        double momentumDeltaFactor,
        double spacingDeltaSeconds,
        int positionDelta,
        bool passCompleted,
        bool positionMaintained,
        bool sideBySideContinues,
        double mistakeExposureSpike,
        double offLinePenaltyFactor,
        double confidencePositive,
        double confidenceNegative,
        double pressureIncrease,
        double pressureRelief,
        double moraleShift,
        double recoveryOpportunity,
        double issueBurden,
        double actorAdvantage,
        double opponentAdvantage,
        double intensity,
        bool eventFailedCleanly,
        bool eventCausedMistakeExposureSpike,
        bool eventRequestsStateWriteBack)
    {
        return new RacecraftEventResolutionOutput(
            EventType: eventType,
            OutcomeState: outcomeState,
            TimingConsequences: new RacecraftTimingConsequences(
                TimeDeltaSeconds: timeDeltaSeconds,
                MomentumDeltaFactor: momentumDeltaFactor,
                SpacingDeltaSeconds: spacingDeltaSeconds),
            PositionConsequences: new RacecraftPositionConsequences(
                PositionDelta: positionDelta,
                PassCompleted: passCompleted,
                PositionMaintained: positionMaintained,
                SideBySideContinues: sideBySideContinues),
            StabilityConsequences: new RacecraftStabilityConsequences(
                MistakeExposureSpike: Math.Clamp(mistakeExposureSpike, 0d, 0.60d),
                OffLinePenaltyFactor: Math.Clamp(offLinePenaltyFactor, 1d, 1.35d)),
            MentalHooks: new RacecraftMentalHooks(
                ConfidencePositiveSignal: Math.Clamp(confidencePositive, 0d, 1d),
                ConfidenceNegativeSignal: Math.Clamp(confidenceNegative, 0d, 1d),
                PressureIncreaseSignal: Math.Clamp(pressureIncrease, 0d, 1d),
                PressureReliefSignal: Math.Clamp(pressureRelief, 0d, 1d),
                MoraleShiftSignal: Math.Clamp(moraleShift, -1d, 1d),
                RecoveryOpportunitySignal: Math.Clamp(recoveryOpportunity, 0d, 1d),
                IssueBurdenSignal: Math.Clamp(issueBurden, 0d, 1d)),
            ActorAdvantageSignal: Math.Clamp(actorAdvantage, 0d, 1d),
            OpponentAdvantageSignal: Math.Clamp(opponentAdvantage, 0d, 1d),
            EventIntensity: Math.Clamp(intensity, 0d, 1d),
            EventFailedCleanly: eventFailedCleanly,
            EventCausedMistakeExposureSpike: eventCausedMistakeExposureSpike,
            EventRequestsStateWriteBack: eventRequestsStateWriteBack);
    }

    private static double NormalizeRating(double value) => Math.Clamp((Math.Clamp(value, 1d, 99d) - 1d) / 98d, 0d, 1d);
}
