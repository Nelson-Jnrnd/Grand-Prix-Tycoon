using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

internal sealed class Step8SessionRaceStateOwner
{
    private readonly RaceWeekendSimulationContext _context;
    private readonly SessionType _sessionType;
    private readonly string _actorKey;
    private readonly IReadOnlyDictionary<string, int> _projectedOrder;
    private readonly IReadOnlyDictionary<string, SimulationEntrant> _projectedField;
    private SessionRaceStateRuntime _runtime;

    public Step8SessionRaceStateOwner(
        RaceWeekendSimulationContext context,
        SessionType sessionType,
        SimulationEntrant entrant)
    {
        _context = context;
        _sessionType = sessionType;
        _actorKey = BuildEntrantKey(entrant);
        _projectedOrder = BuildProjectedOrder(context, sessionType);
        _projectedField = context.Entrants.ToDictionary(BuildEntrantKey, StringComparer.Ordinal);
        _runtime = InitializeRuntime(entrant);
    }

    public Step8SessionStepContext BuildStepContext(
        SimulationEntrant entrant,
        MinisectorDefinition minisector,
        int minisectorIndex)
    {
        var continuity = _runtime.ContinuityContext;
        var lapContext = new LapContext(
            LapNumber: 1,
            IsStartLap: _sessionType == SessionType.FeatureRace && minisectorIndex == 0,
            IsRestartLap: false,
            FuelMassKg: _sessionType == SessionType.FeatureRace ? 42d : 8d,
            TrafficDensity: ResolveTrafficDensity(minisector, continuity));

        var opponent = ResolveOpponent();
        var localBattleContext = BuildLocalBattleContext(entrant, opponent, minisector, lapContext, continuity);
        var issueContext = BuildIssueManagementContext(entrant.DriverFoundation);
        var opponentIssueContext = BuildIssueManagementContext(opponent?.DriverFoundation);
        var triggerType = ResolveRequestedTriggerType(
            minisector,
            lapContext,
            continuity,
            localBattleContext,
            issueContext);

        RacecraftEventContext? eventContext = null;
        if (triggerType != DriverEventTriggerType.None)
        {
            eventContext = new RacecraftEventContext(
                EventType: MapEventType(triggerType),
                TriggerPoint: ResolveTriggerPoint(triggerType, minisector),
                DriverEventTriggerType: triggerType,
                IsAuthorized: true,
                RaceOrderContext: new RaceOrderContext(
                    ActorPosition: _runtime.ActorPosition,
                    OpponentPosition: opponent is null
                        ? _runtime.ActorPosition
                        : _projectedOrder.GetValueOrDefault(BuildEntrantKey(opponent), _runtime.ActorPosition),
                    GapToOpponentSeconds: _runtime.GapToTargetSeconds,
                    GapFrontSeconds: _runtime.GapFrontSeconds,
                    GapBackSeconds: _runtime.GapBackSeconds,
                    SameLapBattle: true,
                    BlueFlagContext: false,
                    SafetyCarOrRestartContext: lapContext.IsRestartLap,
                    DrsOrEquivalentAssistAvailable: _sessionType == SessionType.FeatureRace && minisector.Phase == MinisectorPhase.Straight),
                LocalBattleContext: localBattleContext,
                ActorIssueManagementContext: issueContext,
                OpponentIssueManagementContext: opponentIssueContext,
                ContinuityContext: continuity);
        }

        return new Step8SessionStepContext(
            lapContext,
            triggerType,
            eventContext,
            continuity);
    }

