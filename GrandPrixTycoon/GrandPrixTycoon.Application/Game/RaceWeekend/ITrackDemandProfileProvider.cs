namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface ITrackDemandProfileProvider
{
    TrackDemandProfile GetProfile(RaceWeekendContext weekend);
}
