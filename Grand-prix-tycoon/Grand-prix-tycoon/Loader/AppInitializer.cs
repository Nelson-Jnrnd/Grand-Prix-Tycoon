namespace Grand_prix_tycoon.Loader
{
    public sealed class AppInitializer
    {
        private readonly IEnumerable<IStartupTask> _tasks;
        private bool _hasRun;

        public AppInitializer(IEnumerable<IStartupTask> tasks)
            => _tasks = tasks;

        public async Task InitializeAsync(CancellationToken ct = default)
        {
            if (_hasRun) return;

            foreach (var task in _tasks)
                await task.RunAsync(ct);

            _hasRun = true;
        }
    }
}
