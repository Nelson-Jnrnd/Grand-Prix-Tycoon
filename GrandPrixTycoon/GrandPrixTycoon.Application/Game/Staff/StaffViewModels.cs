using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed record StaffOverviewViewModel(
    IReadOnlyList<StaffSlotVm> FilledSlots,
    IReadOnlyList<StaffRole> VacantRoles,
    string TotalMonthlyStaffCostDisplay);

public sealed record StaffSlotVm(
    Guid StaffId,
    string Name,
    string RoleDisplay,
    StaffRole Role,
    int OverallRating,
    Guid? ContractId,
    int? DaysUntilContractExpiry,
    string? SalaryDisplay,
    ContractRisk ContractRisk);

public sealed record StaffDetailViewModel(
    Guid StaffId,
    string FirstName,
    string LastName,
    string RoleDisplay,
    StaffRole Role,
    int Age,
    string Nationality,
    int OverallRating,
    IReadOnlyDictionary<string, int> CoreSkills,
    IReadOnlyDictionary<string, int> DomainSkills,
    Guid? ContractId,
    int? DaysUntilContractExpiry,
    string? SalaryDisplay,
    ContractRisk ContractRisk);

public sealed record StaffCandidateVm(
    Guid StaffId,
    string Name,
    string RoleDisplay,
    StaffRole Role,
    int OverallRating,
    int Age,
    string Nationality,
    decimal EstimatedSalary,
    string EstimatedSalaryDisplay);

public sealed record HireStaffRequest(
    Guid StaffId,
    int DurationYears,
    decimal AnnualSalary);

public sealed record ReplaceStaffRequest(
    Guid CurrentStaffId,
    Guid NewStaffId,
    int DurationYears,
    decimal AnnualSalary);
