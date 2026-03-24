using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

internal sealed class DriverMentalLifecycleCoordinator
{
    private readonly MentalLifecycleTuning _tuning = Step8DriverModelTuningDefaults.Current.MentalLifecycle;
    private readonly string _sessionName;
    private readonly SessionDrivingMode _drivingMode;
    private readonly int _sessionSequence;
    private readonly List<LapMentalSummary> _lapSummaries = [];
    private MentalAggregateAccumulator _lapAccumulator = MentalAggregateAccumulator.Empty;

    public DriverMentalLifecycleCoordinator(
        string sessionName,
        SessionDrivingMode drivingMode,
        int sessionSequence)
    {
        _sessionName = sessionName;
        _drivingMode = drivingMode;
        _sessionSequence = sessionSequence;
    }

    public MentalCadenceContext BuildMinisectorCadenceContext(
        LapContext lapContext,
        int minisectorIndex,
        bool isFinalMinisectorOfLap,
        bool isSessionBoundary = false,
        bool isWeekendBoundary = false) =>
        new(
            MentalCadenceBoundary.MinisectorSample,
            _sessionSequence,
            lapContext.LapNumber,
            minisectorIndex,
            isFinalMinisectorOfLap,
            isSessionBoundary,
            isWeekendBoundary);

    public DriverMinisectorExecutionResult CaptureMinisectorResult(DriverMinisectorExecutionResult result)
    {
        _lapAccumulator = _lapAccumulator.Accumulate(result, _tuning);
        return result with
        {
            LapMentalSummary = _lapAccumulator.ToLapSummary(result.MentalCadenceContext?.LapNumber ?? 1),
            RacecraftContinuityContext = result.RacecraftContinuityContext ?? result.RacecraftEvaluation.EventContext?.ContinuityContext
        };
    }

    public BoundaryMentalCommitResult CommitLapBoundary(SimulationEntrant entrant, int lapNumber)
    {
        var lapSummary = _lapAccumulator.ToLapSummary(lapNumber);
        _lapSummaries.Add(lapSummary);

        var updatedEntrant = DriverSimulationDeterministicMentalModel.ApplyBoundaryCommit(
            entrant,
            triggerType: MentalTransitionTriggerType.LapSummary,
            cadenceContext: new MentalCadenceContext(
                MentalCadenceBoundary.LapBoundary,
                _sessionSequence,
                lapNumber,
                MinisectorIndex: -1,
                IsFinalMinisectorOfLap: true,
                IsSessionBoundary: false,
                IsWeekendBoundary: false),
            lapSummary,
            sessionSummary: null,
            weekendSummary: null);

        _lapAccumulator = MentalAggregateAccumulator.Empty;
        return new BoundaryMentalCommitResult(updatedEntrant, lapSummary, null, null);
    }

    public BoundaryMentalCommitResult CommitSessionBoundary(SimulationEntrant entrant)
    {
        var sessionSummary = BuildSessionSummary();
        var updatedEntrant = DriverSimulationDeterministicMentalModel.ApplyBoundaryCommit(
            entrant,
            triggerType: MentalTransitionTriggerType.SessionResult,
            cadenceContext: new MentalCadenceContext(
                MentalCadenceBoundary.SessionBoundary,
                _sessionSequence,
                _lapSummaries.LastOrDefault()?.LapNumber ?? 1,
                MinisectorIndex: -1,
                IsFinalMinisectorOfLap: true,
                IsSessionBoundary: true,
                IsWeekendBoundary: false),
            lapSummary: null,
            sessionSummary,
            weekendSummary: null);

        return new BoundaryMentalCommitResult(updatedEntrant, null, sessionSummary, null);
    }

