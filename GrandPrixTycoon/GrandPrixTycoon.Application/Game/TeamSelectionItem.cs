namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// DTO for team selection in new game wizard.
/// </summary>
public sealed record TeamSelectionItem(
    int Id,
    string Name,
    IReadOnlyList<string> DriverNames,
    decimal Points,
    int Position);
