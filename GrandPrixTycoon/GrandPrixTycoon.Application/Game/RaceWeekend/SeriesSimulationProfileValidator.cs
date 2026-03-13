namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class SeriesSimulationProfileValidator : ISeriesSimulationProfileValidator
{
    public void ValidateOrThrow(
        IEnumerable<SeriesSimulationProfile> profiles,
        SeriesSimulationProfile defaultProfile)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(defaultProfile);

        ValidateProfile(defaultProfile, "default");

        foreach (var profile in profiles)
        {
            ValidateProfile(profile, profile.SeriesSlug);
        }
    }

    private static void ValidateProfile(SeriesSimulationProfile profile, string label)
    {
        if (string.IsNullOrWhiteSpace(profile.SeriesSlug))
            throw new InvalidOperationException($"Simulation profile '{label}' must define a series slug.");

        ValidateRange(profile.HardwareDifferentiationFactor, 0.0, 1.5, label, nameof(profile.HardwareDifferentiationFactor));
        ValidateRange(profile.SetupInfluence, 0.0, 1.5, label, nameof(profile.SetupInfluence));
        ValidateRange(profile.TireInfluence, 0.0, 1.5, label, nameof(profile.TireInfluence));
        ValidateRange(profile.ReliabilityInfluence, 0.0, 1.5, label, nameof(profile.ReliabilityInfluence));
        ValidateRange(profile.SpecPerformanceCompression, 0.5, 1.0, label, nameof(profile.SpecPerformanceCompression));
        ValidateRange(profile.DeratingRiskScale, 0.0, 2.0, label, nameof(profile.DeratingRiskScale));
        ValidateRange(profile.FailureRiskScale, 0.0, 2.0, label, nameof(profile.FailureRiskScale));
    }

    private static void ValidateRange(double value, double minInclusive, double maxInclusive, string label, string field)
    {
        if (value < minInclusive || value > maxInclusive)
        {
            throw new InvalidOperationException(
                $"Simulation profile '{label}' has {field} outside the supported range {minInclusive:0.##}-{maxInclusive:0.##}.");
        }
    }
}
