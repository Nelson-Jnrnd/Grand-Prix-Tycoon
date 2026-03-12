using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Championship;

public enum ChampionshipSeasonStatus
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
    Finalized = 3
}

public enum OfficialRoundResultStatus
{
    Official = 0,
    Amended = 1
}

public sealed record OfficialDriverResultEntry(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    decimal PointsAwarded,
    bool IsClassified);

public sealed record OfficialTeamResultEntry(
    int? TeamId,
    string TeamName,
    int ChampionshipPosition,
    decimal PointsAwarded);

public sealed record OfficialSessionChampionshipResult(
    SessionType SessionType,
    string SessionName,
    string ScoringProfileKey,
    IReadOnlyList<OfficialDriverResultEntry> DriverResults,
    IReadOnlyList<OfficialTeamResultEntry> TeamResults);

public sealed record OfficialRoundResult(
    int SeasonId,
    int Round,
    int RaceId,
    string RaceName,
    string SeriesSlug,
    string RulesProfileKey,
    string WeekendFormatKey,
    TeamPointsPolicy TeamPointsPolicy,
    OfficialRoundResultStatus Status,
    int ResultVersion,
    string Source,
    IReadOnlyList<OfficialSessionChampionshipResult> SessionResults,
    IReadOnlyList<OfficialDriverResultEntry> DriverResults,
    IReadOnlyList<OfficialTeamResultEntry> TeamResults);

public sealed record DriverStandingDelta(
    long? DriverPageId,
    string DriverName,
    int PreviousRank,
    int NewRank,
    decimal PreviousPoints,
    decimal NewPoints,
    decimal PointsGained);

public sealed record TeamStandingDelta(
    int? TeamId,
    string TeamName,
    int PreviousRank,
    int NewRank,
    decimal PreviousPoints,
    decimal NewPoints,
    decimal PointsGained);

public sealed record ChampionshipApplyResult(
    OfficialRoundSummary AppliedRound,
    ChampionshipSnapshot PreviousSnapshot,
    ChampionshipSnapshot UpdatedSnapshot,
    IReadOnlyList<DriverStandingDelta> DriverDeltas,
    IReadOnlyList<TeamStandingDelta> TeamDeltas);

public sealed record OfficialRoundRecord(
    int SeasonId,
    int Round,
    int RaceId,
    string RaceName,
    OfficialRoundResultStatus Status,
    int ResultVersion,
    string Source,
    DateTimeOffset AppliedAt);

public sealed record OfficialDriverResult(
    int Round,
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    decimal PointsAwarded,
    bool IsClassified);

public sealed record OfficialTeamResult(
    int Round,
    int? TeamId,
    string TeamName,
    int ChampionshipPosition,
    decimal PointsAwarded);

public sealed record ChampionshipSeasonState(
    int SeasonId,
    int TotalRounds,
    int CurrentRound,
    int CompletedRounds,
    ChampionshipSeasonStatus Status,
    DateTimeOffset? FinalizedAt,
    int? LastAppliedRound,
    int? LastRaceId,
    string? LastRaceName,
    DateTimeOffset? LastAppliedAt);

public sealed record OfficialRoundSummary(
    int Round,
    int RaceId,
    string RaceName,
    OfficialRoundResultStatus Status,
    int ResultVersion,
    DateTimeOffset AppliedAt);

public sealed record ChampionshipPersistenceState(
    ChampionshipSeasonState? SeasonState,
    IReadOnlyList<OfficialRoundRecord> Rounds,
    IReadOnlyList<OfficialDriverResult> DriverResults,
    IReadOnlyList<OfficialTeamResult> TeamResults);

public sealed record ChampionshipSeasonSummary(
    int SeasonId,
    ChampionshipSeasonStatus Status,
    bool IsFinalized,
    int TotalRounds,
    int CompletedRounds,
    DriverStandingRow? DriverChampion,
    TeamStandingRow? TeamChampion,
    IReadOnlyList<DriverStandingRow> FinalDriverStandings,
    IReadOnlyList<TeamStandingRow> FinalTeamStandings,
    IReadOnlyList<OfficialRoundSummary> CompletedRoundSummaries);

/// <summary>
/// A point-in-time view of the active championship season state.
/// </summary>
public sealed record ChampionshipSnapshot(
    int SeasonId,
    ChampionshipSeasonStatus Status,
    int CurrentRound,
    int CompletedRounds,
    int TotalRounds,
    int RemainingRounds,
    int? NextRound,
    bool IsSeasonComplete,
    bool IsSeasonFinalized,
    IReadOnlyList<int> CompletedRoundNumbers,
    IReadOnlyList<OfficialRoundSummary> CompletedRoundsSummary,
    OfficialRoundSummary? LastAppliedRound,
    IReadOnlyList<DriverStandingRow> DriverStandings,
    IReadOnlyList<TeamStandingRow> TeamStandings);
