namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents champion information for display.
    /// </summary>
    public sealed record ChampionInfo(
        string Name,
        long? PageId,
        int? TeamId);
}
