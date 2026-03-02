namespace GrandPrixTycoon.Application.Game.Roster
{
    public interface IRosterService
    {
        Task<RosterViewModel> GetTeamRosterAsync(Guid gameId, CancellationToken ct = default);
    }
}