    public void ApplyResult(DriverMinisectorExecutionResult result)
    {
        var eventContext = result.RacecraftEvaluation.EventContext;
        var resolution = result.RacecraftResolutionOutput;
        var continuity = _runtime.ContinuityContext;
        var targetKey = _runtime.TargetEntrantKey;

        if (resolution.EventType != RacecraftEventType.TrafficInteraction &&
            resolution.EventType != RacecraftEventType.IssueManagementIntervention &&
            eventContext is null)
        {
            _runtime = _runtime with
            {
                ContinuityContext = continuity with
                {
                    ContestedOrderPersists = false,
                    OngoingAttackWindow = false,
                    OngoingDefenseWindow = false,
                    SideBySideCarryover = false,
                    BattleIntensityCarryover = continuity.BattleIntensityCarryover * 0.55d,
                    TrafficPressureCarryover = continuity.TrafficPressureCarryover * 0.70d,
                    IssueManagementPressureCarryover = continuity.IssueManagementPressureCarryover * 0.75d,
                    OpponentLockStrength = continuity.OpponentLockStrength * 0.55d,
                    ConsecutiveBattleSamples = 0,
                    ConsecutiveTrafficSamples = Math.Max(0, continuity.ConsecutiveTrafficSamples - 1)
                }
            };
            return;
        }

        var positionShift = resolution.PositionConsequences.PositionDelta;
        var newActorPosition = Math.Clamp(_runtime.ActorPosition - positionShift, 1, _context.Entrants.Count);
        var nextGap = Math.Clamp(
            _runtime.GapToTargetSeconds +
            resolution.TimingConsequences.SpacingDeltaSeconds +
            resolution.TimingConsequences.TimeDeltaSeconds,
            0.10d,
            2.60d);
        var contestedPersists = resolution.PositionConsequences.SideBySideContinues ||
                                resolution.OutcomeState == RacecraftOutcomeState.NeutralContinuation;

        _runtime = _runtime with
        {
            ActorPosition = newActorPosition,
            GapToTargetSeconds = nextGap,
            GapFrontSeconds = Math.Clamp(nextGap + (resolution.PositionConsequences.PassCompleted ? 0.18d : 0.10d), 0.10d, 2.80d),
            GapBackSeconds = Math.Clamp(nextGap + (resolution.PositionConsequences.PositionMaintained ? 0.08d : 0.22d), 0.10d, 2.80d),
            TargetEntrantKey = contestedPersists ? targetKey : ResolveTargetKey(newActorPosition),
            ContinuityContext = continuity with
            {
                ContestedOrderPersists = contestedPersists,
                OngoingAttackWindow = contestedPersists
                    ? resolution.EventType is RacecraftEventType.OvertakeAttempt or RacecraftEventType.StartLaunch or RacecraftEventType.RestartLaunch
                    : resolution.ActorAdvantageSignal > 0.12d &&
                      resolution.EventType is RacecraftEventType.OvertakeAttempt or RacecraftEventType.StartLaunch or RacecraftEventType.RestartLaunch,
                OngoingDefenseWindow = contestedPersists
                    ? resolution.EventType == RacecraftEventType.DefensiveResponse
                    : resolution.EventType == RacecraftEventType.DefensiveResponse &&
                      resolution.PositionConsequences.PositionMaintained,
                SideBySideCarryover = resolution.PositionConsequences.SideBySideContinues,
                BattleIntensityCarryover = Math.Clamp(
                    (continuity.BattleIntensityCarryover * (contestedPersists ? 0.84d : 0.58d)) +
                    (resolution.EventIntensity * 0.72d),
                    0d,
                    1d),
                TrafficPressureCarryover = Math.Clamp(
                    (continuity.TrafficPressureCarryover * 0.68d) +
                    (eventContext?.LocalBattleContext.CongestionSeverity ?? 0d) * 0.42d +
                    (resolution.EventType == RacecraftEventType.TrafficInteraction ? 0.10d : 0d),
                    0d,
                    1d),
                IssueManagementPressureCarryover = Math.Clamp(
                    (continuity.IssueManagementPressureCarryover * 0.72d) +
                    (resolution.MentalHooks.IssueBurdenSignal * 0.75d) +
                    (eventContext?.ActorIssueManagementContext.IssueSeverity ?? 0d) * 0.35d,
                    0d,
                    1d),
                OpponentLockStrength = contestedPersists
                    ? Math.Clamp((continuity.OpponentLockStrength * 0.62d) + 0.34d, 0d, 1d)
                    : Math.Clamp(continuity.OpponentLockStrength * 0.45d, 0d, 1d),
                ConsecutiveBattleSamples = contestedPersists
                    ? continuity.ConsecutiveBattleSamples + 1
                    : 0,
                ConsecutiveTrafficSamples = resolution.EventType == RacecraftEventType.TrafficInteraction
                    ? continuity.ConsecutiveTrafficSamples + 1
                    : Math.Max(0, continuity.ConsecutiveTrafficSamples - 1)
            }
        };
    }

