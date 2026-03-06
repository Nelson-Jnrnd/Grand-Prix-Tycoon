using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Generates plausible synthetic race dates from round order.
/// Deterministic for a given season (seeded random).
/// Temporary strategy — will be replaced when real historical dates are available.
/// </summary>
public sealed class MockSeasonCalendarProvider : ISeasonCalendarProvider
{
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly ISeasonDetailsService _seasonDetailsService;

    public MockSeasonCalendarProvider(
        ISeasonCatalog seasonCatalog,
        ISeasonDetailsService seasonDetailsService)
    {
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
    }

    public async Task<IReadOnlyList<CalendarItem>> GetDatedCalendarAsync(
        int seasonId, CancellationToken ct = default)
    {
        var season = await _seasonCatalog.FindByIdAsync(seasonId, ct).ConfigureAwait(false);
        if (season is null)
            return Array.Empty<CalendarItem>();

        var calendar = await _seasonDetailsService.GetCalendarAsync(seasonId, ct).ConfigureAwait(false);
        if (calendar.Count == 0)
            return Array.Empty<CalendarItem>();

        return GenerateDates(calendar, season.Year, seasonId);
    }

    private static IReadOnlyList<CalendarItem> GenerateDates(
        IReadOnlyList<CalendarItem> calendar, int year, int seasonId)
    {
        var seasonStart = new DateOnly(year, 3, 1);
        var seasonEnd = new DateOnly(year, 12, 7);
        var totalDays = seasonEnd.DayNumber - seasonStart.DayNumber;

        var count = calendar.Count;
        var baseGap = Math.Max(7, totalDays / count);

        var seed = seasonId * 31 + year;
        var rng = new Random(seed);

        var result = new List<CalendarItem>(count);
        var cursor = seasonStart;
        DateOnly? previousDate = null;

        foreach (var item in calendar.OrderBy(c => c.Round))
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
