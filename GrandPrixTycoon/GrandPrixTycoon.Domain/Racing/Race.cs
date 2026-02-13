namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record Race(int Id, int SeasonId, string Name, int Order, int? TrackId, string? TrackName);
}
