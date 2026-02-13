namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record SeasonEntry(int Id, int SeasonId, string? CarNumber, int? TeamId, string? TeamName);
}
