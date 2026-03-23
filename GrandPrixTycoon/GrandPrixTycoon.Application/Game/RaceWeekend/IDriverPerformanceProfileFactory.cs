using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IDriverPerformanceProfileFactory
{
    DriverSimulationFoundation Create(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug,
        TrackDemandProfile trackProfile,
        SeriesSimulationProfile seriesProfile,
        EntryDriverInfo driver,
        int? teamId,
        string teamName,
        CarSnapshot snapshot);
}
