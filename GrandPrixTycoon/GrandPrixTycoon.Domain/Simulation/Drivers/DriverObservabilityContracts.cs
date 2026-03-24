using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public enum DriverObservationSourceType
{
    Scouting = 0,
    SimulatorProgram = 1,
    FreePractice = 2,
    Qualifying = 3,
    RaceSession = 4,
    WetSession = 5,
    RacecraftEvent = 6,
    EngineerFeedback = 7,
    SessionCarryover = 8,
    OfficialResult = 9
}

public enum DriverObservableDomain
{
    PaceFoundation = 0,
    PaceExecution = 1,
    SetupAdaptation = 2,
    TireManagement = 3,
    WetConfidence = 4,
    PressureHandling = 5,
    RecoveryTrend = 6,
    ConfidenceTrend = 7,
    RacecraftBehavior = 8,
    EngineerFit = 9,
    TeamIntegration = 10,
    SessionForm = 11
}

public enum DriverReportType
{
    ScoutingSummary = 0,
    SessionDebrief = 1,
    QualifyingToRaceCarryover = 2,
    WetRead = 3,
    PressureRead = 4,
    SetupRead = 5,
    LongitudinalDriverReview = 6
}

public enum DriverReportTopic
{
    PaceOverview = 0,
    SetupRead = 1,
    TireRead = 2,
    WetRead = 3,
    PressureRead = 4,
    RacecraftRead = 5,
    EngineerFit = 6,
    CarryoverRead = 7,
    FormTrend = 8,
    Unknowns = 9
}

public enum DriverReportDisplayMode
{
    NarrativeOnly = 0,
    NarrativeWithEstimate = 1
}

public enum DriverReportWarningFlag
{
    LowEvidence = 0,
    MixedSignals = 1,
    StaleEvidence = 2,
    NoWetData = 3,
    ConfoundedSetup = 4,
    SparseRacecraftSample = 5
}

public enum DriverInsightFlag
{
    PaceReadUnlocked = 0,
    SetupReadUnlocked = 1,
    WetReadUnlocked = 2,
    PressureReadUnlocked = 3,
    MixedSignalsDetected = 4,
    StrongCarryoverRead = 5
}

public enum DriverReportDeliverySurface
{
    WeekendDebrief = 0,
    TeamOverview = 1,
    Inbox = 2
}

public enum DriverInsightSeverity
{
    Info = 0,
    Warning = 1
}

public sealed record DriverEvidenceSampleContext(
    double CarCompetitivenessBand,
    double SetupQualityBand,
    double TireConditionBand,
    double PressureBand,
    double TrafficBand,
    double WetnessBand,
    double SampleLengthBand,
    double ComparabilityBand);

public sealed record DriverEvidenceItem(
    Guid EvidenceId,
    long? DriverPageId,
    int? ObserverOrganizationId,
    DriverObservationSourceType SourceType,
    DateTimeOffset TimestampUtc,
    SessionType? SessionType,
    int Round,
    int? TrackId,
    SurfaceStateClass? SurfaceStateClass,
    DriverEvidenceSampleContext SampleContext,
    IReadOnlyList<DriverObservableDomain> ObservedDomains,
    double SignalStrength,
    double SignalDirection,
    double NoiseLevel,
    double Reliability,
    double Novelty,
    double SourceQualityModifier,
    IReadOnlyList<string> NotesTagSet,
    string ProvenanceSummary);

public sealed record DriverEvidenceAggregateCounters(
    int TotalItems,
    int WetItems,
    int RacecraftItems,
    int MentalTrendItems,
    int SetupItems,
    int CarryoverItems,
    int DistinctSessions,
    int ContradictionCount);

public sealed record DriverEvidenceLedger(
    IReadOnlyList<DriverEvidenceItem> Items,
    DriverEvidenceAggregateCounters AggregateCounters,
    DateTimeOffset? LastDecayPassTimestamp,
    DateTimeOffset? LastAggregationPassTimestamp);

public sealed record BeliefEstimate(
    double EstimatedValue,
    double Confidence,
    double Freshness,
    double Breadth,
    double EvidenceWeight,
    DateTimeOffset? LastMeaningfulUpdateTimestamp,
    IReadOnlyList<DriverObservationSourceType> PrimarySources,
    bool LockedForDisplay);

public sealed record DriverProfileBeliefBlock(
    BeliefEstimate PaceFoundation,
    BeliefEstimate PaceExecution);

public sealed record DriverBehaviorBeliefBlock(
    BeliefEstimate SetupAdaptation,
    BeliefEstimate TireManagement,
    BeliefEstimate RacecraftBehavior);

