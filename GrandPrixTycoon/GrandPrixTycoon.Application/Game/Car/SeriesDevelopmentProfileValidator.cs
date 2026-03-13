using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

public sealed class SeriesDevelopmentProfileValidator : ISeriesDevelopmentProfileValidator
{
    public void ValidateOrThrow(
        IEnumerable<SeriesDevelopmentProfile> profiles,
        SeriesDevelopmentProfile defaultProfile)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(defaultProfile);

        ValidateProfile(defaultProfile, "default");

        foreach (var profile in profiles)
        {
            ValidateProfile(profile, profile.SeriesSlug);
        }
    }

    private static void ValidateProfile(SeriesDevelopmentProfile profile, string label)
    {
        if (string.IsNullOrWhiteSpace(profile.SeriesSlug))
            throw new InvalidOperationException($"Development profile '{label}' must define a series slug.");
        if (profile.MaxParallelProjects <= 0)
            throw new InvalidOperationException($"Development profile '{label}' must allow at least one parallel project.");
        if (profile.ProjectCostMultiplier <= 0m)
            throw new InvalidOperationException($"Development profile '{label}' must have a positive cost multiplier.");
        if (profile.BaseProjectDurationDays <= 0)
            throw new InvalidOperationException($"Development profile '{label}' must have a positive base duration.");
        if (profile.BaseCapacity <= 0)
            throw new InvalidOperationException($"Development profile '{label}' must have positive base capacity.");
        if (profile.DevelopableCategories.Count == 0)
            throw new InvalidOperationException($"Development profile '{label}' must expose at least one developable category.");
        if (profile.AllowedAreas.Count == 0)
            throw new InvalidOperationException($"Development profile '{label}' must expose at least one development area.");
    }
}
