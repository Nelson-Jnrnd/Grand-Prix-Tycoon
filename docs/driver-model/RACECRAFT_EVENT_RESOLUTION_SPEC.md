# Racecraft Event Resolution Spec

## Purpose

Define the canonical racecraft layer as an **event-resolution subsystem** rather than a stored-stat subsystem.

This document exists to make racecraft implementation strict, reusable, and architecturally consistent with the locked driver-model philosophy.

It locks:
- the canonical event types handled by the racecraft layer
- the preconditions under which racecraft checks may trigger
- the shared runtime input packet consumed by racecraft event resolution
- the event-local context packets required for overtakes, defense, starts/restarts, traffic interactions, and issue-management interventions
- the canonical outputs and write-back consequences produced by racecraft resolution
- the update cadence and ordering rules for racecraft checks relative to derived outputs, wet behavior, tire support, and lap/minisector pace resolution

It is the authoritative reference for how racecraft is resolved in runtime events without introducing stored headline stats such as `overtakeSkill`, `defenseSkill`, or `trafficSkill` as first-layer driver-sheet truth.

---

## Scope

This document locks:
- the canonical racecraft event taxonomy
- the input and output contracts of the racecraft layer
- the event-trigger rules and precondition gates
- the event-specific resolution pipelines
- the minimum downstream effects that racecraft resolution may write back into timing, stability, mistake exposure, and position state
- the boundary between shared derived outputs and event-specific racecraft transforms
- the rule that racecraft performance must remain a contextual product of existing truth + current context

---

## Non-scope

This document does **not** lock:
- the full sporting-regulation layer for every series
- the global position model or championship timing database
- exact battle-AI strategy logic
- final balancing coefficients or probability formulas
- the full mental-state transition system
- the full wet-weather formulas beyond the already-defined wet context interface
- the full issue/reliability simulation itself
- player-facing commentary or UI phrasing

Those belong to the sporting-rule system, broader race simulation, mental-state spec, wet-weather spec, reliability systems, observability spec, and tuning configs.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`

This document is upstream of:
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Core architectural rule

The racecraft layer is **not** a permanent driver-skill container.

It is an **event-resolution system** that:
- consumes shared runtime outputs and event-local context
- evaluates whether a racecraft event may occur or continue
- resolves an event-local outcome packet
- writes back timing, spacing, stability, and mental hooks where allowed
- does **not** create or own new first-layer persistent stats such as `overtakeSkill`, `defenseSkill`, `startSkill`, or `trafficSkill`

### Implementation consequence

Racecraft performance must be derived from combinations of:
- existing permanent driver truth
- current dynamic state such as confidence, pressure, and familiarity
- current wet-context modifiers
- current tire support and tire condition
- current vehicle/setup constraints
- current local battle geometry and sporting context
- current intent / risk posture

Any implementation that adds stored generic racecraft headline fields violates this spec unless later architecture explicitly supersedes it.

---

## Design intent

Racecraft is not continuous background pace.

Racecraft is the simulation layer that resolves **interaction events** whose outcomes depend on:
- execution under pressure
- local comparative pace opportunity
- local comparative stability and grip availability
- situational judgment
- positioning geometry
- traffic and dirty-air constraints
- willingness to attack, defend, or manage risk

The racecraft layer therefore sits **after** the shared derived-output layer and **after** wet-context adjustment, because events must consume the driver state that is already contextualized for the current minisector and conditions.

It should be treated as a **conditional event-resolution pass** that activates only when preconditions are met.

---

## Ownership

### Canonical owners

The racecraft layer owns:
- racecraft event trigger evaluation
- event-local context packets defined in this spec
- event-local outcome packets defined in this spec
- racecraft-specific timing and spacing deltas returned to downstream orchestration
- racecraft-specific mental hook packets if emitted

Upstream truth owners remain:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverDerivedOutputs`
- wet-context outputs
- tire truth and tire support outputs
- vehicle/setup truth
- track/weather truth
- broader race state / order / spacing state

### Canonical non-owners

