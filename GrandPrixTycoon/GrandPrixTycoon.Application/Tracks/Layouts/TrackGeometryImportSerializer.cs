using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackGeometryImportSerializer : ITrackGeometryImportSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false
    };

    static TrackGeometryImportSerializer()
    {
        Options.Converters.Add(new JsonStringEnumConverter());
    }

    public TrackGeometryImportDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        try
        {
            return JsonSerializer.Deserialize<TrackGeometryImportDocument>(json, Options)
                ?? throw new InvalidOperationException("Track geometry import JSON did not deserialize into a document.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Invalid track geometry import JSON: {ex.Message}", ex);
        }
    }

    public async Task<TrackGeometryImportDocument> LoadAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var json = await File.ReadAllTextAsync(path, Encoding.UTF8, ct).ConfigureAwait(false);
        return Deserialize(json);
    }
}
