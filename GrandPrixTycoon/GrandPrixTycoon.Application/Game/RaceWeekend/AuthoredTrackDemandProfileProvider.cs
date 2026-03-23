using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Resolves track demand profiles from authored layout JSON when available,
/// falling back to the archetype-based provider for tracks without authored layouts.
/// </summary>
public sealed class AuthoredTrackDemandProfileProvider : ITrackDemandProfileProvider
{
    private readonly IAuthoredTrackLayoutProvider _layoutProvider;
    private readonly ITrackLayoutDemandProfileBuilder _profileBuilder;
    private readonly TrackDemandProfileProvider _archetypeFallback;
    private readonly Dictionary<int, TrackDemandProfile> _profileCache = new();

    public AuthoredTrackDemandProfileProvider(
        IAuthoredTrackLayoutProvider layoutProvider,
        ITrackLayoutDemandProfileBuilder profileBuilder,
        TrackDemandProfileProvider archetypeFallback)
    {
        _layoutProvider = layoutProvider ?? throw new ArgumentNullException(nameof(layoutProvider));
        _profileBuilder = profileBuilder ?? throw new ArgumentNullException(nameof(profileBuilder));
        _archetypeFallback = archetypeFallback ?? throw new ArgumentNullException(nameof(archetypeFallback));
    }

    public TrackDemandProfile GetProfile(RaceWeekendContext weekend)
    {
        ArgumentNullException.ThrowIfNull(weekend);

        if (weekend.TrackId is int trackId)
        {
            if (_profileCache.TryGetValue(trackId, out var cached))
                return cached;

            var layout = _layoutProvider.GetLayout(trackId);
            if (layout is not null)
            {
                var profile = _profileBuilder.Build(layout);
                _profileCache[trackId] = profile;
                return profile;
            }
        }

        return _archetypeFallback.GetProfile(weekend);
    }
}
