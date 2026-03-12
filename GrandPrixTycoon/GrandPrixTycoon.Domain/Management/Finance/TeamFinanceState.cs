namespace GrandPrixTycoon.Domain.Management.Finance;

public sealed class TeamFinanceState
{
    public int TeamId { get; }
    public decimal Treasury { get; private set; }
    public decimal SeasonBudget { get; }
    public int LastProcessedMonthKey { get; private set; }

    public TeamFinanceState(int teamId, decimal treasury, decimal seasonBudget, int lastProcessedMonthKey)
    {
        TeamId = teamId;
        Treasury = treasury;
        SeasonBudget = seasonBudget;
        LastProcessedMonthKey = lastProcessedMonthKey;
    }

    public void ApplyTransaction(decimal amount)
    {
        Treasury += amount;
    }

    public void MarkMonthProcessed(DateOnly monthBoundary)
    {
        var monthKey = monthBoundary.Year * 100 + monthBoundary.Month;
        if (monthKey <= LastProcessedMonthKey)
        {
            throw new ArgumentException(
                $"Month {monthKey} already processed (last: {LastProcessedMonthKey}).",
                nameof(monthBoundary));
        }

        LastProcessedMonthKey = monthKey;
    }

    public decimal BudgetRemainingPercent =>
        SeasonBudget > 0 ? Math.Clamp(Treasury / SeasonBudget * 100m, 0m, 100m) : 0m;

    public FinancialHealth Health => Treasury switch
    {
        <= 0 => FinancialHealth.Failed,
        _ when BudgetRemainingPercent < 10 => FinancialHealth.Critical,
        _ when BudgetRemainingPercent < 25 => FinancialHealth.Warning,
        _ => FinancialHealth.Healthy
    };
}
