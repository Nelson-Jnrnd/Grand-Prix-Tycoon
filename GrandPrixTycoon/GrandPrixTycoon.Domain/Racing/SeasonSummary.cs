namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record SeasonSummary(
        int SeasonId,
        int SeriesId,
        string SeriesName,
        int Year,
        int? PreviousSeasonId,
        int? NextSeasonId);
}
