namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Persistence interface for championship season state (per-game).
/// </summary>
public interface IChampionshipRepository
{
    Task<ChampionshipPersistenceState> LoadAsync(Guid gameId, CancellationToken ct = default);

    Task<bool> TryMigrateLegacyAsync(
        Guid gameId,
        ChampionshipSeasonState initialState,
        CancellationToken ct = default);

    Task UpsertSeasonStateAsync(
        Guid gameId,
        ChampionshipSeasonState state,
        CancellationToken ct = default);

    Task ApplyOfficialRoundAsync(
        Guid gameId,
        ChampionshipSeasonState state,
        OfficialRoundRecord round,
        IReadOnlyList<OfficialDriverResult> driverResults,
        IReadOnlyList<OfficialTeamResult> teamResults,
        CancellationToken ct = default);
}
