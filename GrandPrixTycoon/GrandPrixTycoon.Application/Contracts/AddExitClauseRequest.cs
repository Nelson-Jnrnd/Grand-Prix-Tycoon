using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record AddExitClauseRequest(string Name, ClauseParty InvokedBy, int NoticePeriodMonths);
}
