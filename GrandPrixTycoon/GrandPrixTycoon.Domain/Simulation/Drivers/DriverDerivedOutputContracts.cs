namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record PhaseExecutionOutputs(
    double EntryExecutionQuality,
    double ApexExecutionQuality,
    double ExitExecutionQuality,
    double StraightExecutionQuality)
{
    public double Resolve(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => EntryExecutionQuality,
            MinisectorPhase.Apex => ApexExecutionQuality,
            MinisectorPhase.Exit => ExitExecutionQuality,
            _ => StraightExecutionQuality
        };
}

public sealed record MistakeExposureOutputs(
    double SmallMistakeTendencyEntry,
    double SmallMistakeTendencyApex,
    double SmallMistakeTendencyExit,
    double SmallMistakeTendencyStraight,
    double LargeMistakeEscalationEntry,
    double LargeMistakeEscalationApex,
    double LargeMistakeEscalationExit,
    double LargeMistakeEscalationStraight)
{
    public double ResolveSmallMistake(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => SmallMistakeTendencyEntry,
            MinisectorPhase.Apex => SmallMistakeTendencyApex,
            MinisectorPhase.Exit => SmallMistakeTendencyExit,
            _ => SmallMistakeTendencyStraight
        };

    public double ResolveLargeMistake(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => LargeMistakeEscalationEntry,
            MinisectorPhase.Apex => LargeMistakeEscalationApex,
            MinisectorPhase.Exit => LargeMistakeEscalationExit,
            _ => LargeMistakeEscalationStraight
        };
}

public sealed record TireInteractionOutputs(
    double EntrySlipDemand,
    double ApexScrubDemand,
    double ExitTractionSlipDemand,
    double ConditionAdaptationQuality);

public sealed record BalanceInteractionOutputs(
    double EntryBalanceMismatchTolerance,
    double ApexBalanceMismatchTolerance,
    double ExitBalanceMismatchTolerance)
{
    public double Resolve(MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => EntryBalanceMismatchTolerance,
            MinisectorPhase.Apex => ApexBalanceMismatchTolerance,
            _ => ExitBalanceMismatchTolerance
        };
}

public sealed record RacecraftBaseOutputs(
    double StartReactionQuality,
    double RestartReactionQuality,
    double TrafficAdaptationQuality,
    double AttackDecisionQuality,
    double DefenseStabilityQuality,
    double IssueManagementQuality);

public sealed record DriverDerivedOutputs(
    PhaseExecutionOutputs PhaseExecution,
    MistakeExposureOutputs MistakeExposure,
    TireInteractionOutputs TireInteraction,
    BalanceInteractionOutputs BalanceInteraction,
    RacecraftBaseOutputs RacecraftBase)
{
    public double ActivePhaseExecutionQuality(MinisectorPhase phase) => PhaseExecution.Resolve(phase);
    public double ActivePhaseSmallMistakeTendency(MinisectorPhase phase) => MistakeExposure.ResolveSmallMistake(phase);
    public double ActivePhaseLargeMistakeEscalation(MinisectorPhase phase) => MistakeExposure.ResolveLargeMistake(phase);
    public double ActivePhaseBalanceTolerance(MinisectorPhase phase) => BalanceInteraction.Resolve(phase);
}

