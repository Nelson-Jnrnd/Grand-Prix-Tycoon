namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public interface IDriverSimulationPipeline
{
    DriverMinisectorExecutionResult ExecuteMinisector(DriverMinisectorExecutionRequest request);
}
