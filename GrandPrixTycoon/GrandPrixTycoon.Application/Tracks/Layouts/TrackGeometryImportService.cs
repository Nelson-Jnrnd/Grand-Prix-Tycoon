using System.Globalization;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackGeometryImportService : ITrackGeometryImportService
{
    private readonly ITrackGeometryImportSerializer _serializer;
    private readonly ITrackGeometryImportValidator _validator;

    public TrackGeometryImportService(
        ITrackGeometryImportSerializer serializer,
        ITrackGeometryImportValidator validator)
    {
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<TrackGeometryImportResult> ImportAsync(
        string path,
        TrackGeometryImportCoordinateSpace? csvCoordinateSpace = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var extension = Path.GetExtension(path);
        TrackGeometryImportDocument document = extension.ToLowerInvariant() switch
        {
            ".json" => await _serializer.LoadAsync(path, ct).ConfigureAwait(false),
            ".csv" => await LoadCsvAsync(path, csvCoordinateSpace, ct).ConfigureAwait(false),
            _ => throw new InvalidOperationException("Only geometry scaffold JSON and CSV point-list files are supported in this pass.")
        };

        var validation = await _validator.ValidateAsync(document, ct).ConfigureAwait(false);
        var errors = validation.Issues.Where(x => x.Severity == TrackLayoutIssueSeverity.Error).ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Select(x => x.Message)));

        return new TrackGeometryImportResult
        {
            SourceType = document.SourceType,
            CoordinateSpace = document.CoordinateSpace,
            IsClosedLoop = document.IsClosedLoop,
            LapLengthMeters = document.LapLengthMeters,
            StartFinishHint = document.StartFinishHint,
            SourceName = document.SourceName,
            SourceAttribution = document.SourceAttribution,
            Notes = document.Notes,
            Points = document.Points.OrderBy(x => x.Sequence).ToList(),
            Issues = validation.Issues
        };
    }

    private static async Task<TrackGeometryImportDocument> LoadCsvAsync(
        string path,
        TrackGeometryImportCoordinateSpace? csvCoordinateSpace,
        CancellationToken ct)
    {
        if (csvCoordinateSpace is null)
            throw new InvalidOperationException("CSV import requires an explicit coordinate-space choice.");

        var lines = await File.ReadAllLinesAsync(path, ct).ConfigureAwait(false);
        var points = new List<TrackGeometryImportPoint>();
        var rowNumber = 0;
        var dataRowNumber = 0;
        var skippedHeader = false;

        foreach (var rawLine in lines)
        {
            rowNumber++;
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            var parts = rawLine
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length is not 2 and not 3)
            {
                if (!skippedHeader && LooksLikeHeader(parts))
                {
                    skippedHeader = true;
                    continue;
                }

                throw new InvalidOperationException($"CSV import row {rowNumber} must be 'x,y' or 'sequence,x,y'.");
            }

            if (LooksLikeHeader(parts))
            {
                if (dataRowNumber > 0 || skippedHeader)
                    throw new InvalidOperationException($"CSV import row {rowNumber} is not a valid numeric row.");

                skippedHeader = true;
                continue;
            }

            dataRowNumber++;
            if (parts.Length == 2)
            {
                points.Add(new TrackGeometryImportPoint
                {
                    Sequence = dataRowNumber,
                    X = ParseCsvDouble(parts[0], rowNumber, "x"),
                    Y = ParseCsvDouble(parts[1], rowNumber, "y")
                });
            }
            else
            {
                points.Add(new TrackGeometryImportPoint
                {
                    Sequence = ParseCsvInt(parts[0], rowNumber, "sequence"),
                    X = ParseCsvDouble(parts[1], rowNumber, "x"),
                    Y = ParseCsvDouble(parts[2], rowNumber, "y")
                });
            }
        }

        return new TrackGeometryImportDocument
        {
            SchemaVersion = TrackGeometryImportSchema.CurrentVersion,
            SourceType = TrackGeometryImportSourceType.PointList,
            CoordinateSpace = csvCoordinateSpace.Value,
            IsClosedLoop = true,
            SourceName = Path.GetFileNameWithoutExtension(path),
            Notes = "Imported from CSV point list.",
            Points = points
        };
    }

    private static bool LooksLikeHeader(IReadOnlyList<string> parts) =>
        parts.Any(part => !double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out _));

    private static int ParseCsvInt(string raw, int rowNumber, string fieldName)
    {
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return value;

        throw new InvalidOperationException($"CSV import row {rowNumber} has an invalid {fieldName} value.");
    }

    private static double ParseCsvDouble(string raw, int rowNumber, string fieldName)
    {
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return value;

        throw new InvalidOperationException($"CSV import row {rowNumber} has an invalid {fieldName} value.");
    }
}
