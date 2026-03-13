using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Seasons;

namespace GrandPrixTycoon.Application.Game;

public sealed class DashboardService : IDashboardService
{
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly ISeasonEntryCatalog _seasonEntryCatalog;
    private readonly IDriverAssignmentCatalog _driverAssignmentCatalog;
    private readonly IContractManagementService _contractService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly IChampionshipService _championshipService;
    private readonly IFinanceService _financeService;
    private readonly ICarDevelopmentService _carDevelopmentService;

    public DashboardService(
        IGameSessionService sessionService,
        ISeasonCatalog seasonCatalog,
        ISeasonEntryCatalog seasonEntryCatalog,
        IDriverAssignmentCatalog driverAssignmentCatalog,
        IContractManagementService contractService,
        ISeasonCalendarProvider calendarProvider,
        IChampionshipService championshipService,
        IFinanceService financeService,
        ICarDevelopmentService carDevelopmentService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _seasonEntryCatalog = seasonEntryCatalog ?? throw new ArgumentNullException(nameof(seasonEntryCatalog));
        _driverAssignmentCatalog = driverAssignmentCatalog ?? throw new ArgumentNullException(nameof(driverAssignmentCatalog));
        _contractService = contractService ?? throw new ArgumentNullException(nameof(contractService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _carDevelopmentService = carDevelopmentService ?? throw new ArgumentNullException(nameof(carDevelopmentService));
    }

    public async Task<DashboardViewModel> GetDashboardAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var seasonId = session.CurrentSeasonId;

        var seasonTask       = _seasonCatalog.FindByIdAsync(seasonId, ct);
        var calendarTask     = _calendarProvider.GetDatedCalendarAsync(seasonId, ct);
        var championshipTask = _championshipService.GetSnapshotAsync(gameId, ct);
        var entriesTask      = _seasonEntryCatalog.GetBySeasonIdAsync(seasonId, ct);

        await Task.WhenAll(seasonTask, calendarTask, championshipTask, entriesTask);

        var season       = await seasonTask;
        var calendar     = await calendarTask;
        var championship = await championshipTask;
        var entries      = await entriesTask;

        var standings = championship.TeamStandings;

        // Context
        var context = new DashboardContextVm(
            session.TeamName,
            session.SeriesName,
            season?.Year ?? session.CurrentDate.Year,
            session.CurrentDate,
            session.Status.ToString());

        // Next Event — find first race after the current completed round
        NextEventVm? nextEvent = null;
        if (calendar.Count > 0 && session.Phase != Domain.Game.SeasonPhase.PostSeason && !championship.IsSeasonComplete)
        {
            var totalRounds = calendar.Count;
            var currentDate = session.CurrentDate;

            var nextCalItem = calendar
                .OrderBy(c => c.Round)
                .FirstOrDefault(c => c.Round == championship.NextRound);

            if (nextCalItem is not null)
            {
                int? daysAway = nextCalItem.Date.HasValue
                    ? nextCalItem.Date.Value.DayNumber - currentDate.DayNumber
                    : null;

                nextEvent = new NextEventVm(
                    nextCalItem.RaceName,
                    nextCalItem.TrackName,
                    nextCalItem.Country,
                    nextCalItem.Locality,
                    nextCalItem.Round,
                    totalRounds,
                    daysAway);
            }
        }

        // Team Snapshot
        TeamSnapshotVm? teamSnapshot = null;
        var teamRow = standings.FirstOrDefault(s =>
            s.TeamId == session.TeamId ||
            string.Equals(s.TeamName, session.TeamName, StringComparison.OrdinalIgnoreCase));

        if (teamRow is not null)
        {
            teamSnapshot = new TeamSnapshotVm(
                teamRow.Rank,
                standings.Count,
                teamRow.Points,
                teamRow.Wins,
                teamRow.Podiums,
                FormTrend: null,
                UsesPlaceholderFormTrend: true);
        }

        // Drivers — names from entries, points/position from championship standings
        var myEntry = entries.FirstOrDefault(e => e.TeamId == session.TeamId);
        var driverVms = new List<DriverDashboardVm>();

        if (myEntry is not null)
        {
            var assignments = await _driverAssignmentCatalog.GetByEntryIdAsync(myEntry.Id, ct);
            var driverStandings = championship.DriverStandings;

            foreach (var a in assignments.Take(3))
            {
                var driverName = a.DriverName ?? "Unknown Driver";

                var driverRow = driverStandings.FirstOrDefault(d =>
                    (a.PageId.HasValue && d.PageId == a.PageId) ||
                    string.Equals(d.DriverName, driverName, StringComparison.OrdinalIgnoreCase));

                driverVms.Add(new DriverDashboardVm(
                    Name: driverName,
                    Rating: null,
                    Morale: null,
                    ContractEndDisplay: "N/A",
                    Points: driverRow?.Points ?? 0,
                    ChampionshipPosition: driverRow is not null ? $"P{driverRow.Rank}" : null,
                    UsesPlaceholderPerformance: true));
            }
        }

        // Car Status — real data from car development service
        CarStatusVm carStatus;
        IReadOnlyList<RdProjectVm> rdProjects;
        try
        {
            var carOverview = await _carDevelopmentService.GetCarOverviewAsync(gameId, ct);
            var topAttr    = carOverview.Attributes.OrderByDescending(a => a.Value).FirstOrDefault();
            var bottomAttr = carOverview.Attributes.OrderBy(a => a.Value).FirstOrDefault();

            carStatus = new CarStatusVm(
                IsAvailable: true,
                UnavailableReason: null,
                OverallRating: carOverview.OverallRating,
                Reliability: carOverview.ReliabilityRating,
                TopAttributeValue: topAttr?.Value,
                TopAttributeName: topAttr?.Name,
                BottomAttributeValue: bottomAttr?.Value,
                BottomAttributeName: bottomAttr?.Name);

            var devPage = await _carDevelopmentService.GetDevelopmentPageAsync(gameId, ct);
            rdProjects = devPage.ActiveProjects
                .Select(p => new RdProjectVm(p.Name, p.ProgressPercent, p.AreaDisplay))
                .ToList<RdProjectVm>();
        }
        catch
        {
            carStatus  = new CarStatusVm(false, "Car performance data is temporarily unavailable.", null, null, null, null, null, null);
            rdProjects = [];
        }

        var actionItems = new List<ActionItemVm>();

        // Finances
        FinanceSummaryVm finances;
        try
        {
            var snapshot = await _financeService.GetSnapshotAsync(gameId, ct);
            finances = await _financeService.GetSummaryAsync(gameId, ct);

            if (snapshot.OperationsFailed)
            {
                actionItems.Add(new ActionItemVm(
                    "Team operations failed",
                    snapshot.RestrictionReason ?? "The team can no longer continue operations.",
                    "Error",
                    "finances"));
            }
            else if (snapshot.RestrictsDiscretionarySpending)
            {
                actionItems.Add(new ActionItemVm(
                    "Protect treasury reserves",
                    snapshot.RestrictionReason ?? "Core operations now take priority over discretionary spending.",
                    "Warning",
                    "finances"));
            }
        }
        catch
        {
            finances = new FinanceSummaryVm("Unavailable", "flat", "Data unavailable", false, "Finance data is temporarily unavailable.");
        }

        // Action Items — derived from real contract expiry data
        try
        {
            var contractIndex = await _contractService.GetContractsForTeamAsync(gameId, ct);
            var expiring30  = contractIndex.EmployeeContracts.Where(c => c.DaysUntilExpiry is >= 0 and <= 30).ToList();
            var expiring90  = contractIndex.EmployeeContracts.Where(c => c.DaysUntilExpiry is > 30 and <= 90).ToList();

            foreach (var c in expiring30)
                actionItems.Add(new ActionItemVm(
                    $"{c.PersonName} — contract critical",
                    $"Expires in {c.DaysUntilExpiry}d",
                    "Error",
                    $"contracts/{c.ContractId}"));

            foreach (var c in expiring90)
                actionItems.Add(new ActionItemVm(
                    $"{c.PersonName} — contract expiring",
                    $"Expires in {c.DaysUntilExpiry / 30}mo",
                    "Warning",
                    $"contracts/{c.ContractId}"));
        }
        catch
        {
            // Non-fatal: fall back to empty
        }

        if (actionItems.Count == 0)
            actionItems.Add(new ActionItemVm(
                "No urgent actions",
                "All contracts are in good standing",
                "Info",
                null));

        return new DashboardViewModel(
            context,
            nextEvent,
            teamSnapshot,
            driverVms,
            carStatus,
            rdProjects,
            finances,
            actionItems);
    }
}
