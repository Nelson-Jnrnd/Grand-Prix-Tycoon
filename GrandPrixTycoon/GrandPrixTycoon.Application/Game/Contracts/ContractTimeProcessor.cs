using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.Staff;

namespace GrandPrixTycoon.Application.Game.Contracts;

public sealed class ContractTimeProcessor : IContractTimeProcessor
{
    private readonly IGameSessionService _sessionService;
    private readonly IContractRepository _contractRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IFinanceService _financeService;
    private readonly IInboxService _inboxService;

    public ContractTimeProcessor(
        IGameSessionService sessionService,
        IContractRepository contractRepository,
        IStaffRepository staffRepository,
        IFinanceService financeService,
        IInboxService inboxService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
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
            await _financeService.RemoveContractSalaryObligationAsync(gameId, contract, ct).ConfigureAwait(false);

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
    }
}
