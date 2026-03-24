namespace GrandPrixTycoon.Application.Game.Drivers;

public interface IDriverStep8StateRepository
{
    Task<PersistedDriverObservabilitySnapshot?> GetObservabilityStateAsync(
        Guid gameId,
        int observerOrganizationId,
        long driverPageId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PersistedDriverObservabilitySnapshot>> GetObservabilityStatesAsync(
        Guid gameId,
        int observerOrganizationId,
        CancellationToken ct = default);

    Task UpsertObservabilityStateAsync(
        Guid gameId,
        PersistedDriverObservabilitySnapshot snapshot,
        CancellationToken ct = default);

    Task<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>> GetDynamicStatesAsync(
        Guid gameId,
        IReadOnlyCollection<long> driverPageIds,
        CancellationToken ct = default);

    Task UpsertDynamicStatesAsync(
        Guid gameId,
        IReadOnlyCollection<PersistedDriverDynamicStateSnapshot> snapshots,
        CancellationToken ct = default);
}
