using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Domain.Management.Car;

public sealed record DevelopmentExecutionPlan(
    int PlannedDurationDays,
    decimal PlannedTotalCost,
    decimal UpfrontCost,
    decimal RemainingCost,
    int ExpectedGainMin,
    int ExpectedGainTarget,
    int ExpectedGainMax,
    int UnderperformanceRiskPercent,
    int TotalCapacityAtLaunch,
    int UsedCapacityAtLaunch,
    double LoadPressure,
    string Summary,
    string LeadRoleDisplay,
    TechnicalAreaAssessment AreaAssessment,
    IReadOnlyList<string> PositiveFactors,
    IReadOnlyList<string> RiskFactors);

public sealed record DevelopmentOutcomeBreakdown(
    int ExpectedGainMin,
    int ExpectedGainTarget,
    int ExpectedGainMax,
    int ActualGain,
    int UnderperformanceRiskPercent,
    double ExecutionRoll,
    string OutcomeLabel,
    string Summary,
    IReadOnlyList<string> KeyFactors);
