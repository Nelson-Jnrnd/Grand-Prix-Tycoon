namespace GrandPrixTycoon.Domain.Management.Negotiations;

public enum NegotiationStatus
{
    Draft = 0,
    Sent = 1,
    AwaitingResponse = 2,
    CounterReceived = 3,
    Accepted = 4,
    Signed = 5,
    Rejected = 6,
    Cancelled = 7
}
