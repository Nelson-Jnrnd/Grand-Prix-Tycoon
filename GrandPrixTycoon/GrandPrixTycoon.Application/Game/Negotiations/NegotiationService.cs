using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Negotiations;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Negotiations;

namespace GrandPrixTycoon.Application.Game.Negotiations;

public sealed class NegotiationService : INegotiationService
{
    private readonly INegotiationRepository _negotiations;
    private readonly IContractRepository _contracts;
    private readonly IContractManagementService _contractManagement;
    private readonly IFinanceService _financeService;
    private readonly IInboxService _inbox;
    private readonly IGameSessionService _sessionService;

    public NegotiationService(
        INegotiationRepository negotiations,
        IContractRepository contracts,
        IContractManagementService contractManagement,
        IFinanceService financeService,
        IInboxService inbox,
        IGameSessionService sessionService)
    {
        _negotiations = negotiations ?? throw new ArgumentNullException(nameof(negotiations));
        _contracts = contracts ?? throw new ArgumentNullException(nameof(contracts));
        _contractManagement = contractManagement ?? throw new ArgumentNullException(nameof(contractManagement));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _inbox = inbox ?? throw new ArgumentNullException(nameof(inbox));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
    }

    public async Task<NegotiationsIndexVm> GetNegotiationsForTeamAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var all = await _negotiations.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var contracts = await _contracts.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var contractMap = contracts.ToDictionary(c => c.Id);
        var today = session.CurrentDate;

        var active = all
            .Where(n => IsActive(n.Status))
            .OrderBy(n => n.UpdatedAt)
            .Select(n => ToListItemVm(n, contractMap, today))
            .ToList();

        var completed = all
            .Where(n => !IsActive(n.Status))
            .OrderByDescending(n => n.UpdatedAt)
            .Select(n => ToListItemVm(n, contractMap, today))
            .ToList();