    private SessionRaceStateRuntime InitializeRuntime(SimulationEntrant entrant)
    {
        var actorPosition = _projectedOrder.GetValueOrDefault(_actorKey, _context.Entrants.Count);
        var targetEntrant = ResolveProjectedTarget(actorPosition);
        var actorScore = BuildSessionProjectionScore(entrant, _sessionType);
        var targetScore = targetEntrant is null ? actorScore + 4d : BuildSessionProjectionScore(targetEntrant, _sessionType);
        var scoreGap = Math.Clamp((targetScore - actorScore) / 16d, -0.35d, 0.85d);
        var pressure = NormalizeDriverState(entrant.DriverFoundation.Driver.DynamicState.PressureState.PressureLoad);
        var intent = entrant.DriverFoundation.ExternalContextRefs.DrivingIntentContext;
        var issueCarryover = entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.HasActiveIssue
            ? entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.IssueSeverity * 0.22d
            : 0d;
        var openingBattleCarryover = Math.Clamp(
            (Math.Max(0d, intent.AttackIntent - 0.52d) * 0.18d) +
            (Math.Max(0d, pressure - 0.48d) * 0.12d),
            0d,
            0.22d);
        var openingTrafficCarryover = Math.Clamp(
            (intent.PreservationIntent * 0.08d) +
            (Math.Max(0d, pressure - 0.50d) * 0.10d),
            0d,
            0.20d);

        return new SessionRaceStateRuntime(
            ActorPosition: actorPosition,
            GapToTargetSeconds: Math.Clamp(0.44d + (Math.Max(0d, scoreGap) * 0.48d) + (issueCarryover * 0.14d), 0.18d, 1.70d),
            GapFrontSeconds: Math.Clamp(0.50d + (Math.Max(0d, scoreGap) * 0.50d) + (issueCarryover * 0.12d), 0.22d, 1.85d),
            GapBackSeconds: Math.Clamp(0.56d + (Math.Max(0d, -scoreGap) * 0.36d) + (openingTrafficCarryover * 0.18d), 0.24d, 1.90d),
            TargetEntrantKey: targetEntrant is null ? ResolveTargetKey(actorPosition) : BuildEntrantKey(targetEntrant),
            ContinuityContext: new RacecraftContinuityContext(
                ContestedOrderPersists: false,
                OngoingAttackWindow: false,
                OngoingDefenseWindow: false,
                SideBySideCarryover: false,
                BattleIntensityCarryover: openingBattleCarryover,
                TrafficPressureCarryover: openingTrafficCarryover,
                IssueManagementPressureCarryover: issueCarryover,
                OpponentLockStrength: 0d,
                ConsecutiveBattleSamples: 0,
                ConsecutiveTrafficSamples: 0));
    }

    private SimulationEntrant? ResolveOpponent()
    {
        if (_runtime.TargetEntrantKey is not null &&
            _projectedField.TryGetValue(_runtime.TargetEntrantKey, out var locked))
        {
            return locked;
        }

        return _projectedField
            .Where(pair => pair.Key != _actorKey)
            .OrderBy(pair => Math.Abs(_projectedOrder.GetValueOrDefault(pair.Key, int.MaxValue) - _runtime.ActorPosition))
            .Select(pair => pair.Value)
            .FirstOrDefault();
    }

    private LocalBattleContext BuildLocalBattleContext(
        SimulationEntrant entrant,
        SimulationEntrant? opponent,
        MinisectorDefinition minisector,
        LapContext lapContext,
        RacecraftContinuityContext continuity)
    {
        var actorScore = BuildSessionProjectionScore(entrant, _sessionType);
        var opponentScore = opponent is null ? actorScore - 2d : BuildSessionProjectionScore(opponent, _sessionType);
        var relativePaceDelta = Math.Clamp(((actorScore - opponentScore) / 8d) + (continuity.BattleIntensityCarryover * 0.08d), -1d, 1d);
        var gapSeconds = Math.Clamp(
            _runtime.GapToTargetSeconds -
            (continuity.BattleIntensityCarryover * 0.12d) +
            (continuity.SideBySideCarryover ? 0.10d : 0d),
            0.12d,
            1.60d);
        var overlap = Math.Clamp(
            0.14d +
            (Math.Max(0d, 0.78d - gapSeconds) * 0.68d) +
            (Math.Max(0d, relativePaceDelta) * 0.18d) +
            (continuity.BattleIntensityCarryover * 0.22d),
            0d,
            1d);
        var sideBySide = continuity.SideBySideCarryover || overlap >= 0.56d;
        var visibilityCompromised = entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.VisibilityFraction < 0.86d;

        return new LocalBattleContext(
            RelativePaceDelta: relativePaceDelta,
            OverlapFraction: overlap,
            ApproachDeltaSpeedKph: Math.Clamp((relativePaceDelta * 12d) + (continuity.BattleIntensityCarryover * 4d), -8d, 18d),
            DirtyAirSeverity: Math.Clamp(
                (minisector.Phase == MinisectorPhase.Straight ? 0.08d : 0.20d) +
                (Math.Max(0d, 0.95d - gapSeconds) * 0.40d) +
                (continuity.SideBySideCarryover ? 0.06d : 0d),
                0d,
                1d),
            SlipstreamAssistFactor: minisector.Phase == MinisectorPhase.Straight
                ? Math.Clamp(0.14d + (Math.Max(0d, 1.1d - gapSeconds) * 0.34d), 0d, 0.9d)
                : 0d,
            LineCommitmentPressure: Math.Clamp(
                (sideBySide ? 0.32d : 0.12d) +
                (continuity.BattleIntensityCarryover * 0.18d) +
                (minisector.Phase == MinisectorPhase.Entry ? 0.18d : 0.08d),
                0d,
                1d),
            OffLineRequirementSeverity: Math.Clamp(
                (sideBySide ? 0.22d : 0.08d) +
                (visibilityCompromised ? 0.10d : 0d) +
                (entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction * 0.24d),
                0d,
                1d),
            CongestionSeverity: Math.Clamp(
                lapContext.TrafficDensity * 0.70d +
                (continuity.TrafficPressureCarryover * 0.26d),
                0d,
                1d),
            OpponentAttackQuality: NormalizeProjectionScore(opponentScore + 1.0d),
            OpponentDefenseQuality: NormalizeProjectionScore(opponentScore + 0.4d),
            OpponentStabilityQuality: NormalizeProjectionScore(opponentScore),
            OpponentIssuePressure: opponent?.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.IssueSeverity ?? 0d,
            SideBySideState: sideBySide,
            BrakingZoneOpportunity: minisector.Phase == MinisectorPhase.Entry || continuity.OngoingDefenseWindow,
            TractionZoneOpportunity: minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight || continuity.OngoingAttackWindow,
            VisibilityCompromised: visibilityCompromised);
    }

