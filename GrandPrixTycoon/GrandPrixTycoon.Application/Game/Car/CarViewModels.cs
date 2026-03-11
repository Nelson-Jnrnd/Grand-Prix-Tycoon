using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

// ── Car overview page (/car) ─────────────────────────────────────────────────

public sealed record CarOverviewVm(
    int OverallRating,
    int ReliabilityRating,
    IReadOnlyList<CarAttributeVm> Attributes,
    IReadOnlyList<PartSummaryVm> Parts);

public sealed record CarAttributeVm(
    string Name,
    CarAttribute Attribute,
    int Value,
    string GroupLabel);   // "Pace", "Management", "Conditional"

public sealed record PartSummaryVm(
    Guid PartId,
    string Name,
    string CategoryDisplay,
    PartCategory Category,
    int Version,
    int OverallContribution,
    int ReliabilityRating,
    string IntroducedDisplay);

// ── Development page (/rnd) ──────────────────────────────────────────────────

public sealed record DevelopmentPageVm(
    int TotalCapacity,
    int UsedCapacity,
    int AvailableCapacity,
    bool IsSpecSeries,
    int MaxParallelProjects,
    int StaffCapacityBonus,
    IReadOnlyList<ActiveProjectVm> ActiveProjects,
    IReadOnlyList<CompletedProjectVm> CompletedProjects,
    IReadOnlyList<LaunchOptionVm> LaunchOptions);

public sealed record ActiveProjectVm(
    Guid ProjectId,
    string Name,
    string AreaDisplay,
    string? TargetPartDisplay,
    int ProgressPercent,
    string EstimatedCompletionDisplay,
    string CostDisplay,
    int CapacityCost);

public sealed record CompletedProjectVm(
    Guid ProjectId,
    string Name,
    string AreaDisplay,
    string StatusDisplay,
    string? GainDisplay,
    string CompletedDateDisplay,
    string CostDisplay,
    string? OutcomeLabel);   // "Exceeded" / "Met" / "Underperformed" / null (failed/cancelled)

public sealed record LaunchOptionVm(
    PartCategory? TargetPartCategory,
    DevelopmentArea Area,
    string Name,
    string Description,
    int EstimatedDurationDays,
    string EstimatedCostDisplay,
    int ExpectedGain,
    int CapacityCost);

public sealed record LaunchProjectRequest(
    PartCategory? TargetPartCategory,
    DevelopmentArea Area,
    string? CustomName);
