using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

internal sealed class Step8SessionRaceStateOwner
{
    private readonly RaceWeekendSimulationContext _context;
    private readonly SessionType _sessionType;
    private readonly Step8FieldSnapshot _fieldSnapshot;
    private readonly Step8SessionStartupContext _startupContext;
    private readonly string _actorKey;
    private readonly IReadOnlyDictionary<string, int> _projectedOrder;
    private readonly IReadOnlyDictionary<string, double> _projectedScores;
    private readonly IReadOnlyDictionary<string, SimulationEntrant> _projectedField;
    private readonly List<Step8OwnerWindowTrace> _windowTraces = [];
    private SessionRaceStateRuntime _runtime;

    public Step8SessionRaceStateOwner(
        RaceWeekendSimulationContext context,
        SessionType sessionType,
        SimulationEntrant entrant,
        Step8FieldSnapshot fieldSnapshot)
    {
        _context = context;
        _sessionType = sessionType;
        _fieldSnapshot = fieldSnapshot ?? throw new ArgumentNullException(nameof(fieldSnapshot));
        _actorKey = Step8SessionProjectionModel.BuildEntrantKey(entrant);
        _startupContext = _fieldSnapshot.StartupContexts[_actorKey];
        _projectedOrder = _fieldSnapshot.ProjectedOrder;
        _projectedScores = _fieldSnapshot.OrderedEntrants.ToDictionary(
            projected => projected.EntrantKey,
            projected => projected.ProjectionScore,
            StringComparer.Ordinal);
        _projectedField = context.Entrants.ToDictionary(
            Step8SessionProjectionModel.BuildEntrantKey,
            StringComparer.Ordinal);
        _runtime = InitializeRuntime();
    }

