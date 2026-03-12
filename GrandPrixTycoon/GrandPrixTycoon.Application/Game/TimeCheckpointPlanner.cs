using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

public sealed class TimeCheckpointPlanner
{
    private static readonly IReadOnlyDictionary<TimeCheckpointType, int> SameDayOrder =
        new Dictionary<TimeCheckpointType, int>
        {
            [TimeCheckpointType.SeasonStart] = 0,
            [TimeCheckpointType.MonthBoundary] = 1,
            [TimeCheckpointType.ContractDeadline] = 2,
            [TimeCheckpointType.ProjectCompletion] = 3,
            [TimeCheckpointType.RaceWeekend] = 4,
            [TimeCheckpointType.FinancialFailureGate] = 5,
            [TimeCheckpointType.SeasonEnd] = 6
        };

    public IReadOnlyList<TimeCheckpoint> BuildBlockingTimeline(IReadOnlyList<SeasonEvent> events)
    {
        var checkpoints = new List<TimeCheckpoint>(events.Count);

        foreach (var e in events)
        {
            checkpoints.Add(e.Type switch
            {
                SeasonEventType.SeasonStart => new TimeCheckpoint(
                    TimeCheckpointType.SeasonStart,
                    e.Date,
                    e.Name,
                    IsBlocking: true,
                    SourceEvent: e),
                SeasonEventType.RaceWeekend => new TimeCheckpoint(
                    TimeCheckpointType.RaceWeekend,
                    e.Date,
                    e.Name,
                    IsBlocking: true,
                    e.RaceId?.ToString(),
                    e.Round,
                    e.RaceId,
                    e),
                SeasonEventType.SeasonEnd => new TimeCheckpoint(
                    TimeCheckpointType.SeasonEnd,
                    e.Date,
                    e.Name,
                    IsBlocking: true,
                    SourceEvent: e),
                _ => throw new InvalidOperationException($"Unsupported season event type '{e.Type}'.")
            });
        }

        return Sort(checkpoints);
    }

    public IReadOnlyList<TimeCheckpoint> ExpandCrossedCheckpoints(
        DateOnly previousDate,
        DateOnly targetDate,
        IReadOnlyList<Contract> contracts,
        IReadOnlyList<DevelopmentProject> activeProjects,
        TimeCheckpoint reachedBlockingCheckpoint)
    {
        if (targetDate < previousDate)
            throw new ArgumentException("Target date cannot be before previous date.", nameof(targetDate));

        var checkpoints = new List<TimeCheckpoint>();

        foreach (var monthDate in EnumerateMonthBoundaries(previousDate, targetDate))
        {
            checkpoints.Add(new TimeCheckpoint(
                TimeCheckpointType.MonthBoundary,
                monthDate,
                monthDate.ToString("MMMM yyyy"),
                IsBlocking: false,
                ReferenceId: monthDate.ToString("yyyy-MM")));
        }

        foreach (var contract in contracts.Where(c => c.EndDate > previousDate && c.EndDate <= targetDate))
        {
            checkpoints.Add(new TimeCheckpoint(
                TimeCheckpointType.ContractDeadline,
                contract.EndDate,
                $"{contract.PersonName} contract ends",
                IsBlocking: false,
                contract.Id.ToString()));
        }

        foreach (var project in activeProjects
            .Where(p => p.ExpectedCompletionDate > previousDate && p.ExpectedCompletionDate <= targetDate))
        {
            checkpoints.Add(new TimeCheckpoint(
                TimeCheckpointType.ProjectCompletion,
                project.ExpectedCompletionDate,
                $"{project.Name} due",
                IsBlocking: false,
                project.Id.ToString()));
        }

        checkpoints.Add(reachedBlockingCheckpoint);
        checkpoints.Add(new TimeCheckpoint(
            TimeCheckpointType.FinancialFailureGate,
            targetDate,
            "Financial review",
            IsBlocking: false,
            ReferenceId: targetDate.ToString("yyyy-MM-dd")));

        return Sort(checkpoints);
    }

    private static IEnumerable<DateOnly> EnumerateMonthBoundaries(DateOnly previousDate, DateOnly targetDate)
    {
        var cursor = new DateOnly(previousDate.Year, previousDate.Month, 1).AddMonths(1);
        while (cursor <= targetDate)
        {
            yield return cursor;
            cursor = cursor.AddMonths(1);
        }
    }

    private static IReadOnlyList<TimeCheckpoint> Sort(IEnumerable<TimeCheckpoint> checkpoints) =>
        checkpoints
            .OrderBy(c => c.Date)
            .ThenBy(c => SameDayOrder[c.Type])
            .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
