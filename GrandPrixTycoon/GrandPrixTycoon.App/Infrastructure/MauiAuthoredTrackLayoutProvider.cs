using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.App.Infrastructure;

/// <summary>
/// Loads authored track layout JSON files from MAUI app-packaged resources at startup
/// and caches them for synchronous runtime access.
/// </summary>
internal sealed class MauiAuthoredTrackLayoutProvider : IAuthoredTrackLayoutProvider
{
    private readonly Dictionary<(int TrackId, string VariantSlug), TrackLayoutDocument> _layouts = new();
    private readonly HashSet<int> _availableTrackIds = [];

    public MauiAuthoredTrackLayoutProvider(
        IReadOnlyList<string> layoutRelativePaths,
        ITrackLayoutSerializer serializer)
    {
        ArgumentNullException.ThrowIfNull(layoutRelativePaths);
        ArgumentNullException.ThrowIfNull(serializer);

        foreach (var relativePath in layoutRelativePaths)
        {
            try
            {
                using var stream = FileSystem.OpenAppPackageFileAsync(relativePath).GetAwaiter().GetResult();
                using var reader = new StreamReader(stream);
                var json = reader.ReadToEnd();
                var document = serializer.Deserialize(json);

                var key = (document.TrackId, document.VariantSlug);
                _layouts[key] = document;
                _availableTrackIds.Add(document.TrackId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[MauiAuthoredTrackLayoutProvider] Failed to load layout from '{relativePath}': {ex.Message}");
            }
        }
    }

    public TrackLayoutDocument? GetLayout(int trackId, string variantSlug = "default-layout")
    {
        return _layouts.TryGetValue((trackId, variantSlug), out var document) ? document : null;
    }

    public IReadOnlySet<int> GetAvailableTrackIds() => _availableTrackIds;
}