The racecraft layer does **not** own:
- permanent driver attributes
- confidence or pressure persistence itself
- tire state persistence
- raw weather truth
- official position order as canonical truth outside the race-state system
- reliability/issue truth itself

The racecraft layer may request write-backs and return outcome packets, but the authoritative persistence of those broader systems remains elsewhere.

---

## Owned state

The racecraft layer owns **runtime-only** event products.

It does **not** own primary save-data truth for the driver model.

Owned runtime products:
- `RacecraftEventResolutionInput`
- `RacecraftEventTriggerContext`
- `RacecraftEventType`
- `RacecraftEventResolutionOutput`
- `RacecraftTimingConsequences`
- `RacecraftPositionConsequences`
- `RacecraftStabilityConsequences`
- `RacecraftMentalHooks`
- event-specific context packets for overtakes, defense, starts/restarts, traffic interactions, and issue-management support

---

## Canonical event taxonomy

## `RacecraftEventType`

```text
enum RacecraftEventType {
  OvertakeAttempt,
  DefensiveResponse,
  StartLaunch,
  RestartLaunch,
  TrafficInteraction,
  IssueManagementIntervention
}
```

### Event meanings

#### `OvertakeAttempt`
An event in which one car attempts to gain track position on another through local pace advantage, positioning opportunity, braking/traction execution, and risk acceptance.

#### `DefensiveResponse`
An event in which a defending car reacts to a direct threat from an attacking car and attempts to preserve position without excessive time loss or instability.

#### `StartLaunch`
An event resolving launch quality, traction use, reaction, and immediate congestion at the start phase.

#### `RestartLaunch`
A restart-specific launch event under rolling or re-accelerative conditions.

#### `TrafficInteraction`
An event resolving how a driver negotiates slower cars, lapping traffic, dirty-air compromise, local blockage, and follow-vs-force decisions.

#### `IssueManagementIntervention`
An event resolving driver execution while managing a car issue, reliability warning, or instructed restriction that materially changes normal racecraft choices.

---

## Event-trigger model

Racecraft must never run unconditionally every minisector as if it were another generic pace formula.

Instead the orchestration layer must evaluate whether an event is **eligible**.

Eligibility requires:
1. a valid event type
2. a valid trigger point
3. satisfied preconditions
4. sufficient local context to resolve the event

## `RacecraftEventTriggerPoint`

```text
enum RacecraftEventTriggerPoint {
  PreMinisector,
  InMinisectorWindow,
  PostMinisector,
  StartPhase,
  RestartPhase,
  IssueTriggered
}
```

### Trigger philosophy

- **PreMinisector** is used when the geometry is already known before entering the current minisector.
- **InMinisectorWindow** is used when the event depends on the active phase itself, such as entry/braking-zone attack or exit traction move.
- **PostMinisector** is used for confirming outcomes such as completed pass, failed attempt, or sustained side-by-side state.
- **StartPhase** and **RestartPhase** are dedicated windows.
- **IssueTriggered** is reserved for reliability or management events that only exist because an issue state became relevant.

---

## Canonical input contract

## `RacecraftEventResolutionInput`

```text
record RacecraftEventResolutionInput {
  RacecraftEventType eventType;
  RacecraftEventTriggerContext triggerContext;

  DriverProfileTruth actorProfileTruth;
  DriverDynamicState actorDynamicState;
  DriverDerivedOutputs actorDriverOutputs;
  WetAdjustedDriverOutputs actorWetAdjustedOutputs;
  TireModelOutput actorTireModelOutput;

  DriverProfileTruth opponentProfileTruth;
  DriverDynamicState opponentDynamicState;
  DriverDerivedOutputs opponentDriverOutputs;
  WetAdjustedDriverOutputs opponentWetAdjustedOutputs;
  TireModelOutput opponentTireModelOutput;

  VehiclePerformanceState actorVehiclePerformanceState;
  VehiclePerformanceState opponentVehiclePerformanceState;
  SetupBalanceState actorSetupBalanceState;
  SetupBalanceState opponentSetupBalanceState;

  TireSetState actorTireSetState;
  TireSetState opponentTireSetState;

  WeatherGripContext weatherGripContext;
  WetRacecraftContext wetRacecraftContext;

  SessionContext sessionContext;
  LapContext lapContext;
  MinisectorContext minisectorContext;

  RaceOrderContext raceOrderContext;
  LocalBattleContext localBattleContext;
  DriverDrivingIntentContext actorDrivingIntentContext;
  DriverDrivingIntentContext opponentDrivingIntentContext;

  CarIssueManagementContext actorIssueManagementContext;
  CarIssueManagementContext opponentIssueManagementContext;
}
```

