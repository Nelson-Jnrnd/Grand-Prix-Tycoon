using GrandPrixTycoon.Infrastructure.Contracts;

namespace GrandPrixTycoon.Tests.Support;

public sealed class TestGameStateDatabase : IDisposable
{
    public TestGameStateDatabase()
    {
        BaseDirectory = Path.Combine(Path.GetTempPath(), $"gpt_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(BaseDirectory);
        Database = new SqliteGameStateDatabase(BaseDirectory);
    }

    public string BaseDirectory { get; }

    public SqliteGameStateDatabase Database { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(BaseDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Temp SQLite files can remain locked briefly on Windows; cleanup is best-effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Temp SQLite files can remain locked briefly on Windows; cleanup is best-effort.
        }
    }
}
