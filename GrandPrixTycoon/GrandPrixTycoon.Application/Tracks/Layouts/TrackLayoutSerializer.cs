using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutSerializer : ITrackLayoutSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false
    };

    static TrackLayoutSerializer()
    {
        Options.Converters.Add(new JsonStringEnumConverter());
    }

    public string Serialize(TrackLayoutDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var json = JsonSerializer.Serialize(document, Options);
        return json.EndsWith('\n') ? json : $"{json}\n";
    }

    public TrackLayoutDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        try
        {
            return JsonSerializer.Deserialize<TrackLayoutDocument>(json, Options)
                ?? throw new InvalidOperationException("Track layout JSON did not deserialize into a document.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Invalid track layout JSON: {ex.Message}", ex);
        }
    }

    public async Task<TrackLayoutDocument> LoadAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var json = await File.ReadAllTextAsync(path, Encoding.UTF8, ct).ConfigureAwait(false);
        return Deserialize(json);
    }

    public async Task SaveAsync(string path, TrackLayoutDocument document, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        await File.WriteAllTextAsync(path, Serialize(document), new UTF8Encoding(false), ct).ConfigureAwait(false);
    }
}
