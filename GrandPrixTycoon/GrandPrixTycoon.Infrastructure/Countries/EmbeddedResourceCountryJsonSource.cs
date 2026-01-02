using System.Reflection;

namespace GrandPrixTycoon.Infrastructure.Countries
{
    public sealed class EmbeddedResourceCountryJsonSource : ICountryJsonSource
    {
        private readonly Assembly _assembly;
        private readonly string _resourceName;

        public EmbeddedResourceCountryJsonSource(Assembly assembly, string resourceName)
        {
            _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
            _resourceName = string.IsNullOrWhiteSpace(resourceName)
                ? throw new ArgumentException("Resource name must be provided.", nameof(resourceName))
                : resourceName;
        }

        public Task<Stream> OpenAsync(CancellationToken ct = default)
        {
            var stream = _assembly.GetManifestResourceStream(_resourceName);
            if (stream is null)
                throw new FileNotFoundException($"Embedded resource '{_resourceName}' not found in assembly '{_assembly.FullName}'.");

            return Task.FromResult(stream);
        }
    }
}
