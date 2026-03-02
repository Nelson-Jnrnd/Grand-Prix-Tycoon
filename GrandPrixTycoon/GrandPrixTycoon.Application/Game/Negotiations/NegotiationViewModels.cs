using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Negotiations;

namespace GrandPrixTycoon.Application.Game.Negotiations;

public sealed record NegotiationsIndexVm(
    IReadOnlyList<NegotiationListItemVm> Active,
    IReadOnlyList<NegotiationListItemVm> Completed);

public sealed record NegotiationListItemVm(
    Guid NegotiationId,
    Guid ContractId,
    string PersonName,
    string Role,
    NegotiationStatus Status,
    string StatusDisplay,
    string LastActivityDisplay,
    int? DaysUntilContractExpiry,
    bool IsActionRequired);

public sealed record NegotiationDetailVm(
    Guid NegotiationId,
    Guid ContractId,
    string PersonName,
    string Role,
    NegotiationStatus Status,
    DateOnly ContractEndDate,
    int DaysUntilExpiry,
    IReadOnlyList<ProposalVm> Timeline,
    ProposalVm? LatestProposal,
    bool CanAccept,
    bool CanReject,
    bool CanCounter,
    bool CanCancel);

public sealed record ProposalVm(
    Guid ProposalId,
    ClauseParty ProposedBy,
    string ProposedByDisplay,
    DateTime ProposedAt,
    string ProposedAtDisplay,
    ProposalResponse Response,
    OfferSnapshotVm OfferSnapshot,
    string? Notes);

public sealed record OfferSnapshotVm(
    DateOnly StartDate,
    DateOnly EndDate,
    decimal SalaryPerYear,
    string SalaryDisplay,
    IReadOnlyList<ExitClauseVm> ExitClauses,
    IReadOnlyList<BonusClauseVm> BonusClauses,
    ExtensionClauseVm? ExtensionClause);

public sealed record OfferDiffVm(
    bool StartDateChanged,
    DateOnly OldStartDate,
    DateOnly NewStartDate,
    bool EndDateChanged,
    DateOnly OldEndDate,
    DateOnly NewEndDate,
    bool SalaryChanged,
    string OldSalaryDisplay,
    string NewSalaryDisplay,
    IReadOnlyList<ExitClauseVm> AddedExitClauses,
    IReadOnlyList<ExitClauseVm> RemovedExitClauses,
    IReadOnlyList<BonusClauseVm> AddedBonusClauses,
    IReadOnlyList<BonusClauseVm> RemovedBonusClauses,
    bool ExtensionChanged,
    ExtensionClauseVm? OldExtension,
    ExtensionClauseVm? NewExtension);

public sealed record ReviewChecklistItemVm(
    string Severity,
    string Title,
    string Body);
