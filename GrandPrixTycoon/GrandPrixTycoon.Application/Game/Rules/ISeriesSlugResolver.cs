namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Resolves a database series ID to a well-known series slug,
/// or null if the series is not recognized in the rules dataset.
/// </summary>
public interface ISeriesSlugResolver
{
    Task<string?> ResolveSlugAsync(int seriesId, CancellationToken ct = default);
}
