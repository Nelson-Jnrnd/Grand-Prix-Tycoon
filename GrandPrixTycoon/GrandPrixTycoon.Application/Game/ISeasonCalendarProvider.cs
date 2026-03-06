using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Provides a dated calendar for a season.
/// Implementations may generate synthetic dates or resolve real historical dates.
/// </summary>
public interface ISeasonCalendarProvider
{
    Task<IReadOnlyList<CalendarItem>> GetDatedCalendarAsync(
        int seasonId,
        CancellationToken ct = default);
}
