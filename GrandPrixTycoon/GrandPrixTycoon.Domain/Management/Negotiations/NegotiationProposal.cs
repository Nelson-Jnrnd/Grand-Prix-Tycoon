using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Domain.Management.Negotiations;

public sealed class NegotiationProposal
{
    public Guid Id { get; private set; }
    public Guid NegotiationId { get; private set; }
    public ClauseParty ProposedBy { get; private set; }
    public DateTime ProposedAt { get; private set; }
    public DateOnly OfferedStartDate { get; private set; }
    public DateOnly OfferedEndDate { get; private set; }
    public decimal OfferedSalaryPerYear { get; private set; }
    public string OfferedClausesJson { get; private set; }
    public ProposalResponse Response { get; private set; }
    public string? Notes { get; private set; }

    public NegotiationProposal(
        Guid id,
        Guid negotiationId,
        ClauseParty proposedBy,
        DateTime proposedAt,
        DateOnly offeredStartDate,
        DateOnly offeredEndDate,
        decimal offeredSalaryPerYear,
        string offeredClausesJson,
        ProposalResponse response = ProposalResponse.Pending,
        string? notes = null)
    {
        Id = id;
        NegotiationId = negotiationId;
        ProposedBy = proposedBy;
        ProposedAt = proposedAt;
        OfferedStartDate = offeredStartDate;
        OfferedEndDate = offeredEndDate;
        OfferedSalaryPerYear = offeredSalaryPerYear;
        OfferedClausesJson = offeredClausesJson;
        Response = response;
        Notes = notes;
    }

    public void SetResponse(ProposalResponse response) => Response = response;
}
