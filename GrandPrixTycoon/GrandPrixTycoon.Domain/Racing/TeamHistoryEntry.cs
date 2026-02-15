namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a season participation history entry for a team.
    /// </summary>
    public sealed record TeamHistoryEntry(
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int EntriesCount,
        int Wins,
        int Podiums);
}
