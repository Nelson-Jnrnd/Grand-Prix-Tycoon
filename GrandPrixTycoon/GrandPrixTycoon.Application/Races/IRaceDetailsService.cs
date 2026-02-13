using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Races
{
    public interface IRaceDetailsService
    {
        /// <summary>
        /// Gets the race header with full series, season, and track context.
        /// </summary>
        Task<RaceHeader?> GetRaceHeaderAsync(int raceId, CancellationToken ct = default);

        /// <summary>
        /// Gets the full classification for a race with resolved driver/team/entry info.
        /// </summary>
        Task<IReadOnlyList<ClassificationRow>> GetClassificationAsync(int raceId, CancellationToken ct = default);
    }
}
