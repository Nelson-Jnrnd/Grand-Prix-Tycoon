using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IDriverPerformanceProfileFactory
{
    DriverPerformanceProfile Create(Guid gameId, int raceId, EntryDriverInfo driver, int? teamId);
}