### Input intent

#### Actor / opponent split

The racecraft layer resolves interaction between an **actor** and either:
- a direct **opponent**
- a slower traffic target
- local pack context at start/restart

For event types without a meaningful single opponent, the orchestration layer may still populate an opponent-like packet representing the most directly constraining rival or blocking car.

#### `actorDriverOutputs` and `opponentDriverOutputs`

These are the shared base outputs from `DRIVER_DERIVED_OUTPUTS_SPEC.md`.

They provide the base event-facing signals such as:
- phase execution quality
- mistake exposure tendencies
- tire interaction outputs
- balance tolerance outputs
- racecraft base outputs

#### `actorWetAdjustedOutputs` and `opponentWetAdjustedOutputs`

Racecraft must consume the wet-adjusted packets when available.

The racecraft layer must **not** re-derive its own wet behavior.

#### `actorTireModelOutput` and `opponentTireModelOutput`

Racecraft may consume tire support outputs such as:
- entry support
- apex support
- exit support
- stability exposure

It must not directly rewrite tire truth.

#### `raceOrderContext`

Broader positional context.

Minimum expected fields are defined later in this spec.

#### `localBattleContext`

Event-local geometry and opportunity context.

Examples:
- gap to target
- overlap state
- line ownership tendency
- dirty-air severity
- DRS/slipstream or series-equivalent assistance
- nearby pack compression
- off-line requirement

#### `actorDrivingIntentContext` and `opponentDrivingIntentContext`

Intent may affect willingness to attack, defend, or settle.

Intent is context, not truth.

#### `actorIssueManagementContext` and `opponentIssueManagementContext`

Used only when issue-management logic is relevant.

These packets express current reliability restrictions, warnings, or driver instructions.

---

## Supporting context contracts

### `RacecraftEventTriggerContext`

```text
record RacecraftEventTriggerContext {
  RacecraftEventTriggerPoint triggerPoint;
  bool eventPreconditionsSatisfied;
  bool directInteractionLikely;
  bool localGeometryWindowOpen;
  bool resolutionMustRunNow;
}
```

#### Field intent

- `eventPreconditionsSatisfied`: coarse gate from the orchestrator.
- `directInteractionLikely`: indicates a meaningful nearby contest exists.
- `localGeometryWindowOpen`: indicates a physically plausible moment exists.
- `resolutionMustRunNow`: hard gate for mandatory windows such as start/restart or issue-triggered interventions.

### `RaceOrderContext`

```text
record RaceOrderContext {
  int actorPosition;
  int opponentPosition;

  float gapToOpponentSeconds;
  float gapFrontSeconds;
  float gapBackSeconds;

  bool sameLapBattle;
  bool blueFlagContext;
  bool safetyCarOrRestartContext;
  bool drsOrEquivalentAssistAvailable;
}
```

### `LocalBattleContext`

```text
record LocalBattleContext {
  float overlapFraction;
  float approachDeltaSpeedKph;
  float dirtyAirSeverity;
  float slipstreamAssistFactor;
  float lineCommitmentPressure;
  float offLineRequirementSeverity;
  float congestionSeverity;

  bool sideBySideState;
  bool brakingZoneOpportunity;
  bool tractionZoneOpportunity;
  bool visibilityCompromised;
}
```

### `CarIssueManagementContext`

```text
record CarIssueManagementContext {
  bool activeIssueManagement;
  float issueSeverity;
  float allowedRiskBudgetFraction;
  float requiredConservatismFraction;
  float powerLimitationFraction;
  float brakingLimitationFraction;
  float stabilityPenaltyFraction;
}
```

---

## Event-specific context packets

