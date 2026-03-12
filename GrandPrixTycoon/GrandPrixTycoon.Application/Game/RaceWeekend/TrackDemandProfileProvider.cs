namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class TrackDemandProfileProvider : ITrackDemandProfileProvider
{
    private static readonly TrackDemandProfile GenericBalanced = BuildProfile(
        "Generic Balanced",
        (MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.10),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.18),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.12),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.12),
        (MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.08),
        (MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.14),
        (MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.08),
        (MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.10),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.04),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.02),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.02));

    private static readonly TrackDemandProfile MonacoStyle = BuildProfile(
        "Monaco Style",
        (MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.14),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.20),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.18),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.10),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.10),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Low, 0.10),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10));

    private static readonly TrackDemandProfile PowerTrack = BuildProfile(
        "Power Track",
        (MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.24),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.16),
        (MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.12),
        (MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.12),
        (MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.08),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.08),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.06),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.03),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.03));

    private static readonly TrackDemandProfile HighSpeed = BuildProfile(
        "High Speed",
        (MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.14),
        (MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.22),
        (MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.14),
        (MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.14),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.08),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.10),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.08),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10));

    private static readonly TrackDemandProfile TechnicalMixed = BuildProfile(
        "Technical Mixed",
        (MinisectorPhase.Entry, MinisectorSpeedClass.Low, 0.08),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Low, 0.10),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Low, 0.10),
        (MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.12),
        (MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.16),
        (MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.12),
        (MinisectorPhase.Entry, MinisectorSpeedClass.High, 0.08),
        (MinisectorPhase.Apex, MinisectorSpeedClass.High, 0.08),
        (MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.06),
        (MinisectorPhase.Straight, MinisectorSpeedClass.Medium, 0.10));

    private static readonly IReadOnlyDictionary<int, TrackDemandProfile> ProfilesByRaceId =
        new Dictionary<int, TrackDemandProfile>();

    public TrackDemandProfile GetProfile(RaceWeekendContext weekend)
    {
        ArgumentNullException.ThrowIfNull(weekend);

        if (ProfilesByRaceId.TryGetValue(weekend.RaceId, out var byId))
            return byId;

        var name = $"{weekend.TrackName} {weekend.RaceName}".ToLowerInvariant();

        if (ContainsAny(name, "monaco", "singapore", "macau", "detroit"))
            return MonacoStyle;

        if (ContainsAny(name, "monza", "spa", "baku", "jeddah", "daytona"))
            return PowerTrack;

        if (ContainsAny(name, "silverstone", "suzuka", "red bull ring", "cota"))
            return HighSpeed;

        if (ContainsAny(name, "hungaroring", "barcelona", "imola", "interlagos", "zandvoort"))
            return TechnicalMixed;

        return GenericBalanced;
    }

    private static TrackDemandProfile BuildProfile(
        string name,
        params (MinisectorPhase Phase, MinisectorSpeedClass SpeedClass, double Weight)[] minisectors)
    {
        var total = minisectors.Sum(x => x.Weight);
        var normalized = minisectors
            .Select(x => new MinisectorDefinition(x.Phase, x.SpeedClass, x.Weight / total))
            .ToList();

        return new TrackDemandProfile(name, normalized);
    }

    private static bool ContainsAny(string value, params string[] terms) =>
        terms.Any(value.Contains);
}
