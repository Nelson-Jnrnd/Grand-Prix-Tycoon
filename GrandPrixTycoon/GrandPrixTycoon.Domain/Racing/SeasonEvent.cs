namespace GrandPrixTycoon.Domain.Racing;

/// <summary>
/// The type of a dated season event.
/// </summary>
public enum SeasonEventType
{
    SeasonStart,
    RaceWeekend,
    SeasonEnd
}

/// <summary>
/// A dated event in the season timeline.
/// </summary>
public sealed record SeasonEvent(
    SeasonEventType Type,
    DateOnly Date,
    string Name,
    int? Round,
    int? RaceId,
    bool IsBlocking)
{
    /// <summary>
    /// Builds an ordered timeline of season events from a dated calendar.
    /// All events are blocking for v1.
    /// </summary>
    public static IReadOnlyList<SeasonEvent> BuildTimeline(
        IReadOnlyList<CalendarItem> calendar, int year)
    {
        if (calendar.Count == 0)
            return [];

        var ordered = calendar
            .Where(c => c.Date.HasValue)
            .OrderBy(c => c.Date!.Value)
            .ToList();

        if (ordered.Count == 0)
            return [];

        var events = new List<SeasonEvent>(ordered.Count + 2);

        var firstRaceDate = ordered[0].Date!.Value;
        var lastRaceDate = ordered[^1].Date!.Value;

        // Season start: 7 days before first race
        events.Add(new SeasonEvent(
            SeasonEventType.SeasonStart,
            firstRaceDate.AddDays(-7),
            $"{year} Season Start",
            Round: null,
            RaceId: null,
            IsBlocking: true));

        // Race weekends
        foreach (var item in ordered)
        {
            events.Add(new SeasonEvent(
                SeasonEventType.RaceWeekend,
                item.Date!.Value,
                item.RaceName,
                Round: item.Round,
                RaceId: item.RaceId,
                IsBlocking: true));
        }

        // Season end: 7 days after last race
        events.Add(new SeasonEvent(
            SeasonEventType.SeasonEnd,
            lastRaceDate.AddDays(7),
            $"{year} Season End",
            Round: null,
            RaceId: null,
            IsBlocking: true));

        return events;
    }
}
