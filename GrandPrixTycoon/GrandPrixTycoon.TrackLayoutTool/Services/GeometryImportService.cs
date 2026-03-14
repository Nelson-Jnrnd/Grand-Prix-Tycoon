using System.IO;
using System.Globalization;
using System.Text.Json;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class GeometryImportService
{
    public IReadOnlyList<(double X, double Y)> Import(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var extension = Path.GetExtension(path);
        return extension.ToLowerInvariant() switch
        {
            ".csv" => ImportCsv(path),
            ".json" => ImportJson(path),
            _ => throw new InvalidOperationException("Only CSV and JSON point-list files are supported in the first pass.")
        };
    }

    private static IReadOnlyList<(double X, double Y)> ImportCsv(string path)
    {
        var lines = File.ReadAllLines(path);
        var points = new List<(double X, double Y)>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var parts = line.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                continue;

            if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            {
                points.Add((x, y));
            }
        }

        if (points.Count == 0)
            throw new InvalidOperationException("No valid points were found in the CSV file.");

        return points;
    }

    private static IReadOnlyList<(double X, double Y)> ImportJson(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("JSON point import expects an array.");

        var points = new List<(double X, double Y)>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() >= 2)
            {
                points.Add((element[0].GetDouble(), element[1].GetDouble()));
                continue;
            }

            if (element.ValueKind == JsonValueKind.Object)
            {
                if (TryGetCoordinate(element, out var x, "x", "X") &&
                    TryGetCoordinate(element, out var y, "y", "Y"))
                {
                    points.Add((x, y));
                }
            }
        }

        if (points.Count == 0)
            throw new InvalidOperationException("No valid points were found in the JSON file.");

        return points;
    }

    private static bool TryGetCoordinate(JsonElement element, out double value, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var property) && property.TryGetDouble(out value))
                return true;
        }

        value = 0d;
        return false;
    }
}
