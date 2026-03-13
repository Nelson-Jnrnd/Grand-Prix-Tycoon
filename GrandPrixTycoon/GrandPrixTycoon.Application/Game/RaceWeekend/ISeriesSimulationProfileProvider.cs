namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface ISeriesSimulationProfileProvider
{
    SeriesSimulationProfile GetProfile(string? seriesSlug);
}
