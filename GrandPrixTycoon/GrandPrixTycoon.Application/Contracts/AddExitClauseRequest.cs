using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record AddExitClauseRequest(string Name, Party InvokedBy, int NoticePeriodMonths);
}
