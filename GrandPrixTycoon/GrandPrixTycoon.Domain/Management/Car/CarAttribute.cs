namespace GrandPrixTycoon.Domain.Management.Car;

public enum CarAttribute
{
    // Core pace / extraction
    EntryStability,
    TurnInResponse,
    LowSpeedCornering,
    MediumSpeedCornering,
    HighSpeedCornering,
    HighSpeedStability,
    Traction,
    PowerOutput,
    DragEfficiency,

    // Management / sustainability
    SetupWindow,
    TireManagement,
    Reliability,

    // Conditional (only relevant in ERS/hybrid series)
    EnergyDeployment
}
