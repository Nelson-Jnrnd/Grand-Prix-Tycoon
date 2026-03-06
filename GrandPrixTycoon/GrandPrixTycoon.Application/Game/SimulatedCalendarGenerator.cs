using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Generates plausible synthetic race dates from round order.
/// Deterministic for a given seed (seeded random).
/// Dates are spread across March–December, snapped to Sundays, with 7-day minimum gap.
/// </summary>
public sealed class SimulatedCalendarGenerator : ISimulatedCalendarGenerator
{
    public IReadOnlyList<CalendarItem> Generate(
        IReadOnlyList<CalendarItem> undatedCalendar, int year, int seed)
    {
        if (undatedCalendar.Count == 0)
            return [];

        var seasonStart = new DateOnly(year, 3, 1);
        var seasonEnd = new DateOnly(year, 12, 7);
        var totalDays = seasonEnd.DayNumber - seasonStart.DayNumber;

        var count = undatedCalendar.Count;
        var baseGap = Math.Max(7, totalDays / count);

        var rng = new Random(seed * 31 + year);

        var result = new List<CalendarItem>(count);
        var cursor = seasonStart;
        DateOnly? previousDate = null;

        foreach (var item in undatedCalendar.OrderBy(c => c.Round))
        {
            var jitter = rng.Next(-3, 4); // -3 to +3 days
            var candidate = cursor.AddDays(jitter);

            // Ensure minimum gap from previous race
            if (previousDate.HasValue)
            {
                var minDate = previousDate.Value.AddDays(7);
                if (candidate < minDate)
                    candidate = minDate;
            }

            // Don't go before season start
            if (candidate < seasonStart)
                candidate = seasonStart;

            // Snap forward to Sunday
            var daysTillSunday = ((int)DayOfWeek.Sunday - (int)candidate.DayOfWeek + 7) % 7;
            if (daysTillSunday > 0)
                candidate = candidate.AddDays(daysTillSunday);

            // If snapped Sunday collides with previous race date, advance one week
            if (previousDate.HasValue && candidate <= previousDate.Value)
                candidate = candidate.AddDays(7);

            result.Add(item with { Date = candidate });
            previousDate = candidate;
            cursor = candidate.AddDays(baseGap);
        }

        return result;
    }
}
