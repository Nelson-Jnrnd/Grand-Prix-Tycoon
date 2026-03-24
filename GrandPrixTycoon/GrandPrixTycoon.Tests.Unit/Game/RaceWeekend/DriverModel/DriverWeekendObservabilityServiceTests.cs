using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverWeekendObservabilityServiceTests
{
    [Fact]
    public void BuildEvidenceLedger_CreatesEvidenceWithProvenance_AndDoesNotMutateHiddenTruth()
    {
        var store = new Step8BridgeArtifactStore();
        var service = new DriverWeekendObservabilityService(store);
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var entrant = DriverSimulationTestData.CreateEntrant();
        var beforeTruth = entrant.DriverFoundation.Driver;
        var weekendWeatherTruth = new WeekendWeatherTruth(
            24680,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.72d, 0.18d, 0.74d)
            });
        var context = DriverSimulationTestData.CreateContext([entrant], weekendWeatherTruth);
        var artifact = bridge.BuildInternal(context);
        var raw = new AdvancedRaceWeekendResolver(bridge, store).Resolve(context);
        var official = BuildOfficialWeekendResult(raw, context);

        var ledger = service.BuildEvidenceLedger(
            official,
            artifact,
            Assert.Single(artifact.PublicResult.Entrants),
            context.Weekend.RaceDate,
            context.Weekend.TrackId,
            observerOrganizationId: entrant.TeamId);

        Assert.NotEmpty(ledger.Items);
        Assert.Contains(ledger.Items, item => item.SourceType == DriverObservationSourceType.EngineerFeedback);
        Assert.Contains(ledger.Items, item => item.SourceType == DriverObservationSourceType.RaceSession);
        Assert.Contains(ledger.Items, item => item.SourceType == DriverObservationSourceType.OfficialResult);
        Assert.Contains(ledger.Items, item => item.SourceType == DriverObservationSourceType.WetSession);
        Assert.All(ledger.Items, item => Assert.False(string.IsNullOrWhiteSpace(item.ProvenanceSummary)));
        Assert.Equal(beforeTruth, entrant.DriverFoundation.Driver);
    }

    [Fact]
    public void RecomputeBeliefs_RepeatedEvidenceIncreasesConfidence()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var single = BuildLedger([
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.72d, now.AddDays(-1), DriverObservationSourceType.Qualifying)
        ]);
        var repeated = BuildLedger([
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.72d, now.AddDays(-3), DriverObservationSourceType.Qualifying),
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.70d, now.AddDays(-2), DriverObservationSourceType.RaceSession),
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.74d, now.AddDays(-1), DriverObservationSourceType.EngineerFeedback)
        ]);

        var singleBelief = service.RecomputeBeliefs(single, now);
        var repeatedBelief = service.RecomputeBeliefs(repeated, now);

        Assert.True(repeatedBelief.ProfileBeliefs.PaceExecution.Confidence > singleBelief.ProfileBeliefs.PaceExecution.Confidence);
    }

    [Fact]
    public void RecomputeBeliefs_ContradictoryEvidencePreventsOverconfidence()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var consistent = BuildLedger([
            CreateEvidence(DriverObservableDomain.PressureHandling, 0.78d, now.AddDays(-2), DriverObservationSourceType.RaceSession),
            CreateEvidence(DriverObservableDomain.PressureHandling, 0.74d, now.AddDays(-1), DriverObservationSourceType.RacecraftEvent)
        ]);
        var contradictory = BuildLedger([
            CreateEvidence(DriverObservableDomain.PressureHandling, 0.78d, now.AddDays(-2), DriverObservationSourceType.RaceSession),
            CreateEvidence(DriverObservableDomain.PressureHandling, 0.24d, now.AddDays(-1), DriverObservationSourceType.RacecraftEvent)
        ]);

        var consistentBelief = service.RecomputeBeliefs(consistent, now);
        var contradictoryBelief = service.RecomputeBeliefs(contradictory, now);

        Assert.True(contradictoryBelief.MentalBeliefs.PressureHandling.Confidence < consistentBelief.MentalBeliefs.PressureHandling.Confidence);
    }

    [Fact]
    public void RecomputeBeliefs_StaleEvidenceDecaysFreshness()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var stale = BuildLedger([
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.68d, now.AddDays(-80), DriverObservationSourceType.EngineerFeedback)
        ]);
        var fresh = BuildLedger([
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.68d, now.AddDays(-2), DriverObservationSourceType.EngineerFeedback)
        ]);

        var staleBelief = service.RecomputeBeliefs(stale, now);
        var freshBelief = service.RecomputeBeliefs(fresh, now);

        Assert.True(staleBelief.BehaviorBeliefs.SetupAdaptation.Freshness < freshBelief.BehaviorBeliefs.SetupAdaptation.Freshness);
        Assert.True(staleBelief.BehaviorBeliefs.SetupAdaptation.Confidence < freshBelief.BehaviorBeliefs.SetupAdaptation.Confidence);
    }

    [Fact]
    public void BuildVisibilityFlags_DryOnlyEvidenceDoesNotUnlockWetSection()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var dryLedger = BuildLedger([
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.70d, now.AddDays(-1), DriverObservationSourceType.Qualifying),
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.66d, now.AddDays(-1), DriverObservationSourceType.EngineerFeedback)
        ]);

        var belief = service.RecomputeBeliefs(dryLedger, now);
        var visibility = service.BuildVisibilityFlags(belief, dryLedger);

        Assert.False(visibility.CanShowWetSection);
        Assert.Equal(0d, belief.ContextBeliefs.WetConfidence.Confidence);
    }

    [Fact]
    public void BuildVisibilityFlags_CustomThresholdsCanTightenGatingWithoutChangingBeliefSource()
    {
        var store = new Step8BridgeArtifactStore();
        var defaultService = new DriverWeekendObservabilityService(store);
        var strictService = new DriverWeekendObservabilityService(
            store,
            Step8DriverModelTuningDefaults.Current with
            {
                Observability = Step8DriverModelTuningDefaults.Current.Observability with
                {
                    WetVisibilityConfidenceThreshold = 0.95d,
                    WetVisibilityBreadthThreshold = 0.95d
                }
            });
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var wetLedger = BuildLedger([
            CreateEvidence(DriverObservableDomain.WetConfidence, 0.76d, now.AddDays(-1), DriverObservationSourceType.WetSession, wetnessBand: 0.72d),
            CreateEvidence(DriverObservableDomain.WetConfidence, 0.74d, now.AddHours(-12), DriverObservationSourceType.RaceSession, wetnessBand: 0.68d),
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.66d, now.AddHours(-10), DriverObservationSourceType.EngineerFeedback, wetnessBand: 0.32d)
        ]);
        var belief = defaultService.RecomputeBeliefs(wetLedger, now);

        var defaultVisibility = defaultService.BuildVisibilityFlags(belief, wetLedger);
        var strictVisibility = strictService.BuildVisibilityFlags(belief, wetLedger);

        Assert.True(defaultVisibility.CanShowWetSection);
        Assert.False(strictVisibility.CanShowWetSection);
        Assert.True(belief.ContextBeliefs.WetConfidence.Confidence > 0d);
        Assert.DoesNotContain(nameof(DriverProfileTruth), strictVisibility.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BuildReports_UsesBeliefStateOnly_AndAvoidsInternalPacketNames()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var ledger = BuildLedger([
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.20d, now.AddDays(-1), DriverObservationSourceType.Qualifying),
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.80d, now.AddDays(-1), DriverObservationSourceType.EngineerFeedback),
            CreateEvidence(DriverObservableDomain.SessionForm, 0.30d, now.AddDays(-1), DriverObservationSourceType.OfficialResult)
        ]);
        var belief = service.RecomputeBeliefs(ledger, now);
        var visibility = service.BuildVisibilityFlags(belief, ledger);
        var state = new DriverObservabilityState(
            DriverPageId: 44,
            ObserverOrganizationId: 12,
            KnowledgeVersion: 1,
            LastGlobalBeliefUpdateTimestamp: now,
            LastReportGenerationTimestamp: null,
            BeliefState: belief,
            EvidenceLog: ledger,
            ReportState: service.BuildReportingState(belief, ledger, visibility),
            VisibilityFlags: visibility);

        var reports = service.BuildReports("Report Driver", "Test Team", state, now);
        var sessionDebrief = Assert.Single(reports, report => report.ReportType == DriverReportType.SessionDebrief);
        var reportText = string.Join(" ", sessionDebrief.Sections.Select(section => section.TextBody));

        Assert.DoesNotContain("AdjustedActivePhaseExecutionQuality", reportText, StringComparison.Ordinal);
        Assert.DoesNotContain("ProjectionBreakdown", reportText, StringComparison.Ordinal);
        Assert.Contains("softer", reportText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildLatestInsightSummaries_PackagesMultipleReportTypes_WithEvidenceGating()
    {
        var service = new DriverWeekendObservabilityService(new Step8BridgeArtifactStore());
        var now = new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero);
        var ledger = BuildLedger([
            CreateEvidence(DriverObservableDomain.PaceExecution, 0.71d, now.AddDays(-1), DriverObservationSourceType.Qualifying),
            CreateEvidence(DriverObservableDomain.SetupAdaptation, 0.76d, now.AddDays(-1), DriverObservationSourceType.EngineerFeedback),
            CreateEvidence(DriverObservableDomain.SessionForm, 0.68d, now.AddDays(-1), DriverObservationSourceType.OfficialResult),
            CreateEvidence(DriverObservableDomain.PressureHandling, 0.66d, now.AddDays(-1), DriverObservationSourceType.RacecraftEvent)
        ]);
        var belief = service.RecomputeBeliefs(ledger, now);
        var visibility = service.BuildVisibilityFlags(belief, ledger);
        var reportState = service.BuildReportingState(belief, ledger, visibility);
        var state = new DriverObservabilityState(
            DriverPageId: 44,
            ObserverOrganizationId: 12,
            KnowledgeVersion: 1,
            LastGlobalBeliefUpdateTimestamp: now,
            LastReportGenerationTimestamp: null,
            BeliefState: belief,
            EvidenceLog: ledger,
            ReportState: reportState,
            VisibilityFlags: visibility);

        var reports = service.BuildReports("Insight Driver", "Test Team", state, now);
        var packagedState = state with
        {
            ReportState = service.BuildReportingState(belief, ledger, visibility, reports)
        };
        var latestInsights = service.BuildLatestInsightSummaries(packagedState, reports);

        Assert.True(latestInsights.Count >= 3);
        Assert.Contains(latestInsights, summary => summary.ReportType == DriverReportType.SessionDebrief);
        Assert.Contains(latestInsights, summary => summary.ReportType == DriverReportType.SetupRead);
        Assert.Contains(latestInsights, summary => summary.ReportType == DriverReportType.WetRead && summary.Severity == DriverInsightSeverity.Warning);
    }

    [Fact]
    public void PublicStep8ResultSurfaces_RemainUnchanged()
    {
        var bridgeProperties = typeof(SimulationBridgeResult).GetProperties().Select(property => property.Name).OrderBy(name => name).ToArray();
        var entrantProperties = typeof(EntrantEventPerformanceProfile).GetProperties().Select(property => property.Name).OrderBy(name => name).ToArray();

        Assert.Equal(["Entrants", "SeriesProfile", "SeriesSlug", "TrackProfile"], bridgeProperties);
        Assert.Equal(["BaseCarAttributes", "EffectivePerformance", "Entrant", "Explanation", "Modifiers", "SessionPace"], entrantProperties);
    }

    private static DriverEvidenceLedger BuildLedger(IReadOnlyList<DriverEvidenceItem> items)
    {
        var contradictions = items
            .SelectMany(item => item.ObservedDomains.Select(domain => (domain, sign: Math.Sign(item.SignalDirection))))
            .GroupBy(x => x.domain)
            .Count(group => group.Any(x => x.sign > 0) && group.Any(x => x.sign < 0));

        return new DriverEvidenceLedger(
            items,
            new DriverEvidenceAggregateCounters(
                TotalItems: items.Count,
                WetItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.WetConfidence)),
                RacecraftItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.RacecraftBehavior)),
                MentalTrendItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.PressureHandling)),
                SetupItems: items.Count(item => item.ObservedDomains.Contains(DriverObservableDomain.SetupAdaptation)),
                CarryoverItems: items.Count(item => item.SourceType == DriverObservationSourceType.SessionCarryover),
                DistinctSessions: items.Where(item => item.SessionType.HasValue).Select(item => item.SessionType!.Value).Distinct().Count(),
                ContradictionCount: contradictions),
            items.Max(item => item.TimestampUtc),
            items.Max(item => item.TimestampUtc));
    }

    private static DriverEvidenceItem CreateEvidence(
        DriverObservableDomain domain,
        double estimatedValue,
        DateTimeOffset timestampUtc,
        DriverObservationSourceType sourceType,
        double wetnessBand = 0d) =>
        new(
            Guid.NewGuid(),
            44,
            12,
            sourceType,
            timestampUtc,
            SessionType.FeatureRace,
            1,
            14,
            wetnessBand > 0.18d ? SurfaceStateClass.Wet : SurfaceStateClass.Dry,
            new DriverEvidenceSampleContext(
                CarCompetitivenessBand: 0.62d,
                SetupQualityBand: 0.58d,
                TireConditionBand: 0.70d,
                PressureBand: domain == DriverObservableDomain.PressureHandling ? 0.72d : 0.40d,
                TrafficBand: 0.44d,
                WetnessBand: wetnessBand,
                SampleLengthBand: 0.84d,
                ComparabilityBand: 0.74d),
            [domain],
            SignalStrength: 0.72d,
            SignalDirection: Math.Clamp((estimatedValue * 2d) - 1d, -1d, 1d),
            NoiseLevel: 0.18d,
            Reliability: 0.76d,
            Novelty: 0.44d,
            SourceQualityModifier: 0.94d,
            NotesTagSet: ["test"],
            ProvenanceSummary: "Unit test evidence.");

    private static OfficialWeekendResult BuildOfficialWeekendResult(
        RawWeekendOutcome raw,
        RaceWeekendSimulationContext context)
    {
        var sessions = raw.Sessions
            .Select(session => new OfficialSessionResult(
                session.SessionType,
                session.SessionName,
                session.Kind,
                AwardsChampionshipPoints: session.Kind == WeekendSessionResultKind.Classification,
                ScoringProfileKey: session.Kind == WeekendSessionResultKind.Classification ? "test" : null,
                session.Grid.Select(entry => new QualifyingEntry(
                    entry.DriverPageId,
                    entry.DriverName,
                    entry.TeamId,
                    entry.TeamName,
                    entry.GridPosition)).ToList(),
                session.Classification.Select(entry => new RaceClassificationEntry(
                    entry.DriverPageId,
                    entry.DriverName,
                    entry.TeamId,
                    entry.TeamName,
                    entry.FinishPosition,
                    0m,
                    entry.IsClassified)).ToList()))
            .ToList();

        return new OfficialWeekendResult(
            raw.Round,
            raw.RaceId,
            raw.RaceName,
            raw.Resolver,
            context.SeriesSlug,
            "test-rules",
            "test-weekend",
            sessions,
            new OfficialRoundResult(
                SeasonId: 2026,
                Round: raw.Round,
                RaceId: raw.RaceId,
                RaceName: raw.RaceName,
                SeriesSlug: context.SeriesSlug,
                RulesProfileKey: "test-rules",
                WeekendFormatKey: "test-weekend",
                TeamPointsPolicy: TeamPointsPolicy.SumAllDrivers,
                Status: OfficialRoundResultStatus.Official,
                ResultVersion: 1,
                Source: "UnitTest",
                SessionResults: [],
                DriverResults: [],
                TeamResults: []));
    }
}
