namespace GrandPrixTycoon.App.Infrastructure
{
    internal sealed class MauiDriverDatabaseSource
    {
        private readonly string _relativePath;
        private readonly Lazy<string> _databasePath;

        public MauiDriverDatabaseSource(string relativePath)
        {
            _relativePath = relativePath;
            _databasePath = new Lazy<string>(InitializeDatabasePath, LazyThreadSafetyMode.ExecutionAndPublication);
        }

        /// <summary>
        /// Gets the database path. Thread-safe and ensures the database is copied only once.
        /// </summary>
        public string DatabasePath => _databasePath.Value;

        private string InitializeDatabasePath()
        {
            var targetPath = Path.Combine(FileSystem.CacheDirectory, Path.GetFileName(_relativePath));

            using var sourceStream = FileSystem.OpenAppPackageFileAsync(_relativePath).GetAwaiter().GetResult();

            // Always copy if size differs (handles database updates)
            var sourceLength = sourceStream.Length;
            var targetExists = File.Exists(targetPath);
            var needsCopy = !targetExists || new FileInfo(targetPath).Length != sourceLength;

            if (needsCopy)
            {
                using var targetStream = File.Create(targetPath);
                sourceStream.CopyTo(targetStream);
            }

            return targetPath;
        }
    }
}
