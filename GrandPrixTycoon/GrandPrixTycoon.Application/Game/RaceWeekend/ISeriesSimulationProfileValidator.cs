namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface ISeriesSimulationProfileValidator
{
    void ValidateOrThrow(
        IEnumerable<SeriesSimulationProfile> profiles,
        SeriesSimulationProfile defaultProfile);
}
