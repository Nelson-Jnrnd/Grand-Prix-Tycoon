using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutWorkspaceService : ITrackLayoutWorkspaceService
{
    private readonly ITrackLayoutSerializer _serializer;

    public TrackLayoutWorkspaceService(ITrackLayoutSerializer serializer)
    {
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
    }

    public TrackLayoutDocument CreateNew(Track track, string variantSlug, string? variantName = null)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentException.ThrowIfNullOrWhiteSpace(variantSlug);

        var cleanedSlug = variantSlug.Trim();
        return new TrackLayoutDocument
        {
            TrackId = track.Id,
            VariantSlug = cleanedSlug,
            LayoutId = BuildLayoutId(track.Id, cleanedSlug),
            TrackName = track.Name,
            VariantName = string.IsNullOrWhiteSpace(variantName) ? HumanizeVariantSlug(cleanedSlug) : variantName.Trim(),
            Country = track.Country,
            Locality = track.Locality,
            LapLengthMeters = 1000d,
            StartFinishDistanceMeters = 0d,
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = true,
                Points =
                [
                    new TrackLayoutPoint { Sequence = 1, X = 0.2d, Y = 0.2d, DistanceMeters = 0d },
                    new TrackLayoutPoint { Sequence = 2, X = 0.8d, Y = 0.2d, DistanceMeters = 333.33d },
                    new TrackLayoutPoint { Sequence = 3, X = 0.8d, Y = 0.8d, DistanceMeters = 666.66d },
                    new TrackLayoutPoint { Sequence = 4, X = 0.2d, Y = 0.2d, DistanceMeters = 1000d }
                ]
            },
            Minisectors =
            [
                new TrackLayoutMinisector
                {
                    Sequence = 1,
                    Label = "Sector 1",
                    StartDistanceMeters = 0d,
                    EndDistanceMeters = 1000d,
                    Phase = MinisectorPhase.Straight,
                    SpeedClass = MinisectorSpeedClass.Medium,
                    TireStress = 0.5d,
                    ReliabilityStress = 0.5d,
                    EnergyRelevance = 0.5d
                }
            ]
        };
    }

    public TrackLayoutDocument Duplicate(TrackLayoutDocument source, string variantSlug, string? variantName = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(variantSlug);

        var cleanedSlug = variantSlug.Trim();
        return source with
        {
            VariantSlug = cleanedSlug,
            LayoutId = BuildLayoutId(source.TrackId, cleanedSlug),
            VariantName = string.IsNullOrWhiteSpace(variantName) ? HumanizeVariantSlug(cleanedSlug) : variantName.Trim()
        };
    }

    public string GetCanonicalFileName(int trackId, string variantSlug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(variantSlug);
        return $"{BuildLayoutId(trackId, variantSlug)}.json";
    }

    public string GetCanonicalFilePath(string layoutDirectory, int trackId, string variantSlug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutDirectory);
        return Path.Combine(layoutDirectory, GetCanonicalFileName(trackId, variantSlug));
    }

    public Task<TrackLayoutDocument> OpenAsync(string path, CancellationToken ct = default) =>
        _serializer.LoadAsync(path, ct);

    public Task SaveCanonicalAsync(string layoutDirectory, TrackLayoutDocument document, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutDirectory);
        ArgumentNullException.ThrowIfNull(document);

        var path = GetCanonicalFilePath(layoutDirectory, document.TrackId, document.VariantSlug);
        return _serializer.SaveAsync(path, document, ct);
    }

    public static string BuildLayoutId(int trackId, string? variantSlug) =>
        $"{trackId}-{(variantSlug ?? string.Empty).Trim()}";

    private static string HumanizeVariantSlug(string variantSlug)
    {
        var parts = variantSlug
            .Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return "Variant";

        return string.Join(' ', parts.Select(x => char.ToUpperInvariant(x[0]) + x[1..]));
    }
}
