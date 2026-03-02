namespace GrandPrixTycoon.UI.Components.Negotiations;

public enum OfferedClauseType { Exit, Bonus, Extension }

/// <summary>Mutable VM used only in the OfferBuilderPage form state.</summary>
public sealed class MutableClauseVm
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int InvokedBy { get; set; } = 1; // Team by default
    public int NoticePeriodMonths { get; set; } = 1;
    public decimal Amount { get; set; } = 100_000;
    public DateOnly ExtendedEndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(1));
    public int OptionType { get; set; } = 0; // Unilateral
    public bool IsAlwaysTrue { get; set; } = true;
    public int PerformanceMetric { get; set; } = 0; // Points
    public int ComparisonOperator { get; set; } = 1; // GreaterOrEqual
    public double TargetValue { get; set; } = 50;

    public DateTime? ExtendedEndDateAsDateTime =>
        ExtendedEndDate == default ? null : ExtendedEndDate.ToDateTime(TimeOnly.MinValue);
}
