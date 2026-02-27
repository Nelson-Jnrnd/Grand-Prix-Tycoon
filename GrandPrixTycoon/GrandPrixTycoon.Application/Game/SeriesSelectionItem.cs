namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// DTO for series selection in new game wizard.
/// </summary>
public sealed record SeriesSelectionItem(
    int Id,
    string Name,
    int? Tier,
    string? Region,
    int TeamCount,
    int MostRecentYear);
