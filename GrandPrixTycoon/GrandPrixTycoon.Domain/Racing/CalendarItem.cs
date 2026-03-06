namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record CalendarItem(
        int RaceId,
        int Round,
        string RaceName,
        int? TrackId,
        string? TrackName,
        string? Country,
        string? Locality,
        DateOnly? Date = null);
}
