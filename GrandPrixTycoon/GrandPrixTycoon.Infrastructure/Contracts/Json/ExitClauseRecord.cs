using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Infrastructure.Contracts.Json
{
    internal sealed class ExitClauseRecord
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public Party InvokedBy { get; set; }
        public int NoticePeriodMonths { get; set; }
        public ConditionRecord? Condition { get; set; }
    }
}
