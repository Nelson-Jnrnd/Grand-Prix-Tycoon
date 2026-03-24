using System.Text.Json.Serialization;
using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public enum WeekendSessionResultKind
{
    Grid = 0,
    Classification = 1
}

public enum RawClassificationStatus
{
    Classified = 0,
    NotClassified = 1
}

public enum RaceWeekendCompletionStage
{
    None = 0,
    Officialized = 1,
    ChampionshipApplied = 2,
    FinanceApplied = 3,
    ProgressionStarted = 4,
    Completed = 5,
    Failed = 6
}

public enum RaceWeekendFailureStage
{
    None = 0,
    Championship = 1,
    Finance = 2,
    Progression = 3
}

public sealed record RawQualifyingEntry(
    int EntryId,
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int GridPosition);

public sealed record RawClassificationEntry(
    int EntryId,
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    RawClassificationStatus Status,
    string? StatusReason)
{
    public bool IsClassified => Status == RawClassificationStatus.Classified;
}

public sealed record RawSessionResult(
    SessionType SessionType,
    string SessionName,
    WeekendSessionResultKind Kind,
    IReadOnlyList<RawQualifyingEntry> Grid,
    IReadOnlyList<RawClassificationEntry> Classification);

public sealed record RawWeekendOutcome(
    int Round,
    int RaceId,
    string RaceName,
    string Resolver,
    IReadOnlyList<RawSessionResult> Sessions);

public sealed record OfficialSessionResult(
    SessionType SessionType,
    string SessionName,
    WeekendSessionResultKind Kind,
    bool AwardsChampionshipPoints,
    string? ScoringProfileKey,
    IReadOnlyList<QualifyingEntry> Grid,
    IReadOnlyList<RaceClassificationEntry> Classification);

public sealed record OfficialWeekendResult(
    int Round,
    int RaceId,
    string RaceName,
    string Resolver,
    string SeriesSlug,
    string RulesProfileKey,
    string WeekendFormatKey,
    IReadOnlyList<OfficialSessionResult> Sessions,
    OfficialRoundResult ChampionshipResult)
{
    [JsonIgnore]
    public OfficialSessionResult? QualifyingSession =>
        Sessions.FirstOrDefault(s => s.SessionType == SessionType.Qualifying);

    [JsonIgnore]
    public OfficialSessionResult? FeatureRaceSession =>
        Sessions.FirstOrDefault(s => s.SessionType == SessionType.FeatureRace);
}

public sealed record RaceWeekendFinanceRequest(
    int Round,
    int RaceId,
    string RaceName,
    DateOnly EventDate);

public sealed record RaceWeekendFinanceEffect(
    int Round,
    int RaceId,
    DateOnly EventDate,
    int TransactionsRecorded,
    decimal PlayerTeamNetChange,
    string PlayerTeamNetChangeDisplay,
    decimal PlayerTeamTreasuryBefore,
    string PlayerTeamTreasuryBeforeDisplay,
    decimal PlayerTeamTreasuryAfter,
    string PlayerTeamTreasuryAfterDisplay,
    FinancialHealth PlayerFinancialHealth,
    bool RestrictsDiscretionarySpending,
    bool OperationsFailed,
    string? RestrictionReason,
    IReadOnlyList<FinanceAdvanceItem> Items);

public sealed record WeekendCompletionResult(
    OfficialWeekendResult OfficialWeekend,
    ChampionshipApplyResult ChampionshipApplyResult,
    ChampionshipSnapshot ChampionshipSnapshot,
    RaceWeekendFinanceEffect FinanceEffect,
    AdvanceResult PostRaceAdvance,
    WeekendDriverDebrief? DriverDebrief,
    bool WasRecovered);

public sealed record WeekendDriverDebrief(
    int Round,
    int RaceId,
    string RaceName,
    IReadOnlyList<WeekendDriverDebriefEntry> Drivers);

public sealed record WeekendDriverDebriefEntry(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    DriverObservabilityState ObservabilityState,
    IReadOnlyList<DriverReportOutput> Reports)
{
    [JsonIgnore]
    public DriverReportOutput? SessionDebrief =>
        Reports.FirstOrDefault(report => report.ReportType == DriverReportType.SessionDebrief);
}

public sealed record RaceWeekendPreparationResult(
    int Round,
    int RaceId,
    string RaceName,
    DateOnly RaceDate,
    AdvanceResult? PreparationAdvance,
    bool AlreadyPrepared);

public sealed record RaceWeekendCompletionState(
    int Round,
    int RaceId,
    string RaceName,
    RaceWeekendCompletionStage Stage,
    RaceWeekendFailureStage FailureStage,
    string? FailureMessage,
    string? OfficialWeekendJson,
    string? ChampionshipApplyJson,
    string? FinanceEffectJson,
    string? PostRaceAdvanceJson,
    DateTimeOffset? UpdatedAt);
