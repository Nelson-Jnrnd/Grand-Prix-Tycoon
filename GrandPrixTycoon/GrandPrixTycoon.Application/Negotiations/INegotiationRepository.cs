using GrandPrixTycoon.Domain.Management.Negotiations;

namespace GrandPrixTycoon.Application.Negotiations;

public interface INegotiationRepository
{
    Task<Negotiation?> GetByIdAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
    Task<IReadOnlyList<Negotiation>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task<Negotiation?> GetActiveForContractAsync(Guid gameId, Guid contractId, CancellationToken ct = default);
    Task AddAsync(Guid gameId, Negotiation negotiation, CancellationToken ct = default);
    Task UpdateAsync(Guid gameId, Negotiation negotiation, CancellationToken ct = default);
    Task DeleteAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
}