The orchestration layer may either populate the generic input packet only or provide event-specific context helpers.

These helpers are canonical for stricter implementations.

## `OvertakeAttemptContext`

```text
record OvertakeAttemptContext {
  float attackOpportunityQuality;
  float closingRateQuality;
  float brakingWindowQuality;
  float exitRunQuality;
  float lineOwnershipPressure;
  float offLinePenaltyRisk;
  bool drsAssistActive;
  bool moveMustCommitThisWindow;
}
```

## `DefensiveResponseContext`

```text
record DefensiveResponseContext {
  float defendableLineStrength;
  float brakingDefenseWindowQuality;
  float tractionDefenseWindowQuality;
  float placementFlexibility;
  float lineCompromisePenaltyRisk;
  bool forcedCompromiseState;
}
```

## `StartRestartContext`

```text
record StartRestartContext {
  float gridSideGripBias;
  float launchWindowClarity;
  float clutchOrReleaseDifficulty;
  float packCompressionSeverity;
  float wheelspinRiskSeverity;
  float reactionDemandSeverity;
  bool rollingRestart;
}
```

## `TrafficInteractionContext`

```text
record TrafficInteractionContext {
  float trafficDensitySeverity;
  float slowerCarPredictability;
  float cleanAirValue;
  float followPenaltySeverity;
  float forcePastOpportunityQuality;
  float blueFlagComplianceExpectation;
  bool lappingScenario;
}
```

## `IssueManagementEventContext`

```text
record IssueManagementEventContext {
  float issueAdaptationDemand;
  float requiredDriverRestraint;
  float failureEscalationRisk;
  float strategicUrgency;
  bool driverInstructionActive;
}
```

---

## Canonical precondition gates

### Overtake attempt preconditions

An `OvertakeAttempt` may only trigger if all of the following are true:
- direct local opponent exists
- local gap and speed delta make an attempt physically plausible
- track window exists for the active phase or immediate next phase
- actor is not fully restricted by issue-management conservatism
- no higher-priority race-state block forbids the move

### Defensive response preconditions

A `DefensiveResponse` may only trigger if:
- opponent threat is active
- actor holds position or contested overlap exists
- a defensive choice still matters for the local window

### Start / restart preconditions

A start/restart event may only trigger in dedicated race-state windows.

### Traffic interaction preconditions

A traffic event may only trigger if:
- a slower or constrained car is locally relevant
- traffic imposes a meaningful pace, line, or dirty-air consequence

### Issue-management preconditions

An issue-management event may only trigger if:
- issue state is active or a driver instruction materially changes normal behavior
- the active issue is severe enough to modify attack/defense/placement decisions

---

## Canonical output contract

## `RacecraftEventResolutionOutput`

```text
record RacecraftEventResolutionOutput {
  RacecraftEventType eventType;
  RacecraftOutcomeState outcomeState;

  RacecraftTimingConsequences timingConsequences;
  RacecraftPositionConsequences positionConsequences;
  RacecraftStabilityConsequences stabilityConsequences;
  RacecraftMentalHooks mentalHooks;

  float actorAdvantageSignal;
  float opponentAdvantageSignal;
  float eventIntensity;

  bool passCompleted;
  bool positionMaintained;
  bool sideBySideContinues;
  bool eventFailedCleanly;
  bool eventCausedMistakeExposureSpike;
  bool eventRequestsStateWriteBack;
}
```

## `RacecraftOutcomeState`

```text
enum RacecraftOutcomeState {
  NoResolution,
  AdvantageActor,
  AdvantageOpponent,
  NeutralContinuation,
  CleanAbort,
  ForcedAbort,
  EscalatedInstability
}
```

### Output philosophy

The racecraft layer returns **signals and consequences**, not final championship bookkeeping.

It tells the orchestration layer:
- whether the event changed local advantage
- whether a pass or defense succeeded
- what timing/spacing/stability consequences should be applied
- which mental hooks should be written back later if relevant

---

## Consequence packets

## `RacecraftTimingConsequences`

