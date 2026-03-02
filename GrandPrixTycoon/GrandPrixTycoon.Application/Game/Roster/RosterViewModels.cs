using GrandPrixTycoon.Application.Game.Contracts;

namespace GrandPrixTycoon.Application.Game.Roster
{
    public sealed record RosterPersonVm(
        Guid ContractId,
        long? PersonPageId,
        string Name,
        string Role,
        DateOnly ContractEndDate,
        int DaysUntilExpiry,
        string SalaryDisplay,
        int ExitClauseCount,
        int BonusClauseCount,
        bool HasExtensionClause,
        ContractRisk Risk);

    public sealed record RosterViewModel(
        IReadOnlyList<RosterPersonVm> Drivers,
        IReadOnlyList<RosterPersonVm> KeyStaff,
        int RiskCount);
}
