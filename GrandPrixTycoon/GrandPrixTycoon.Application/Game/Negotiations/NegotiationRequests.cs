namespace GrandPrixTycoon.Application.Game.Negotiations;

public sealed record StartNegotiationRequest(
    Guid ContractId,
    DateOnly OfferedStartDate,
    DateOnly OfferedEndDate,
    decimal OfferedSalaryPerYear,
    string OfferedClausesJson);

public sealed record CounterOfferRequest(
    Guid NegotiationId,
    DateOnly OfferedStartDate,
    DateOnly OfferedEndDate,
    decimal OfferedSalaryPerYear,
    string OfferedClausesJson,
    string? Notes = null);