    public static BoundaryMentalCommitResult CommitWeekendBoundary(
        SimulationEntrant entrant,
        IReadOnlyList<SessionMentalSummary> sessionSummaries)
    {
        var weekendSummary = BuildWeekendSummary(sessionSummaries);
        var updatedEntrant = DriverSimulationDeterministicMentalModel.ApplyBoundaryCommit(
            entrant,
            triggerType: MentalTransitionTriggerType.WeekendResult,
            cadenceContext: new MentalCadenceContext(
                MentalCadenceBoundary.WeekendBoundary,
                sessionSummaries.Count,
                LapNumber: 1,
                MinisectorIndex: -1,
                IsFinalMinisectorOfLap: true,
                IsSessionBoundary: true,
                IsWeekendBoundary: true),
            lapSummary: null,
            sessionSummary: null,
            weekendSummary);

        return new BoundaryMentalCommitResult(updatedEntrant, null, null, weekendSummary);
    }

    public SessionMentalSummary BuildSessionSummary()
    {
        var aggregate = _lapSummaries.Aggregate(
            MentalAggregateAccumulator.Empty,
            (current, summary) => current.Accumulate(summary));
        return new SessionMentalSummary(
            _sessionName,
            _drivingMode,
            _lapSummaries.Count,
            aggregate.ToAggregateInputs());
    }

    private static WeekendMentalSummary BuildWeekendSummary(
        IReadOnlyList<SessionMentalSummary> sessionSummaries)
    {
        var aggregate = sessionSummaries.Aggregate(
            MentalAggregateAccumulator.Empty,
            (current, summary) => current.Accumulate(summary));
        return new WeekendMentalSummary(
            sessionSummaries.Count,
            aggregate.ToAggregateInputs());
    }

    internal sealed record BoundaryMentalCommitResult(
        SimulationEntrant UpdatedEntrant,
        LapMentalSummary? LapSummary,
        SessionMentalSummary? SessionSummary,
        WeekendMentalSummary? WeekendSummary);

