namespace GrandPrixTycoon.Infrastructure.Contracts.Json
{
    [Obsolete("JSON contract persistence is replaced by SQLite.")]
    internal sealed class ExitClauseRecord
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string InvokedBy { get; set; } = string.Empty;
        public int NoticePeriodMonths { get; set; }
        public ConditionRecord? Condition { get; set; }
    }
}
