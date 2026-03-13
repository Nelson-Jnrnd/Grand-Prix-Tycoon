using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Domain.Management.Personnel;

public sealed record TechnicalRoleContribution(
    StaffRole Role,
    string RoleDisplay,
    bool IsFilled,
    bool IsProxy,
    string? StaffName,
    double CapabilityScore,
    int CapacityContribution,
    string Summary);

public sealed record TechnicalAreaAssessment(
    DevelopmentArea Area,
    string AreaDisplay,
    string LeadRoleDisplay,
    bool MissingLeadRole,
    bool UsesProxyLead,
    double SpeedScore,
    double EfficiencyScore,
    double QualityScore,
    double VarianceControlScore,
    string Summary,
    IReadOnlyList<string> PositiveFactors,
    IReadOnlyList<string> RiskFactors);

public sealed record TechnicalDepartmentSnapshot(
    string SeriesSlug,
    bool IsSpecSeries,
    int TotalCapacity,
    int StaffCapacityBonus,
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Risks,
    IReadOnlyList<TechnicalRoleContribution> RoleContributions,
    IReadOnlyList<TechnicalAreaAssessment> AreaAssessments)
{
    public TechnicalAreaAssessment GetAssessment(DevelopmentArea area) =>
        AreaAssessments.First(x => x.Area == area);
}
