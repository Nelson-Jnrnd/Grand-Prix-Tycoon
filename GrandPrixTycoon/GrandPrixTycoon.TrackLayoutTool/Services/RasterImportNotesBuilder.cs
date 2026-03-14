namespace GrandPrixTycoon.TrackLayoutTool.Services;

public static class RasterImportNotesBuilder
{
    public static string Build(
        string? existing,
        string extractionMode,
        string rotationLabel,
        double threshold,
        double brightnessScale,
        bool invertColors,
        IReadOnlyList<string> manualCleanupNotes)
    {
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(existing))
            notes.Add(existing.Trim());

        notes.Add($"Raster import settings: mode={extractionMode}, rotation={rotationLabel}, threshold={threshold:F2}, brightness={brightnessScale:F2}, invert={invertColors}.");

        if (manualCleanupNotes.Count > 0)
            notes.Add($"Review cleanup actions:{Environment.NewLine}- {string.Join(Environment.NewLine + "- ", manualCleanupNotes)}");

        return string.Join($"{Environment.NewLine}{Environment.NewLine}", notes);
    }
}
