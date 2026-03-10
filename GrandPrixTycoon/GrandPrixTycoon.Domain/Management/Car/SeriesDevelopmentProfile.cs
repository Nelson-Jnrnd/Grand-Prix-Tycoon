namespace GrandPrixTycoon.Domain.Management.Car;

/// <summary>
/// Per-series configuration controlling how car development behaves.
/// Spec series restrict which parts and areas can be developed, shifting value
/// toward setup, reliability, and operations work instead.
/// </summary>
public sealed record SeriesDevelopmentProfile(
    string SeriesSlug,
    bool IsSpecSeries,
    int MaxParallelProjects,
    decimal ProjectCostMultiplier,
    int BaseProjectDurationDays,
    IReadOnlySet<PartCategory> DevelopableCategories,
    IReadOnlySet<DevelopmentArea> AllowedAreas,
    int BaseCapacity);