```text
record RacecraftTimingConsequences {
  float actorTimeDeltaSeconds;
  float opponentTimeDeltaSeconds;
  float actorExitMomentumDelta;
  float opponentExitMomentumDelta;
  float actorSpacingDeltaSeconds;
  float opponentSpacingDeltaSeconds;
}
```

### Meaning

These are local event consequences, not whole-lap summaries.

Typical examples:
- attacking too late may cost actor time even if no pass is completed
- successful defense may preserve position but cost exit momentum
- traffic negotiation may reduce time loss versus a generic follow model

## `RacecraftPositionConsequences`

```text
record RacecraftPositionConsequences {
  bool swapPositions;
  bool actorGainsTrackPosition;
  bool opponentGainsTrackPosition;
  bool contestedOrderPersists;
  float resultingOverlapFraction;
}
```

## `RacecraftStabilityConsequences`

```text
record RacecraftStabilityConsequences {
  float actorStabilityExposureDelta;
  float opponentStabilityExposureDelta;
  float actorMistakeExposureDelta;
  float opponentMistakeExposureDelta;
  bool actorForcedCompromiseLine;
  bool opponentForcedCompromiseLine;
}
```

## `RacecraftMentalHooks`

```text
record RacecraftMentalHooks {
  float actorConfidenceDeltaSignal;
  float opponentConfidenceDeltaSignal;
  float actorPressureDeltaSignal;
  float opponentPressureDeltaSignal;
  float actorMoraleDeltaSignal;
  float opponentMoraleDeltaSignal;

  bool actorShouldRecordPositiveRacecraftMoment;
  bool actorShouldRecordNegativeRacecraftMoment;
  bool opponentShouldRecordPositiveRacecraftMoment;
  bool opponentShouldRecordNegativeRacecraftMoment;
}
```

These are **signals**, not direct state mutations.

The mental subsystem remains the owner of actual state-transition rules.

---

## Event-resolution pipelines

## Overtake attempt pipeline

1. Confirm preconditions and geometry window.
2. Assemble actor and opponent racecraft-facing runtime signals from:
   - base driver outputs
   - wet-adjusted outputs
   - tire support outputs
   - local battle context
   - intent / conservatism context
3. Derive **attack commitment quality** from actor context.
4. Derive **defensive resistance quality** from opponent context.
5. Derive **opportunity cost and instability exposure** for both cars.
6. Resolve one of the following:
   - clean pass
   - failed but clean attempt
   - side-by-side continuation
   - forced abort due to context collapse
   - instability escalation exposure
7. Emit timing, spacing, position, stability, and mental hook packets.

### Canonical consumed signals

Typical consumed fields include:
- actor/opponent entry execution quality
- actor/opponent exit execution quality
- actor/opponent high-pressure composure-facing signals if represented in derived outputs
- actor/opponent tire support factors
- wet racecraft modifiers
- local speed delta and overlap
- intent/risk posture

### Canonical produced consequences

Possible consequences:
- position swap
- local time loss to either side
- exit momentum gain or loss
- temporary mistake-exposure spike
- positive/negative mental hooks

---

## Defense resolution pipeline

1. Confirm threat state and meaningful defense window.
2. Evaluate line-preservation quality and compromise cost.
3. Evaluate whether defending preserves position, over-defends and loses time, or collapses under pressure.
4. Resolve defense outcome.
5. Emit timing, spacing, stability, and mental hooks.

### Key implementation note

Defense must not be treated as a hidden standalone `defenseSkill` stat.

It is the contextual product of:
- existing execution quality
- balance tolerance
- pressure handling
- line placement context
- wet/visibility context
- tire support and local stability

---

## Start / restart pipeline

1. Confirm start-specific or restart-specific window.
2. Evaluate launch demand context.
3. Combine traction-side execution, reaction-side demand handling, local congestion tolerance, and current grip context.
4. Resolve one of:
   - strong launch gain
   - neutral launch
   - compromised launch
   - wheelspin / bog-down style loss
   - high-congestion survival with or without gain
5. Emit local position/timing/stability consequences and mental hooks.

### Start/restart distinction

