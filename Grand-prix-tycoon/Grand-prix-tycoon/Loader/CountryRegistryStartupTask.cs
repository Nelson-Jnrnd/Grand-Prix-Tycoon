using GPT_Core.management.personnel.countries;

namespace Grand_prix_tycoon.Loader
{
    public sealed class CountryRegistryStartupTask : IStartupTask
    {
        private readonly CountryRegistry _registry;

        public CountryRegistryStartupTask(CountryRegistry registry)
            => _registry = registry;

        public async Task RunAsync(CancellationToken ct = default)
        {
            if (_registry.IsLoaded)
                return;

            await using var stream = await FileSystem.OpenAppPackageFileAsync("data/countries.json");
            await _registry.LoadFromJsonStreamAsync(stream, ct);
        }
    }
}
