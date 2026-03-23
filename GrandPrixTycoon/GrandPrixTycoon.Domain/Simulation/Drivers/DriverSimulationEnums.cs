namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public enum MinisectorPhase
{
    Entry,
    Apex,
    Exit,
    Straight
}

public enum MinisectorSpeedClass
{
    Low,
    Medium,
    High
}

public enum DriverSimulationUpdateBoundary
{
    StaticLoad,
    WeekendBoundary,
    SessionBoundary,
    LapBoundary,
    SectorBoundary,
    MinisectorStep,
    EventTrigger,
    DeferredCommit
}

public enum SessionDrivingMode
{
    Practice,
    Qualifying,
    Race,
    Test
}

public enum SurfaceStateClass
{
    Dry,
    Damp,
    Wet,
    StandingWater
}

public enum DriverEventTriggerType
{
    None,
    StartSequence,
    RestartSequence,
    OvertakeAttempt,
    DefenseResponse,
    TrafficInteraction,
    IssueManagement,
    IncidentResolution
}

public enum RacecraftEventType
{
    OvertakeAttempt,
    DefensiveResponse,
    StartLaunch,
    RestartLaunch,
    TrafficInteraction,
    IssueManagementIntervention
}

public enum RacecraftEventTriggerPoint
{
    PreMinisector,
    InMinisectorWindow,
    PostMinisector,
    StartPhase,
    RestartPhase,
    IssueTriggered
}

public enum RacecraftOutcomeState
{
    NoResolution,
    AdvantageActor,
    AdvantageOpponent,
    NeutralContinuation,
    CleanAbort,
    ForcedAbort,
    EscalatedInstability
}

public enum MentalTransitionTriggerType
{
    MinisectorSample,
    LapSummary,
    RacecraftEventOutcome,
    WetStressSample,
    ReliabilityIssueSample,
    InstructionInteraction,
    SessionResult,
    WeekendResult,
    RelationshipInteraction
}

public enum MentalCadenceBoundary
{
    MinisectorSample,
    LapBoundary,
    SessionBoundary,
    WeekendBoundary
}

public enum RelationshipTargetRole
{
    RaceEngineer,
    PerformanceEngineer,
    Teammate,
    TeamPrincipal,
    TeamOrganization,
    Other
}

public enum TireCategory
{
    Slick,
    Intermediate,
    Wet
}