- `StartLaunch` emphasizes reaction + standstill traction + first-phase congestion.
- `RestartLaunch` emphasizes re-acceleration timing, awareness, and pack reaction under rolling conditions.

---

## Traffic interaction pipeline

1. Confirm traffic relevance.
2. Evaluate the local penalty of following versus forcing a move.
3. Evaluate prediction quality and clean-air reward.
4. Resolve one of:
   - efficient pass-through
   - managed delay
   - over-committed delay
   - dirty-air-induced compromise
5. Emit timing/stability/mental consequences.

### Traffic guardrail

Traffic interaction is a racecraft event class, not a stored `trafficSkill` stat.

Any stable “good in traffic” behavior must emerge from existing truth + context combinations.

---

## Issue-management event pipeline

1. Confirm issue-management event trigger.
2. Read issue restrictions and required conservatism.
3. Evaluate whether actor correctly adapts attack/defense/placement behavior.
4. Resolve one of:
   - disciplined adaptation
   - neutral adaptation
   - over-cautious adaptation with time loss
   - under-cautious adaptation with instability/failure exposure spike
5. Emit timing/stability/mental consequences and any event-local warnings.

### Key intent

This event class exists so issue management remains situational and behavioral, not a binary pure reliability flag disconnected from driver execution.

---

## Update cadence

Racecraft event evaluation runs at **event-trigger cadence**, not unconditional cadence.

### Allowed trigger frequencies

- per dedicated start/restart window
- per minisector when preconditions indicate an interaction window exists
- after a minisector when confirming an already-active side-by-side or contested state
- immediately upon issue-triggered behavioral events

### Disallowed pattern

It is invalid to run every racecraft event type every minisector for every driver pair as a default behavior pass.

The orchestrator must prefilter likely interactions.

---

## Update order

Canonical racecraft ordering inside the runtime pipeline:

1. Load current local race-state and geometry context.
2. Derive base `DriverDerivedOutputs`.
3. Apply wet-weather modifiers to produce wet-adjusted outputs and wet racecraft context.
4. Update or read current tire support outputs for the active window.
5. Evaluate event trigger eligibility.
6. If eligible, assemble `RacecraftEventResolutionInput`.
7. Resolve the event-specific pipeline.
8. Return local timing/position/stability consequences.
9. Queue mental-hook write-backs for the mental subsystem if relevant.
10. Continue broader lap/race orchestration.

### Important rule

Racecraft must consume the already-contextualized outputs from upstream systems.

It must not recompute wet behavior or tire truth on its own.

---

## Derived values

The racecraft layer may derive internal helper signals as long as they remain runtime-local and non-authoritative.

Examples:
- `attackCommitmentQuality`
- `defenseResistanceQuality`
- `launchExecutionQuality`
- `trafficPredictionQuality`
- `issueAdaptationQuality`
- `eventRiskExposure`
- `positionConversionQuality`

### Guardrail

Such helper values:
- may be cached for telemetry/debugging
- may be used by the current event-resolution call
- must not become hidden permanent truth unless later architecture explicitly promotes them

---

## Interaction with other subsystems

### Driver model

Consumes driver truth only through the canonical derived-output packets and dynamic state.

### Wet-weather layer

Consumes:
- `WeatherGripContext`
- `WetRacecraftContext`
- `WetAdjustedDriverOutputs`

The racecraft layer must not independently infer separate wet-driver behavior.

### Tire model

Consumes tire support outputs and tire-state consequences only through approved interfaces.

Racecraft may increase stability or mistake exposure, but direct tire-truth mutation belongs to tire/lap orchestration.

### Mental-state layer

Racecraft emits `RacecraftMentalHooks`, but the mental subsystem remains the owner of actual confidence/morale/pressure state transitions.

### Observability layer

Racecraft events are prime telemetry and commentary sources, but public reporting rules are defined elsewhere.

---

## Persistence / save-data implications

The racecraft layer is primarily runtime-local.

Persistent save-data should store only what the broader race-state system or telemetry system explicitly needs.

### Persistable by broader systems if required

- current side-by-side / contested-order state if the race orchestrator models multi-window battles
- driver session-level racecraft notes for telemetry/replay
- mental-state hook consequences after the mental layer resolves them

