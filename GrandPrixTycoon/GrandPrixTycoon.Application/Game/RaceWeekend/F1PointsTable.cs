namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Standard F1 points table: 25-18-15-12-10-8-6-4-2-1 for positions 1-10.
/// </summary>
public static class F1PointsTable
{
    private static readonly decimal[] Standard =
        [25, 18, 15, 12, 10, 8, 6, 4, 2, 1];

    public static decimal ForPosition(int position) =>
        position >= 1 && position <= Standard.Length
            ? Standard[position - 1]
            : 0;
}