    private DriverEventTriggerType ResolveRequestedTriggerType(
        MinisectorDefinition minisector,
        LapContext lapContext,
        RacecraftContinuityContext continuity,
        LocalBattleContext localBattleContext,
        CarIssueManagementContext issueContext)
    {
        if (lapContext.IsStartLap && minisector.Phase != MinisectorPhase.Apex)
        {
            return DriverEventTriggerType.StartSequence;
        }

        if (lapContext.IsRestartLap && minisector.Phase != MinisectorPhase.Apex)
        {
            return DriverEventTriggerType.RestartSequence;
        }

        if (issueContext.ActiveIssueManagement &&
            (issueContext.IssueSeverity >= 0.42d || continuity.IssueManagementPressureCarryover >= 0.28d))
        {
            return DriverEventTriggerType.IssueManagement;
        }

        if (continuity.OngoingDefenseWindow &&
            (localBattleContext.SideBySideState || minisector.Phase is MinisectorPhase.Entry or MinisectorPhase.Apex))
        {
            return DriverEventTriggerType.DefenseResponse;
        }

        if (continuity.OngoingAttackWindow &&
            (localBattleContext.SideBySideState || minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight))
        {
            return DriverEventTriggerType.OvertakeAttempt;
        }

        if (minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight &&
            localBattleContext.RelativePaceDelta >= -0.02d &&
            localBattleContext.OverlapFraction >= 0.26d)
        {
            return DriverEventTriggerType.OvertakeAttempt;
        }

        if (minisector.Phase is MinisectorPhase.Entry or MinisectorPhase.Apex &&
            localBattleContext.OverlapFraction >= 0.22d &&
            localBattleContext.CongestionSeverity >= 0.18d)
        {
            return DriverEventTriggerType.DefenseResponse;
        }

        return lapContext.TrafficDensity >= 0.26d ||
               continuity.TrafficPressureCarryover >= 0.22d
            ? DriverEventTriggerType.TrafficInteraction
            : DriverEventTriggerType.None;
    }

    private double ResolveTrafficDensity(
        MinisectorDefinition minisector,
        RacecraftContinuityContext continuity)
    {
        var fieldDensity = Math.Clamp((_context.Entrants.Count - 1) / 18d, 0d, 1d);
        var sessionBias = _sessionType == SessionType.FeatureRace ? 0.18d : 0.08d;
        var phaseBias = minisector.Phase switch
        {
            MinisectorPhase.Entry => 0.06d,
            MinisectorPhase.Apex => 0.08d,
            MinisectorPhase.Exit => 0.04d,
            _ => 0.02d
        };

        return Math.Clamp(
            fieldDensity +
            sessionBias +
            phaseBias +
            (continuity.TrafficPressureCarryover * 0.30d) +
            (continuity.ContestedOrderPersists ? 0.05d : 0d),
            0d,
            0.95d);
    }

    private string? ResolveTargetKey(int actorPosition)
    {
        var targetPosition = actorPosition <= 1 ? 2 : actorPosition - 1;
        return _projectedOrder
            .Where(pair => pair.Key != _actorKey && pair.Value == targetPosition)
            .Select(pair => pair.Key)
            .FirstOrDefault();
    }

