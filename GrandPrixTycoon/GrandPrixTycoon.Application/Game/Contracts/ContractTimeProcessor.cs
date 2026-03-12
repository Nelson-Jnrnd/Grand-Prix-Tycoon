using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Contracts;

public sealed class ContractTimeProcessor : IContractTimeProcessor
{
    private readonly IGameSessionService _sessionService;
    private readonly IContractRepository _contractRepository;
    private readonly IFinanceRepository _financeRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IInboxService _inboxService;

    public ContractTimeProcessor(
        IGameSessionService sessionService,
        IContractRepository contractRepository,
        IFinanceRepository financeRepository,
        IStaffRepository staffRepository,
        IInboxService inboxService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _inboxService = inboxService ?? throw new ArgumentNullException(nameof(inboxService));
    }

    public async Task<IReadOnlyList<ContractAdvanceAlert>> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default)
    {
        if (checkpoint.Type != TimeCheckpointType.ContractDeadline)
            return [];

        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var contracts = await _contractRepository.GetAllAsync(gameId, ct).ConfigureAwait(false);
        var expiredContracts = contracts
            .Where(c => c.EndDate > previousDate && c.EndDate <= checkpoint.Date)
            .OrderBy(c => c.EndDate)
            .ToList();

        if (expiredContracts.Count == 0)
            return [];

        var alerts = new List<ContractAdvanceAlert>(expiredContracts.Count);

        foreach (var contract in expiredContracts)
        {
            if (!contract.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase))
            {
                await ReleaseExpiredStaffMemberAsync(gameId, contract, ct).ConfigureAwait(false);
            }

            await _contractRepository.DeleteAsync(gameId, contract.Id, ct).ConfigureAwait(false);

            if (contract.TeamId != session.TeamId)
                continue;

            var message = contract.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase)
                ? $"{contract.PersonName}'s driver contract has expired."
                : $"{contract.PersonName} has left their {contract.Role} role after contract expiry.";

            alerts.Add(new ContractAdvanceAlert(
                contract.Id,
                contract.PersonName,
                contract.Role,
                contract.EndDate,
                message,
                Expired: true));

            await _inboxService.AddItemAsync(
                gameId,
                session.TeamId,
                "Contract expired",
                message,
                "Warning",
                "contracts",
                ct).ConfigureAwait(false);
        }

        return alerts;
    }

    private async Task ReleaseExpiredStaffMemberAsync(
        Guid gameId,
        Domain.Management.Contracts.Contract contract,
        CancellationToken ct)
    {
        var staff = await _staffRepository.GetByTeamIdAsync(gameId, contract.TeamId, ct).ConfigureAwait(false);
        var member = staff.FirstOrDefault(s =>
            s.FullName.Equals(contract.PersonName, StringComparison.OrdinalIgnoreCase));

        if (member is not null)
        {
            await _staffRepository.UpdateTeamIdAsync(gameId, member.Id, 0, ct).ConfigureAwait(false);
        }

        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, contract.TeamId, ct)
            .ConfigureAwait(false);
        var roleObligations = obligations.Where(o =>
            o.Category == TransactionCategory.StaffSalary &&
            o.Name.Contains(contract.Role, StringComparison.OrdinalIgnoreCase));

        foreach (var obligation in roleObligations)
        {
            obligation.Deactivate();
            await _financeRepository.UpdateObligationAsync(gameId, obligation, ct).ConfigureAwait(false);
        }
    }
}
