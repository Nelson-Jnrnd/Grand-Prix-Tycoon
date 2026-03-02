using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Domain.Management.Negotiations;

public sealed class Negotiation
{
    private readonly List<NegotiationProposal> _proposals = [];

    public Guid Id { get; private set; }
    public Guid ContractId { get; private set; }
    public int TeamId { get; private set; }
    public string PersonName { get; private set; }
    public string Role { get; private set; }
    public NegotiationStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyList<NegotiationProposal> Proposals => _proposals.AsReadOnly();

    public Negotiation(
        Guid id,
        Guid contractId,
        int teamId,
        string personName,
        string role,
        NegotiationStatus status,
        DateTime createdAt,
        DateTime updatedAt)
    {
        Id = id;
        ContractId = contractId;
        TeamId = teamId;
        PersonName = personName;
        Role = role;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public void AddProposal(NegotiationProposal proposal)
    {
        _proposals.Add(proposal);
        UpdatedAt = DateTime.UtcNow;
    }

    public void LoadProposal(NegotiationProposal proposal) => _proposals.Add(proposal);

    public void SetStatus(NegotiationStatus status)
    {
        Status = status;
        UpdatedAt = DateTime.UtcNow;
    }

    public NegotiationProposal? LatestProposal()
        => _proposals.OrderByDescending(p => p.ProposedAt).FirstOrDefault();

    public static Negotiation Create(Guid contractId, int teamId, string personName, string role)
        => new(Guid.NewGuid(), contractId, teamId, personName, role,
               NegotiationStatus.Draft, DateTime.UtcNow, DateTime.UtcNow);

    public NegotiationProposal AddTeamOffer(
        DateOnly offeredStartDate,
        DateOnly offeredEndDate,
        decimal offeredSalaryPerYear,
        string offeredClausesJson,
        string? notes = null)
    {
        var proposal = new NegotiationProposal(
            Guid.NewGuid(), Id, ClauseParty.Team, DateTime.UtcNow,
            offeredStartDate, offeredEndDate, offeredSalaryPerYear,
            offeredClausesJson, ProposalResponse.Pending, notes);
        AddProposal(proposal);
        return proposal;
    }
}