public sealed record DriverMentalBeliefBlock(
    BeliefEstimate PressureHandling,
    BeliefEstimate RecoveryTrend,
    BeliefEstimate ConfidenceTrend);

public sealed record DriverRelationshipBeliefBlock(
    BeliefEstimate EngineerFit,
    BeliefEstimate TeamIntegration);

public sealed record DriverContextBeliefBlock(
    BeliefEstimate WetConfidence,
    BeliefEstimate SessionForm);

public sealed record DriverObservabilityBeliefState(
    DriverProfileBeliefBlock ProfileBeliefs,
    DriverBehaviorBeliefBlock BehaviorBeliefs,
    DriverMentalBeliefBlock MentalBeliefs,
    DriverRelationshipBeliefBlock RelationshipBeliefs,
    DriverContextBeliefBlock ContextBeliefs,
    double OverallKnowledgeRating);

public sealed record DriverReportingState(
    IReadOnlyList<string> LastDeliveredReportHashes,
    IReadOnlyDictionary<DriverReportTopic, string> LastKnownNarrativeSummaries,
    IReadOnlyList<DriverReportWarningFlag> ActiveWarnings,
    IReadOnlyList<DriverInsightFlag> UnreadInsightFlags,
    IReadOnlyList<DriverReportDeliveryRecord> DeliveryRecords,
    IReadOnlyList<DriverLatestInsightSummary> LatestInsights);

public sealed record DriverVisibilityFlags(
    bool CanShowSetupSection,
    bool CanShowTireSection,
    bool CanShowWetSection,
    bool CanShowPressureSection,
    bool CanShowRacecraftSection,
    bool CanShowEngineerFitSection,
    bool CanShowCarryoverSection,
    bool CanShowLongitudinalSection,
    bool CanShowNumericEstimateWidgets);

public sealed record DriverObservabilityState(
    long? DriverPageId,
    int? ObserverOrganizationId,
    int KnowledgeVersion,
    DateTimeOffset LastGlobalBeliefUpdateTimestamp,
    DateTimeOffset? LastReportGenerationTimestamp,
    DriverObservabilityBeliefState BeliefState,
    DriverEvidenceLedger EvidenceLog,
    DriverReportingState ReportState,
    DriverVisibilityFlags VisibilityFlags);

public sealed record DriverReportRequestContext(
    long? DriverPageId,
    int? ObserverOrganizationId,
    DriverReportType ReportType,
    DateTimeOffset RequestedAtUtc,
    SessionType? SessionType,
    int Round,
    int? TrackId,
    bool AllowNumericWidgets,
    bool AllowComparativeLanguage,
    double MinConfidenceForStrongClaims);

public sealed record DriverSourceCoverageSummary(
    int TotalEvidenceItems,
    int WetEvidenceItems,
    int RacecraftEvidenceItems,
    int DistinctSources,
    int DistinctSessions);

public sealed record NumericEstimateWidget(
    double DisplayValue,
    double UncertaintyBandLow,
    double UncertaintyBandHigh,
    double DisplayConfidence);

public sealed record DriverReportSection(
    DriverReportTopic Topic,
    DriverReportDisplayMode DisplayMode,
    double ClaimStrength,
    double EvidenceStrength,
    string TextBody,
    NumericEstimateWidget? OptionalEstimate,
    string? OptionalComparison,
    IReadOnlyList<DriverObservationSourceType> SourceBadges);

public sealed record DriverReportOutput(
    long? DriverPageId,
    string DriverName,
    string TeamName,
    DriverReportType ReportType,
    DateTimeOffset GeneratedAtUtc,
    double KnowledgeQuality,
    double ConfidenceRating,
    IReadOnlyList<DriverReportSection> Sections,
    IReadOnlyList<DriverReportWarningFlag> Warnings,
    IReadOnlyList<DriverInsightFlag> InsightFlags,
    DriverSourceCoverageSummary SourceCoverageSummary,
    bool HiddenTruthLeakCheckPassed);

public sealed record DriverReportDeliveryRecord(
    DriverReportDeliverySurface Surface,
    DriverReportType ReportType,
    string ContentHash,
    int Round,
    int Priority,
    DateTimeOffset DeliveredAtUtc,
    bool WasNew);

public sealed record DriverLatestInsightSummary(
    DriverReportType ReportType,
    DriverReportTopic Topic,
    string Title,
    string Headline,
    string ContentHash,
    DriverInsightSeverity Severity,
    int Priority,
    bool IsNew,
    IReadOnlyList<DriverObservationSourceType> SourceBadges,
    IReadOnlyList<DriverInsightFlag> InsightFlags,
    IReadOnlyList<DriverReportWarningFlag> WarningFlags);
