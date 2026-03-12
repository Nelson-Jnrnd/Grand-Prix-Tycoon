using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

public enum TimeCheckpointType
{
    SeasonStart = 0,
    MonthBoundary = 1,
    ContractDeadline = 2,
    ProjectCompletion = 3,
    RaceWeekend = 4,
    FinancialFailureGate = 5,
    SeasonEnd = 6
}

public sealed record TimeCheckpoint(
    TimeCheckpointType Type,
    DateOnly Date,
    string DisplayName,
    bool IsBlocking,
    string? ReferenceId = null,
    int? Round = null,
    int? RaceId = null,
    SeasonEvent? SourceEvent = null);
