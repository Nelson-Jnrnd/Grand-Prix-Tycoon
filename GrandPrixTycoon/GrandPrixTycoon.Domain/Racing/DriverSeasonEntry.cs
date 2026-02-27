namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a season in which a driver participated (for the Seasons tab).
    /// </summary>
    public sealed record DriverSeasonEntry(
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int? ChampionshipPosition,
        IReadOnlyList<DriverSeasonTeam> Teams);

    /// <summary>
    /// Represents a team the driver was associated with in a season.
    /// </summary>
    public sealed record DriverSeasonTeam(
        int? TeamId,
        string TeamName);
}
