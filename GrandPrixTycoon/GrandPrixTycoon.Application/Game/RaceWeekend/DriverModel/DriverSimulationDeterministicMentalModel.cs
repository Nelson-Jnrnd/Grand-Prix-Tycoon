using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

internal static class DriverSimulationDeterministicMentalModel
{
    private const double RatingMin = 1d;
    private const double RatingMax = 99d;

    public static MentalRuntimeInfluenceOutputs BuildRuntimeInfluenceOutputs(
        DriverDerivationInput input,
        DriverDerivedOutputs sharedDerivedOutputs,
        MentalModelTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.MentalModel;
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(sharedDerivedOutputs);

        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var confidenceShock = Clamp01(input.DynamicState.ConfidenceState.RecentConfidenceShock);
        var pressure = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var pressureSpike = Clamp01(input.DynamicState.PressureState.PressureSpike);
        var recovery = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var composure = NormalizeRating(input.ProfileTruth.MentalDescriptors.ComposureBaseline);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var form = NormalizeRating(input.DynamicState.FormState.FormLevel);
        var familiarity = Average(
            NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity),
            NormalizeRating(input.FamiliarityState.CarFamiliarityState.CarFamiliarity),
            NormalizeRating(input.FamiliarityState.TeamFamiliarityState.TeamFamiliarity));
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var sessionSetupBurden = DriverSimulationDeterministicDryModel.ResolveSetupSessionBurden(
            input.SetupBalanceState,
            input.MinisectorContext.Phase);
        var issuePressure = DriverSimulationDeterministicDryModel.ResolveVehicleIssuePressure(
            input.VehiclePerformanceState,
            minisectorReliabilityStress: 0.06d,
            issueManagementQuality: DriverSimulationDeterministicDryModel.NormalizeDriverRating(
                sharedDerivedOutputs.RacecraftBase.IssueManagementQuality));
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        issuePressure = Clamp01(issuePressure + (issueBurden * 0.08d) + (sessionSetupBurden * 0.04d));
        var activeTriggerStress = input.MinisectorContext.EventTriggerType switch
        {
            DriverEventTriggerType.StartSequence => 0.12d,
            DriverEventTriggerType.RestartSequence => 0.10d,
            DriverEventTriggerType.OvertakeAttempt => 0.07d,
            DriverEventTriggerType.DefenseResponse => 0.08d,
            DriverEventTriggerType.TrafficInteraction => 0.05d,
            DriverEventTriggerType.IssueManagement => 0.09d,
            _ => 0d
        };
        var trafficStress = Clamp01(input.LapContext.TrafficDensity * 0.65d);
        var focusPressure = Clamp01(
            (pressure * 0.60d) +
            (pressureSpike * 0.25d) +
            activeTriggerStress +
            (sessionSetupBurden * 0.06d));
        var stableRecovery = Clamp01(
            (recovery * 0.34d) +
            (adaptation * 0.18d) +
            (form * 0.14d) +
            (familiarity * 0.14d) +
            ((1d - pressure) * 0.12d) +
            ((1d - confidenceShock) * 0.08d) +
            (setupConfidence * 0.04d) -
            (issueBurden * 0.05d));

        var deliveryRealization = Clamp(
            0.92d +
            (confidence * 0.06d) +
            (form * 0.03d) +
            (stableRecovery * 0.04d) -
            (focusPressure * 0.05d) -
            (issuePressure * 0.03d) -
            (sessionSetupBurden * 0.03d),
            0.82d,
            1.05d);
        var adaptationTrust = Clamp(
            0.88d +
            (adaptation * 0.07d) +
            (confidence * 0.04d) +
            (stableRecovery * 0.04d) -
            (confidenceShock * 0.06d) -
            (focusPressure * 0.04d) -
            (trafficStress * 0.02d) +
            (setupConfidence * 0.05d) -
            (sessionSetupBurden * 0.06d),
            0.78d,
            1.06d);
        var mistakeEscalation = Clamp(
            0.94d +
            (focusPressure * 0.10d) +
            (confidenceShock * 0.10d) +
            (issuePressure * 0.06d) -
            (composure * 0.08d) -
            (stableRecovery * 0.05d) +
            (sessionSetupBurden * 0.08d),
            0.84d,
            1.24d);
        var riskCompression = Clamp(
            1.01d +
            ((confidence - 0.5d) * 0.08d) -
            (focusPressure * 0.10d) -
            (issuePressure * 0.10d) -
            (trafficStress * 0.04d) +
            (pressureTolerance * 0.04d) +
            (setupConfidence * 0.03d) -
            (sessionSetupBurden * 0.03d),
            0.78d,
            1.05d);
        var optimalPressureBias = Clamp01(
            1d - Math.Abs(focusPressure - (0.42d + (pressureTolerance * 0.10d))) / 0.55d);
        var pressureExecution = Clamp(
            0.88d +
            (optimalPressureBias * 0.08d) +
            (pressureTolerance * 0.05d) +
            (composure * 0.03d) -
            (Math.Max(0d, focusPressure - 0.65d) * 0.16d) -
            (issuePressure * 0.03d),
            0.80d,
            1.04d);
        var recoveryMomentum = Clamp(
            0.86d +
            (stableRecovery * 0.12d) +
            (recovery * 0.05d) -
            (focusPressure * 0.06d) -
            (issuePressure * 0.04d) +
            (setupConfidence * 0.03d) -
            (issueBurden * 0.03d),
            0.78d,
            1.08d);

