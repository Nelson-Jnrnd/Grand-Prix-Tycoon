namespace GrandPrixTycoon.Domain.RaceWeekend;

public sealed record RaceClassificationEntry(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    decimal PointsAwarded,
    bool IsClassified);

public sealed record RaceClassification(
    IReadOnlyList<RaceClassificationEntry> Results);
