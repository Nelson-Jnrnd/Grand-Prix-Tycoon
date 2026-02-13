namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Header information for a race details page including series, season, track context.
    /// </summary>
    public sealed record RaceHeader(
        int RaceId,
        string RaceName,
        int Round,
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int? TrackId,
        string? TrackName,
        string? TrackCountry,
        string? TrackLocality);
}