### Not persistable as primary truth

The following must **not** be persisted as driver-sheet truth from this layer:
- `overtakeSkill`
- `defenseSkill`
- `trafficSkill`
- `startSkill`
- `restartSkill`
- `issueManagementRacecraftSkill`

Those are expressly disallowed headline stats under the current architecture.

---

## Tuning hooks

The following belong in tuning/config rather than hardcoded architecture:
- trigger thresholds for attack viability
- geometry thresholds for overlap and gap windows
- wet-context severity curves on racecraft opportunity
- start/restart congestion severity scaling
- traffic penalty curves
- issue-management conservatism penalties and rewards
- mental-hook signal magnitudes

### Architecture-level invariants

The following are architectural and must remain code-level structure unless explicitly redesigned:
- racecraft is event-driven, not a generic persistent stat block
- racecraft consumes shared derived outputs
- wet and tire context are upstream inputs, not independently recomputed subsystems
- mental write-backs are emitted as signals, not direct racecraft-owned state mutation

---

## Open questions

1. Should the race orchestrator support explicit multi-minisector “battle sessions” as a first-class object or keep all continuity via `contestedOrderPersists` only?
2. How much of side-by-side geometry should live here versus in a broader track-position subsystem?
3. Should some series-specific aids or restrictions be modeled as generic `drsOrEquivalentAssistAvailable` only, or expanded into a richer sporting-context packet later?
4. How strong should issue-management events be relative to generic pace loss versus failure-escalation exposure?

---

## Validation cases

### 1. Architecture guardrail validation

Verify that the implementation does not introduce stored driver-sheet fields named or functioning as:
- `overtakeSkill`
- `defenseSkill`
- `trafficSkill`
- `startSkill`
- `restartSkill`

### 2. Clean pass sanity case

Setup:
- actor has better exit support, strong attack opportunity, moderate overlap, low pressure, dry conditions
- opponent has weaker exit support and neutral defense context

Expected:
- event resolves to actor advantage or clean pass
- actor gains momentum or position with manageable time/stability cost

### 3. Failed attack sanity case

Setup:
- actor commits from weak geometry with high off-line penalty risk
- opponent has strong defendable line and strong entry support

Expected:
- no free success
- actor loses time or momentum and may get a mistake-exposure spike

### 4. Wet defense sanity case

Setup:
- both cars in wet conditions, off-line penalty severe, visibility compromised

Expected:
- overtaking window quality drops
- forced off-line state increases instability exposure
- clean defense becomes more plausible without requiring a stored `wetDefenseSkill`

### 5. Start chaos sanity case

Setup:
- high pack compression, mixed grip bias, moderate wheelspin risk

Expected:
- spread of launch outcomes depends on existing execution/context signals
- congestion tolerance matters
- no single hidden start stat is required

### 6. Traffic management sanity case

Setup:
- actor is faster overall but faces high dirty-air penalty and low pass window quality

Expected:
- managed delay or dirty-air compromise occurs instead of binary instant pass/fail

### 7. Issue-management adaptation sanity case

Setup:
- actor has active braking limitation and high conservatism requirement
- urgency remains moderate

Expected:
- disciplined adaptation reduces failure-escalation exposure but may cost time
- under-cautious choices can increase instability/failure exposure

### 8. Upstream dependency validation

Verify that racecraft consumes:
- shared derived outputs
- wet-adjusted outputs
- tire support outputs

And verify that it does **not** recompute those as separate parallel systems.

### 9. Determinism validation

For identical event input packets and identical state, the racecraft event resolver must return identical outputs.

### 10. No-unconditional-explosion validation

Verify the orchestrator does not evaluate every event type for every car pair every minisector by default.

A trigger prefilter must exist.

---

## Summary rule

Racecraft is an **event-resolution layer**.

It must:
- activate only when preconditions and trigger windows exist
- consume the canonical shared driver outputs and upstream wet/tire context
- resolve local interaction outcomes
- write back timing, spacing, stability, and mental signals
- avoid reintroducing stored generic racecraft stats as first-layer truth
