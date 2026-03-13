namespace GrandPrixTycoon.Application.Game;

public sealed record DashboardContextVm(
    string TeamName,
    string SeriesName,
    int SeasonYear,
    DateOnly CurrentDate,
    string GameStatus);

/// <summary>
/// Next race event on the calendar.
/// DaysAway is null because the Race domain entity has no Date field.
/// </summary>
public sealed record NextEventVm(
    string RaceName,
    string? TrackName,
    string? Country,
    string? Locality,
    int Round,
    int TotalRounds,
    int? DaysAway);

public sealed record TeamSnapshotVm(
    int Position,
    int TotalTeams,
    decimal Points,
    int Wins,
    int Podiums,
    string? FormTrend,
    bool UsesPlaceholderFormTrend);

public sealed record DriverDashboardVm(
    string Name,
    int? Rating,
    int? Morale,
    string ContractEndDisplay,
    decimal? Points,
    string? ChampionshipPosition,
    bool UsesPlaceholderPerformance);

public sealed record CarStatusVm(
    bool IsAvailable,
    string? UnavailableReason,
    int? OverallRating,
    int? Reliability,
    int? TopAttributeValue,
    string? TopAttributeName,
    int? BottomAttributeValue,
    string? BottomAttributeName);

public sealed record RdProjectVm(
    string Name,
    int ProgressPercent,
    string Category);

public sealed record FinanceSummaryVm(
    string BalanceDisplay,
    string ForecastArrow,
    string BudgetSpentDisplay,
    bool IsAvailable,
    string? UnavailableReason);

public sealed record ActionItemVm(
    string Title,
    string Subtitle,
    string Severity,
    string? NavigateTo);

public sealed record DashboardViewModel(
    DashboardContextVm Context,
    NextEventVm? NextEvent,
    TeamSnapshotVm? TeamSnapshot,
    IReadOnlyList<DriverDashboardVm> Drivers,
    CarStatusVm CarStatus,
    IReadOnlyList<RdProjectVm> RdProjects,
    FinanceSummaryVm Finances,
    IReadOnlyList<ActionItemVm> ActionItems);
