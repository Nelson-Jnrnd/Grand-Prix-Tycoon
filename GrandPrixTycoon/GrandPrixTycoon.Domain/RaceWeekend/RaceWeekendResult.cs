namespace GrandPrixTycoon.Domain.RaceWeekend;

public sealed record RaceWeekendResult(
    int Round,
    int RaceId,
    string RaceName,
    QualifyingResult Qualifying,
    RaceClassification Race);
