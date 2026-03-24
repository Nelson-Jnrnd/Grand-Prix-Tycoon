using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

namespace GrandPrixTycoon.App.Infrastructure;

internal static class MauiStep8DriverModelTuningLoader
{
    public static Step8DriverModelTuning Load(string relativePath)
    {
        try
        {
            using var stream = FileSystem.OpenAppPackageFileAsync(relativePath).GetAwaiter().GetResult();
            using var reader = new StreamReader(stream);
            return Step8DriverModelTuningJson.ResolveOrDefault(reader.ReadToEnd());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[MauiStep8DriverModelTuningLoader] Falling back to default Step 8 tuning because '{relativePath}' could not be loaded: {ex.Message}");
            return Step8DriverModelTuningDefaults.Current;
        }
    }
}
