using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Resolves a dated calendar for a season.
/// Checks for historical dates first, then falls back to simulated generation.
/// If the season has no races, uses the latest known season for the same series as a template.
/// </summary>
public sealed class CalendarResolver : ISeasonCalendarProvider
{
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly ISimulatedCalendarGenerator _simulatedGenerator;

    public CalendarResolver(
        ISeasonCatalog seasonCatalog,
        ISeasonDetailsService seasonDetailsService,
        ISimulatedCalendarGenerator simulatedGenerator)
    {
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _simulatedGenerator = simulatedGenerator ?? throw new ArgumentNullException(nameof(simulatedGenerator));
    }

    public async Task<IReadOnlyList<CalendarItem>> GetDatedCalendarAsync(
        int seasonId, CancellationToken ct = default)
    {
        var season = await _seasonCatalog.FindByIdAsync(seasonId, ct).ConfigureAwait(false);
        if (season is null)
            return [];

        var calendar = await _seasonDetailsService.GetCalendarAsync(seasonId, ct).ConfigureAwait(false);

        // If all items already have dates, treat as historical and return as-is
        if (calendar.Count > 0 && calendar.All(c => c.Date.HasValue))
            return calendar;

        // If this season has no races, use the latest known season with races as a template
        if (calendar.Count == 0)
        {
            var templateCalendar = await FindTemplateCalendarAsync(season.SeriesId, ct).ConfigureAwait(false);
            if (templateCalendar is null || templateCalendar.Count == 0)
                return [];

            calendar = templateCalendar;
        }

        // Generate simulated dates
        return _simulatedGenerator.Generate(calendar, season.Year, seasonId);
    }

    private async Task<IReadOnlyList<CalendarItem>?> FindTemplateCalendarAsync(
        int seriesId, CancellationToken ct)
    {
        var seasons = await _seasonCatalog.GetBySeriesIdAsync(seriesId, ct).ConfigureAwait(false);

        // Search from most recent year backward for a season with races
        foreach (var candidate in seasons.OrderByDescending(s => s.Year))
        {
            var calendar = await _seasonDetailsService.GetCalendarAsync(candidate.Id, ct).ConfigureAwait(false);
            if (calendar.Count > 0)
                return calendar;
        }

        return null;
    }
}