    public Step8SessionStepContext BuildStepContext(
        SimulationEntrant entrant,
        MinisectorDefinition minisector,
        int minisectorIndex)
    {
        var continuity = _runtime.ContinuityContext;
        var activeFieldContext = BuildActiveFieldContext(_runtime.ActorPosition);
        var opportunityPressure = Math.Clamp((_runtime.OpportunityPressure * 0.55d) + (activeFieldContext.OpportunityPressure * 0.45d), 0d, 1d);
        var threatPressure = Math.Clamp((_runtime.ThreatPressure * 0.55d) + (activeFieldContext.ThreatPressure * 0.45d), 0d, 1d);
        var packCompression = Math.Clamp((_runtime.PackCompression * 0.55d) + (activeFieldContext.PackCompression * 0.45d), 0d, 1d);
        var issuePressure = Math.Clamp(
            continuity.IssueManagementPressureCarryover +
            entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.IssueSeverity * 0.18d,
            0d,
            1d);
        var lapContext = new LapContext(
            LapNumber: 1,
            IsStartLap: _sessionType == SessionType.FeatureRace && minisectorIndex == 0,
            IsRestartLap: false,
            FuelMassKg: _sessionType == SessionType.FeatureRace ? 42d : 8d,
            TrafficDensity: ResolveTrafficDensity(minisector, continuity, activeFieldContext));

        var primaryAttackTargetKey = activeFieldContext.PrimaryAttackRival?.EntrantKey ?? _runtime.PrimaryAttackTargetKey;
        var primaryDefenseTargetKey = activeFieldContext.PrimaryDefenseRival?.EntrantKey ?? _runtime.PrimaryDefenseTargetKey;
        var opponent = ResolveOpponent(primaryAttackTargetKey, primaryDefenseTargetKey, continuity, opportunityPressure, threatPressure);
        var localBattleContext = BuildLocalBattleContext(
            entrant,
            opponent,
            minisector,
            lapContext,
            continuity,
            activeFieldContext,
            opportunityPressure,
            threatPressure,
            packCompression);
        var issueContext = BuildIssueManagementContext(entrant.DriverFoundation);
        var opponentIssueContext = BuildIssueManagementContext(opponent?.DriverFoundation);
        var triggerType = ResolveRequestedTriggerType(
            minisector,
            lapContext,
            continuity,
            localBattleContext,
            issueContext,
            opportunityPressure,
            threatPressure,
            activeFieldContext);

        RacecraftEventContext? eventContext = null;
        if (triggerType != DriverEventTriggerType.None)
        {
            var opponentPosition = opponent is null
                ? _runtime.ActorPosition
                : _projectedOrder.GetValueOrDefault(Step8SessionProjectionModel.BuildEntrantKey(opponent), _runtime.ActorPosition);
            var gapToOpponent = string.Equals(primaryDefenseTargetKey, opponent is null ? null : Step8SessionProjectionModel.BuildEntrantKey(opponent), StringComparison.Ordinal)
                ? _runtime.GapToDefenseWindowSeconds
                : _runtime.GapToAttackWindowSeconds;

            eventContext = new RacecraftEventContext(
                EventType: MapEventType(triggerType),
                TriggerPoint: ResolveTriggerPoint(triggerType, minisector),
                DriverEventTriggerType: triggerType,
                IsAuthorized: true,
                RaceOrderContext: new RaceOrderContext(
                    ActorPosition: _runtime.ActorPosition,
                    OpponentPosition: opponentPosition,
                    GapToOpponentSeconds: gapToOpponent,
                    GapFrontSeconds: _runtime.GapToAttackWindowSeconds,
                    GapBackSeconds: _runtime.GapToDefenseWindowSeconds,
                    SameLapBattle: true,
                    BlueFlagContext: false,
                    SafetyCarOrRestartContext: lapContext.IsRestartLap,
                    DrsOrEquivalentAssistAvailable: _sessionType == SessionType.FeatureRace && minisector.Phase == MinisectorPhase.Straight),
                LocalBattleContext: localBattleContext,
                ActorIssueManagementContext: issueContext,
                OpponentIssueManagementContext: opponentIssueContext,
                ContinuityContext: continuity);
        }

        _windowTraces.Add(new Step8OwnerWindowTrace(
            minisectorIndex,
            minisector.Phase,
            minisector.SpeedClass,
            _runtime.ActorPosition,
            primaryAttackTargetKey,
            primaryDefenseTargetKey,
            _runtime.NearbyEntrantKeys,
            _runtime.GapToAttackWindowSeconds,
            _runtime.GapToDefenseWindowSeconds,
            opportunityPressure,
            threatPressure,
            packCompression,
            lapContext.TrafficDensity,
            issuePressure,
            triggerType,
            continuity));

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

        if (resolution.EventType != RacecraftEventType.TrafficInteraction &&
            resolution.EventType != RacecraftEventType.IssueManagementIntervention &&
            eventContext is null)
        {
            var decayedFieldContext = BuildActiveFieldContext(_runtime.ActorPosition);
            _runtime = _runtime with
            {
                PrimaryAttackTargetKey = decayedFieldContext.PrimaryAttackRival?.EntrantKey,
                PrimaryDefenseTargetKey = decayedFieldContext.PrimaryDefenseRival?.EntrantKey,
                NearbyEntrantKeys = BuildNearbyEntrantKeys(decayedFieldContext),
                GapToAttackWindowSeconds = BlendGap(_runtime.GapToAttackWindowSeconds, ResolveGapToAttackWindow(decayedFieldContext, _runtime.ActorPosition), 0.70d),
                GapToDefenseWindowSeconds = BlendGap(_runtime.GapToDefenseWindowSeconds, ResolveGapToDefenseWindow(decayedFieldContext, _runtime.ActorPosition), 0.70d),
                OpportunityPressure = Math.Clamp((_runtime.OpportunityPressure * 0.58d) + (decayedFieldContext.OpportunityPressure * 0.42d), 0d, 1d),
                ThreatPressure = Math.Clamp((_runtime.ThreatPressure * 0.58d) + (decayedFieldContext.ThreatPressure * 0.42d), 0d, 1d),
                PackCompression = Math.Clamp((_runtime.PackCompression * 0.60d) + (decayedFieldContext.PackCompression * 0.40d), 0d, 1d),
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
        var refreshedFieldContext = BuildActiveFieldContext(newActorPosition);
        var contestedPersists = resolution.PositionConsequences.SideBySideContinues ||
                                resolution.OutcomeState == RacecraftOutcomeState.NeutralContinuation;
        var newGapToAttack = Math.Clamp(
            BlendGap(
                _runtime.GapToAttackWindowSeconds +
                resolution.TimingConsequences.SpacingDeltaSeconds +
                resolution.TimingConsequences.TimeDeltaSeconds,
                ResolveGapToAttackWindow(refreshedFieldContext, newActorPosition),
                contestedPersists ? 0.55d : 0.38d),
            0.10d,
            2.80d);
        var newGapToDefense = Math.Clamp(
            BlendGap(
                _runtime.GapToDefenseWindowSeconds -
                resolution.TimingConsequences.SpacingDeltaSeconds +
                (resolution.PositionConsequences.PositionMaintained ? -0.04d : 0.08d),
                ResolveGapToDefenseWindow(refreshedFieldContext, newActorPosition),
                contestedPersists ? 0.55d : 0.38d),
            0.10d,
            2.80d);

        _runtime = _runtime with
        {
            ActorPosition = newActorPosition,
            PrimaryAttackTargetKey = refreshedFieldContext.PrimaryAttackRival?.EntrantKey,
            PrimaryDefenseTargetKey = refreshedFieldContext.PrimaryDefenseRival?.EntrantKey,
            NearbyEntrantKeys = BuildNearbyEntrantKeys(refreshedFieldContext),
            GapToAttackWindowSeconds = newGapToAttack,
            GapToDefenseWindowSeconds = newGapToDefense,
            OpportunityPressure = Math.Clamp(
                (refreshedFieldContext.OpportunityPressure * 0.52d) +
                (_runtime.OpportunityPressure * 0.18d) +
                (resolution.ActorAdvantageSignal * 0.22d) +
                (contestedPersists ? 0.08d : 0d),
                0d,
                1d),
            ThreatPressure = Math.Clamp(
                (refreshedFieldContext.ThreatPressure * 0.52d) +
                (_runtime.ThreatPressure * 0.18d) +
                (resolution.OpponentAdvantageSignal * 0.22d) +
                (contestedPersists ? 0.08d : 0d),
                0d,
                1d),
            PackCompression = Math.Clamp(
                (refreshedFieldContext.PackCompression * 0.55d) +
                (_runtime.PackCompression * 0.15d) +
                (contestedPersists ? 0.12d : 0d) +
                (resolution.EventIntensity * 0.08d),
                0d,
                1d),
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
                    (resolution.EventIntensity * 0.72d) +
                    (refreshedFieldContext.PackCompression * 0.10d),
                    0d,
                    1d),
                TrafficPressureCarryover = Math.Clamp(
                    (continuity.TrafficPressureCarryover * 0.68d) +
                    (eventContext?.LocalBattleContext.CongestionSeverity ?? 0d) * 0.42d +
                    (refreshedFieldContext.TrafficCompression * 0.12d) +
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

    public Step8SessionOwnerDiagnostics BuildDiagnostics() =>
        new(_actorKey, _startupContext, _windowTraces.ToList());

    private SessionRaceStateRuntime InitializeRuntime() =>
        new(
            _startupContext.ProjectedPosition,
            _startupContext.GapToAttackWindowSeconds,
            _startupContext.GapToDefenseWindowSeconds,
            _startupContext.PrimaryAttackTargetKey,
            _startupContext.PrimaryDefenseTargetKey,
            _startupContext.NearbyEntrantKeys,
            _startupContext.StartupOpportunityPressure,
            _startupContext.StartupThreatPressure,
            _startupContext.StartupPackCompression,
            new RacecraftContinuityContext(
                ContestedOrderPersists: false,
                OngoingAttackWindow: false,
                OngoingDefenseWindow: false,
                SideBySideCarryover: false,
                BattleIntensityCarryover: _startupContext.StartupBattleSeed,
                TrafficPressureCarryover: _startupContext.StartupTrafficSeed,
                IssueManagementPressureCarryover: _startupContext.StartupIssueSeed,
                OpponentLockStrength: 0d,
                ConsecutiveBattleSamples: 0,
                ConsecutiveTrafficSamples: 0));

    private Step8NearbyFieldContext BuildActiveFieldContext(int actorPosition) =>
        Step8SessionProjectionModel.ResolveNearbyFieldContext(_fieldSnapshot, _actorKey, actorPosition);

    private SimulationEntrant? ResolveOpponent(
        string? primaryAttackTargetKey,
        string? primaryDefenseTargetKey,
        RacecraftContinuityContext continuity,
        double opportunityPressure,
        double threatPressure)
    {
        var preferDefense = continuity.OngoingDefenseWindow || threatPressure > opportunityPressure + 0.04d;
        var preferredKey = preferDefense ? primaryDefenseTargetKey : primaryAttackTargetKey;
        if (preferredKey is not null &&
            _projectedField.TryGetValue(preferredKey, out var preferredOpponent))
        {
            return preferredOpponent;
        }

        var secondaryKey = preferDefense ? primaryAttackTargetKey : primaryDefenseTargetKey;
        if (secondaryKey is not null &&
            _projectedField.TryGetValue(secondaryKey, out var secondaryOpponent))
        {
            return secondaryOpponent;
        }

        return _runtime.NearbyEntrantKeys
            .Select(key => _projectedField.GetValueOrDefault(key))
            .FirstOrDefault(entrant => entrant is not null);
    }

    private LocalBattleContext BuildLocalBattleContext(
        SimulationEntrant entrant,
        SimulationEntrant? opponent,
        MinisectorDefinition minisector,
        LapContext lapContext,
        RacecraftContinuityContext continuity,
        Step8NearbyFieldContext activeFieldContext,
        double opportunityPressure,
        double threatPressure,
        double packCompression)
    {
        var actorScore = _projectedScores.GetValueOrDefault(_actorKey);
        var opponentKey = opponent is null ? null : Step8SessionProjectionModel.BuildEntrantKey(opponent);
        var opponentScore = opponentKey is null
            ? actorScore - 2d
            : _projectedScores.GetValueOrDefault(opponentKey, actorScore - 2d);
        var usingDefenseTarget = string.Equals(opponentKey, _runtime.PrimaryDefenseTargetKey, StringComparison.Ordinal);
        var baseGap = usingDefenseTarget ? _runtime.GapToDefenseWindowSeconds : _runtime.GapToAttackWindowSeconds;
        var relativePaceDelta = Math.Clamp(
            ((actorScore - opponentScore) / 8d) +
            (continuity.BattleIntensityCarryover * 0.08d) +
            (opportunityPressure * 0.10d) -
            (threatPressure * 0.06d),
            -1d,
            1d);
        var gapSeconds = Math.Clamp(
            baseGap -
            (continuity.BattleIntensityCarryover * 0.12d) -
            (packCompression * 0.08d) +
            (continuity.SideBySideCarryover ? 0.10d : 0d),
            0.12d,
            1.60d);
        var overlap = Math.Clamp(
            0.14d +
            (Math.Max(0d, 0.78d - gapSeconds) * 0.68d) +
            (Math.Max(0d, relativePaceDelta) * 0.18d) +
            (continuity.BattleIntensityCarryover * 0.22d) +
            (activeFieldContext.PackCompression * 0.08d),
            0d,
            1d);
        var sideBySide = continuity.SideBySideCarryover || overlap >= 0.56d;
        var visibilityCompromised = entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.VisibilityFraction < 0.86d;
        var congestionSeverity = Math.Clamp(
            (lapContext.TrafficDensity * 0.54d) +
            (activeFieldContext.TrafficCompression * 0.22d) +
            (packCompression * 0.12d) +
            (_runtime.NearbyEntrantKeys.Count / 4d * 0.12d),
            0d,
            1d);

        return new LocalBattleContext(
            RelativePaceDelta: relativePaceDelta,
            OverlapFraction: overlap,
            ApproachDeltaSpeedKph: Math.Clamp((relativePaceDelta * 12d) + (continuity.BattleIntensityCarryover * 4d), -8d, 18d),
            DirtyAirSeverity: Math.Clamp(
                (minisector.Phase == MinisectorPhase.Straight ? 0.08d : 0.20d) +
                (Math.Max(0d, 0.95d - gapSeconds) * 0.40d) +
                (activeFieldContext.PackCompression * 0.08d) +
                (continuity.SideBySideCarryover ? 0.06d : 0d),
                0d,
                1d),
            SlipstreamAssistFactor: minisector.Phase == MinisectorPhase.Straight
                ? Math.Clamp(0.14d + (Math.Max(0d, 1.1d - gapSeconds) * 0.34d) + (opportunityPressure * 0.08d), 0d, 0.9d)
                : 0d,
            LineCommitmentPressure: Math.Clamp(
                (sideBySide ? 0.32d : 0.12d) +
                (continuity.BattleIntensityCarryover * 0.18d) +
                (Math.Max(opportunityPressure, threatPressure) * 0.10d) +
                (minisector.Phase == MinisectorPhase.Entry ? 0.18d : 0.08d),
                0d,
                1d),
            OffLineRequirementSeverity: Math.Clamp(
                (sideBySide ? 0.22d : 0.08d) +
                (visibilityCompromised ? 0.10d : 0d) +
                (entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction * 0.24d),
                0d,
                1d),
            CongestionSeverity: congestionSeverity,
            OpponentAttackQuality: Step8SessionProjectionModel.NormalizeProjectionScore(opponentScore + 1.0d),
            OpponentDefenseQuality: Step8SessionProjectionModel.NormalizeProjectionScore(opponentScore + 0.4d),
            OpponentStabilityQuality: Step8SessionProjectionModel.NormalizeProjectionScore(opponentScore),
            OpponentIssuePressure: opponent?.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.IssueSeverity ?? 0d,
            SideBySideState: sideBySide,
            BrakingZoneOpportunity: minisector.Phase == MinisectorPhase.Entry || continuity.OngoingDefenseWindow || threatPressure >= opportunityPressure + 0.04d,
            TractionZoneOpportunity: minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight || continuity.OngoingAttackWindow || opportunityPressure >= threatPressure - 0.03d,
            VisibilityCompromised: visibilityCompromised);
    }

    private DriverEventTriggerType ResolveRequestedTriggerType(
        MinisectorDefinition minisector,
        LapContext lapContext,
        RacecraftContinuityContext continuity,
        LocalBattleContext localBattleContext,
        CarIssueManagementContext issueContext,
        double opportunityPressure,
        double threatPressure,
        Step8NearbyFieldContext activeFieldContext)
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
            (localBattleContext.SideBySideState ||
             threatPressure >= opportunityPressure - 0.05d ||
             minisector.Phase is MinisectorPhase.Entry or MinisectorPhase.Apex))
        {
            return DriverEventTriggerType.DefenseResponse;
        }

        if (continuity.OngoingAttackWindow &&
            (localBattleContext.SideBySideState ||
             opportunityPressure >= threatPressure - 0.05d ||
             minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight))
        {
            return DriverEventTriggerType.OvertakeAttempt;
        }

        if (minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight &&
            localBattleContext.RelativePaceDelta >= -0.06d &&
            (localBattleContext.OverlapFraction >= 0.24d || opportunityPressure >= 0.32d))
        {
            return DriverEventTriggerType.OvertakeAttempt;
        }

        if (minisector.Phase is MinisectorPhase.Entry or MinisectorPhase.Apex &&
            (localBattleContext.OverlapFraction >= 0.20d || threatPressure >= 0.30d))
        {
            return DriverEventTriggerType.DefenseResponse;
        }

        return lapContext.TrafficDensity >= 0.26d ||
               continuity.TrafficPressureCarryover >= 0.22d ||
               activeFieldContext.TrafficCompression >= 0.36d
            ? DriverEventTriggerType.TrafficInteraction
            : DriverEventTriggerType.None;
    }

    private double ResolveTrafficDensity(
        MinisectorDefinition minisector,
        RacecraftContinuityContext continuity,
        Step8NearbyFieldContext activeFieldContext)
    {
        var sessionBias = _sessionType == SessionType.FeatureRace ? 0.18d : 0.08d;
        var phaseBias = minisector.Phase switch
        {
            MinisectorPhase.Entry => 0.06d,
            MinisectorPhase.Apex => 0.08d,
            MinisectorPhase.Exit => 0.04d,
            _ => 0.02d
        };

        return Math.Clamp(
            _fieldSnapshot.FieldDensity +
            sessionBias +
            phaseBias +
            (activeFieldContext.PackCompression * 0.24d) +
            (activeFieldContext.TrafficCompression * 0.18d) +
            (continuity.TrafficPressureCarryover * 0.30d) +
            (continuity.ContestedOrderPersists ? 0.05d : 0d),
            0d,
            0.95d);
    }

    private static IReadOnlyList<string> BuildNearbyEntrantKeys(Step8NearbyFieldContext fieldContext) =>
        fieldContext.FrontWindow
            .Select(rival => rival.EntrantKey)
            .Concat(fieldContext.RearWindow.Select(rival => rival.EntrantKey))
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static double ResolveGapToAttackWindow(Step8NearbyFieldContext fieldContext, int actorPosition) =>
        fieldContext.PrimaryAttackRival is null
            ? 2.40d
            : Math.Clamp(
                0.26d +
                (Math.Max(0d, fieldContext.PrimaryAttackRival.ScoreDelta) * 0.20d) +
                ((actorPosition - 1) / 20d) +
                (fieldContext.PackCompression * 0.12d) -
                (fieldContext.OpportunityPressure * 0.16d),
                0.14d,
                2.40d);

    private static double ResolveGapToDefenseWindow(Step8NearbyFieldContext fieldContext, int actorPosition) =>
        fieldContext.PrimaryDefenseRival is null
            ? 2.40d
            : Math.Clamp(
                0.28d +
                (Math.Max(0d, -fieldContext.PrimaryDefenseRival.ScoreDelta) * 0.16d) +
                ((20 - actorPosition) / 20d * 0.05d) -
                (fieldContext.ThreatPressure * 0.18d),
                0.14d,
                2.40d);

    private static double BlendGap(double currentGap, double targetGap, double currentWeight) =>
        (currentGap * currentWeight) + (targetGap * (1d - currentWeight));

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

    internal sealed record Step8SessionStepContext(
        LapContext LapContext,
        DriverEventTriggerType RequestedTriggerType,
        RacecraftEventContext? EventContext,
        RacecraftContinuityContext ContinuityContext);

    private sealed record SessionRaceStateRuntime(
        int ActorPosition,
        double GapToAttackWindowSeconds,
        double GapToDefenseWindowSeconds,
        string? PrimaryAttackTargetKey,
        string? PrimaryDefenseTargetKey,
        IReadOnlyList<string> NearbyEntrantKeys,
        double OpportunityPressure,
        double ThreatPressure,
        double PackCompression,
        RacecraftContinuityContext ContinuityContext);
}
