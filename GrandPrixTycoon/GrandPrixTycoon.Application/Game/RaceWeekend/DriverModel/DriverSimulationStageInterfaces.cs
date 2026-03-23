using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public interface ISharedDriverDerivationStage
{
    DriverDerivedOutputs Derive(DriverDerivationInput input);
}

public interface IMentalRuntimeInfluenceStage
{
    MentalRuntimeInfluenceOutputs Resolve(DriverDerivationInput input, DriverDerivedOutputs sharedDerivedOutputs);
}

public interface IWetWeatherResolutionStage
{
    WetWeatherBehaviorOutput Resolve(DriverDerivationInput input, DriverDerivedOutputs runtimeAdjustedOutputs);
}

public interface ITireInputAssemblyStage
{
    TireModelInput Assemble(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput);
}

public interface ITireModelStage
{
    TireModelOutput Update(TireModelInput input);
}

public interface IBaselineDriverPerformanceStage
{
    DriverBaselinePerformanceOutput Resolve(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput);
}

public interface IRacecraftTriggerStage
{
    DriverRacecraftEvaluation Evaluate(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput);
}

public interface IRacecraftResolutionStage
{
    RacecraftEventResolutionOutput Resolve(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput,
        DriverRacecraftEvaluation racecraftEvaluation);
}

public interface IImmediateDriverConsequenceStage
{
    DriverImmediateConsequenceOutput Apply(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput);
}

public interface IMentalTransitionStage
{
    MentalStateTransitionOutput Process(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        DriverImmediateConsequenceOutput immediateConsequenceOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput);
}