    private sealed record MentalAggregateAccumulator(
        MentalTransitionSignalSet SignalTotals,
        MentalPerformanceSummary PerformanceTotals,
        double AcuteShockLoad,
        double RoutineTrendLoad,
        int MinisectorSamples,
        int EventCount,
        int BattleSamples,
        int TrafficSamples,
        int IssueSamples)
    {
        public static MentalAggregateAccumulator Empty =>
            new(
                new MentalTransitionSignalSet(0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d),
                new MentalPerformanceSummary(0d, 0d, 0d, 0d, 0d, 0d, 0d),
                0d,
                0d,
                0,
                0,
                0,
                0,
                0);

        public MentalAggregateAccumulator Accumulate(DriverMinisectorExecutionResult result, MentalLifecycleTuning tuning)
        {
            var triggerType = result.RacecraftEvaluation.TriggerType;
            var isBattle = triggerType is DriverEventTriggerType.OvertakeAttempt or DriverEventTriggerType.DefenseResponse or DriverEventTriggerType.StartSequence or DriverEventTriggerType.RestartSequence;
            var isTraffic = triggerType == DriverEventTriggerType.TrafficInteraction;
            var isIssue = triggerType == DriverEventTriggerType.IssueManagement ||
                          result.UpdatedEntrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.HasActiveIssue;

            return this with
            {
                SignalTotals = Sum(SignalTotals, result.MentalStateTransitionOutput.SignalSet),
                PerformanceTotals = Sum(PerformanceTotals, result.ImmediateConsequenceOutput.PerformanceSummary),
                AcuteShockLoad = AcuteShockLoad +
                                 result.ImmediateConsequenceOutput.PerformanceSummary.MajorMistakeShockSignal +
                                 result.RacecraftResolutionOutput.MentalHooks.ConfidenceNegativeSignal +
                                 (result.RacecraftResolutionOutput.EventIntensity * tuning.AcuteShockEventIntensityWeight),
                RoutineTrendLoad = RoutineTrendLoad +
                                   result.ImmediateConsequenceOutput.PerformanceSummary.ExecutionCleanlinessSignal +
                                   result.ImmediateConsequenceOutput.PerformanceSummary.AdaptationSuccessSignal +
                                   result.ImmediateConsequenceOutput.PerformanceSummary.RhythmStabilitySignal -
                                   (result.ImmediateConsequenceOutput.PerformanceSummary.ExecutionErrorLoad * tuning.RoutineTrendErrorWeight),
                MinisectorSamples = MinisectorSamples + 1,
                EventCount = EventCount + (triggerType == DriverEventTriggerType.None ? 0 : 1),
                BattleSamples = BattleSamples + (isBattle ? 1 : 0),
                TrafficSamples = TrafficSamples + (isTraffic ? 1 : 0),
                IssueSamples = IssueSamples + (isIssue ? 1 : 0)
            };
        }

        public MentalAggregateAccumulator Accumulate(LapMentalSummary summary)
        {
            var aggregate = summary.AggregateInputs;
            return this with
            {
                SignalTotals = Sum(SignalTotals, aggregate.SignalTotals),
                PerformanceTotals = Sum(PerformanceTotals, aggregate.PerformanceTotals),
                AcuteShockLoad = AcuteShockLoad + aggregate.AcuteShockLoad,
                RoutineTrendLoad = RoutineTrendLoad + aggregate.RoutineTrendLoad,
                MinisectorSamples = MinisectorSamples + aggregate.MinisectorSamples,
                EventCount = EventCount + aggregate.EventCount,
                BattleSamples = BattleSamples + aggregate.BattleSamples,
                TrafficSamples = TrafficSamples + aggregate.TrafficSamples,
                IssueSamples = IssueSamples + aggregate.IssueSamples
            };
        }

        public MentalAggregateAccumulator Accumulate(SessionMentalSummary summary)
        {
            var aggregate = summary.AggregateInputs;
            return this with
            {
                SignalTotals = Sum(SignalTotals, aggregate.SignalTotals),
                PerformanceTotals = Sum(PerformanceTotals, aggregate.PerformanceTotals),
                AcuteShockLoad = AcuteShockLoad + aggregate.AcuteShockLoad,
                RoutineTrendLoad = RoutineTrendLoad + aggregate.RoutineTrendLoad,
                MinisectorSamples = MinisectorSamples + aggregate.MinisectorSamples,
                EventCount = EventCount + aggregate.EventCount,
                BattleSamples = BattleSamples + aggregate.BattleSamples,
                TrafficSamples = TrafficSamples + aggregate.TrafficSamples,
                IssueSamples = IssueSamples + aggregate.IssueSamples
            };
        }

        public LapMentalSummary ToLapSummary(int lapNumber) =>
            new(lapNumber, ToAggregateInputs());

        public MentalAggregateInputs ToAggregateInputs() =>
            new(
                SignalTotals,
                PerformanceTotals,
                AcuteShockLoad,
                RoutineTrendLoad,
                MinisectorSamples,
                EventCount,
                BattleSamples,
                TrafficSamples,
                IssueSamples);

        private static MentalTransitionSignalSet Sum(
            MentalTransitionSignalSet left,
            MentalTransitionSignalSet right) =>
            new(
                left.ConfidencePositiveSignal + right.ConfidencePositiveSignal,
                left.ConfidenceNegativeSignal + right.ConfidenceNegativeSignal,
                left.MoralePositiveSignal + right.MoralePositiveSignal,
                left.MoraleNegativeSignal + right.MoraleNegativeSignal,
                left.PressureIncreaseSignal + right.PressureIncreaseSignal,
                left.PressureReliefSignal + right.PressureReliefSignal,
                left.RecoveryOpportunitySignal + right.RecoveryOpportunitySignal,
                left.CooperationStrainSignal + right.CooperationStrainSignal,
                left.CooperationSupportSignal + right.CooperationSupportSignal);

        private static MentalPerformanceSummary Sum(
            MentalPerformanceSummary left,
            MentalPerformanceSummary right) =>
            new(
                left.ExecutionCleanlinessSignal + right.ExecutionCleanlinessSignal,
                left.ExecutionErrorLoad + right.ExecutionErrorLoad,
                left.MajorMistakeShockSignal + right.MajorMistakeShockSignal,
                left.AdaptationSuccessSignal + right.AdaptationSuccessSignal,
                left.RhythmStabilitySignal + right.RhythmStabilitySignal,
                left.ResultVsExpectationSignal + right.ResultVsExpectationSignal,
                left.IssueManagementBurdenSignal + right.IssueManagementBurdenSignal);
    }
}
