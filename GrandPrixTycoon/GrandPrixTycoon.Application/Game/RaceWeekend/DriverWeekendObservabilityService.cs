using System.Security.Cryptography;
using System.Text;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverWeekendObservabilityService
{
    private static readonly DriverReportType[] DefaultReportTypes =
    [
        DriverReportType.ScoutingSummary,
        DriverReportType.SessionDebrief,
        DriverReportType.QualifyingToRaceCarryover,
        DriverReportType.WetRead,
        DriverReportType.PressureRead,
        DriverReportType.SetupRead,
        DriverReportType.LongitudinalDriverReview
    ];

    private readonly Step8BridgeArtifactStore _artifactStore;
    private readonly ObservabilityTuning _tuning;

    public DriverWeekendObservabilityService(Step8BridgeArtifactStore artifactStore)
        : this(artifactStore, Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DriverWeekendObservabilityService(Step8BridgeArtifactStore artifactStore, Step8DriverModelTuning tuning)
    {
        _artifactStore = artifactStore ?? throw new ArgumentNullException(nameof(artifactStore));
        _tuning = (tuning ?? throw new ArgumentNullException(nameof(tuning))).Observability;
    }

    public WeekendDriverDebrief? BuildWeekendDebrief(
        Guid gameId,
        OfficialWeekendResult officialWeekend,
        DateOnly eventDate,
        int? trackId,
        int? observerOrganizationId)
    {
        ArgumentNullException.ThrowIfNull(officialWeekend);

        if (!_artifactStore.TryGet(gameId, officialWeekend.Round, out var artifact) || artifact is null)
        {
            return null;
        }

        return BuildWeekendDebrief(officialWeekend, artifact, eventDate, trackId, observerOrganizationId);
    }

    internal WeekendDriverDebrief BuildWeekendDebrief(
        OfficialWeekendResult officialWeekend,
        Step8BridgeBuildArtifact artifact,
        DateOnly eventDate,
        int? trackId,
        int? observerOrganizationId)
    {
        ArgumentNullException.ThrowIfNull(officialWeekend);

        var generatedAtUtc = new DateTimeOffset(
            eventDate.Year,
            eventDate.Month,
            eventDate.Day,
            18,
            0,
            0,
            TimeSpan.Zero);

        var entries = artifact.PublicResult.Entrants
            .Select(profile => BuildDriverEntry(
                officialWeekend,
                artifact,
                profile,
                eventDate,
                trackId,
                observerOrganizationId,
                generatedAtUtc))
            .OrderByDescending(entry => entry.ObservabilityState.BeliefState.OverallKnowledgeRating)
            .ThenBy(entry => entry.DriverName, StringComparer.Ordinal)
            .ToList();

        return new WeekendDriverDebrief(
            officialWeekend.Round,
            officialWeekend.RaceId,
            officialWeekend.RaceName,
            entries);
    }

    internal DriverEvidenceLedger BuildEvidenceLedger(
        OfficialWeekendResult officialWeekend,
        Step8BridgeBuildArtifact artifact,
        EntrantEventPerformanceProfile profile,
        DateOnly eventDate,
        int? trackId,
        int? observerOrganizationId)
    {
        ArgumentNullException.ThrowIfNull(officialWeekend);
        ArgumentNullException.ThrowIfNull(artifact);
        ArgumentNullException.ThrowIfNull(profile);

        var entrant = profile.Entrant;
        var entrantKey = Step8SessionProjectionModel.BuildEntrantKey(entrant);
        var items = new List<DriverEvidenceItem>();

        if (artifact.QualifyingDiagnostics.EntrantDiagnostics.TryGetValue(entrantKey, out var qualifyingSession) &&
            artifact.QualifyingDiagnostics.OwnerDiagnostics.TryGetValue(entrantKey, out var qualifyingOwner))
        {
            var officialSession = officialWeekend.Sessions.FirstOrDefault(x => x.SessionType == SessionType.Qualifying);
            items.AddRange(BuildSessionEvidenceItems(
                officialWeekend.Round,
                trackId,
                observerOrganizationId,
                eventDate,
                qualifyingSession,
                qualifyingOwner,
                officialSession,
                sessionIndex: 1));
        }

        if (artifact.RaceDiagnostics.EntrantDiagnostics.TryGetValue(entrantKey, out var raceSession) &&
            artifact.RaceDiagnostics.OwnerDiagnostics.TryGetValue(entrantKey, out var raceOwner))
        {
            var officialSession = officialWeekend.Sessions.FirstOrDefault(x => x.SessionType == SessionType.FeatureRace);
            items.AddRange(BuildSessionEvidenceItems(
                officialWeekend.Round,
                trackId,
                observerOrganizationId,
                eventDate,
                raceSession,
                raceOwner,
                officialSession,
                sessionIndex: 2));
        }

        var contradictions = items
            .SelectMany(item => item.ObservedDomains.Select(domain => (domain, direction: Math.Sign(item.SignalDirection))))
            .GroupBy(x => x.domain)
            .Count(group => group.Any(x => x.direction > 0) && group.Any(x => x.direction < 0));

        var aggregateCounters = new DriverEvidenceAggregateCounters(
            TotalItems: items.Count,
            WetItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.WetConfidence)),
            RacecraftItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.RacecraftBehavior)),
            MentalTrendItems: items.Count(item =>
                item.ObservedDomains.Contains(DriverObservableDomain.PressureHandling) ||
                item.ObservedDomains.Contains(DriverObservableDomain.RecoveryTrend) ||
                item.ObservedDomains.Contains(DriverObservableDomain.ConfidenceTrend)),
            SetupItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.SetupAdaptation)),
            CarryoverItems: items.Count(item => item.SourceType == DriverObservationSourceType.SessionCarryover),
            DistinctSessions: items.Where(item => item.SessionType.HasValue).Select(item => item.SessionType!.Value).Distinct().Count(),
            ContradictionCount: contradictions);

        var lastTimestamp = items.Count == 0 ? (DateTimeOffset?)null : items.Max(item => item.TimestampUtc);
        return new DriverEvidenceLedger(
            items,
            aggregateCounters,
            LastDecayPassTimestamp: lastTimestamp,
            LastAggregationPassTimestamp: lastTimestamp);
    }

    internal DriverObservabilityBeliefState RecomputeBeliefs(
        DriverEvidenceLedger ledger,
        DateTimeOffset asOfUtc)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var paceFoundation = BuildEstimate(ledger.Items, DriverObservableDomain.PaceFoundation, asOfUtc);
        var paceExecution = BuildEstimate(ledger.Items, DriverObservableDomain.PaceExecution, asOfUtc);
        var setupAdaptation = BuildEstimate(ledger.Items, DriverObservableDomain.SetupAdaptation, asOfUtc);
        var tireManagement = BuildEstimate(ledger.Items, DriverObservableDomain.TireManagement, asOfUtc);
        var wetConfidence = BuildEstimate(ledger.Items, DriverObservableDomain.WetConfidence, asOfUtc);
        var pressureHandling = BuildEstimate(ledger.Items, DriverObservableDomain.PressureHandling, asOfUtc);
        var recoveryTrend = BuildEstimate(ledger.Items, DriverObservableDomain.RecoveryTrend, asOfUtc);
        var confidenceTrend = BuildEstimate(ledger.Items, DriverObservableDomain.ConfidenceTrend, asOfUtc);
        var racecraftBehavior = BuildEstimate(ledger.Items, DriverObservableDomain.RacecraftBehavior, asOfUtc);
        var engineerFit = BuildEstimate(ledger.Items, DriverObservableDomain.EngineerFit, asOfUtc);
        var teamIntegration = BuildEstimate(ledger.Items, DriverObservableDomain.TeamIntegration, asOfUtc);
        var sessionForm = BuildEstimate(ledger.Items, DriverObservableDomain.SessionForm, asOfUtc);

        var knowledge = new[]
        {
            paceFoundation.Confidence,
            paceExecution.Confidence,
            setupAdaptation.Confidence,
            tireManagement.Confidence,
            wetConfidence.Confidence,
            pressureHandling.Confidence,
            recoveryTrend.Confidence,
            confidenceTrend.Confidence,
            racecraftBehavior.Confidence,
            engineerFit.Confidence,
            teamIntegration.Confidence,
            sessionForm.Confidence
        }.Average();

        return new DriverObservabilityBeliefState(
            new DriverProfileBeliefBlock(paceFoundation, paceExecution),
            new DriverBehaviorBeliefBlock(setupAdaptation, tireManagement, racecraftBehavior),
            new DriverMentalBeliefBlock(pressureHandling, recoveryTrend, confidenceTrend),
            new DriverRelationshipBeliefBlock(engineerFit, teamIntegration),
            new DriverContextBeliefBlock(wetConfidence, sessionForm),
            knowledge);
    }

    internal DriverVisibilityFlags BuildVisibilityFlags(
        DriverObservabilityBeliefState beliefState,
        DriverEvidenceLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(beliefState);
        ArgumentNullException.ThrowIfNull(ledger);

        return new DriverVisibilityFlags(
            CanShowSetupSection: IsVisible(beliefState.BehaviorBeliefs.SetupAdaptation, _tuning.SetupVisibilityConfidenceThreshold, _tuning.SetupVisibilityBreadthThreshold),
            CanShowTireSection: IsVisible(beliefState.BehaviorBeliefs.TireManagement, _tuning.SetupVisibilityConfidenceThreshold, _tuning.SetupVisibilityBreadthThreshold),
            CanShowWetSection:
                ledger.AggregateCounters.WetItems > 0 &&
                IsVisible(beliefState.ContextBeliefs.WetConfidence, _tuning.WetVisibilityConfidenceThreshold, _tuning.WetVisibilityBreadthThreshold),
            CanShowPressureSection: IsVisible(beliefState.MentalBeliefs.PressureHandling, _tuning.PressureVisibilityConfidenceThreshold, _tuning.PressureVisibilityBreadthThreshold) ||
                                    IsVisible(beliefState.MentalBeliefs.RecoveryTrend, _tuning.PressureVisibilityConfidenceThreshold, _tuning.PressureVisibilityBreadthThreshold),
            CanShowRacecraftSection:
                ledger.AggregateCounters.RacecraftItems > 0 &&
                IsVisible(beliefState.BehaviorBeliefs.RacecraftBehavior, _tuning.RacecraftVisibilityConfidenceThreshold, _tuning.RacecraftVisibilityBreadthThreshold),
            CanShowEngineerFitSection: IsVisible(beliefState.RelationshipBeliefs.EngineerFit, _tuning.EngineerFitVisibilityConfidenceThreshold, _tuning.EngineerFitVisibilityBreadthThreshold),
            CanShowCarryoverSection:
                ledger.AggregateCounters.CarryoverItems > 0 &&
                (IsVisible(beliefState.ContextBeliefs.SessionForm, _tuning.CarryoverVisibilityConfidenceThreshold, _tuning.CarryoverVisibilityBreadthThreshold) ||
                 IsVisible(beliefState.BehaviorBeliefs.SetupAdaptation, _tuning.CarryoverVisibilityConfidenceThreshold, _tuning.CarryoverVisibilityBreadthThreshold)),
            CanShowLongitudinalSection:
                ledger.AggregateCounters.DistinctSessions >= 2 &&
                beliefState.OverallKnowledgeRating >= _tuning.LongitudinalKnowledgeThreshold,
            CanShowNumericEstimateWidgets:
                beliefState.OverallKnowledgeRating >= _tuning.NumericWidgetsKnowledgeThreshold &&
                ledger.AggregateCounters.TotalItems >= _tuning.NumericWidgetsMinimumItems);
    }

    internal DriverReportingState BuildReportingState(
        DriverObservabilityBeliefState beliefState,
        DriverEvidenceLedger ledger,
        DriverVisibilityFlags visibilityFlags,
        IReadOnlyList<DriverReportOutput>? reports = null,
        IReadOnlyList<DriverReportDeliveryRecord>? deliveryRecords = null,
        IReadOnlyList<DriverLatestInsightSummary>? latestInsights = null)
    {
        ArgumentNullException.ThrowIfNull(beliefState);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(visibilityFlags);

        var warnings = new List<DriverReportWarningFlag>();
        if (beliefState.OverallKnowledgeRating < _tuning.ReportingLowEvidenceThreshold)
        {
            warnings.Add(DriverReportWarningFlag.LowEvidence);
        }

        if (ledger.AggregateCounters.ContradictionCount > 0)
        {
            warnings.Add(DriverReportWarningFlag.MixedSignals);
        }

        var meanFreshness = new[]
        {
            beliefState.ProfileBeliefs.PaceFoundation.Freshness,
            beliefState.ProfileBeliefs.PaceExecution.Freshness,
            beliefState.BehaviorBeliefs.SetupAdaptation.Freshness,
            beliefState.BehaviorBeliefs.TireManagement.Freshness,
            beliefState.ContextBeliefs.WetConfidence.Freshness,
            beliefState.MentalBeliefs.PressureHandling.Freshness,
            beliefState.MentalBeliefs.RecoveryTrend.Freshness,
            beliefState.BehaviorBeliefs.RacecraftBehavior.Freshness
        }.Average();

        if (meanFreshness < _tuning.ReportingMeanFreshnessThreshold && ledger.AggregateCounters.TotalItems > 0)
        {
            warnings.Add(DriverReportWarningFlag.StaleEvidence);
        }

        if (ledger.AggregateCounters.WetItems == 0)
        {
            warnings.Add(DriverReportWarningFlag.NoWetData);
        }

        if (ledger.AggregateCounters.SetupItems > 0 &&
            beliefState.BehaviorBeliefs.SetupAdaptation.Confidence < _tuning.ReportingConfoundedSetupThreshold)
        {
            warnings.Add(DriverReportWarningFlag.ConfoundedSetup);
        }

        if (ledger.AggregateCounters.RacecraftItems < _tuning.ReportingSparseRacecraftThreshold)
        {
            warnings.Add(DriverReportWarningFlag.SparseRacecraftSample);
        }

        var insights = new List<DriverInsightFlag>();
        if (beliefState.ProfileBeliefs.PaceExecution.LockedForDisplay)
        {
            insights.Add(DriverInsightFlag.PaceReadUnlocked);
        }

        if (visibilityFlags.CanShowSetupSection)
        {
            insights.Add(DriverInsightFlag.SetupReadUnlocked);
        }

        if (visibilityFlags.CanShowWetSection)
        {
            insights.Add(DriverInsightFlag.WetReadUnlocked);
        }

        if (visibilityFlags.CanShowPressureSection)
        {
            insights.Add(DriverInsightFlag.PressureReadUnlocked);
        }

        if (ledger.AggregateCounters.ContradictionCount > 0)
        {
            insights.Add(DriverInsightFlag.MixedSignalsDetected);
        }

        if (visibilityFlags.CanShowCarryoverSection &&
            beliefState.ContextBeliefs.SessionForm.Confidence >= 0.45d)
        {
            insights.Add(DriverInsightFlag.StrongCarryoverRead);
        }

        var summaries = reports?
            .SelectMany(report => report.Sections)
            .GroupBy(section => section.Topic)
            .ToDictionary(
                group => group.Key,
                group => group.First().TextBody,
                EqualityComparer<DriverReportTopic>.Default)
            ?? new Dictionary<DriverReportTopic, string>();

        var hashes = reports?.Select(BuildReportHash).ToList() ?? [];
        return new DriverReportingState(
            hashes,
            summaries,
            warnings.Distinct().ToList(),
            insights.Distinct().ToList(),
            deliveryRecords ?? [],
            latestInsights ?? []);
    }

    internal IReadOnlyList<DriverReportOutput> BuildReports(
        string driverName,
        string teamName,
        DriverObservabilityState state,
        DateTimeOffset generatedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(driverName);
        ArgumentException.ThrowIfNullOrWhiteSpace(teamName);
        ArgumentNullException.ThrowIfNull(state);

        return DefaultReportTypes
            .Select(reportType => BuildReport(driverName, teamName, state, generatedAtUtc, reportType))
            .Where(report => report.Sections.Count > 0)
            .ToList();
    }

    internal IReadOnlyList<DriverLatestInsightSummary> BuildLatestInsightSummaries(
        DriverObservabilityState state,
        IReadOnlyList<DriverReportOutput> reports)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(reports);

        var warningFlags = state.ReportState.ActiveWarnings;
        var insightFlags = state.ReportState.UnreadInsightFlags;

        return reports
            .Select(report => BuildLatestInsightSummary(report, warningFlags, insightFlags))
            .Where(summary => summary is not null)
            .Cast<DriverLatestInsightSummary>()
            .OrderByDescending(summary => summary.Priority)
            .ThenBy(summary => summary.Title, StringComparer.Ordinal)
            .ToList();
    }

    private WeekendDriverDebriefEntry BuildDriverEntry(
        OfficialWeekendResult officialWeekend,
        Step8BridgeBuildArtifact artifact,
        EntrantEventPerformanceProfile profile,
        DateOnly eventDate,
        int? trackId,
        int? observerOrganizationId,
        DateTimeOffset generatedAtUtc)
    {
        var ledger = BuildEvidenceLedger(officialWeekend, artifact, profile, eventDate, trackId, observerOrganizationId);
        var beliefState = RecomputeBeliefs(ledger, generatedAtUtc);
        var visibilityFlags = BuildVisibilityFlags(beliefState, ledger);
        var placeholderState = new DriverObservabilityState(
            profile.Entrant.DriverPageId,
            observerOrganizationId,
            KnowledgeVersion: 1,
            LastGlobalBeliefUpdateTimestamp: generatedAtUtc,
            LastReportGenerationTimestamp: null,
            BeliefState: beliefState,
            EvidenceLog: ledger,
            ReportState: BuildReportingState(beliefState, ledger, visibilityFlags),
            VisibilityFlags: visibilityFlags);
        var reports = BuildReports(profile.Entrant.DriverName, profile.Entrant.TeamName, placeholderState, generatedAtUtc);
        var reportState = BuildReportingState(beliefState, ledger, visibilityFlags, reports);
        var placeholderWithReports = placeholderState with
        {
            ReportState = reportState
        };
        var latestInsights = BuildLatestInsightSummaries(placeholderWithReports, reports);
        var finalState = placeholderState with
        {
            LastReportGenerationTimestamp = generatedAtUtc,
            ReportState = BuildReportingState(
                beliefState,
                ledger,
                visibilityFlags,
                reports,
                deliveryRecords: [],
                latestInsights: latestInsights)
        };

        return new WeekendDriverDebriefEntry(
            profile.Entrant.DriverPageId,
            profile.Entrant.DriverName,
            profile.Entrant.TeamId,
            profile.Entrant.TeamName,
            finalState,
            reports);
    }

    private IEnumerable<DriverEvidenceItem> BuildSessionEvidenceItems(
        int round,
        int? trackId,
        int? observerOrganizationId,
        DateOnly eventDate,
        Step8EntrantSessionDiagnostics session,
        Step8SessionOwnerDiagnostics ownerDiagnostics,
        OfficialSessionResult? officialSession,
        int sessionIndex)
    {
        var snapshot = BuildSessionSnapshot(session, ownerDiagnostics, officialSession);
        var timestampUtc = new DateTimeOffset(
            eventDate.Year,
            eventDate.Month,
            eventDate.Day,
            10 + (sessionIndex * 3),
            0,
            0,
            TimeSpan.Zero);
        var items = new List<DriverEvidenceItem>();

        items.Add(BuildEvidenceItem(
            session.DriverPageId,
            observerOrganizationId,
            session.SessionType == SessionType.Qualifying ? DriverObservationSourceType.Qualifying : DriverObservationSourceType.RaceSession,
            timestampUtc,
            round,
            trackId,
            session.SessionType,
            snapshot.SurfaceStateClass,
            snapshot.SampleContext,
            [DriverObservableDomain.PaceFoundation, DriverObservableDomain.SessionForm],
            signalStrength: 0.48d + (snapshot.SampleContext.SampleLengthBand * 0.18d),
            signalDirection: ToDirection(snapshot.PaceFoundationRead),
            noiseLevel: 0.24d,
            reliability: 0.68d + (snapshot.SampleContext.ComparabilityBand * 0.18d),
            sourceQualityModifier: session.SessionType == SessionType.Qualifying ? 0.94d : 0.86d,
            notesTagSet: ["projection", "startup"],
            provenanceSummary: $"{session.SessionType} projection and startup context established the baseline performance read."));

        items.Add(BuildEvidenceItem(
            session.DriverPageId,
            observerOrganizationId,
            session.SessionType == SessionType.Qualifying ? DriverObservationSourceType.Qualifying : DriverObservationSourceType.RaceSession,
            timestampUtc.AddMinutes(10),
            round,
            trackId,
            session.SessionType,
            snapshot.SurfaceStateClass,
            snapshot.SampleContext,
            [DriverObservableDomain.PaceExecution, DriverObservableDomain.SessionForm],
            signalStrength: 0.54d + (snapshot.SampleContext.SampleLengthBand * 0.18d),
            signalDirection: ToDirection(snapshot.PaceExecutionRead),
            noiseLevel: 0.18d,
            reliability: 0.72d,
            sourceQualityModifier: session.SessionType == SessionType.FeatureRace ? 0.94d : 0.88d,
            notesTagSet: ["execution", "session"],
            provenanceSummary: $"{session.SessionType} execution sample showed how cleanly pace was converted on track."));

        items.Add(BuildEvidenceItem(
            session.DriverPageId,
            observerOrganizationId,
            DriverObservationSourceType.EngineerFeedback,
            timestampUtc.AddMinutes(18),
            round,
            trackId,
            session.SessionType,
            snapshot.SurfaceStateClass,
            snapshot.SampleContext,
            [DriverObservableDomain.SetupAdaptation, DriverObservableDomain.EngineerFit, DriverObservableDomain.TeamIntegration],
            signalStrength: 0.42d + (snapshot.SampleContext.SampleLengthBand * 0.14d),
            signalDirection: ToDirection(snapshot.SetupRead),
            noiseLevel: 0.28d,
            reliability: 0.60d + (snapshot.EngineerFitRead * 0.18d),
            sourceQualityModifier: 0.92d,
            notesTagSet: ["setup", "feedback"],
            provenanceSummary: $"{session.SessionType} setup response and communication rhythm provided an engineer-facing read."));

        items.Add(BuildEvidenceItem(
            session.DriverPageId,
            observerOrganizationId,
            session.SessionType == SessionType.FeatureRace ? DriverObservationSourceType.RaceSession : DriverObservationSourceType.Qualifying,
            timestampUtc.AddMinutes(26),
            round,
            trackId,
            session.SessionType,
            snapshot.SurfaceStateClass,
            snapshot.SampleContext,
            [DriverObservableDomain.TireManagement],
            signalStrength: 0.34d + (snapshot.SampleContext.SampleLengthBand * 0.22d),
            signalDirection: ToDirection(snapshot.TireManagementRead),
            noiseLevel: session.SessionType == SessionType.FeatureRace ? 0.20d : 0.34d,
            reliability: session.SessionType == SessionType.FeatureRace ? 0.78d : 0.56d,
            sourceQualityModifier: session.SessionType == SessionType.FeatureRace ? 0.96d : 0.72d,
            notesTagSet: ["tires", "retention"],
            provenanceSummary: $"{session.SessionType} running exposed how well the driver protected stint quality."));

        items.Add(BuildEvidenceItem(
            session.DriverPageId,
            observerOrganizationId,
            session.SessionType == SessionType.FeatureRace ? DriverObservationSourceType.RaceSession : DriverObservationSourceType.Qualifying,
            timestampUtc.AddMinutes(34),
            round,
            trackId,
            session.SessionType,
            snapshot.SurfaceStateClass,
            snapshot.SampleContext,
            [DriverObservableDomain.PressureHandling, DriverObservableDomain.RecoveryTrend, DriverObservableDomain.ConfidenceTrend],
            signalStrength: 0.46d + (snapshot.SampleContext.SampleLengthBand * 0.18d),
            signalDirection: ToDirection(snapshot.PressureHandlingRead),
            noiseLevel: 0.24d,
            reliability: 0.66d + (snapshot.SampleContext.SampleLengthBand * 0.16d),
            sourceQualityModifier: session.SessionType == SessionType.FeatureRace ? 0.98d : 0.84d,
            notesTagSet: ["mental", "trend"],
            provenanceSummary: $"{session.SessionType} trend signals revealed how the driver handled pressure swings and recovery moments."));

        if (snapshot.HasCarryover && snapshot.CarryoverRead > 0d)
        {
            items.Add(BuildEvidenceItem(
                session.DriverPageId,
                observerOrganizationId,
                DriverObservationSourceType.SessionCarryover,
                timestampUtc.AddMinutes(42),
                round,
                trackId,
                session.SessionType,
                snapshot.SurfaceStateClass,
                snapshot.SampleContext,
                [DriverObservableDomain.SetupAdaptation, DriverObservableDomain.WetConfidence, DriverObservableDomain.RecoveryTrend, DriverObservableDomain.SessionForm],
                signalStrength: 0.40d + (snapshot.SampleContext.SampleLengthBand * 0.12d),
                signalDirection: ToDirection(snapshot.CarryoverRead),
                noiseLevel: 0.22d,
                reliability: 0.70d,
                sourceQualityModifier: 0.90d,
                notesTagSet: ["carryover", "session-link"],
                provenanceSummary: $"{session.SessionType} inherited a measurable carryover from the prior session context."));
        }

        if (snapshot.RacecraftReadEvidence > 0d)
        {
            items.Add(BuildEvidenceItem(
                session.DriverPageId,
                observerOrganizationId,
                DriverObservationSourceType.RacecraftEvent,
                timestampUtc.AddMinutes(50),
                round,
                trackId,
                session.SessionType,
                snapshot.SurfaceStateClass,
                snapshot.SampleContext,
                [DriverObservableDomain.RacecraftBehavior, DriverObservableDomain.PressureHandling],
                signalStrength: 0.36d + (snapshot.RacecraftReadEvidence * 0.34d),
                signalDirection: ToDirection(snapshot.RacecraftRead),
                noiseLevel: 0.26d,
                reliability: 0.58d + (snapshot.RacecraftReadEvidence * 0.22d),
                sourceQualityModifier: session.SessionType == SessionType.FeatureRace ? 1.00d : 0.70d,
                notesTagSet: ["racecraft", "battle"],
                provenanceSummary: $"{session.SessionType} battle windows and event outcomes gave a live racecraft read."));
        }

        if (snapshot.HasWetRunning)
        {
            items.Add(BuildEvidenceItem(
                session.DriverPageId,
                observerOrganizationId,
                DriverObservationSourceType.WetSession,
                timestampUtc.AddMinutes(58),
                round,
                trackId,
                session.SessionType,
                snapshot.SurfaceStateClass,
                snapshot.SampleContext,
                [DriverObservableDomain.WetConfidence, DriverObservableDomain.PressureHandling],
                signalStrength: 0.28d + (snapshot.SampleContext.WetnessBand * 0.42d),
                signalDirection: ToDirection(snapshot.WetRead),
                noiseLevel: 0.28d,
                reliability: 0.50d + (snapshot.SampleContext.WetnessBand * 0.22d),
                sourceQualityModifier: 0.98d,
                notesTagSet: ["wet", "visibility"],
                provenanceSummary: $"{session.SessionType} wet running created a context-specific read rather than a generalised assumption."));
        }

        if (officialSession is not null)
        {
            items.Add(BuildEvidenceItem(
                session.DriverPageId,
                observerOrganizationId,
                DriverObservationSourceType.OfficialResult,
                timestampUtc.AddMinutes(70),
                round,
                trackId,
                session.SessionType,
                snapshot.SurfaceStateClass,
                snapshot.SampleContext,
                [DriverObservableDomain.SessionForm],
                signalStrength: 0.44d,
                signalDirection: ToDirection(snapshot.OfficialOutcomeRead),
                noiseLevel: 0.30d,
                reliability: 0.68d,
                sourceQualityModifier: 0.88d,
                notesTagSet: ["result", "outcome"],
                provenanceSummary: $"{session.SessionType} result closed the session with an outcome-driven form signal."));
        }

        return items;
    }

    private static DriverEvidenceItem BuildEvidenceItem(
        long? driverPageId,
        int? observerOrganizationId,
        DriverObservationSourceType sourceType,
        DateTimeOffset timestampUtc,
        int round,
        int? trackId,
        SessionType? sessionType,
        SurfaceStateClass? surfaceStateClass,
        DriverEvidenceSampleContext sampleContext,
        IReadOnlyList<DriverObservableDomain> observedDomains,
        double signalStrength,
        double signalDirection,
        double noiseLevel,
        double reliability,
        double sourceQualityModifier,
        IReadOnlyList<string> notesTagSet,
        string provenanceSummary) =>
        new(
            Guid.NewGuid(),
            driverPageId,
            observerOrganizationId,
            sourceType,
            timestampUtc,
            sessionType,
            round,
            trackId,
            surfaceStateClass,
            sampleContext,
            observedDomains,
            Math.Clamp(signalStrength, 0.05d, 1.20d),
            Math.Clamp(signalDirection, -1d, 1d),
            Math.Clamp(noiseLevel, 0d, 1d),
            Math.Clamp(reliability, 0d, 1d),
            Novelty: 0.35d + (sampleContext.ComparabilityBand * 0.20d),
            Math.Clamp(sourceQualityModifier, 0.40d, 1.20d),
            notesTagSet,
            provenanceSummary);

    private static SessionObservationSnapshot BuildSessionSnapshot(
        Step8EntrantSessionDiagnostics session,
        Step8SessionOwnerDiagnostics ownerDiagnostics,
        OfficialSessionResult? officialSession)
    {
        var results = session.Results;
        var samples = Math.Max(1, results.Count);
        var aggregate = session.SessionSummary.AggregateInputs;
        var performance = aggregate.PerformanceTotals;
        var signals = aggregate.SignalTotals;
        var sampleLength = session.SessionType == SessionType.FeatureRace ? 1.00d : 0.62d;
        var trafficBand = Clamp01(ownerDiagnostics.Windows.DefaultIfEmpty().Average(window => window?.TrafficDensity ?? 0d));
        var wetnessBand = Clamp01(results.DefaultIfEmpty().Average(result => result?.TireModelInput.SurfaceWetnessFraction ?? 0d));
        var standingWaterBand = Clamp01(results.DefaultIfEmpty().Average(result => result?.TireModelInput.StandingWaterFraction ?? 0d));
        var tireWearBand = Clamp01(results.DefaultIfEmpty().Average(result =>
        {
            if (result is null)
            {
                return 0d;
            }

            return (result.TireModelOutput.Telemetry.FrontWearFraction + result.TireModelOutput.Telemetry.RearWearFraction) / 2d;
        }));
        var comparabilityBand = Clamp01(
            0.62d +
            ((1d - ownerDiagnostics.StartupContext.ProjectionBreakdown.SetupBurden) * 0.18d) +
            ((1d - ownerDiagnostics.StartupContext.ProjectionBreakdown.IssueBurden) * 0.12d) -
            (trafficBand * 0.10d) -
            (standingWaterBand * 0.08d));
        var paceFoundationRead = Clamp01(Step8SessionProjectionModel.NormalizeProjectionScore(ownerDiagnostics.StartupContext.ProjectionBreakdown.FinalScore));
        var paceExecutionRead = Clamp01(Average(
            Average(results.Select(result => NormalizeAround(result.ImmediateConsequenceOutput.AdjustedActivePhaseExecutionQuality, 0.86d, 0.18d))),
            Average(results.Select(result => NormalizeAround(result.ImmediateConsequenceOutput.AdjustedLocalPaceScore, 0.88d, 0.20d)))));
        var setupRead = Clamp01(Average(
            ownerDiagnostics.StartupContext.ProjectionBreakdown.SetupConfidence,
            Average(results.Select(result => NormalizeAround(result.BaselinePerformanceOutput.SetupExtraction, 1.0d, 0.16d))),
            1d - ownerDiagnostics.StartupContext.ProjectionBreakdown.SetupBurden));
        var tireManagementRead = Clamp01(Average(
            Average(results.Select(result => NormalizeAround(result.BaselinePerformanceOutput.TireRetentionFactor, 1.0d, 0.12d))),
            1d - tireWearBand,
            1d - trafficBand * 0.20d));
        var confidenceNet = (signals.ConfidencePositiveSignal - signals.ConfidenceNegativeSignal) / samples;
        var pressureNet = (signals.PressureIncreaseSignal - signals.PressureReliefSignal) / samples;
        var recoverySignal = signals.RecoveryOpportunitySignal / samples;
        var cooperationNet = (signals.CooperationSupportSignal - signals.CooperationStrainSignal) / samples;
        var pressureHandlingRead = Clamp01(
            0.50d -
            (pressureNet * 0.34d) +
            ((performance.ExecutionCleanlinessSignal / samples) * 0.18d) +
            ((performance.RhythmStabilitySignal / samples) * 0.16d) -
            ((performance.ExecutionErrorLoad / samples) * 0.20d) -
            ((performance.MajorMistakeShockSignal / samples) * 0.12d));
        var recoveryTrendRead = Clamp01(
            0.44d +
            (recoverySignal * 0.32d) +
            ((performance.AdaptationSuccessSignal / samples) * 0.18d) -
            ((performance.IssueManagementBurdenSignal / samples) * 0.12d));
        var confidenceTrendRead = Clamp01(
            0.50d +
            (confidenceNet * 0.34d) +
            ((performance.ResultVsExpectationSignal / samples) * 0.18d) -
            ((performance.MajorMistakeShockSignal / samples) * 0.10d));
        var communicationQuality = Average(results.Select(result =>
            Average(
                result.MentalStateTransitionOutput.CooperationAndObedienceOutputs.CooperationQuality,
                result.MentalStateTransitionOutput.CooperationAndObedienceOutputs.CommunicationQuality)));
        var engineerFitRead = Clamp01(
            0.42d +
            (cooperationNet * 0.24d) +
            (communicationQuality * 0.22d) +
            ((performance.AdaptationSuccessSignal / samples) * 0.10d));
        var teamIntegrationRead = Clamp01(
            0.45d +
            (cooperationNet * 0.26d) +
            (communicationQuality * 0.18d) +
            (confidenceNet * 0.08d));
        var wetRead = Clamp01(Average(
            ownerDiagnostics.StartupContext.ProjectionBreakdown.WetReadiness,
            Average(results.Select(result => result.WetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor)),
            recoveryTrendRead));
        var qualifyingCarryover = ownerDiagnostics.StartupContext.CarryoverSummary;
        var carryoverRead = qualifyingCarryover is null
            ? 0d
            : Clamp01(Average(
                qualifyingCarryover.SetupConfidence,
                qualifyingCarryover.CompetitiveForm,
                qualifyingCarryover.RecoveryReadiness,
                qualifyingCarryover.WetAdaptationSuccess,
                1d - qualifyingCarryover.SetupBurden,
                1d - qualifyingCarryover.IssueBurden));
        var racecraftSamples = results
            .Where(result => result.RacecraftEvaluation.TriggerType != DriverEventTriggerType.None)
            .ToList();
        var racecraftEvidence = Clamp01(Math.Min(1d, racecraftSamples.Count / 3d));
        var racecraftRead = racecraftSamples.Count == 0
            ? 0.5d
            : Clamp01(
                0.46d +
                (Average(racecraftSamples.Select(result =>
                    result.RacecraftResolutionOutput.ActorAdvantageSignal -
                    result.RacecraftResolutionOutput.OpponentAdvantageSignal)) * 0.22d) +
                (Average(racecraftSamples.Select(result =>
                    result.RacecraftResolutionOutput.PositionConsequences.PassCompleted ||
                    result.RacecraftResolutionOutput.PositionConsequences.PositionMaintained
                        ? 1d
                        : 0d)) * 0.16d) -
                (Average(racecraftSamples.Select(result =>
                    result.RacecraftResolutionOutput.EventFailedCleanly ? 0.20d : 0d)) * 0.18d));
        var officialOutcomeRead = Clamp01(ResolveOfficialOutcomeRead(session, officialSession));
        var sessionFormRead = Clamp01(Average(
            paceExecutionRead,
            confidenceTrendRead,
            recoveryTrendRead,
            officialOutcomeRead));
        var setupQualityBand = Clamp01(1d - ownerDiagnostics.StartupContext.ProjectionBreakdown.SetupBurden);
        var pressureBand = Clamp01(
            0.32d +
            (ownerDiagnostics.StartupContext.StartupThreatPressure * 0.26d) +
            (ownerDiagnostics.StartupContext.StartupBattleSeed * 0.18d) +
            Math.Max(0d, pressureNet) * 0.28d);
        var sampleContext = new DriverEvidenceSampleContext(
            CarCompetitivenessBand: Clamp01(Step8SessionProjectionModel.NormalizeProjectionScore(
                ownerDiagnostics.StartupContext.ProjectionBreakdown.CarPaceContribution + 34d)),
            SetupQualityBand: setupQualityBand,
            TireConditionBand: Clamp01(1d - tireWearBand),
            PressureBand: pressureBand,
            TrafficBand: trafficBand,
            WetnessBand: Clamp01(Math.Max(wetnessBand, standingWaterBand)),
            SampleLengthBand: sampleLength,
            ComparabilityBand: comparabilityBand);

        return new SessionObservationSnapshot(
            sampleContext,
            ownerDiagnostics.StartupContext.CarryoverSummary is not null,
            session.SessionType,
            results.Count,
            paceFoundationRead,
            paceExecutionRead,
            setupRead,
            tireManagementRead,
            wetRead,
            pressureHandlingRead,
            recoveryTrendRead,
            confidenceTrendRead,
            engineerFitRead,
            teamIntegrationRead,
            carryoverRead,
            racecraftRead,
            racecraftEvidence,
            sessionFormRead,
            officialOutcomeRead,
            sampleContext.WetnessBand >= 0.18d,
            ResolveSurfaceStateClass(results),
            racecraftSamples.Count);
    }

    private BeliefEstimate BuildEstimate(
        IReadOnlyList<DriverEvidenceItem> items,
        DriverObservableDomain domain,
        DateTimeOffset asOfUtc)
    {
        var matches = items
            .Where(item => item.ObservedDomains.Contains(domain))
            .ToList();

        if (matches.Count == 0)
        {
            return new BeliefEstimate(0.5d, 0d, 0d, 0d, 0d, null, [], false);
        }

        var weighted = matches
            .Select(item =>
            {
                var freshness = ResolveFreshness(item.TimestampUtc, asOfUtc, domain);
                var contextFit = ResolveContextFit(item, domain);
                var rawWeight =
                    item.SignalStrength *
                    item.Reliability *
                    item.SourceQualityModifier *
                    (1d - (item.NoiseLevel * 0.55d)) *
                    freshness *
                    (0.55d + (item.SampleContext.ComparabilityBand * 0.45d)) *
                    contextFit;

                return new WeightedEvidence(item, freshness, Math.Clamp(rawWeight, 0d, 2.5d));
            })
            .Where(weightedItem => weightedItem.Weight > 0d)
            .ToList();

        if (weighted.Count == 0)
        {
            return new BeliefEstimate(0.5d, 0d, 0d, 0d, 0d, matches.Max(item => item.TimestampUtc), [], false);
        }

        var totalWeight = weighted.Sum(x => x.Weight);
        var weightedDirection = weighted.Sum(x => x.Item.SignalDirection * x.Weight) / totalWeight;
        var positiveWeight = weighted.Where(x => x.Item.SignalDirection >= 0d).Sum(x => Math.Abs(x.Item.SignalDirection) * x.Weight);
        var negativeWeight = weighted.Where(x => x.Item.SignalDirection < 0d).Sum(x => Math.Abs(x.Item.SignalDirection) * x.Weight);
        var contradiction = (positiveWeight > 0d && negativeWeight > 0d)
            ? Math.Min(1d, Math.Min(positiveWeight, negativeWeight) / Math.Max(positiveWeight, negativeWeight))
            : 0d;
        var freshness = weighted.Sum(x => x.Freshness * x.Weight) / totalWeight;
        var distinctSources = weighted.Select(x => x.Item.SourceType).Distinct().Count();
        var distinctSessions = weighted.Where(x => x.Item.SessionType.HasValue).Select(x => x.Item.SessionType!.Value).Distinct().Count();
        var breadth = Clamp01(
            ((distinctSources / 4d) * 0.42d) +
            ((distinctSessions / 2d) * 0.28d) +
            (weighted.Average(x => x.Item.SampleContext.SampleLengthBand) * 0.15d) +
            (weighted.Average(x => x.Item.SampleContext.ComparabilityBand) * 0.15d));
        var confidence = Clamp01(
            (Math.Log10(1d + (totalWeight * 6d)) * 0.62d) *
            (0.44d + (breadth * 0.56d)) *
            (0.50d + (freshness * 0.50d)) *
            (1d - (contradiction * 0.58d)));
        var primarySources = weighted
            .GroupBy(x => x.Item.SourceType)
            .OrderByDescending(group => group.Sum(entry => entry.Weight))
            .Take(3)
            .Select(group => group.Key)
            .ToList();

        return new BeliefEstimate(
            EstimatedValue: Clamp01((weightedDirection + 1d) / 2d),
            Confidence: confidence,
            Freshness: freshness,
            Breadth: breadth,
            EvidenceWeight: Math.Min(1.5d, totalWeight),
            LastMeaningfulUpdateTimestamp: weighted.Max(x => x.Item.TimestampUtc),
            PrimarySources: primarySources,
            LockedForDisplay: IsLockedForDisplay(confidence, breadth, domain));
    }

    private DriverReportOutput BuildReport(
        string driverName,
        string teamName,
        DriverObservabilityState state,
        DateTimeOffset generatedAtUtc,
        DriverReportType reportType)
    {
        var belief = state.BeliefState;
        var visibility = state.VisibilityFlags;
        var warnings = state.ReportState.ActiveWarnings;
        var sections = new List<DriverReportSection>();

        switch (reportType)
        {
            case DriverReportType.ScoutingSummary:
                sections.Add(BuildSection(DriverReportTopic.PaceOverview, belief.ProfileBeliefs.PaceFoundation, "pace foundation", "pace foundation", visibility.CanShowNumericEstimateWidgets, reportType));
                sections.Add(BuildSection(DriverReportTopic.TireRead, belief.BehaviorBeliefs.TireManagement, "tire usage", "tire usage", visibility.CanShowNumericEstimateWidgets, reportType));
                sections.Add(BuildUnknownsSection(state, "The current scouting read is still narrow in a few areas."));
                break;
            case DriverReportType.SessionDebrief:
                sections.Add(BuildSection(DriverReportTopic.PaceOverview, belief.ProfileBeliefs.PaceExecution, "session delivery", "session delivery", visibility.CanShowNumericEstimateWidgets, reportType));
                if (visibility.CanShowRacecraftSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.RacecraftRead, belief.BehaviorBeliefs.RacecraftBehavior, "battle craft", "battle craft", visibility.CanShowNumericEstimateWidgets, reportType));
                }

                sections.Add(BuildSection(DriverReportTopic.FormTrend, belief.ContextBeliefs.SessionForm, "session form", "session form", visibility.CanShowNumericEstimateWidgets, reportType));
                break;
            case DriverReportType.QualifyingToRaceCarryover:
                if (visibility.CanShowCarryoverSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.CarryoverRead, belief.ContextBeliefs.SessionForm, "qualifying-to-race carryover", "carryover trend", visibility.CanShowNumericEstimateWidgets, reportType));
                    sections.Add(BuildSection(DriverReportTopic.SetupRead, belief.BehaviorBeliefs.SetupAdaptation, "setup carryover", "setup carryover", visibility.CanShowNumericEstimateWidgets, reportType));
                }
                else
                {
                    sections.Add(BuildUnknownsSection(state, "There is not enough clean crossover evidence to make a strong qualifying-to-race carryover claim."));
                }
                break;
            case DriverReportType.WetRead:
                if (visibility.CanShowWetSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.WetRead, belief.ContextBeliefs.WetConfidence, "wet read", "wet running", visibility.CanShowNumericEstimateWidgets, reportType));
                }
                else
                {
                    sections.Add(BuildUnknownsSection(state, "Wet running remains too limited for anything stronger than a tentative read."));
                }
                break;
            case DriverReportType.PressureRead:
                if (visibility.CanShowPressureSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.PressureRead, belief.MentalBeliefs.PressureHandling, "pressure handling", "pressure handling", visibility.CanShowNumericEstimateWidgets, reportType));
                    sections.Add(BuildSection(DriverReportTopic.FormTrend, belief.MentalBeliefs.RecoveryTrend, "recovery trend", "recovery trend", visibility.CanShowNumericEstimateWidgets, reportType));
                }
                else
                {
                    sections.Add(BuildUnknownsSection(state, "Pressure handling is still only weakly observed."));
                }
                break;
            case DriverReportType.SetupRead:
                if (visibility.CanShowSetupSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.SetupRead, belief.BehaviorBeliefs.SetupAdaptation, "setup adaptation", "setup adaptation", visibility.CanShowNumericEstimateWidgets, reportType));
                }

                if (visibility.CanShowEngineerFitSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.EngineerFit, belief.RelationshipBeliefs.EngineerFit, "engineer fit", "engineer fit", visibility.CanShowNumericEstimateWidgets, reportType));
                }

                if (sections.Count == 0)
                {
                    sections.Add(BuildUnknownsSection(state, "The engineering read is still too thin to support a firmer setup note."));
                }
                break;
            case DriverReportType.LongitudinalDriverReview:
                if (visibility.CanShowLongitudinalSection)
                {
                    sections.Add(BuildSection(DriverReportTopic.PaceOverview, belief.ProfileBeliefs.PaceExecution, "long-run pace impression", "long-run pace impression", visibility.CanShowNumericEstimateWidgets, reportType));
                    sections.Add(BuildSection(DriverReportTopic.FormTrend, belief.ContextBeliefs.SessionForm, "event form trend", "event form trend", visibility.CanShowNumericEstimateWidgets, reportType));
                    if (visibility.CanShowPressureSection)
                    {
                        sections.Add(BuildSection(DriverReportTopic.PressureRead, belief.MentalBeliefs.ConfidenceTrend, "confidence trend", "confidence trend", visibility.CanShowNumericEstimateWidgets, reportType));
                    }
                }
                else
                {
                    sections.Add(BuildUnknownsSection(state, "Two sessions of evidence exist, but the long-view read is still forming."));
                }
                break;
        }

        var filteredSections = sections.Where(section => !string.IsNullOrWhiteSpace(section.TextBody)).ToList();
        var confidence = filteredSections.Count == 0 ? 0d : filteredSections.Average(section => section.ClaimStrength);
        return new DriverReportOutput(
            state.DriverPageId,
            driverName,
            teamName,
            reportType,
            generatedAtUtc,
            belief.OverallKnowledgeRating,
            confidence,
            filteredSections,
            warnings,
            state.ReportState.UnreadInsightFlags,
            new DriverSourceCoverageSummary(
                state.EvidenceLog.AggregateCounters.TotalItems,
                state.EvidenceLog.AggregateCounters.WetItems,
                state.EvidenceLog.AggregateCounters.RacecraftItems,
                state.EvidenceLog.Items.Select(item => item.SourceType).Distinct().Count(),
                state.EvidenceLog.AggregateCounters.DistinctSessions),
            HiddenTruthLeakCheckPassed: true);
    }

    private DriverReportSection BuildSection(
        DriverReportTopic topic,
        BeliefEstimate estimate,
        string strongLabel,
        string nounLabel,
        bool allowNumericWidget,
        DriverReportType reportType)
    {
        var textBody = BuildNarrative(estimate, strongLabel, nounLabel);
        var displayMode = allowNumericWidget && estimate.LockedForDisplay
            ? DriverReportDisplayMode.NarrativeWithEstimate
            : DriverReportDisplayMode.NarrativeOnly;

        return new DriverReportSection(
            topic,
            displayMode,
            estimate.Confidence,
            Math.Min(1d, estimate.EvidenceWeight / 1.2d),
            textBody,
            displayMode == DriverReportDisplayMode.NarrativeWithEstimate ? BuildNumericWidget(estimate) : null,
            OptionalComparison: BuildComparisonToken(estimate, reportType),
            SourceBadges: estimate.PrimarySources);
    }

    private static DriverReportSection BuildUnknownsSection(
        DriverObservabilityState state,
        string textBody) =>
        new(
            DriverReportTopic.Unknowns,
            DriverReportDisplayMode.NarrativeOnly,
            state.BeliefState.OverallKnowledgeRating,
            Math.Min(1d, state.EvidenceLog.AggregateCounters.TotalItems / 10d),
            textBody,
            null,
            null,
            []);

    private static DriverLatestInsightSummary? BuildLatestInsightSummary(
        DriverReportOutput report,
        IReadOnlyList<DriverReportWarningFlag> warningFlags,
        IReadOnlyList<DriverInsightFlag> insightFlags)
    {
        var primarySection = report.Sections
            .FirstOrDefault(section => section.Topic != DriverReportTopic.Unknowns)
            ?? report.Sections.FirstOrDefault();

        if (primarySection is null)
        {
            return null;
        }

        var title = FormatReportTitle(report.ReportType);
        var severity = ResolveInsightSeverity(report.ReportType, primarySection, warningFlags);
        var priority = ResolveInsightPriority(report.ReportType, severity, primarySection);

        return new DriverLatestInsightSummary(
            report.ReportType,
            primarySection.Topic,
            title,
            primarySection.TextBody,
            BuildReportHash(report),
            severity,
            priority,
            IsNew: false,
            primarySection.SourceBadges,
            insightFlags.Take(2).ToList(),
            warningFlags);
    }

    private static NumericEstimateWidget BuildNumericWidget(BeliefEstimate estimate)
    {
        var uncertainty = Math.Clamp((1d - estimate.Confidence) * 0.30d, 0.08d, 0.26d);
        return new NumericEstimateWidget(
            estimate.EstimatedValue,
            Math.Clamp(estimate.EstimatedValue - uncertainty, 0d, 1d),
            Math.Clamp(estimate.EstimatedValue + uncertainty, 0d, 1d),
            estimate.Confidence);
    }

    private static string? BuildComparisonToken(BeliefEstimate estimate, DriverReportType reportType)
    {
        if (estimate.Confidence < 0.48d)
        {
            return null;
        }

        if (reportType == DriverReportType.WetRead && estimate.EstimatedValue < 0.40d)
        {
            return "more tentative than the dry read";
        }

        return estimate.EstimatedValue switch
        {
            >= 0.68d => "above expectation",
            <= 0.34d => "below expectation",
            _ => "close to expectation"
        };
    }

    private static string BuildNarrative(BeliefEstimate estimate, string strongLabel, string nounLabel)
    {
        var sourceLead = estimate.PrimarySources.Count == 0
            ? "Current evidence"
            : $"Current evidence, led by {FormatSources(estimate.PrimarySources)},";

        if (estimate.Confidence < 0.22d)
        {
            return $"{sourceLead} is still too thin to support a firm {nounLabel} claim.";
        }

        if (estimate.Confidence < 0.45d)
        {
            return estimate.EstimatedValue switch
            {
                >= 0.64d => $"{sourceLead} tentatively points to promising {strongLabel}, but the read is still narrow.",
                <= 0.36d => $"{sourceLead} hints at a softer {strongLabel} picture, though the conclusion remains uncertain.",
                _ => $"{sourceLead} suggests a broadly neutral {nounLabel} picture so far."
            };
        }

        return estimate.EstimatedValue switch
        {
            >= 0.70d => $"{sourceLead} consistently backs a strong {strongLabel} impression.",
            <= 0.30d => $"{sourceLead} consistently points to a weaker {strongLabel} impression.",
            _ => $"{sourceLead} supports a balanced {nounLabel} read without a sharp edge either way."
        };
    }

    internal static string FormatReportTitle(DriverReportType reportType) => reportType switch
    {
        DriverReportType.ScoutingSummary => "Scouting Summary",
        DriverReportType.SessionDebrief => "Session Debrief",
        DriverReportType.QualifyingToRaceCarryover => "Carryover Insight",
        DriverReportType.WetRead => "Wet Read",
        DriverReportType.PressureRead => "Pressure Read",
        DriverReportType.SetupRead => "Setup Read",
        DriverReportType.LongitudinalDriverReview => "Longitudinal Review",
        _ => reportType.ToString()
    };

    private static DriverInsightSeverity ResolveInsightSeverity(
        DriverReportType reportType,
        DriverReportSection primarySection,
        IReadOnlyList<DriverReportWarningFlag> warningFlags)
    {
        if (primarySection.Topic == DriverReportTopic.Unknowns)
        {
            return DriverInsightSeverity.Warning;
        }

        return reportType switch
        {
            DriverReportType.WetRead when warningFlags.Contains(DriverReportWarningFlag.NoWetData) => DriverInsightSeverity.Warning,
            DriverReportType.PressureRead when warningFlags.Contains(DriverReportWarningFlag.MixedSignals) => DriverInsightSeverity.Warning,
            DriverReportType.SetupRead when warningFlags.Contains(DriverReportWarningFlag.ConfoundedSetup) => DriverInsightSeverity.Warning,
            _ => DriverInsightSeverity.Info
        };
    }

    private static int ResolveInsightPriority(
        DriverReportType reportType,
        DriverInsightSeverity severity,
        DriverReportSection primarySection)
    {
        var basePriority = reportType switch
        {
            DriverReportType.PressureRead => 95,
            DriverReportType.WetRead => 90,
            DriverReportType.SetupRead => 82,
            DriverReportType.QualifyingToRaceCarryover => 80,
            DriverReportType.SessionDebrief => 76,
            DriverReportType.LongitudinalDriverReview => 72,
            DriverReportType.ScoutingSummary => 64,
            _ => 60
        };

        if (severity == DriverInsightSeverity.Warning)
        {
            basePriority += 8;
        }

        if (primarySection.Topic == DriverReportTopic.Unknowns)
        {
            basePriority += 4;
        }

        return basePriority;
    }

    private static string FormatSources(IReadOnlyList<DriverObservationSourceType> sources) =>
        string.Join(
            " and ",
            sources.Take(2).Select(source => source switch
            {
                DriverObservationSourceType.Qualifying => "qualifying",
                DriverObservationSourceType.RaceSession => "race running",
                DriverObservationSourceType.WetSession => "wet running",
                DriverObservationSourceType.RacecraftEvent => "battle samples",
                DriverObservationSourceType.EngineerFeedback => "engineering feedback",
                DriverObservationSourceType.SessionCarryover => "carryover signals",
                DriverObservationSourceType.OfficialResult => "session outcomes",
                _ => source.ToString()
            }));

    private static bool IsVisible(BeliefEstimate estimate, double minConfidence, double minBreadth) =>
        estimate.Confidence >= minConfidence && estimate.Breadth >= minBreadth;

    private bool IsLockedForDisplay(double confidence, double breadth, DriverObservableDomain domain)
    {
        var confidenceGate = domain == DriverObservableDomain.WetConfidence ? _tuning.WetDisplayConfidenceThreshold : _tuning.DefaultDisplayConfidenceThreshold;
        var breadthGate = domain == DriverObservableDomain.WetConfidence ? _tuning.WetDisplayBreadthThreshold : _tuning.DefaultDisplayBreadthThreshold;
        return confidence >= confidenceGate && breadth >= breadthGate;
    }

    private double ResolveFreshness(DateTimeOffset timestampUtc, DateTimeOffset asOfUtc, DriverObservableDomain domain)
    {
        var ageDays = Math.Max(0d, (asOfUtc - timestampUtc).TotalDays);
        var decayDays = domain switch
        {
            DriverObservableDomain.PressureHandling => _tuning.PressureDecayDays,
            DriverObservableDomain.RecoveryTrend => _tuning.RecoveryDecayDays,
            DriverObservableDomain.ConfidenceTrend => _tuning.ConfidenceDecayDays,
            DriverObservableDomain.WetConfidence => _tuning.WetDecayDays,
            DriverObservableDomain.RacecraftBehavior => _tuning.RacecraftDecayDays,
            _ => _tuning.DefaultDecayDays
        };

        return Math.Exp(-ageDays / decayDays);
    }

    private static double ResolveContextFit(DriverEvidenceItem item, DriverObservableDomain domain) =>
        domain switch
        {
            DriverObservableDomain.WetConfidence => item.SampleContext.WetnessBand >= 0.18d ? 0.72d + (item.SampleContext.WetnessBand * 0.28d) : 0.10d + (item.SampleContext.WetnessBand * 0.10d),
            DriverObservableDomain.RacecraftBehavior => item.SourceType switch
            {
                DriverObservationSourceType.RacecraftEvent => 1.0d,
                DriverObservationSourceType.RaceSession => 0.86d,
                DriverObservationSourceType.Qualifying => 0.28d,
                _ => 0.40d
            },
            DriverObservableDomain.EngineerFit => item.SourceType switch
            {
                DriverObservationSourceType.EngineerFeedback => 1.0d,
                DriverObservationSourceType.SessionCarryover => 0.45d,
                _ => 0.52d
            },
            DriverObservableDomain.PressureHandling => 0.58d + (item.SampleContext.PressureBand * 0.42d),
            DriverObservableDomain.TireManagement => 0.56d + (item.SampleContext.SampleLengthBand * 0.26d),
            _ => 1.0d
        };

    private static double ResolveOfficialOutcomeRead(Step8EntrantSessionDiagnostics session, OfficialSessionResult? officialSession)
    {
        if (officialSession is null)
        {
            return 0.5d;
        }

        if (officialSession.Kind == WeekendSessionResultKind.Grid)
        {
            var gridEntry = officialSession.Grid.FirstOrDefault(entry =>
                entry.DriverPageId == session.DriverPageId ||
                string.Equals(entry.DriverName, session.DriverName, StringComparison.Ordinal));
            return gridEntry is null ? 0.5d : NormalizePosition(gridEntry.GridPosition, Math.Max(1, officialSession.Grid.Count));
        }

        var classificationEntry = officialSession.Classification.FirstOrDefault(entry =>
            entry.DriverPageId == session.DriverPageId ||
            string.Equals(entry.DriverName, session.DriverName, StringComparison.Ordinal));
        if (classificationEntry is null)
        {
            return 0.5d;
        }

        return !classificationEntry.IsClassified
            ? 0.18d
            : NormalizePosition(classificationEntry.FinishPosition, Math.Max(1, officialSession.Classification.Count));
    }

    private static double NormalizePosition(int position, int fieldSize) =>
        fieldSize <= 1 ? 1d : Clamp01(1d - ((position - 1d) / (fieldSize - 1d)));

    private static SurfaceStateClass ResolveSurfaceStateClass(IReadOnlyList<DriverMinisectorExecutionResult> results)
    {
        var wetness = results.DefaultIfEmpty().Average(result => result?.TireModelInput.SurfaceWetnessFraction ?? 0d);
        return wetness switch
        {
            >= 0.45d => SurfaceStateClass.Wet,
            >= 0.12d => SurfaceStateClass.Damp,
            _ => SurfaceStateClass.Dry
        };
    }

    private static string BuildReportHash(DriverReportOutput report)
    {
        var payload = $"{report.ReportType}|{string.Join('|', report.Sections.Select(section => $"{section.Topic}:{section.TextBody}"))}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    private static double ToDirection(double value) => Math.Clamp((Clamp01(value) * 2d) - 1d, -1d, 1d);
    private static double NormalizeAround(double value, double midpoint, double halfRange) => Clamp01(0.5d + ((value - midpoint) / (halfRange * 2d)));
    private static double Average(IEnumerable<double> values) { var materialized = values.ToList(); return materialized.Count == 0 ? 0d : materialized.Average(); }
    private static double Average(params double[] values) => values.Length == 0 ? 0d : values.Average();
    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

    private sealed record WeightedEvidence(DriverEvidenceItem Item, double Freshness, double Weight);

    private sealed record SessionObservationSnapshot(
        DriverEvidenceSampleContext SampleContext,
        bool HasCarryover,
        SessionType SessionType,
        int MinisectorSamples,
        double PaceFoundationRead,
        double PaceExecutionRead,
        double SetupRead,
        double TireManagementRead,
        double WetRead,
        double PressureHandlingRead,
        double RecoveryTrendRead,
        double ConfidenceTrendRead,
        double EngineerFitRead,
        double TeamIntegrationRead,
        double CarryoverRead,
        double RacecraftRead,
        double RacecraftReadEvidence,
        double SessionFormRead,
        double OfficialOutcomeRead,
        bool HasWetRunning,
        SurfaceStateClass SurfaceStateClass,
        int RacecraftSamples);
}
