using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Placeholder resolver that randomly shuffles entrants for qualifying and race positions.
/// All drivers are classified. Points are left at 0 — scoring is handled by IResultScorer.
/// </summary>
public sealed class PlaceholderRaceWeekendResolver : IRaceWeekendResolver
{
    public RawWeekendOutcome Resolve(RaceWeekendSimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var weekend = context.Weekend;
        var drivers = FlattenDrivers(weekend.Entries);

        var qualifyingGrid = ShuffleAndBuildQualifying(drivers);
        var raceClassification = ShuffleAndBuildRace(drivers);

        return new RawWeekendOutcome(
            weekend.Round,
            weekend.RaceId,
            weekend.RaceName,
            nameof(PlaceholderRaceWeekendResolver),
            [
                new RawSessionResult(
                    Domain.ChampionshipRules.SessionType.Qualifying,
                    "Qualifying",
                    WeekendSessionResultKind.Grid,
                    qualifyingGrid,
                    []),
                new RawSessionResult(
                    Domain.ChampionshipRules.SessionType.FeatureRace,
                    "Race",
                    WeekendSessionResultKind.Classification,
                    [],
                    raceClassification)
            ]);
    }

    private static List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)> FlattenDrivers(
        IReadOnlyList<EntryWithDrivers> entries)
    {
        var drivers = new List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)>();

        foreach (var entry in entries)
        {
            foreach (var driver in entry.Drivers)
            {
                drivers.Add((entry.EntryId, driver.PageId, driver.DriverName, entry.TeamId, entry.TeamDisplayName));
            }
        }

        return drivers;
    }

    private static IReadOnlyList<RawQualifyingEntry> ShuffleAndBuildQualifying(
        List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)> drivers)
    {
        var shuffled = new List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)>(drivers);
        Shuffle(shuffled);

        return shuffled.Select((d, i) => new RawQualifyingEntry(
            d.EntryId,
            d.PageId,
            d.Name,
            d.TeamId,
            d.TeamName,
            GridPosition: i + 1)).ToList();
    }

    private static IReadOnlyList<RawClassificationEntry> ShuffleAndBuildRace(
        List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)> drivers)
    {
        var shuffled = new List<(int EntryId, long? PageId, string Name, int? TeamId, string TeamName)>(drivers);
        Shuffle(shuffled);

        return shuffled.Select((d, i) =>
        {
            var position = i + 1;
            return new RawClassificationEntry(
                d.EntryId,
                d.PageId,
                d.Name,
                d.TeamId,
                d.TeamName,
                FinishPosition: position,
                Status: RawClassificationStatus.Classified,
                StatusReason: null);
        }).ToList();
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
