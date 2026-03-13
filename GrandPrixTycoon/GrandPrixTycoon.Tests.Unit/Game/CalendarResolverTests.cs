using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Tests.Unit.Game;

public sealed class CalendarResolverTests
{
    [Fact]
    public async Task GetDatedCalendarAsync_ReturnsHistoricalCalendarWithoutGeneration()
    {
        var historicalCalendar = new List<CalendarItem>
        {
            new(11, 1, "Round 1", 1, "Track One", "UK", "Town", new DateOnly(2026, 3, 10)),
            new(12, 2, "Round 2", 2, "Track Two", "Italy", "Town", new DateOnly(2026, 4, 14))
        };

        var generator = new RecordingGenerator();
        var resolver = new CalendarResolver(
            new StubSeasonCatalog(new Season(2026, 1, "Formula 1", 2026)),
            new StubSeasonDetailsService(new Dictionary<int, IReadOnlyList<CalendarItem>> { [2026] = historicalCalendar }),
            generator);

        var result = await resolver.GetDatedCalendarAsync(2026);

        Assert.Same(historicalCalendar, result);
        Assert.False(generator.WasCalled);
    }

    [Fact]
    public async Task GetDatedCalendarAsync_UsesLatestSeasonWithRacesAsTemplate()
    {
        var template = new List<CalendarItem>
        {
            new(21, 1, "Template One", 1, "Template Track", "UK", "Town"),
            new(22, 2, "Template Two", 2, "Template Track 2", "Italy", "Town")
        };
        var generator = new RecordingGenerator(
            new List<CalendarItem>
            {
                template[0] with { Date = new DateOnly(2026, 3, 1) },
                template[1] with { Date = new DateOnly(2026, 4, 1) }
            });

        var resolver = new CalendarResolver(
            new StubSeasonCatalog(
                new Season(2026, 99, "Formula Test", 2026),
                new Season(2025, 99, "Formula Test", 2025),
                new Season(2024, 99, "Formula Test", 2024)),
            new StubSeasonDetailsService(new Dictionary<int, IReadOnlyList<CalendarItem>>
            {
                [2026] = [],
                [2025] = template,
                [2024] = [template[0] with { RaceId = 99 }]
            }),
            generator);

        var result = await resolver.GetDatedCalendarAsync(2026);

        Assert.True(generator.WasCalled);
        Assert.Equal(2026, generator.Year);
        Assert.Equal(2026, generator.Seed);
        Assert.Equal(template, generator.CalendarPassed);
        Assert.Collection(
            result,
            item => Assert.Equal(new DateOnly(2026, 3, 1), item.Date),
            item => Assert.Equal(new DateOnly(2026, 4, 1), item.Date));
    }

    [Fact]
    public async Task GetDatedCalendarAsync_ReturnsEmptyWhenSeasonDoesNotExist()
    {
        var resolver = new CalendarResolver(
            new StubSeasonCatalog(),
            new StubSeasonDetailsService(new Dictionary<int, IReadOnlyList<CalendarItem>>()),
            new RecordingGenerator());

        var result = await resolver.GetDatedCalendarAsync(404);

        Assert.Empty(result);
    }

    private sealed class StubSeasonCatalog : ISeasonCatalog
    {
        private readonly IReadOnlyList<Season> _seasons;

        public StubSeasonCatalog(params Season[] seasons)
        {
            _seasons = seasons;
        }

        public Task<IReadOnlyList<Season>> GetAllAsync(CancellationToken ct = default) => Task.FromResult(_seasons);

        public Task<Season?> FindByIdAsync(int id, CancellationToken ct = default) =>
            Task.FromResult(_seasons.SingleOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<Season>> GetBySeriesIdAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Season>>(_seasons.Where(x => x.SeriesId == seriesId).ToList());
    }

    private sealed class StubSeasonDetailsService : ISeasonDetailsService
    {
        private readonly IReadOnlyDictionary<int, IReadOnlyList<CalendarItem>> _calendars;

        public StubSeasonDetailsService(IReadOnlyDictionary<int, IReadOnlyList<CalendarItem>> calendars)
        {
            _calendars = calendars;
        }

        public Task<SeasonSummary?> GetSeasonSummaryAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<SeasonSummary?>(null);

        public Task<IReadOnlyList<CalendarItem>> GetCalendarAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult(_calendars.TryGetValue(seasonId, out var calendar) ? calendar : (IReadOnlyList<CalendarItem>)[]);

        public Task<IReadOnlyList<DriverStandingRow>> GetDriverStandingsAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DriverStandingRow>>([]);

        public Task<IReadOnlyList<TeamStandingRow>> GetTeamStandingsAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TeamStandingRow>>([]);

        public Task<IReadOnlyList<EntryWithDrivers>> GetEntriesAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<EntryWithDrivers>>([]);
    }

    private sealed class RecordingGenerator : ISimulatedCalendarGenerator
    {
        private readonly IReadOnlyList<CalendarItem> _result;

        public RecordingGenerator(IReadOnlyList<CalendarItem>? result = null)
        {
            _result = result ?? [];
        }

        public bool WasCalled { get; private set; }

        public IReadOnlyList<CalendarItem>? CalendarPassed { get; private set; }

        public int Year { get; private set; }

        public int Seed { get; private set; }

        public IReadOnlyList<CalendarItem> Generate(IReadOnlyList<CalendarItem> undatedCalendar, int year, int seed)
        {
            WasCalled = true;
            CalendarPassed = undatedCalendar;
            Year = year;
            Seed = seed;
            return _result;
        }
    }
}
