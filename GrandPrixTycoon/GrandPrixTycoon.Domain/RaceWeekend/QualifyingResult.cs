namespace GrandPrixTycoon.Domain.RaceWeekend;

public sealed record QualifyingEntry(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int GridPosition);

public sealed record QualifyingResult(
    IReadOnlyList<QualifyingEntry> Grid);
