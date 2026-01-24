using System.Text;

namespace GrandPrixTycoon.Infrastructure.Contracts
{
    public sealed class FileContractStore : IContractStore
    {
        private readonly string _filePath;
        private readonly Func<string> _seedJsonFactory;

        public FileContractStore(string filePath, Func<string> seedJsonFactory)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath)
                ? throw new ArgumentException("File path must be provided.", nameof(filePath))
                : filePath;
            _seedJsonFactory = seedJsonFactory ?? throw new ArgumentNullException(nameof(seedJsonFactory));
        }

        public async Task EnsureInitializedAsync(CancellationToken ct = default)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            if (File.Exists(_filePath))
                return;

            await File.WriteAllTextAsync(_filePath, _seedJsonFactory(), Encoding.UTF8, ct).ConfigureAwait(false);
        }

        public async Task<Stream> OpenReadAsync(CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            return new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public async Task<Stream> OpenWriteAsync(CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            return new FileStream(_filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        }
    }
}
