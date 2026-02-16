namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record SeriesSummary(
        int Id,
        string Name,
        int? FirstYear,
        int? LastYear,
        int? Tier,
        string? Region);
}