        return new NegotiationsIndexVm(active, completed);
    }

    public async Task<NegotiationDetailVm?> GetNegotiationDetailAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetByIdAsync(gameId, negotiationId, ct).ConfigureAwait(false);
        if (negotiation is null) return null;

        var contract = await _contracts.GetByIdAsync(gameId, negotiation.ContractId, ct).ConfigureAwait(false);
        var today = session.CurrentDate;
        var daysLeft = contract is not null
            ? contract.EndDate.DayNumber - today.DayNumber
            : 0;

        return ToDetailVm(negotiation, contract?.EndDate ?? DateOnly.MinValue, daysLeft);
    }

    public async Task<NegotiationDetailVm?> GetActiveNegotiationForContractAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetActiveForContractAsync(gameId, contractId, ct).ConfigureAwait(false);
        if (negotiation is null) return null;

        var contract = await _contracts.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false);
        var today = session.CurrentDate;
        var daysLeft = contract is not null
            ? contract.EndDate.DayNumber - today.DayNumber
            : 0;

        return ToDetailVm(negotiation, contract?.EndDate ?? DateOnly.MinValue, daysLeft);
    }

    public async Task<NegotiationDetailVm> StartNegotiationAsync(Guid gameId, StartNegotiationRequest request, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var contract = await _contracts.GetByIdAsync(gameId, request.ContractId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Contract {request.ContractId} not found.");

        // Check for existing active negotiation
        var existing = await _negotiations.GetActiveForContractAsync(gameId, request.ContractId, ct).ConfigureAwait(false);
        if (existing is not null)
            throw new InvalidOperationException($"An active negotiation already exists for contract {request.ContractId}.");

        var negotiation = Negotiation.Create(request.ContractId, session.TeamId, contract.PersonName, contract.Role);
        negotiation.AddTeamOffer(
            request.OfferedStartDate,
            request.OfferedEndDate,
            request.OfferedSalaryPerYear,
            request.OfferedClausesJson);
        negotiation.SetStatus(NegotiationStatus.Sent);

        await _negotiations.AddAsync(gameId, negotiation, ct).ConfigureAwait(false);

        await _inbox.AddItemAsync(gameId, session.TeamId,
            $"Offer sent to {contract.PersonName}",
            $"Your offer is awaiting a response. End date: {request.OfferedEndDate:d MMM yyyy}.",
            "Info",
            $"negotiations/{negotiation.Id}",
            ct).ConfigureAwait(false);

        var daysLeft = contract.EndDate.DayNumber - session.CurrentDate.DayNumber;
        return ToDetailVm(negotiation, contract.EndDate, daysLeft);
    }

    public async Task<NegotiationDetailVm> SendCounterOfferAsync(Guid gameId, CounterOfferRequest request, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetByIdAsync(gameId, request.NegotiationId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Negotiation {request.NegotiationId} not found.");

        // Mark previous proposal as countered
        var previous = negotiation.LatestProposal();
        previous?.SetResponse(ProposalResponse.Countered);

        negotiation.AddTeamOffer(
            request.OfferedStartDate,
            request.OfferedEndDate,
            request.OfferedSalaryPerYear,
            request.OfferedClausesJson,
            request.Notes);
        negotiation.SetStatus(NegotiationStatus.Sent);

        await _negotiations.UpdateAsync(gameId, negotiation, ct).ConfigureAwait(false);

        var contract = await _contracts.GetByIdAsync(gameId, negotiation.ContractId, ct).ConfigureAwait(false);
        var daysLeft = contract is not null
            ? contract.EndDate.DayNumber - session.CurrentDate.DayNumber
            : 0;

        await _inbox.AddItemAsync(gameId, session.TeamId,
            $"Counter-offer sent to {negotiation.PersonName}",
            $"Your counter-offer has been sent. Awaiting response.",
            "Info",
            $"negotiations/{negotiation.Id}",
            ct).ConfigureAwait(false);

        return ToDetailVm(negotiation, contract?.EndDate ?? DateOnly.MinValue, daysLeft);
    }

    public async Task<NegotiationDetailVm> AcceptNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetByIdAsync(gameId, negotiationId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Negotiation {negotiationId} not found.");

        var latest = negotiation.LatestProposal()
            ?? throw new InvalidOperationException("No proposal to accept.");
        latest.SetResponse(ProposalResponse.Accepted);
        negotiation.SetStatus(NegotiationStatus.Accepted);

        await _negotiations.UpdateAsync(gameId, negotiation, ct).ConfigureAwait(false);

        var contract = await _contracts.GetByIdAsync(gameId, negotiation.ContractId, ct).ConfigureAwait(false);
        var daysLeft = contract is not null
            ? contract.EndDate.DayNumber - session.CurrentDate.DayNumber
            : 0;

        await _inbox.AddItemAsync(gameId, session.TeamId,
            $"Offer accepted — ready to sign",
            $"The offer with {negotiation.PersonName} has been accepted. Sign the contract to finalise.",
            "Warning",
            $"negotiations/{negotiation.Id}/sign",
            ct).ConfigureAwait(false);

        return ToDetailVm(negotiation, contract?.EndDate ?? DateOnly.MinValue, daysLeft);
    }

    public async Task RejectNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetByIdAsync(gameId, negotiationId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Negotiation {negotiationId} not found.");

        var latest = negotiation.LatestProposal();
        latest?.SetResponse(ProposalResponse.Rejected);
        negotiation.SetStatus(NegotiationStatus.Rejected);

        await _negotiations.UpdateAsync(gameId, negotiation, ct).ConfigureAwait(false);

        await _inbox.AddItemAsync(gameId, session.TeamId,
            $"Negotiation ended — {negotiation.PersonName}",
            "The negotiation has been rejected. No contract changes were made.",
            "Info",
            $"contracts",
            ct).ConfigureAwait(false);
    }

    public async Task<ContractDetailViewModel> SignNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var negotiation = await _negotiations.GetByIdAsync(gameId, negotiationId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Negotiation {negotiationId} not found.");

        if (negotiation.Status != NegotiationStatus.Accepted)
            throw new InvalidOperationException("Negotiation must be in Accepted status to sign.");

        var latest = negotiation.LatestProposal()
            ?? throw new InvalidOperationException("No accepted proposal found.");

        await _financeService
            .EnsureCanCommitAsync(gameId, latest.OfferedSalaryPerYear / 12m, $"signing {negotiation.PersonName}", ct)
            .ConfigureAwait(false);

        var contract = await _contracts.GetByIdAsync(gameId, negotiation.ContractId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Contract {negotiation.ContractId} not found.");

        // Apply accepted offer terms to contract
        contract.Renew(latest.OfferedEndDate, latest.OfferedSalaryPerYear);
        var clausesDoc = OfferedClausesDocument.Deserialize(latest.OfferedClausesJson);
        clausesDoc.ApplyToContract(contract);

        await _contracts.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
        await _financeService.SyncContractSalaryObligationAsync(gameId, contract, ct).ConfigureAwait(false);

        negotiation.SetStatus(NegotiationStatus.Signed);
        await _negotiations.UpdateAsync(gameId, negotiation, ct).ConfigureAwait(false);

        await _inbox.AddItemAsync(gameId, session.TeamId,
            $"Contract signed — {negotiation.PersonName}",
            $"Contract signed until {latest.OfferedEndDate:d MMM yyyy}. Roster updated.",
            "Info",
            $"contracts/{negotiation.ContractId}",
            ct).ConfigureAwait(false);

        var detail = await _contractManagement.GetContractDetailAsync(gameId, negotiation.ContractId, ct).ConfigureAwait(false);
        return detail!;
    }

    public async Task CancelNegotiationAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        var negotiation = await _negotiations.GetByIdAsync(gameId, negotiationId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Negotiation {negotiationId} not found.");

        negotiation.SetStatus(NegotiationStatus.Cancelled);
        await _negotiations.UpdateAsync(gameId, negotiation, ct).ConfigureAwait(false);
    }

    // --- Helpers ---

    private static bool IsActive(NegotiationStatus status) =>
        status is NegotiationStatus.Draft or NegotiationStatus.Sent
            or NegotiationStatus.AwaitingResponse or NegotiationStatus.CounterReceived
            or NegotiationStatus.Accepted;

    private static string FormatStatus(NegotiationStatus status) => status switch
    {
        NegotiationStatus.Draft => "Draft",
        NegotiationStatus.Sent => "Offer Sent",
        NegotiationStatus.AwaitingResponse => "Awaiting Response",
        NegotiationStatus.CounterReceived => "Counter Received",
        NegotiationStatus.Accepted => "Ready to Sign",
        NegotiationStatus.Signed => "Signed",
        NegotiationStatus.Rejected => "Rejected",
        NegotiationStatus.Cancelled => "Cancelled",
        _ => "Unknown"
    };

    private static bool IsActionRequired(NegotiationStatus status) =>
        status is NegotiationStatus.CounterReceived or NegotiationStatus.Accepted;

    private static NegotiationListItemVm ToListItemVm(
        Negotiation n,
        Dictionary<Guid, Domain.Management.Contracts.Contract> contractMap,
        DateOnly today)
    {
        int? daysLeft = contractMap.TryGetValue(n.ContractId, out var c)
            ? c.EndDate.DayNumber - today.DayNumber
            : null;

        return new NegotiationListItemVm(
            n.Id, n.ContractId, n.PersonName, n.Role,
            n.Status, FormatStatus(n.Status),
            FormatRelativeTime(n.UpdatedAt),
            daysLeft,
            IsActionRequired(n.Status));
    }

    private static NegotiationDetailVm ToDetailVm(Negotiation n, DateOnly contractEndDate, int daysLeft)
    {
        var timeline = n.Proposals
            .OrderBy(p => p.ProposedAt)
            .Select(ToProposalVm)
            .ToList();

        var latest = timeline.LastOrDefault();

        return new NegotiationDetailVm(
            n.Id, n.ContractId, n.PersonName, n.Role,
            n.Status, contractEndDate, daysLeft,
            timeline, latest,
            CanAccept: n.Status == NegotiationStatus.CounterReceived,
            CanReject: n.Status is NegotiationStatus.CounterReceived or NegotiationStatus.Sent or NegotiationStatus.AwaitingResponse,
            CanCounter: n.Status == NegotiationStatus.CounterReceived,
            CanCancel: IsActive(n.Status) && n.Status != NegotiationStatus.Accepted);
    }

    private static ProposalVm ToProposalVm(NegotiationProposal p)
    {
        var doc = OfferedClausesDocument.Deserialize(p.OfferedClausesJson);
        var snapshot = new OfferSnapshotVm(
            p.OfferedStartDate,
            p.OfferedEndDate,
            p.OfferedSalaryPerYear,
            FormatAmount(p.OfferedSalaryPerYear),
            doc.ToExitClauseVms(),
            doc.ToBonusClauseVms(),
            doc.ToExtensionClauseVm());

        return new ProposalVm(
            p.Id,
            p.ProposedBy,
            p.ProposedBy == ClauseParty.Team ? "Your offer" : "Their offer",
            p.ProposedAt,
            FormatRelativeTime(p.ProposedAt),
            p.Response,
            snapshot,
            p.Notes);
    }

    private static string FormatRelativeTime(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;
        if (diff.TotalMinutes < 1) return "just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
        return dt.ToString("MMM d");
    }

    private static string FormatAmount(decimal amount)
    {
        if (amount >= 1_000_000) return $"${amount / 1_000_000:F1}M";
        if (amount >= 1_000) return $"${amount / 1_000:F0}K";
        return $"${amount:F0}";
    }
}
