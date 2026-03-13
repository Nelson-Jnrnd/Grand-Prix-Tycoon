using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

public sealed record CarOverviewVm(
    int OverallRating,
    int ReliabilityRating,
    string ProfileSummary,
    string StrengthsSummary,
    string WeaknessesSummary,
    IReadOnlyList<CarInsightVm> Strengths,
    IReadOnlyList<CarInsightVm> Weaknesses,
    IReadOnlyList<CarAreaSummaryVm> Areas,
    IReadOnlyList<CarAttributeVm> Attributes,
    IReadOnlyList<RecentUpgradeVm> RecentUpgrades,
    IReadOnlyList<PartSummaryVm> Parts);

public sealed record CarAttributeVm(
    string Name,
    CarAttribute Attribute,
    int Value,
    string GroupLabel);

public sealed record CarAreaSummaryVm(
    string Name,
    int AverageValue,
    string Summary,
    IReadOnlyList<CarAttributeVm> Attributes);

public sealed record CarInsightVm(
    string Label,
    int Value,
    string Summary);

public sealed record RecentUpgradeVm(
    Guid ProjectId,
    string ProjectName,
    string TargetDisplay,
    string CompletedDateDisplay,
    string GainDisplay,
    string OutcomeLabel,
    string ImpactSummary,
    string OutcomeSummary);

public sealed record PartSummaryVm(
    Guid PartId,
    string Name,
    string CategoryDisplay,
    PartCategory Category,
    int Version,
    int OverallContribution,
    int ReliabilityRating,
    string IntroducedDisplay,
    bool IsLatestUpgrade,
    string? DeltaDisplay,
    string? SourceProjectName);

public sealed record DevelopmentPageVm(
    string TreasuryDisplay,
    int TotalCapacity,
    int UsedCapacity,
    int AvailableCapacity,
    bool IsSpecSeries,
    int MaxParallelProjects,
    int StaffCapacityBonus,
    string TechnicalDepartmentSummary,
    IReadOnlyList<string> DepartmentStrengths,
    IReadOnlyList<string> DepartmentRisks,
    IReadOnlyList<TechnicalRoleVm> TechnicalRoles,
    string? CapacityWarning,
    IReadOnlyList<ActiveProjectVm> ActiveProjects,
    IReadOnlyList<CompletedProjectVm> CompletedProjects,
    IReadOnlyList<LaunchOptionVm> LaunchOptions);

public sealed record TechnicalRoleVm(
    string RoleDisplay,
    string? StaffName,
    bool IsFilled,
    string CapabilityDisplay,
    string Summary);

public sealed record ActiveProjectVm(
    Guid ProjectId,
    string Name,
    string AreaDisplay,
    string? TargetPartDisplay,
    int ProgressPercent,
    string EstimatedCompletionDisplay,
    string CostDisplay,
    int CapacityCost,
    string ExpectedRangeDisplay,
    string LeadRoleDisplay,
    string ExecutionSummary,
    string RiskDisplay);

public sealed record CompletedProjectVm(
    Guid ProjectId,
    string Name,
    string AreaDisplay,
    string StatusDisplay,
    string? GainDisplay,
    string CompletedDateDisplay,
    string CostDisplay,
    string? OutcomeLabel,
    string ExpectedRangeDisplay,
    string Summary,
    IReadOnlyList<string> KeyFactors);

public sealed record LaunchOptionVm(
    PartCategory? TargetPartCategory,
    DevelopmentArea Area,
    string AreaDisplay,
    string? TargetPartDisplay,
    string Name,
    string Description,
    int EstimatedDurationDays,
    string UpfrontCostDisplay,
    string TotalCostDisplay,
    string ProjectedCompletionDisplay,
    int ExpectedGain,
    string ExpectedGainRangeDisplay,
    int CapacityCost,
    string LeadRoleDisplay,
    string ExecutionSummary,
    string UnderperformanceRiskLabel,
    bool CanLaunch,
    IReadOnlyList<string> BlockedReasons,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> PositiveFactors,
    IReadOnlyList<string> RiskFactors);

public sealed record LaunchProjectRequest(
    PartCategory? TargetPartCategory,
    DevelopmentArea Area,
    string? CustomName);
