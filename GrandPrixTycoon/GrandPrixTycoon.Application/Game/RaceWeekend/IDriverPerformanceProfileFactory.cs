using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IDriverPerformanceProfileFactory
{
    DriverSimulationFoundation Create(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug,
        EntryDriverInfo driver,
        int? teamId,
        string teamName,
        CarSnapshot snapshot);
}
