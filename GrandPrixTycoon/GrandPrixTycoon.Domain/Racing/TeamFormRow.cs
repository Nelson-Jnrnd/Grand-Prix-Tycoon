namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a recent race result row for a team's form display.
    /// </summary>
    public sealed record TeamFormRow(
        int RaceId,
        string RaceName,
        int Round,
        string? BestFinish,
        int NonClassifiedCount);
}
