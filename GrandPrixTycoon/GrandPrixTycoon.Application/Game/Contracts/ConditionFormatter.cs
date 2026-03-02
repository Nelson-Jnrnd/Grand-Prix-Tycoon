using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public static class ConditionFormatter
    {
        public static string Format(Condition condition) => condition switch
        {
            AlwaysTrueCondition => "Always",
            PerformanceCondition p => FormatPerformance(p),
            _ => "Unknown condition"
        };

        private static string FormatPerformance(PerformanceCondition p)
        {
            var scope = p.TimeScope switch
            {
                TimeScope.Season => "Season",
                TimeScope.Weekend => "Weekend",
                TimeScope.LastNWeekends => $"Last {p.LastNWeekends} weekends",
                _ => p.TimeScope.ToString()
            };

            var metric = p.Metric switch
            {
                PerformanceMetric.Points => "Points",
                PerformanceMetric.Wins => "Wins",
                PerformanceMetric.Podiums => "Podiums",
                PerformanceMetric.Position => "Position",
                PerformanceMetric.QualifyingPosition => "Qualifying position",
                PerformanceMetric.FastestLap => "Fastest laps",
                _ => p.Metric.ToString()
            };

            var session = p.SessionType == SessionType.Any ? string.Empty : $" ({p.SessionType})";

            var agg = p.AggregationType switch
            {
                AggregationType.Sum => "Sum",
                AggregationType.Average => "Avg",
                AggregationType.Single => "Single",
                _ => p.AggregationType.ToString()
            };

            var op = p.Operator switch
            {
                ComparisonOperator.GreaterThan => ">",
                ComparisonOperator.GreaterOrEqual => ">=",
                ComparisonOperator.LessThan => "<",
                ComparisonOperator.LessOrEqual => "<=",
                ComparisonOperator.Equal => "=",
                _ => "?"
            };

            var target = p.TargetValue == Math.Floor(p.TargetValue)
                ? ((int)p.TargetValue).ToString()
                : p.TargetValue.ToString("G4");

            return $"{scope}: {metric}{session} [{agg}] {op} {target}";
        }
    }
}
