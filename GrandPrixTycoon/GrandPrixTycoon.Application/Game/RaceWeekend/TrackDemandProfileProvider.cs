using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class TrackDemandProfileProvider : ITrackDemandProfileProvider
{
    private static readonly TrackDemandProfile GenericBalanced = BuildProfile(
        "Generic Balanced",
        [
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.10, 0.08, 0.08, 0.05),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.18, 0.10, 0.08, 0.02),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.12, 0.12, 0.08, 0.04),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.12, 0.05, 0.07, 0.08),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.08, 0.05, 0.12, 0.04),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.14, 0.07, 0.12, 0.03),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.08, 0.08, 0.10, 0.05),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.10, 0.04, 0.10, 0.10),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.04, 0.10, 0.06, 0.02),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.02, 0.10, 0.05, 0.01),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.02, 0.12, 0.05, 0.02)
        ]);

    private static readonly TrackDemandProfile MonacoStyle = BuildProfile(
        "Monaco Style",
        [
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.14, 0.12, 0.06, 0.01),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.20, 0.14, 0.05, 0.01),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.18, 0.15, 0.05, 0.02),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.10, 0.10, 0.06, 0.02),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.10, 0.10, 0.06, 0.02),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08, 0.12, 0.06, 0.03),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Low, 0.10, 0.06, 0.04, 0.01),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10, 0.05, 0.05, 0.03)
        ]);

    private static readonly TrackDemandProfile PowerTrack = BuildProfile(
        "Power Track",
        [
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.24, 0.03, 0.11, 0.12),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.16, 0.03, 0.08, 0.10),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.12, 0.06, 0.12, 0.08),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.12, 0.08, 0.11, 0.10),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.08, 0.05, 0.10, 0.05),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.08, 0.05, 0.07, 0.04),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08, 0.07, 0.07, 0.05),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.06, 0.05, 0.06, 0.03),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.03, 0.05, 0.04, 0.01),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.03, 0.06, 0.04, 0.02)
        ]);

    private static readonly TrackDemandProfile HighSpeed = BuildProfile(
        "High Speed",
        [
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.14, 0.05, 0.12, 0.06),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.22, 0.06, 0.14, 0.04),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.14, 0.08, 0.12, 0.06),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.14, 0.03, 0.10, 0.10),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.08, 0.05, 0.08, 0.03),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.10, 0.06, 0.08, 0.03),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08, 0.07, 0.08, 0.04),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10, 0.03, 0.07, 0.07)
        ]);

    private static readonly TrackDemandProfile TechnicalMixed = BuildProfile(
        "Technical Mixed",
        [
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.08, 0.10, 0.05, 0.01),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.10, 0.12, 0.05, 0.01),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.10, 0.13, 0.05, 0.02),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.12, 0.09, 0.07, 0.03),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.16, 0.10, 0.07, 0.03),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.12, 0.12, 0.07, 0.04),
            Sector(MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.08, 0.05, 0.09, 0.03),
            Sector(MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.08, 0.05, 0.09, 0.03),
            Sector(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.06, 0.07, 0.08, 0.03),
            Sector(MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10, 0.04, 0.06, 0.05)
        ]);

    private static readonly IReadOnlyDictionary<string, TrackDemandProfile> ProfilesByCanonicalKey =
        new Dictionary<string, TrackDemandProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["monaco"] = MonacoStyle,
            ["monza"] = PowerTrack,
            ["spa"] = PowerTrack,
            ["silverstone"] = HighSpeed,
            ["suzuka"] = HighSpeed,
            ["hungaroring"] = TechnicalMixed,
            ["imola"] = TechnicalMixed,
            ["barcelona"] = TechnicalMixed,
            ["interlagos"] = TechnicalMixed,
            ["zandvoort"] = TechnicalMixed,
            ["singapore"] = MonacoStyle,
            ["baku"] = PowerTrack,
            ["jeddah"] = PowerTrack,
            ["red bull ring"] = HighSpeed,
            ["cota"] = HighSpeed,
            ["detroit"] = MonacoStyle,
            ["macau"] = MonacoStyle
        };

    public TrackDemandProfile GetProfile(RaceWeekendContext weekend)
    {
        ArgumentNullException.ThrowIfNull(weekend);

        var canonicalKeys = BuildCanonicalKeys(weekend);
        foreach (var key in canonicalKeys)
        {
            if (ProfilesByCanonicalKey.TryGetValue(key, out var profile))
                return profile;
        }

        return GenericBalanced;
    }

    private static IReadOnlyList<string> BuildCanonicalKeys(RaceWeekendContext weekend)
    {
        var candidates = new[]
        {
            Normalize(weekend.TrackName),
            Normalize(weekend.RaceName),
            Normalize(weekend.Locality),
            Normalize(weekend.Country)
        };

        return candidates
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToLowerInvariant();

    private static MinisectorDefinition Sector(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass,
        double weight,
        double tireStress,
        double reliabilityStress,
        double energyRelevance) =>
        new(phase, speedClass, weight, tireStress, reliabilityStress, energyRelevance);

    private static TrackDemandProfile BuildProfile(
        string name,
        IReadOnlyList<MinisectorDefinition> minisectors)
    {
        var total = minisectors.Sum(x => x.Weight);
        var normalized = minisectors
            .Select(x => x with { Weight = x.Weight / total })
            .ToList();

        var demandSummaries = new List<TrackDemandSummary>
        {
            new("Low-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.Low).Sum(x => x.Weight)),
            new("Medium-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.Medium).Sum(x => x.Weight)),
            new("High-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.High).Sum(x => x.Weight)),
            new("Straight-Line", normalized.Where(x => x.Phase == MinisectorPhase.Straight).Sum(x => x.Weight)),
            new("Tire Stress", normalized.Sum(x => x.Weight * x.TireStress)),
            new("Reliability Stress", normalized.Sum(x => x.Weight * x.ReliabilityStress))
        };

        return new TrackDemandProfile(name, normalized, demandSummaries);
    }
}
