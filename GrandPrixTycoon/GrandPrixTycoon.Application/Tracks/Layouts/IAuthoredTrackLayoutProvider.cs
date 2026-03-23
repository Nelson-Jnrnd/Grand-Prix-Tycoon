namespace GrandPrixTycoon.Application.Tracks.Layouts;

/// <summary>
/// Provides access to authored track layout documents at runtime.
/// Implementations load canonical layout JSON keyed by TrackId + VariantSlug.
/// </summary>
public interface IAuthoredTrackLayoutProvider
{
    TrackLayoutDocument? GetLayout(int trackId, string variantSlug = "default-layout");
    IReadOnlySet<int> GetAvailableTrackIds();
}
