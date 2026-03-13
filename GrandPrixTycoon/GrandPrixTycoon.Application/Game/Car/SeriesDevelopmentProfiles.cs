using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

/// <summary>
/// Per-series development profiles. Follows the same dictionary + GetX pattern
/// as SeriesEconomyProfiles and StaffStructureProfiles.
/// Spec series restrict hardware development, shifting value toward setup,
/// reliability, and operations work.
/// </summary>
public static class SeriesDevelopmentProfiles
{
    // ── Category sets ─────────────────────────────────────────────────────────

    private static readonly HashSet<PartCategory> AllCategories =
        [.. Enum.GetValues<PartCategory>()];

    // Allowed in spec series: setup-relevant mechanical parts only
    private static readonly HashSet<PartCategory> SpecCategories =
        [PartCategory.Suspension, PartCategory.Brakes, PartCategory.Steering];

    // Formula E has partial hardware freedom (electronics + aero + mechanical)
    private static readonly HashSet<PartCategory> FormulaECategories =
    [
        PartCategory.PowerUnit, PartCategory.Gearbox,
        PartCategory.Cooling, PartCategory.Suspension,
        PartCategory.FrontWing, PartCategory.RearWing, PartCategory.Floor
    ];

    private static readonly HashSet<PartCategory> IndyCarCategories =
        [PartCategory.Suspension, PartCategory.Brakes, PartCategory.Steering, PartCategory.Cooling];

    // ── Area sets ─────────────────────────────────────────────────────────────

    private static readonly HashSet<DevelopmentArea> AllAreas =
        [.. Enum.GetValues<DevelopmentArea>()];

    private static readonly HashSet<DevelopmentArea> SpecAreas =
        [DevelopmentArea.Setup, DevelopmentArea.Reliability];

    // ── Profiles ──────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, SeriesDevelopmentProfile>
        Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [SeriesSlug.F1] = new SeriesDevelopmentProfile(
            SeriesSlug:                SeriesSlug.F1,
            IsSpecSeries:              false,
            MaxParallelProjects:       4,
            ProjectCostMultiplier:     1.0m,
            BaseProjectDurationDays:   42,
            DevelopableCategories:     AllCategories,
            AllowedAreas:              AllAreas,
            BaseCapacity:              10),

        [SeriesSlug.F2] = new SeriesDevelopmentProfile(
            SeriesSlug:                SeriesSlug.F2,
            IsSpecSeries:              true,
            MaxParallelProjects:       2,
            ProjectCostMultiplier:     0.3m,
            BaseProjectDurationDays:   35,
            DevelopableCategories:     SpecCategories,
            AllowedAreas:              SpecAreas,
            BaseCapacity:              4),

        [SeriesSlug.F3] = new SeriesDevelopmentProfile(
            SeriesSlug:                SeriesSlug.F3,
            IsSpecSeries:              true,
            MaxParallelProjects:       1,
            ProjectCostMultiplier:     0.2m,
            BaseProjectDurationDays:   28,
            DevelopableCategories:     SpecCategories,
            AllowedAreas:              SpecAreas,
            BaseCapacity:              3),

        [SeriesSlug.FormulaE] = new SeriesDevelopmentProfile(
            SeriesSlug:                SeriesSlug.FormulaE,
            IsSpecSeries:              false,
            MaxParallelProjects:       3,
            ProjectCostMultiplier:     0.6m,
            BaseProjectDurationDays:   38,
            DevelopableCategories:     FormulaECategories,
            AllowedAreas:              AllAreas,
            BaseCapacity:              8),

        [SeriesSlug.IndyCar] = new SeriesDevelopmentProfile(
            SeriesSlug:                SeriesSlug.IndyCar,
            IsSpecSeries:              true,
            MaxParallelProjects:       2,
            ProjectCostMultiplier:     0.4m,
            BaseProjectDurationDays:   35,
            DevelopableCategories:     IndyCarCategories,
            AllowedAreas:              SpecAreas,
            BaseCapacity:              5),
    };

    private static readonly SeriesDevelopmentProfile Default = new(
        SeriesSlug:                "default",
        IsSpecSeries:              false,
        MaxParallelProjects:       2,
        ProjectCostMultiplier:     0.5m,
        BaseProjectDurationDays:   35,
        DevelopableCategories:     AllCategories,
        AllowedAreas:              AllAreas,
        BaseCapacity:              6);

    public static SeriesDevelopmentProfile GetProfile(string? seriesSlug) =>
        seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var p) ? p : Default;

    public static IReadOnlyCollection<SeriesDevelopmentProfile> GetAllProfiles() =>
        Profiles.Values.ToList().AsReadOnly();

    public static SeriesDevelopmentProfile GetDefaultProfile() => Default;
}
