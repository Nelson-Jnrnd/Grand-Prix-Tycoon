namespace GrandPrixTycoon.Application.Game.Drivers;

public sealed record TeamDriverInsightsVm(
    IReadOnlyList<TeamDriverInsightVm> Drivers);

public sealed record TeamDriverInsightVm(
    long? DriverPageId,
    string DriverName,
    string LatestTitle,
    string LatestHeadline,
    bool HasNewInsights,
    string KnowledgeDisplay,
    string? WarningText,
    string WarningSeverity,
    IReadOnlyList<string> InsightChips,
    IReadOnlyList<string> SourceBadges,
    IReadOnlyList<DriverInsightItemVm> Items);

public sealed record DriverInsightItemVm(
    string Title,
    string Headline,
    string Severity,
    bool IsNew,
    IReadOnlyList<string> SourceBadges);
