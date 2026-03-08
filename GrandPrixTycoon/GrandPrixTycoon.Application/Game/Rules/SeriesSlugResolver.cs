using GrandPrixTycoon.Application.Series;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Resolves database series IDs to well-known slugs by matching series names.
/// Results are cached after the first resolution.
/// </summary>
public sealed class SeriesSlugResolver : ISeriesSlugResolver
{
    private readonly ISeriesCatalog _seriesCatalog;
    private readonly Lazy<Task<Dictionary<int, string>>> _mapping;

    private static readonly (string Fragment, string Slug)[] KnownSeries =
    [
        ("Formula One World Championship", SeriesSlug.F1),
        ("Formula 1", SeriesSlug.F1),
        ("FIA Formula 2", SeriesSlug.F2),
        ("Formula 2 Championship", SeriesSlug.F2),
        ("FIA Formula 3", SeriesSlug.F3),
        ("Formula 3 Championship", SeriesSlug.F3),
        ("Formula E", SeriesSlug.FormulaE),
        ("IndyCar", SeriesSlug.IndyCar),
    ];

    public SeriesSlugResolver(ISeriesCatalog seriesCatalog)
    {
        _seriesCatalog = seriesCatalog ?? throw new ArgumentNullException(nameof(seriesCatalog));
        _mapping = new Lazy<Task<Dictionary<int, string>>>(BuildMappingAsync);
    }

    public async Task<string?> ResolveSlugAsync(int seriesId, CancellationToken ct = default)
    {
        var map = await _mapping.Value.ConfigureAwait(false);
        return map.TryGetValue(seriesId, out var slug) ? slug : null;
    }

    private async Task<Dictionary<int, string>> BuildMappingAsync()
    {
        var allSeries = await _seriesCatalog.GetAllAsync().ConfigureAwait(false);
        var result = new Dictionary<int, string>();

        foreach (var series in allSeries)
        {
            foreach (var (fragment, slug) in KnownSeries)
            {
                if (series.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                {
                    result.TryAdd(series.Id, slug);
                    break;
                }
            }
        }

        return result;
    }
}
