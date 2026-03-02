using GrandPrixTycoon.Application.Game.Contracts;

namespace GrandPrixTycoon.Application.Game.Negotiations;

public interface INegotiationService
{
    Task<NegotiationsIndexVm> GetNegotiationsForTeamAsync(Guid gameId, CancellationToken ct = default);
    Task<NegotiationDetailVm?> GetNegotiationDetailAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
    Task<NegotiationDetailVm?> GetActiveNegotiationForContractAsync(Guid gameId, Guid contractId, CancellationToken ct = default);
    Task<NegotiationDetailVm> StartNegotiationAsync(Guid gameId, StartNegotiationRequest request, CancellationToken ct = default);
    Task<NegotiationDetailVm> SendCounterOfferAsync(Guid gameId, CounterOfferRequest request, CancellationToken ct = default);
    Task<NegotiationDetailVm> AcceptNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
    Task RejectNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
    Task<ContractDetailViewModel> SignNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
    Task CancelNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default);
}
