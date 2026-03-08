using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// All curated weekend format definitions, indexed by key for lookup.
/// </summary>
public static class WeekendFormats
{
    public static readonly WeekendFormat F1Standard = new(
        "f1-standard", "F1 Standard Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Free Practice 1", false, null),
            new SessionDefinition(SessionType.Practice, "Free Practice 2", false, null),
            new SessionDefinition(SessionType.Practice, "Free Practice 3", false, null),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.FeatureRace, "Race", true, "f1-standard"),
        ]);

    public static readonly WeekendFormat F1Sprint = new(
        "f1-sprint", "F1 Sprint Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Free Practice 1", false, null),
            new SessionDefinition(SessionType.SprintQualifying, "Sprint Qualifying", false, null),
            new SessionDefinition(SessionType.SprintRace, "Sprint Race", true, "f1-sprint"),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.FeatureRace, "Race", true, "f1-standard"),
        ]);

    public static readonly WeekendFormat F2Standard = new(
        "f2-standard", "F2 Standard Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Free Practice", false, null),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.SprintRace, "Sprint Race", true, "f2-sprint"),
            new SessionDefinition(SessionType.FeatureRace, "Feature Race", true, "f2-feature"),
        ]);

    public static readonly WeekendFormat F3Standard = new(
        "f3-standard", "F3 Standard Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Free Practice", false, null),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.SprintRace, "Sprint Race", true, "f3-sprint"),
            new SessionDefinition(SessionType.FeatureRace, "Feature Race", true, "f3-feature"),
        ]);

    public static readonly WeekendFormat FeStandard = new(
        "fe-standard", "Formula E Standard Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Free Practice 1", false, null),
            new SessionDefinition(SessionType.Practice, "Free Practice 2", false, null),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.FeatureRace, "Race", true, "fe-standard"),
        ]);

    public static readonly WeekendFormat IndyCarStandard = new(
        "indycar-standard", "IndyCar Standard Weekend",
        [
            new SessionDefinition(SessionType.Practice, "Practice 1", false, null),
            new SessionDefinition(SessionType.Practice, "Practice 2", false, null),
            new SessionDefinition(SessionType.Qualifying, "Qualifying", false, null),
            new SessionDefinition(SessionType.FeatureRace, "Race", true, "indycar-standard"),
        ]);

    public static readonly IReadOnlyDictionary<string, WeekendFormat> All =
        new Dictionary<string, WeekendFormat>(StringComparer.OrdinalIgnoreCase)
        {
            [F1Standard.Key] = F1Standard,
            [F1Sprint.Key] = F1Sprint,
            [F2Standard.Key] = F2Standard,
            [F3Standard.Key] = F3Standard,
            [FeStandard.Key] = FeStandard,
            [IndyCarStandard.Key] = IndyCarStandard,
        };
}
