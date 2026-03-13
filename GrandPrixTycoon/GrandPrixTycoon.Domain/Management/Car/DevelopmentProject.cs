namespace GrandPrixTycoon.Domain.Management.Car;

/// <summary>
/// A development project targeting a specific part category or general area.
/// Lifecycle: Active → Completed / Failed / Cancelled.
/// Outcomes are uncertain and depend on technical staff quality.
/// </summary>
public sealed class DevelopmentProject
{
    public DevelopmentProject(
        Guid id,
        int teamId,
        string name,
        PartCategory? targetPartCategory,
        DevelopmentArea area,
        DateOnly startDate,
        DateOnly expectedCompletionDate,
        decimal estimatedCost,
        int expectedGain,
        int capacityCost,
        ProjectStatus status = ProjectStatus.Active,
        decimal actualCostSoFar = 0m,
        DateOnly? actualCompletionDate = null,
        int? actualGain = null,
        DevelopmentExecutionPlan? executionPlan = null,
        DevelopmentOutcomeBreakdown? outcomeBreakdown = null)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        TeamId = teamId;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        TargetPartCategory = targetPartCategory;
        Area = area;
        StartDate = startDate;
        ExpectedCompletionDate = expectedCompletionDate;
        EstimatedCost = estimatedCost;
        ExpectedGain = expectedGain;
        CapacityCost = capacityCost;
        Status = status;
        ActualCostSoFar = actualCostSoFar;
        ActualCompletionDate = actualCompletionDate;
        ActualGain = actualGain;
        ExecutionPlan = executionPlan;
        OutcomeBreakdown = outcomeBreakdown;
    }

    public Guid Id { get; }
    public int TeamId { get; }
    public string Name { get; }
    public PartCategory? TargetPartCategory { get; }
    public DevelopmentArea Area { get; }
    public DateOnly StartDate { get; }
    public DateOnly ExpectedCompletionDate { get; }
    public DateOnly? ActualCompletionDate { get; private set; }
    public decimal EstimatedCost { get; }
    public decimal ActualCostSoFar { get; private set; }
    public int ExpectedGain { get; }
    public int? ActualGain { get; private set; }
    public ProjectStatus Status { get; private set; }
    public int CapacityCost { get; }
    public DevelopmentExecutionPlan? ExecutionPlan { get; private set; }
    public DevelopmentOutcomeBreakdown? OutcomeBreakdown { get; private set; }

    public int TotalDays =>
        ExpectedCompletionDate.DayNumber - StartDate.DayNumber;

    public int ElapsedDays(DateOnly currentDate) =>
        Math.Max(0, Math.Min(
            currentDate.DayNumber - StartDate.DayNumber,
            TotalDays));

    public int ProgressPercent(DateOnly currentDate) =>
        TotalDays > 0
            ? Math.Clamp(ElapsedDays(currentDate) * 100 / TotalDays, 0, 100)
            : 100;

    public bool IsDue(DateOnly currentDate) =>
        Status == ProjectStatus.Active && currentDate >= ExpectedCompletionDate;

    public void AttachExecutionPlan(DevelopmentExecutionPlan executionPlan)
    {
        ExecutionPlan = executionPlan ?? throw new ArgumentNullException(nameof(executionPlan));
    }

    public void Complete(int actualGain, DateOnly completionDate, DevelopmentOutcomeBreakdown? outcomeBreakdown = null)
    {
        Status = ProjectStatus.Completed;
        ActualGain = actualGain;
        ActualCompletionDate = completionDate;
        OutcomeBreakdown = outcomeBreakdown;
    }

    public void Fail(DateOnly completionDate, DevelopmentOutcomeBreakdown? outcomeBreakdown = null)
    {
        Status = ProjectStatus.Failed;
        ActualGain = 0;
        ActualCompletionDate = completionDate;
        OutcomeBreakdown = outcomeBreakdown;
    }

    public void Cancel(DateOnly cancellationDate)
    {
        Status = ProjectStatus.Cancelled;
        ActualCompletionDate = cancellationDate;
    }

    public void AddCost(decimal amount) =>
        ActualCostSoFar += amount;
}
