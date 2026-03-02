namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class PerformanceCondition : Condition
    {
        public PerformanceCondition(
            PerformanceMetric metric,
            SessionType sessionType,
            AggregationType aggregationType,
            ComparisonOperator @operator,
            double targetValue,
            TimeScope timeScope,
            int? lastNWeekends = null)
        {
            if (timeScope == TimeScope.LastNWeekends && (lastNWeekends is null or <= 0))
                throw new ArgumentException("LastNWeekends must be a positive integer when TimeScope is LastNWeekends.", nameof(lastNWeekends));

            Metric = metric;
            SessionType = sessionType;
            AggregationType = aggregationType;
            Operator = @operator;
            TargetValue = targetValue;
            TimeScope = timeScope;
            LastNWeekends = lastNWeekends;
        }

        public PerformanceMetric Metric { get; }
        public SessionType SessionType { get; }
        public AggregationType AggregationType { get; }
        public ComparisonOperator Operator { get; }
        public double TargetValue { get; }
        public TimeScope TimeScope { get; }
        public int? LastNWeekends { get; }
    }
}