        return new MentalRuntimeInfluenceOutputs(
            DeliveryRealizationFactor: deliveryRealization,
            AdaptationTrustFactor: adaptationTrust,
            MistakeEscalationModifier: mistakeEscalation,
            RiskCompressionFactor: riskCompression,
            PressureExecutionModifier: pressureExecution,
            RecoveryMomentumFactor: recoveryMomentum);
    }

    public static MentalStateTransitionInput BuildTransitionInput(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        DriverImmediateConsequenceOutput immediateConsequenceOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput,
        MentalModelTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.MentalModel;
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(immediateConsequenceOutput);
        ArgumentNullException.ThrowIfNull(racecraftResolutionOutput);

        var triggerType = ResolveTriggerType(input, wetWeatherBehaviorOutput, racecraftResolutionOutput, tuning);
        var competitivePressureContext = BuildCompetitivePressureContext(request, input, racecraftResolutionOutput);
        var cadenceContext = request.MentalCadenceContext ?? new MentalCadenceContext(
            MentalCadenceBoundary.MinisectorSample,
            SessionSequence: 0,
            LapNumber: request.LapContext.LapNumber,
            MinisectorIndex: request.MinisectorIndex,
            IsFinalMinisectorOfLap: false,
            IsSessionBoundary: false,
            IsWeekendBoundary: false);

        return new MentalStateTransitionInput(
            triggerType,
            cadenceContext,
            input.ProfileTruth,
            input.DynamicState,
            input.FamiliarityState,
            input.RelationshipState,
            finalDerivedOutputs,
            wetWeatherBehaviorOutput.MentalHooks,
            racecraftResolutionOutput.MentalHooks,
            immediateConsequenceOutput.PerformanceSummary,
            competitivePressureContext,
            LapSummary: null,
            SessionSummary: null,
            WeekendSummary: null);
    }

    public static SimulationEntrant ApplyBoundaryCommit(
        SimulationEntrant entrant,
        MentalTransitionTriggerType triggerType,
        MentalCadenceContext cadenceContext,
        LapMentalSummary? lapSummary,
        SessionMentalSummary? sessionSummary,
        WeekendMentalSummary? weekendSummary)
    {
        ArgumentNullException.ThrowIfNull(entrant);

        var transitionInput = BuildBoundaryTransitionInput(
            entrant.DriverFoundation,
            triggerType,
            cadenceContext,
            lapSummary,
            sessionSummary,
            weekendSummary);
        var transitionOutput = ProcessTransition(transitionInput);
        var updatedDriver = entrant.DriverFoundation.Driver with
        {
            DynamicState = transitionOutput.UpdatedDynamicState,
            RelationshipState = transitionOutput.UpdatedRelationshipState
        };

        return entrant.WithDriverFoundation(
            entrant.DriverFoundation.WithDriver(updatedDriver));
    }

    public static MentalStateTransitionOutput ProcessTransition(MentalStateTransitionInput input, MentalModelTuning? tuning = null)
    {
        tuning ??= Step8DriverModelTuningDefaults.Current.MentalModel;
        ArgumentNullException.ThrowIfNull(input);

        var signalSet = BuildSignalSet(input);
        var updatedPressureState = UpdatePressureState(input, signalSet, tuning);
        var updatedConfidenceState = UpdateConfidenceState(input, signalSet, updatedPressureState, tuning);
        var updatedFormState = UpdateFormState(input, signalSet, tuning);
        var updatedMoraleState = UpdateMoraleState(input, signalSet);
        var updatedDynamicState = input.DynamicState with
        {
            ConfidenceState = updatedConfidenceState,
            PressureState = updatedPressureState,
            FormState = updatedFormState,
            MoraleState = updatedMoraleState,
            AvailabilityState = UpdateAvailabilityState(input, updatedPressureState)
        };
        var updatedRelationshipState = UpdateRelationshipState(input, signalSet);
        var runtimeInfluenceOutputs = BuildRuntimeInfluenceOutputsFromUpdatedState(input, updatedDynamicState, updatedRelationshipState, signalSet);
        var cooperationOutputs = BuildCooperationAndObedienceOutputs(
            input.ProfileTruth,
            updatedDynamicState,
            updatedRelationshipState);
        var commitTrace = new MentalCommitTrace(
            input.CadenceContext,
            AppliedImmediateCommit: input.CadenceContext.Boundary == MentalCadenceBoundary.MinisectorSample,
            AppliedBoundaryCommit: input.CadenceContext.Boundary != MentalCadenceBoundary.MinisectorSample,
            input.LapSummary,
            input.SessionSummary,
            input.WeekendSummary);

        return new MentalStateTransitionOutput(
            updatedDynamicState,
            updatedRelationshipState,
            runtimeInfluenceOutputs,
            cooperationOutputs,
            signalSet,
            commitTrace);
    }

    private static MentalTransitionTriggerType ResolveTriggerType(
        DriverDerivationInput input,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput,
        MentalModelTuning tuning)
    {
        if (racecraftResolutionOutput.EventType != RacecraftEventType.TrafficInteraction ||
            racecraftResolutionOutput.OutcomeState != RacecraftOutcomeState.NoResolution)
        {
            return MentalTransitionTriggerType.RacecraftEventOutcome;
        }

        if (input.VehiclePerformanceState.HasActiveIssue && input.VehiclePerformanceState.IssueSeverity >= tuning.TriggerReliabilityIssueThreshold)
        {
            return MentalTransitionTriggerType.ReliabilityIssueSample;
        }

        if (wetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor >= tuning.TriggerWetApplicabilityThreshold ||
            wetWeatherBehaviorOutput.MentalHooks.PressureIncreaseSignal >= tuning.TriggerWetPressureThreshold)
        {
            return MentalTransitionTriggerType.WetStressSample;
        }

        return MentalTransitionTriggerType.MinisectorSample;
    }

    private static CompetitivePressureContext BuildCompetitivePressureContext(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        RacecraftEventResolutionOutput racecraftResolutionOutput)
    {
        var eventContext = request.EventContext;
        var raceOrderContext = eventContext?.RaceOrderContext;
        var battleContext = eventContext?.LocalBattleContext;
        var continuity = eventContext?.ContinuityContext;
        var setupConfidence = DriverSimulationDeterministicDryModel.ResolveSetupConfidence(input.SetupBalanceState);
        var issueBurden = DriverSimulationDeterministicDryModel.ResolveIssueContextBurden(
            input.VehiclePerformanceState,
            input.DrivingIntentContext);
        var confidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var form = NormalizeRating(input.DynamicState.FormState.FormLevel);

        return new CompetitivePressureContext(
            ChampionshipStakesSignal: Clamp01(
                (input.SessionContext.DrivingMode == SessionDrivingMode.Race ? 0.28d : 0.12d) +
                (Math.Max(0d, 0.55d - setupConfidence) * 0.12d) +
                (Math.Max(0d, issueBurden - 0.28d) * 0.10d) +
                (Math.Max(0d, 0.48d - form) * 0.08d)),
            PositionThreatSignal: Clamp01(
                (raceOrderContext is null ? 0d : (1.2d - raceOrderContext.GapBackSeconds) / 1.2d) +
                (racecraftResolutionOutput.OpponentAdvantageSignal * 0.35d) +
                (Math.Max(0d, 0.55d - setupConfidence) * 0.10d) +
                (issueBurden * 0.12d)),
            StartOrRestartIntensitySignal: input.MinisectorContext.EventTriggerType is DriverEventTriggerType.StartSequence or DriverEventTriggerType.RestartSequence
                ? Clamp01(0.72d + ((continuity?.BattleIntensityCarryover ?? 0d) * 0.10d))
                : Clamp01((continuity?.BattleIntensityCarryover ?? 0d) * 0.08d),
            WetUncertaintyCarrySignal: Clamp01(
                input.WeatherTrackState.SurfaceWetnessFraction +
                ((1d - input.WeatherTrackState.VisibilityFraction) * 0.60d) +
                (Math.Max(0d, 0.55d - setupConfidence) * input.WeatherTrackState.SurfaceWetnessFraction * 0.18d) +
                (Math.Max(0d, 0.5d - confidence) * 0.08d)),
            IssueSeveritySignal: input.VehiclePerformanceState.HasActiveIssue
                ? Clamp01(input.VehiclePerformanceState.IssueSeverity + (issueBurden * 0.20d))
                : Clamp01(issueBurden * 0.30d),
            TrafficCompressionSignal: Clamp01(
                (input.LapContext.TrafficDensity * 0.65d) +
                ((battleContext?.CongestionSeverity ?? 0d) * 0.35d) +
                ((continuity?.BattleIntensityCarryover ?? 0d) * 0.12d) +
                (input.DrivingIntentContext.PreservationIntent * 0.06d)));
    }

    private static MentalTransitionSignalSet BuildSignalSet(MentalStateTransitionInput input)
    {
        var familiarity = Average(
            NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity),
            NormalizeRating(input.FamiliarityState.CarFamiliarityState.CarFamiliarity),
            NormalizeRating(input.FamiliarityState.TeamFamiliarityState.TeamFamiliarity));
        var recovery = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var discipline = NormalizeRating(input.ProfileTruth.MentalDescriptors.DisciplineBaseline);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var confidencePositive = Clamp01(
            (input.PerformanceSummary.ExecutionCleanlinessSignal * 0.24d) +
            (input.PerformanceSummary.AdaptationSuccessSignal * 0.28d) +
            (input.PerformanceSummary.RhythmStabilitySignal * 0.20d) +
            (Math.Max(0d, input.PerformanceSummary.ResultVsExpectationSignal) * 0.12d) +
            (input.RacecraftMentalHooks.ConfidencePositiveSignal * 0.16d) +
            (input.RacecraftMentalHooks.RecoveryOpportunitySignal * 0.08d));
        var confidenceNegative = Clamp01(
            (input.PerformanceSummary.ExecutionErrorLoad * 0.20d) +
            (input.PerformanceSummary.MajorMistakeShockSignal * 0.34d) +
            (input.WetMentalHooks.ConfidenceStrainSignal * 0.16d) +
            (input.RacecraftMentalHooks.ConfidenceNegativeSignal * 0.18d) +
            (input.PerformanceSummary.IssueManagementBurdenSignal * 0.12d) +
            ((1d - familiarity) * 0.08d));
        var pressureIncrease = Clamp01(
            (input.WetMentalHooks.PressureIncreaseSignal * 0.24d) +
            (input.RacecraftMentalHooks.PressureIncreaseSignal * 0.20d) +
            (input.CompetitivePressureContext.PositionThreatSignal * 0.12d) +
            (input.CompetitivePressureContext.StartOrRestartIntensitySignal * 0.16d) +
            (input.CompetitivePressureContext.WetUncertaintyCarrySignal * 0.10d) +
            (input.CompetitivePressureContext.IssueSeveritySignal * 0.10d) +
            (input.CompetitivePressureContext.TrafficCompressionSignal * 0.08d) +
            (input.PerformanceSummary.ExecutionErrorLoad * 0.10d));
        var pressureRelief = Clamp01(
            (input.WetMentalHooks.AdaptationReliefSignal * 0.22d) +
            (input.RacecraftMentalHooks.PressureReliefSignal * 0.20d) +
            (input.PerformanceSummary.AdaptationSuccessSignal * 0.22d) +
            (input.PerformanceSummary.RhythmStabilitySignal * 0.18d) +
            (input.RacecraftMentalHooks.RecoveryOpportunitySignal * 0.10d) +
            (recovery * 0.08d));
        var moralePositive = Clamp01(
            (Math.Max(0d, input.PerformanceSummary.ResultVsExpectationSignal) * 0.26d) +
            (Math.Max(0d, input.RacecraftMentalHooks.MoraleShiftSignal) * 0.24d) +
            (input.PerformanceSummary.RhythmStabilitySignal * 0.10d));
        var moraleNegative = Clamp01(
            (Math.Max(0d, -input.PerformanceSummary.ResultVsExpectationSignal) * 0.28d) +
            (Math.Max(0d, -input.RacecraftMentalHooks.MoraleShiftSignal) * 0.22d) +
            (input.PerformanceSummary.MajorMistakeShockSignal * 0.08d) +
            (input.PerformanceSummary.IssueManagementBurdenSignal * 0.06d));
        var recoveryOpportunity = Clamp01(
            (input.PerformanceSummary.RhythmStabilitySignal * 0.24d) +
            (input.PerformanceSummary.AdaptationSuccessSignal * 0.18d) +
            (input.RacecraftMentalHooks.RecoveryOpportunitySignal * 0.18d) +
            (input.WetMentalHooks.AdaptationReliefSignal * 0.12d) +
            (recovery * 0.16d) +
            (discipline * 0.12d) -
            (input.CompetitivePressureContext.IssueSeveritySignal * 0.08d));
        var baseSignals = new MentalTransitionSignalSet(
            ConfidencePositiveSignal: confidencePositive,
            ConfidenceNegativeSignal: confidenceNegative,
            MoralePositiveSignal: moralePositive,
            MoraleNegativeSignal: moraleNegative,
            PressureIncreaseSignal: pressureIncrease,
            PressureReliefSignal: pressureRelief,
            RecoveryOpportunitySignal: recoveryOpportunity,
            CooperationStrainSignal: Clamp01(
                (input.PerformanceSummary.ExecutionErrorLoad * 0.08d) +
                (input.CompetitivePressureContext.IssueSeveritySignal * 0.08d) +
                ((1d - pressureTolerance) * 0.06d)),
            CooperationSupportSignal: Clamp01(
                (input.PerformanceSummary.AdaptationSuccessSignal * 0.08d) +
                (input.PerformanceSummary.RhythmStabilitySignal * 0.08d)));

        var aggregateInputs = ResolveAggregateInputs(input);
        if (aggregateInputs is null)
        {
            return ScaleSignalsForCadence(baseSignals, input);
        }

        var divisor = Math.Max(1, aggregateInputs.MinisectorSamples);
        var averagedSignals = AverageSignals(aggregateInputs.SignalTotals, divisor);
        var averagedPerformance = AveragePerformance(aggregateInputs.PerformanceTotals, divisor);
        var boundaryFactor = input.CadenceContext.Boundary switch
        {
            MentalCadenceBoundary.LapBoundary => 0.42d,
            MentalCadenceBoundary.SessionBoundary => 0.68d,
            MentalCadenceBoundary.WeekendBoundary => 0.56d,
            _ => 0d
        };

        var combined = new MentalTransitionSignalSet(
            ConfidencePositiveSignal: Clamp01(baseSignals.ConfidencePositiveSignal + (averagedSignals.ConfidencePositiveSignal * boundaryFactor) + (Math.Max(0d, aggregateInputs.RoutineTrendLoad) / divisor * 0.06d)),
            ConfidenceNegativeSignal: Clamp01(baseSignals.ConfidenceNegativeSignal + (averagedSignals.ConfidenceNegativeSignal * boundaryFactor) + ((aggregateInputs.AcuteShockLoad / divisor) * 0.04d)),
            MoralePositiveSignal: Clamp01(baseSignals.MoralePositiveSignal + (averagedSignals.MoralePositiveSignal * boundaryFactor) + (Math.Max(0d, averagedPerformance.ResultVsExpectationSignal) * 0.10d)),
            MoraleNegativeSignal: Clamp01(baseSignals.MoraleNegativeSignal + (averagedSignals.MoraleNegativeSignal * boundaryFactor) + (Math.Max(0d, -averagedPerformance.ResultVsExpectationSignal) * 0.10d)),
            PressureIncreaseSignal: Clamp01(baseSignals.PressureIncreaseSignal + (averagedSignals.PressureIncreaseSignal * boundaryFactor) + ((aggregateInputs.BattleSamples / (double)divisor) * 0.08d)),
            PressureReliefSignal: Clamp01(baseSignals.PressureReliefSignal + (averagedSignals.PressureReliefSignal * boundaryFactor) + (averagedSignals.RecoveryOpportunitySignal * 0.08d)),
            RecoveryOpportunitySignal: Clamp01(baseSignals.RecoveryOpportunitySignal + (averagedSignals.RecoveryOpportunitySignal * boundaryFactor) + (Math.Max(0d, aggregateInputs.RoutineTrendLoad) / divisor * 0.04d)),
            CooperationStrainSignal: Clamp01(baseSignals.CooperationStrainSignal + (averagedSignals.CooperationStrainSignal * boundaryFactor) + ((aggregateInputs.IssueSamples / (double)divisor) * 0.05d)),
            CooperationSupportSignal: Clamp01(baseSignals.CooperationSupportSignal + (averagedSignals.CooperationSupportSignal * boundaryFactor)));

        return ScaleSignalsForCadence(combined, input);
    }

    private static PressureState UpdatePressureState(
        MentalStateTransitionInput input,
        MentalTransitionSignalSet signalSet,
        MentalModelTuning tuning)
    {
        var currentLoad = NormalizeRating(input.DynamicState.PressureState.PressureLoad);
        var pressureTolerance = NormalizeRating(input.ProfileTruth.MentalDescriptors.PressureToleranceBaseline);
        var recovery = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var cadenceFactor = ResolveCadenceFactor(input, immediateFactor: tuning.ImmediatePressureCadence, lapFactor: tuning.LapPressureCadence, sessionFactor: tuning.SessionPressureCadence, weekendFactor: tuning.WeekendPressureCadence);
        var netIncrease = (signalSet.PressureIncreaseSignal * (0.65d + ((1d - pressureTolerance) * 0.20d))) -
                          (signalSet.PressureReliefSignal * (0.50d + (recovery * 0.18d)));
        var updatedLoad = Clamp01(currentLoad + (netIncrease * 0.24d * cadenceFactor));
        var updatedSpike = Clamp01(
            (input.DynamicState.PressureState.PressureSpike * 0.55d) +
            (signalSet.PressureIncreaseSignal * 0.38d * cadenceFactor) -
            (signalSet.PressureReliefSignal * 0.22d * cadenceFactor));
        var updatedErrorBurden = Clamp01(
            (input.DynamicState.PressureState.RecentErrorBurden * 0.62d) +
            (input.PerformanceSummary.ExecutionErrorLoad * 0.22d * cadenceFactor) +
            (input.PerformanceSummary.MajorMistakeShockSignal * 0.24d * cadenceFactor) -
            (signalSet.RecoveryOpportunitySignal * 0.10d * cadenceFactor));

        return new PressureState(
            PressureLoad: ScaleRating(updatedLoad),
            PressureSpike: updatedSpike,
            RecentErrorBurden: updatedErrorBurden);
    }

    private static ConfidenceState UpdateConfidenceState(
        MentalStateTransitionInput input,
        MentalTransitionSignalSet signalSet,
        PressureState updatedPressureState,
        MentalModelTuning tuning)
    {
        var currentConfidence = NormalizeRating(input.DynamicState.ConfidenceState.ConfidenceLevel);
        var recovery = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var adaptation = NormalizeRating(input.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var familiarity = Average(
            NormalizeRating(input.FamiliarityState.TrackFamiliarityState.TrackFamiliarity),
            NormalizeRating(input.FamiliarityState.CarFamiliarityState.CurrentVehicleConfidence),
            NormalizeRating(input.FamiliarityState.TeamFamiliarityState.OperationalTrust));
        var shockBias = Clamp01(
            signalSet.ConfidenceNegativeSignal * (0.80d + ((1d - familiarity) * 0.25d)));
        var rebuildBias = Clamp01(
            signalSet.ConfidencePositiveSignal * (0.58d + (recovery * 0.22d) + (adaptation * 0.12d)));
        var pressureOverflow = Math.Max(0d, NormalizeRating(updatedPressureState.PressureLoad) - 0.62d);
        var cadenceFactor = ResolveCadenceFactor(input, immediateFactor: tuning.ImmediateConfidenceCadence, lapFactor: tuning.LapConfidenceCadence, sessionFactor: tuning.SessionConfidenceCadence, weekendFactor: tuning.WeekendConfidenceCadence);
        var updatedConfidence = Clamp01(
            currentConfidence -
            (shockBias * 0.22d * cadenceFactor) -
            (pressureOverflow * 0.08d * cadenceFactor) +
            (rebuildBias * 0.14d * cadenceFactor) +
            (signalSet.RecoveryOpportunitySignal * (0.06d + (recovery * 0.04d)) * cadenceFactor));
        var updatedShock = Clamp01(
            (input.DynamicState.ConfidenceState.RecentConfidenceShock * 0.58d) +
            (input.PerformanceSummary.MajorMistakeShockSignal * 0.26d * cadenceFactor) +
            (signalSet.ConfidenceNegativeSignal * 0.20d * cadenceFactor) -
            (signalSet.RecoveryOpportunitySignal * 0.14d * cadenceFactor));
        var trend = Clamp(
            ((updatedConfidence - currentConfidence) * 35d) +
            ((signalSet.ConfidencePositiveSignal - signalSet.ConfidenceNegativeSignal) * 6d),
            -12d,
            12d);
        var recoveryBias = Clamp(
            input.DynamicState.ConfidenceState.ConfidenceRecoveryBias +
            ((signalSet.RecoveryOpportunitySignal - signalSet.ConfidenceNegativeSignal) * 3d),
            0d,
            99d);

        return new ConfidenceState(
            ConfidenceLevel: ScaleRating(updatedConfidence),
            ConfidenceTrend: trend,
            ConfidenceRecoveryBias: recoveryBias,
            RecentConfidenceShock: updatedShock);
    }

    private static FormState UpdateFormState(
        MentalStateTransitionInput input,
        MentalTransitionSignalSet signalSet,
        MentalModelTuning tuning)
    {
        var currentForm = NormalizeRating(input.DynamicState.FormState.FormLevel);
        var cadenceFactor = ResolveCadenceFactor(input, immediateFactor: tuning.ImmediateFormCadence, lapFactor: tuning.LapFormCadence, sessionFactor: tuning.SessionFormCadence, weekendFactor: tuning.WeekendFormCadence);
        var rhythmBlend =
            (input.PerformanceSummary.RhythmStabilitySignal * 0.44d) +
            (input.PerformanceSummary.ExecutionCleanlinessSignal * 0.22d) +
            (signalSet.RecoveryOpportunitySignal * 0.18d) -
            (input.PerformanceSummary.ExecutionErrorLoad * 0.26d);
        var updatedForm = Clamp01(currentForm + (rhythmBlend * 0.10d * cadenceFactor));

        return new FormState(
            FormLevel: ScaleRating(updatedForm),
            FormTrend: Clamp((updatedForm - currentForm) * 25d, -9d, 9d));
    }

    private static MoraleState UpdateMoraleState(
        MentalStateTransitionInput input,
        MentalTransitionSignalSet signalSet)
    {
        var currentMorale = NormalizeRating(input.DynamicState.MoraleState.MoraleLevel);
        var cadenceAllowsVisibleMoraleMovement =
            input.CadenceContext.Boundary is MentalCadenceBoundary.SessionBoundary or MentalCadenceBoundary.WeekendBoundary ||
            input.TriggerType is MentalTransitionTriggerType.RacecraftEventOutcome or MentalTransitionTriggerType.ReliabilityIssueSample;
        var moraleFactor = input.CadenceContext.Boundary switch
        {
            MentalCadenceBoundary.SessionBoundary => 0.08d,
            MentalCadenceBoundary.WeekendBoundary => 0.10d,
            _ when cadenceAllowsVisibleMoraleMovement => 0.03d,
            _ => 0.005d
        };
        var moraleDelta = (signalSet.MoralePositiveSignal - signalSet.MoraleNegativeSignal) * moraleFactor;
        var updatedMorale = Clamp01(currentMorale + moraleDelta);

        return new MoraleState(
            MoraleLevel: ScaleRating(updatedMorale),
            MoraleTrend: Clamp((updatedMorale - currentMorale) * 18d, -6d, 6d),
            TeamSatisfaction: Clamp(
                input.DynamicState.MoraleState.TeamSatisfaction +
                ((signalSet.CooperationSupportSignal - signalSet.CooperationStrainSignal) * 1.5d),
                0d,
                99d),
            RoleSecurityFeeling: Clamp(
                input.DynamicState.MoraleState.RoleSecurityFeeling +
                ((signalSet.MoralePositiveSignal - signalSet.MoraleNegativeSignal) * 1.4d),
                0d,
                99d));
    }

    private static AvailabilityState UpdateAvailabilityState(
        MentalStateTransitionInput input,
        PressureState updatedPressureState)
    {
        var cadenceFactor = ResolveCadenceFactor(input, immediateFactor: 0.45d, lapFactor: 0.90d, sessionFactor: 1.05d, weekendFactor: 0.75d);
        return input.DynamicState.AvailabilityState with
        {
            StressAccumulation = Clamp(
                input.DynamicState.AvailabilityState.StressAccumulation +
                (updatedPressureState.PressureSpike * 1.1d * cadenceFactor) +
                (input.PerformanceSummary.IssueManagementBurdenSignal * 1.8d * cadenceFactor) -
                (input.PerformanceSummary.RhythmStabilitySignal * 0.6d * cadenceFactor),
                0d,
                99d)
        };
    }

    private static DriverRelationshipState UpdateRelationshipState(
        MentalStateTransitionInput input,
        MentalTransitionSignalSet signalSet)
    {
        if (input.RelationshipState.Relationships.Count == 0)
        {
            return input.RelationshipState;
        }

        var relationshipFactor = input.CadenceContext.Boundary switch
        {
            MentalCadenceBoundary.SessionBoundary => 0.90d,
            MentalCadenceBoundary.WeekendBoundary => 1.10d,
            _ when input.TriggerType is MentalTransitionTriggerType.RacecraftEventOutcome or MentalTransitionTriggerType.ReliabilityIssueSample => 0.35d,
            _ => 0.08d
        };

        var updates = input.RelationshipState.Relationships.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                if (pair.Key.TargetRole != RelationshipTargetRole.RaceEngineer)
                {
                    return pair.Value;
                }

                var supportDelta = (signalSet.CooperationSupportSignal - signalSet.CooperationStrainSignal) * 1.8d * relationshipFactor;
                var stabilityDelta = (signalSet.RecoveryOpportunitySignal - signalSet.ConfidenceNegativeSignal) * 1.2d * relationshipFactor;
                return pair.Value with
                {
                    Trust = Clamp(pair.Value.Trust + (supportDelta * 0.50d), 0d, 99d),
                    CommunicationQuality = Clamp(pair.Value.CommunicationQuality + (supportDelta * 0.65d), 0d, 99d),
                    SupportFeeling = Clamp(pair.Value.SupportFeeling + supportDelta, 0d, 99d),
                    Stability = Clamp(pair.Value.Stability + stabilityDelta, 0d, 99d),
                    Resentment = Clamp(pair.Value.Resentment + (signalSet.CooperationStrainSignal * 0.50d) - (signalSet.CooperationSupportSignal * 0.35d), 0d, 99d)
                };
            });

        return input.RelationshipState with { Relationships = updates };
    }

    private static MentalRuntimeInfluenceOutputs BuildRuntimeInfluenceOutputsFromUpdatedState(
        MentalStateTransitionInput input,
        DriverDynamicState updatedDynamicState,
        DriverRelationshipState updatedRelationshipState,
        MentalTransitionSignalSet signalSet)
    {
        var updatedDerivationInput = new DriverDerivationInput(
            input.ProfileTruth,
            updatedDynamicState,
            input.FamiliarityState,
            updatedRelationshipState,
            new VehiclePerformanceState(1d, 1d, 1d),
            DriverSimulationNeutralDefaults.BuildNeutralSetupBalanceState(),
            DriverSimulationNeutralDefaults.BuildNeutralTireState(),
            DriverSimulationNeutralDefaults.BuildNeutralTireCompound(),
            DriverSimulationNeutralDefaults.BuildNeutralWeatherTrackState(),
            DriverSimulationNeutralDefaults.BuildNeutralSessionContext("Mental Runtime", null, null),
            new LapContext(1),
            new MinisectorContext(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0d, 0d, 0),
            DriverSimulationNeutralDefaults.BuildNeutralDrivingIntent());

        var baseOutputs = BuildRuntimeInfluenceOutputs(updatedDerivationInput, input.BaseDriverOutputs, Step8DriverModelTuningDefaults.Current.MentalModel);
        return baseOutputs with
        {
            RecoveryMomentumFactor = Clamp(baseOutputs.RecoveryMomentumFactor + (signalSet.RecoveryOpportunitySignal * 0.04d), 0.78d, 1.10d),
            RiskCompressionFactor = Clamp(baseOutputs.RiskCompressionFactor - (signalSet.PressureIncreaseSignal * 0.03d), 0.75d, 1.05d)
        };
    }

    private static MentalStateTransitionInput BuildBoundaryTransitionInput(
        DriverSimulationFoundation foundation,
        MentalTransitionTriggerType triggerType,
        MentalCadenceContext cadenceContext,
        LapMentalSummary? lapSummary,
        SessionMentalSummary? sessionSummary,
        WeekendMentalSummary? weekendSummary)
    {
        return new MentalStateTransitionInput(
            triggerType,
            cadenceContext,
            foundation.Driver.ProfileTruth,
            foundation.Driver.DynamicState,
            foundation.Driver.FamiliarityState,
            foundation.Driver.RelationshipState,
            DriverSimulationNeutralDefaults.BuildNeutralDerivedOutputs(),
            new WetMentalHooks(0d, 0d, 0d, 0d),
            new RacecraftMentalHooks(0d, 0d, 0d, 0d, 0d, 0d, 0d),
            DriverSimulationNeutralDefaults.BuildNeutralMentalPerformanceSummary(),
            DriverSimulationNeutralDefaults.BuildNeutralCompetitivePressureContext(),
            lapSummary,
            sessionSummary,
            weekendSummary);
    }

    private static MentalAggregateInputs? ResolveAggregateInputs(MentalStateTransitionInput input) =>
        input.CadenceContext.Boundary switch
        {
            MentalCadenceBoundary.LapBoundary => input.LapSummary?.AggregateInputs,
            MentalCadenceBoundary.SessionBoundary => input.SessionSummary?.AggregateInputs,
            MentalCadenceBoundary.WeekendBoundary => input.WeekendSummary?.AggregateInputs,
            _ => null
        };

    private static MentalTransitionSignalSet AverageSignals(MentalTransitionSignalSet signals, int divisor) =>
        new(
            signals.ConfidencePositiveSignal / divisor,
            signals.ConfidenceNegativeSignal / divisor,
            signals.MoralePositiveSignal / divisor,
            signals.MoraleNegativeSignal / divisor,
            signals.PressureIncreaseSignal / divisor,
            signals.PressureReliefSignal / divisor,
            signals.RecoveryOpportunitySignal / divisor,
            signals.CooperationStrainSignal / divisor,
            signals.CooperationSupportSignal / divisor);

    private static MentalPerformanceSummary AveragePerformance(MentalPerformanceSummary performance, int divisor) =>
        new(
            performance.ExecutionCleanlinessSignal / divisor,
            performance.ExecutionErrorLoad / divisor,
            performance.MajorMistakeShockSignal / divisor,
            performance.AdaptationSuccessSignal / divisor,
            performance.RhythmStabilitySignal / divisor,
            performance.ResultVsExpectationSignal / divisor,
            performance.IssueManagementBurdenSignal / divisor);

    private static MentalTransitionSignalSet ScaleSignalsForCadence(
        MentalTransitionSignalSet signals,
        MentalStateTransitionInput input)
    {
        if (input.CadenceContext.Boundary != MentalCadenceBoundary.MinisectorSample)
        {
            return signals;
        }

        var immediateFactor = input.TriggerType switch
        {
            MentalTransitionTriggerType.RacecraftEventOutcome => 0.90d,
            MentalTransitionTriggerType.ReliabilityIssueSample => 0.82d,
            MentalTransitionTriggerType.WetStressSample => 0.62d,
            _ => 0.36d
        };
        return new MentalTransitionSignalSet(
            ConfidencePositiveSignal: Clamp01(signals.ConfidencePositiveSignal * immediateFactor),
            ConfidenceNegativeSignal: Clamp01(signals.ConfidenceNegativeSignal * immediateFactor),
            MoralePositiveSignal: Clamp01(signals.MoralePositiveSignal * 0.20d),
            MoraleNegativeSignal: Clamp01(signals.MoraleNegativeSignal * 0.20d),
            PressureIncreaseSignal: Clamp01(signals.PressureIncreaseSignal * immediateFactor),
            PressureReliefSignal: Clamp01(signals.PressureReliefSignal * immediateFactor),
            RecoveryOpportunitySignal: Clamp01(signals.RecoveryOpportunitySignal * Math.Max(0.28d, immediateFactor)),
            CooperationStrainSignal: Clamp01(signals.CooperationStrainSignal * 0.30d),
            CooperationSupportSignal: Clamp01(signals.CooperationSupportSignal * 0.30d));
    }

    private static double ResolveCadenceFactor(
        MentalStateTransitionInput input,
        double immediateFactor,
        double lapFactor,
        double sessionFactor,
        double weekendFactor) =>
        input.CadenceContext.Boundary switch
        {
            MentalCadenceBoundary.LapBoundary => lapFactor,
            MentalCadenceBoundary.SessionBoundary => sessionFactor,
            MentalCadenceBoundary.WeekendBoundary => weekendFactor,
            _ => input.TriggerType switch
            {
                MentalTransitionTriggerType.RacecraftEventOutcome => Math.Max(immediateFactor, 0.80d),
                MentalTransitionTriggerType.ReliabilityIssueSample => Math.Max(immediateFactor, 0.72d),
                MentalTransitionTriggerType.WetStressSample => Math.Max(immediateFactor, 0.52d),
                _ => immediateFactor
            }
        };

    private static CooperationAndObedienceOutputs BuildCooperationAndObedienceOutputs(
        DriverProfileTruth profileTruth,
        DriverDynamicState dynamicState,
        DriverRelationshipState relationshipState)
    {
        var cooperation = NormalizeRating(profileTruth.MentalDescriptors.CooperationBaseline);
        var pressure = NormalizeRating(dynamicState.PressureState.PressureLoad);
        var morale = NormalizeRating(dynamicState.MoraleState.MoraleLevel);
        var engineerRelationship = relationshipState.Relationships
            .Where(x => x.Key.TargetRole == RelationshipTargetRole.RaceEngineer)
            .Select(x => x.Value)
            .DefaultIfEmpty(new DirectionalRelationshipRecord(55d, 55d, 55d, 55d, 0d, 55d, 55d))
            .First();
        var trust = NormalizeRating(engineerRelationship.Trust);
        var communication = NormalizeRating(engineerRelationship.CommunicationQuality);
        var support = NormalizeRating(engineerRelationship.SupportFeeling);
        var obedience = NormalizeRating(engineerRelationship.ObedienceAlignment);

        return new CooperationAndObedienceOutputs(
            CooperationQuality: Clamp(0.86d + (cooperation * 0.10d) + (support * 0.04d) - (pressure * 0.04d), 0.78d, 1.04d),
            ObedienceQuality: Clamp(0.84d + (obedience * 0.10d) + (trust * 0.04d) + (morale * 0.03d) - (pressure * 0.05d), 0.76d, 1.05d),
            CommunicationQuality: Clamp(0.84d + (communication * 0.11d) + (support * 0.03d) - (pressure * 0.04d), 0.76d, 1.05d));
    }

    private static double NormalizeRating(double value) =>
        Clamp01((Math.Clamp(value, RatingMin, RatingMax) - RatingMin) / (RatingMax - RatingMin));

    private static double ScaleRating(double value) =>
        Math.Clamp(RatingMin + (Clamp01(value) * (RatingMax - RatingMin)), 0d, 99d);

    private static double Average(params double[] values) => values.Length == 0 ? 0d : values.Average();

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

    private static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
}
