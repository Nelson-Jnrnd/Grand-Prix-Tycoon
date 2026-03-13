using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IDriverPerformanceProfileFactory
{
    DriverBridgeInput Create(Guid gameId, int raceId, EntryDriverInfo driver, int? teamId);
}
