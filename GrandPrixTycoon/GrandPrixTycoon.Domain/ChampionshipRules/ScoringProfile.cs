namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// A named points-by-position mapping.
/// Position 1 maps to PointsByPosition[0], etc.
/// Positions beyond the array length earn 0 points.
/// </summary>
public sealed record ScoringProfile(
    string Key,
    string DisplayName,
    IReadOnlyList<decimal> PointsByPosition)
{
    public decimal ForPosition(int position) =>
        position >= 1 && position <= PointsByPosition.Count
            ? PointsByPosition[position - 1]
            : 0m;
}
