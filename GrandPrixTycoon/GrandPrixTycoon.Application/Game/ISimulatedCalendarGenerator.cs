using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Generates simulated race dates for a calendar that has no historical dates.
/// </summary>
public interface ISimulatedCalendarGenerator
{
    IReadOnlyList<CalendarItem> Generate(
        IReadOnlyList<CalendarItem> undatedCalendar,
        int year,
        int seed);
}