    private static CarIssueManagementContext BuildIssueManagementContext(DriverSimulationFoundation? foundation)
    {
        if (foundation is null)
        {
            return new CarIssueManagementContext(false, 0d, 1d, 0d, 0d, 0d, 0d);
        }

        var vehicleState = foundation.ExternalContextRefs.VehiclePerformanceState;
        var conservatism = Math.Clamp(foundation.ExternalContextRefs.DrivingIntentContext.IssueManagementConservatism, 0d, 1d);
        var severity = vehicleState.HasActiveIssue ? Math.Clamp(vehicleState.IssueSeverity, 0d, 1d) : 0d;
        return new CarIssueManagementContext(
            ActiveIssueManagement: vehicleState.HasActiveIssue,
            IssueSeverity: severity,
            AllowedRiskBudgetFraction: Math.Clamp(1d - (severity * 0.60d) - (conservatism * 0.20d), 0.12d, 1d),
            RequiredConservatismFraction: Math.Clamp((severity * 0.55d) + (conservatism * 0.30d), 0d, 1d),
            PowerLimitationFraction: severity * 0.30d,
            BrakingLimitationFraction: severity * 0.34d,
            StabilityPenaltyFraction: severity * 0.28d);
    }

    private static RacecraftEventType MapEventType(DriverEventTriggerType triggerType) =>
        triggerType switch
        {
            DriverEventTriggerType.OvertakeAttempt => RacecraftEventType.OvertakeAttempt,
            DriverEventTriggerType.DefenseResponse => RacecraftEventType.DefensiveResponse,
            DriverEventTriggerType.StartSequence => RacecraftEventType.StartLaunch,
            DriverEventTriggerType.RestartSequence => RacecraftEventType.RestartLaunch,
            DriverEventTriggerType.IssueManagement => RacecraftEventType.IssueManagementIntervention,
            _ => RacecraftEventType.TrafficInteraction
        };

    private static RacecraftEventTriggerPoint ResolveTriggerPoint(
        DriverEventTriggerType triggerType,
        MinisectorDefinition minisector) =>
        triggerType switch
        {
            DriverEventTriggerType.StartSequence => RacecraftEventTriggerPoint.StartPhase,
            DriverEventTriggerType.RestartSequence => RacecraftEventTriggerPoint.RestartPhase,
            DriverEventTriggerType.IssueManagement => RacecraftEventTriggerPoint.IssueTriggered,
            DriverEventTriggerType.OvertakeAttempt when minisector.Phase == MinisectorPhase.Entry => RacecraftEventTriggerPoint.InMinisectorWindow,
            DriverEventTriggerType.DefenseResponse when minisector.Phase == MinisectorPhase.Entry => RacecraftEventTriggerPoint.InMinisectorWindow,
            _ => RacecraftEventTriggerPoint.PreMinisector
        };

    private static IReadOnlyDictionary<string, int> BuildProjectedOrder(
        RaceWeekendSimulationContext context,
        SessionType sessionType) =>
        Step8SessionProjectionModel.BuildProjectedOrder(context.Entrants, sessionType);

    private static double BuildSessionProjectionScore(SimulationEntrant entrant, SessionType sessionType) =>
        Step8SessionProjectionModel.BuildSessionProjectionScore(entrant, sessionType);

    private static string BuildEntrantKey(SimulationEntrant entrant) =>
        Step8SessionProjectionModel.BuildEntrantKey(entrant);

    private static double NormalizeProjectionScore(double score) =>
        Step8SessionProjectionModel.NormalizeProjectionScore(score);

    private SimulationEntrant? ResolveProjectedTarget(int actorPosition)
    {
        var targetKey = ResolveTargetKey(actorPosition);
        return targetKey is not null && _projectedField.TryGetValue(targetKey, out var target)
            ? target
            : null;
    }

    private static double NormalizeDriverState(double value) =>
        Math.Clamp((Math.Clamp(value, 1d, 99d) - 1d) / 98d, 0d, 1d);

    internal sealed record Step8SessionStepContext(
        LapContext LapContext,
        DriverEventTriggerType RequestedTriggerType,
        RacecraftEventContext? EventContext,
        RacecraftContinuityContext ContinuityContext);

    private sealed record SessionRaceStateRuntime(
        int ActorPosition,
        double GapToTargetSeconds,
        double GapFrontSeconds,
        double GapBackSeconds,
        string? TargetEntrantKey,
        RacecraftContinuityContext ContinuityContext);
}
