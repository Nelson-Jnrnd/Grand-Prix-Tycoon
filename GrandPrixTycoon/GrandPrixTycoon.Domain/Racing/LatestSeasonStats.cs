namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Statistics derived from the latest season of a series.
    /// </summary>
    public sealed record LatestSeasonStats(
        int? LatestSeasonId,
        int? LatestYear,
        int TeamCount,
        int DriverCount,
        ChampionInfo? DriversChampion,
        ChampionInfo? TeamsChampion);
}
