using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Pre-race context for a race weekend: the race identity, location, and all entrants.
/// </summary>
public sealed record RaceWeekendContext(
    int SeriesId,
    int Round,
    int RaceId,
    int? TrackId,
    string RaceName,
    string? TrackName,
    string? Country,
    string? Locality,
    DateOnly RaceDate,
    IReadOnlyList<EntryWithDrivers> Entries);
