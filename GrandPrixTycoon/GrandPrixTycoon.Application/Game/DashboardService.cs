using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Seasons;

namespace GrandPrixTycoon.Application.Game;

public sealed class DashboardService : IDashboardService
{
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly ISeasonEntryCatalog _seasonEntryCatalog;
    private readonly IDriverAssignmentCatalog _driverAssignmentCatalog;
    private readonly IContractManagementService _contractService;
    private readonly ISeasonCalendarProvider _calendarProvider;

    public DashboardService(
        IGameSessionService sessionService,
        ISeasonCatalog seasonCatalog,
        ISeasonDetailsService seasonDetailsService,
        ISeasonEntryCatalog seasonEntryCatalog,
        IDriverAssignmentCatalog driverAssignmentCatalog,
        IContractManagementService contractService,
        ISeasonCalendarProvider calendarProvider)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _seasonEntryCatalog = seasonEntryCatalog ?? throw new ArgumentNullException(nameof(seasonEntryCatalog));
        _driverAssignmentCatalog = driverAssignmentCatalog ?? throw new ArgumentNullException(nameof(driverAssignmentCatalog));
        _contractService = contractService ?? throw new ArgumentNullException(nameof(contractService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
    }

    public async Task<DashboardViewModel> GetDashboardAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var seasonId = session.CurrentSeasonId;

        var seasonTask    = _seasonCatalog.FindByIdAsync(seasonId, ct);
        var calendarTask  = _calendarProvider.GetDatedCalendarAsync(seasonId, ct);
        var standingsTask = _seasonDetailsService.GetTeamStandingsAsync(seasonId, ct);
        var entriesTask   = _seasonEntryCatalog.GetBySeasonIdAsync(seasonId, ct);

        await Task.WhenAll(seasonTask, calendarTask, standingsTask, entriesTask);

        var season    = await seasonTask;
        var calendar  = await calendarTask;
        var standings = await standingsTask;
        var entries   = await entriesTask;

        // Context
        var context = new DashboardContextVm(
            session.TeamName,
            session.SeriesName,
            season?.Year ?? session.CurrentDate.Year,
            session.CurrentDate,
            session.Status.ToString());

        // Next Event — find first race after the current completed round
        NextEventVm? nextEvent = null;
        if (calendar.Count > 0 && session.Phase != Domain.Game.SeasonPhase.PostSeason)
        {
            var totalRounds = calendar.Count;
            var currentDate = session.CurrentDate;

            var nextCalItem = calendar
                .OrderBy(c => c.Round)
                .FirstOrDefault(c => c.Round > session.CurrentRound);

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
                FormTrend: "=");
        }

        // Drivers (real names + points; stub rating/morale)
        var myEntry = entries.FirstOrDefault(e => e.TeamId == session.TeamId);
        var driverVms = new List<DriverDashboardVm>();

        if (myEntry is not null)
        {
            var assignments = await _driverAssignmentCatalog.GetByEntryIdAsync(myEntry.Id, ct);

            foreach (var a in assignments.Take(3))
            {
                driverVms.Add(new DriverDashboardVm(
                    Name: a.DriverName ?? "Unknown Driver",
                    Rating: 72,
                    Morale: 80,
                    ContractEndDisplay: "N/A",
                    Points: a.Points,
                    ChampionshipPosition: a.Position));
            }
        }

        // Car Status (stub)
        var carStatus = new CarStatusVm(68, 71, 65, 83, 74);

        // R&D Projects (stub)
        var rdProjects = new List<RdProjectVm>
        {
            new("Aero Package Update", 63, "Aero"),
            new("Gearbox Reliability", 28, "Drivetrain")
        };

        // Finances (stub)
        var finances = new FinanceSummaryVm(
            BalanceDisplay: "$12.4M",
            ForecastArrow: "down",
            BudgetSpentDisplay: "42% of season budget");

        // Action Items — derived from real contract expiry data
        var actionItems = new List<ActionItemVm>();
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
