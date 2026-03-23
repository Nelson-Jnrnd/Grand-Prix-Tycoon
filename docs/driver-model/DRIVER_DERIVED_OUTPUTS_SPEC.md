# Driver Derived Outputs Spec

## Purpose

Define the canonical shared derived-output layer produced by the driver model.

This document exists to make the downstream simulation layers implementable without each subsystem inventing its own parallel driver formulas.

It locks:
- the shared runtime output packet produced by the driver derivation pass
- the canonical field names for phase execution, mistake exposure, tire interaction, balance interaction, and racecraft-facing outputs
- the semantic meaning, ranges, and intended usage of each output
- the runtime update cadence and derivation order
- the boundary between base derived outputs and downstream modifier layers

It is the authoritative reference for the internal driver-facing outputs consumed by pace resolution, tire interaction, wet-context modifiers, racecraft event resolution, and later mental-state modifiers.

---

## Scope

This document locks:
- the canonical `DriverDerivedOutputs` runtime object
- the canonical sub-packets inside that object
- the semantic meaning of each output field
- which outputs are produced every minisector versus only when event-capable context is needed
- which inputs are required to derive those outputs
- how downstream systems are allowed to consume and modify the shared outputs
- the rule that racecraft, wet, and mental behavior must plug into this shared layer rather than define parallel first-class driver metrics

---

## Non-scope

This document does **not** lock:
- final balance coefficients
- final formulas for converting these outputs into lap-time deltas or event success probabilities
- the wet-weather modifier formulas themselves
- the mental-state transition rules themselves
- the racecraft event-resolution logic itself
- scouting or UI exposure
- persistence schema for telemetry/debug caches

Those belong in the downstream subsystem specs.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`

This document is upstream of:
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Design intent

The driver model should not expose raw permanent skills directly to the lap or event layers.

Instead, the simulation should derive a small canonical runtime packet from:
- permanent hidden truth
- temporary hidden truth
- setup/car interaction context
- current tire awareness context
- current local simulation context

That packet is the **shared language** used by downstream systems.

### Architectural guardrail

The simulation must not create separate parallel runtime interfaces such as:
- one wet-only execution model
- one racecraft-only execution model
- one mental-only execution model

All such layers must either:
- consume the fields defined here
- or modify the fields defined here

If a downstream subsystem needs a new first-class driver runtime output, this spec must be extended rather than bypassed.

---

## Canonical output philosophy

### 1. Outputs are contextual, not permanent

These outputs are not driver sheet stats.

They are contextual realizations of driver capability under the current situation.

Example:
- `entryExecutionQuality` is not a stored braking stat
- it is the runtime quality of corner-entry execution available in the current context

### 2. Outputs are normalized signals, not direct probabilities

Unless explicitly stated otherwise, fields in this spec are **normalized internal signals**.

They should usually be interpreted as:
- a quality factor
- a tendency/exposure factor
- a demand factor
- a tolerance factor

They are **not** automatically:
- a percentage chance
- a public-facing rating
- a direct lap-time delta

Those conversions belong to the consuming subsystem.

### 3. Higher-is-better must be explicit

This spec uses two conventions:
- `Quality`, `Tolerance`, `Adaptation`, `Judgment`, and `Stability` fields: higher = better
- `Tendency`, `Exposure`, `Demand`, and `Escalation` fields: higher = more severe / more likely / more stressful

### 4. Outputs are runtime-only by default

`DriverDerivedOutputs` is a runtime product.

It is not authoritative save-data state.

It may be cached temporarily for:
- telemetry
- debugging
- replay inspection
- AI evaluation

But the canonical rule is:
> derive on demand from truth + context, do not persist as primary truth

---

## Ownership

Canonical owner of the shared output packet:
- the driver derivation pass

Canonical readers:
- minisector pace/delivery resolution
- mistake resolution
- tire model input assembly
- wet modifier layer
- racecraft event-resolution layer
- observability/telemetry systems
- AI decision support if applicable

Canonical non-owners:
- the tire subsystem
- the racecraft subsystem
- the wet subsystem
- the mental subsystem
- UI/reporting systems

These systems may consume or modify the packet during the current runtime pipeline, but they do **not** own the underlying truth that produced it.

---

## Canonical input contract

The driver derivation pass consumes one canonical runtime input packet.

## `DriverDerivationInput`

```text
record DriverDerivationInput {
  DriverProfileTruth profileTruth;
  DriverDynamicState dynamicState;

  VehiclePerformanceState vehiclePerformanceState;
  SetupBalanceState setupBalanceState;

  TireSetState tireSetState;
  TireCompoundDefinition tireCompoundDefinition;

  SessionContext sessionContext;
  LapContext lapContext;
  MinisectorContext minisectorContext;

  DriverDrivingIntentContext drivingIntentContext;
}
```

### Input intent

#### `profileTruth`
Persistent hidden driver truth.

Examples of fields that may influence derivation:
- braking/control-side core capacities
- cornering/rotation-side capacities
- traction/power-application capacities
- consistency and rhythm tendencies
- composure and human-factor descriptors
- adaptability tendencies

#### `dynamicState`
Temporary hidden driver truth.

Examples of fields that may influence derivation:
- confidence
- morale
- current pressure load
- familiarity with car/team/track
- short-run or weekend form modifiers if used

#### `vehiclePerformanceState`
Car-side context relevant to the driver.

Examples:
- mechanical response envelope
- issue restrictions
- current power delivery or reliability derates
- braking support context

#### `setupBalanceState`
Current setup-fit and balance-mismatch context.

Examples:
- entry instability tendency
- mid-corner balance mismatch
- exit traction balance mismatch
- ride/platform disturbance relevant to confidence or tolerance

#### `tireSetState` + `tireCompoundDefinition`
Current tire truth available before the tire model updates for the current minisector.

Examples:
- current wear/temperature/condition
- compound family / temperature windows

The derivation layer may read tire truth to determine how well the driver can adapt to current condition.
It does **not** mutate tire truth.

#### `sessionContext`, `lapContext`, `minisectorContext`
Current runtime context.

Examples:
- session type
- lap/stint phase
- minisector phase and speed class
- push mode / preservation mode
- local traffic or restart flags when event-capable outputs are requested

#### `drivingIntentContext`
Current non-driver-truth control intent.

Examples:
- attack / balanced / preserve directive
- issue-management conservatism
- tire-preservation emphasis
- target risk level if the strategy layer exposes one

`drivingIntentContext` is **context**, not driver truth.

---

## Numeric conventions

Unless stated otherwise:
- normalized quality/tolerance/adaptation/judgment fields use range `0.0 .. 1.0`
- normalized exposure/tendency/demand/escalation fields use range `0.0 .. 1.0`
- `0.0` means absence or worst-case end of the signal
- `1.0` means best-case end for positive-quality fields or strongest-severity end for negative/exposure fields

### Important semantic note

A field such as `smallMistakeTendencyEntry = 0.80` does **not** mean an 80% probability of error.

It means:
- the driver is currently carrying high normalized exposure for a small entry mistake
- the consuming subsystem converts that signal into actual check frequency and severity using its own formulas and context

---

## Canonical root output container

## `DriverDerivedOutputs`

Shared runtime packet produced by the driver derivation pass.

```text
record DriverDerivedOutputs {
  PhaseExecutionOutputs phaseExecution;
  MistakeExposureOutputs mistakeExposure;
  TireInteractionOutputs tireInteraction;
  BalanceInteractionOutputs balanceInteraction;
  RacecraftBaseOutputs racecraftBase;
}
```

### Persistence intent

`DriverDerivedOutputs` is:
- runtime-only
- recomputed each time the derivation pass runs
- not authoritative save-data truth

A telemetry/debug cache may store snapshots of this packet, but simulation continuity must not depend on those caches.

---

## Phase execution outputs

## `PhaseExecutionOutputs`

Canonical execution-quality outputs used by pace/delivery layers.

```text
record PhaseExecutionOutputs {
  float entryExecutionQuality;
  float apexExecutionQuality;
  float exitExecutionQuality;
  float straightExecutionQuality;
}
```

### Field semantics

#### `entryExecutionQuality`
Quality of realizing driver potential in `CornerEntry` contexts.

Used for:
- braking and turn-in execution quality
- realization of entry-side capacity under current context
- phase-local pace delivery loss calculations

Higher = better execution.

#### `apexExecutionQuality`
Quality of realizing driver potential in `CornerApex` contexts.

Used for:
- mid-corner precision
- rotation/hold quality
- low-speed and loaded steady-state cornering realization

Higher = better execution.

#### `exitExecutionQuality`
Quality of realizing driver potential in `CornerExit` contexts.

Used for:
- traction-phase realization
- throttle reapplication quality
- exit-line discipline under the current context

Higher = better execution.

#### `straightExecutionQuality`
Quality of realizing driver potential in `Straight` contexts.

Used for:
- straight-line discipline and stability
- line quality after exits
- efficient speed carry and issue-managed deployment realization when applicable

Higher = better execution.

### Architectural note

These are the canonical shared phase outputs.

Later systems must not invent parallel names such as:
- `wetEntryExecution`
- `mentalEntryExecution`
- `racecraftEntryExecution`

Instead, they must modify or consume `entryExecutionQuality`.

---

## Mistake exposure outputs

## `MistakeExposureOutputs`

Canonical normalized mistake signals used by pace and event layers.

```text
record MistakeExposureOutputs {
  float smallMistakeTendencyEntry;
  float smallMistakeTendencyApex;
  float smallMistakeTendencyExit;
  float smallMistakeTendencyStraight;

  float largeMistakeEscalationEntry;
  float largeMistakeEscalationApex;
  float largeMistakeEscalationExit;
  float largeMistakeEscalationStraight;
}
```

### Small-mistake tendency semantics

A `smallMistakeTendency*` field represents current normalized exposure to a **non-catastrophic** execution loss in that phase.

Typical downstream use:
- small lockup / compromised turn-in
- slight apex hesitation
- minor traction waste
- straight-line bobble or poor deployment discipline

Higher = higher exposure.

### Large-mistake escalation semantics

A `largeMistakeEscalation*` field represents current normalized tendency for an error state in that phase to escalate into a more severe event.

Typical downstream use:
- converting an unstable entry into a major lockup/run-wide
- converting poor exit control into a significant traction event or spin risk
- converting poor wet adaptation into a larger failure mode

Higher = greater escalation risk once the subsystem determines that an underlying error event is present.

### Architectural guardrail

The model must keep the distinction:
- small-mistake tendency = exposure to routine execution loss
- large-mistake escalation = severity amplification tendency

They must not be collapsed into one generic “mistake stat”.

---

## Tire interaction outputs

## `TireInteractionOutputs`

Canonical driver-generated tire-demand outputs consumed by tire input assembly.

```text
record TireInteractionOutputs {
  float entrySlipDemand;
  float apexScrubDemand;
  float exitTractionSlipDemand;
  float conditionAdaptationQuality;
}
```

### Field semantics

#### `entrySlipDemand`
Normalized driver-generated entry-side slip/load demand.

Typical downstream use:
- braking instability stress
- turn-in scrub generation
- front-axle thermal/load stress amplification

Higher = more tire stress demand.

#### `apexScrubDemand`
Normalized driver-generated steady-state scrub demand through the apex phase.

Typical downstream use:
- mid-corner scrub
- thermal accumulation through sustained loading
- condition degradation pressure in long loaded corners

Higher = more tire stress demand.

#### `exitTractionSlipDemand`
Normalized driver-generated exit-side traction slip demand.

Typical downstream use:
- rear-axle traction stress
- exit overheating
- traction-limited wear/amplification

Higher = more tire stress demand.

#### `conditionAdaptationQuality`
Normalized quality of adapting the driving style to the **current** tire condition.

Typical downstream use:
- reducing wasteful slip when tires are overheated, worn, or outside window
- moderating driver inefficiency under degraded or changing tire state
- influencing how much raw demand turns into avoidable tire abuse

Higher = better adaptation to present condition.

### Ownership boundary note

`tirePreservationIntent` is **not** part of `TireInteractionOutputs`.

It belongs to the strategy/driving-intent side and enters the tire model through `DriverDrivingIntentContext`.

The derivation layer owns:
- what the driver naturally does in the current context
- how well the driver adapts to the current tire condition

It does not own:
- the team’s instructed preservation target

---

## Balance interaction outputs

## `BalanceInteractionOutputs`

Canonical outputs describing how well the driver can tolerate current setup/balance mismatch by phase.

```text
record BalanceInteractionOutputs {
  float entryBalanceMismatchTolerance;
  float apexBalanceMismatchTolerance;
  float exitBalanceMismatchTolerance;
}
```

### Field semantics

#### `entryBalanceMismatchTolerance`
Normalized tolerance for the current entry-side balance mismatch.

Typical downstream use:
- handling unstable rear on entry
- coping with entry understeer or nervous turn-in balance
- resisting delivery collapse from entry mismatch

Higher = better tolerance.

#### `apexBalanceMismatchTolerance`
Normalized tolerance for current steady-state / apex balance mismatch.

Typical downstream use:
- carrying performance through mid-corner imbalance
- maintaining precision under platform/balance imperfection

Higher = better tolerance.

#### `exitBalanceMismatchTolerance`
Normalized tolerance for current exit-side balance mismatch.

Typical downstream use:
- managing traction-limited balance issues
- containing wheelspin-prone or power-application mismatch behavior

Higher = better tolerance.

### Guardrail

These are runtime tolerances, not permanent “likes oversteer / understeer” UI-facing stats.

Persistent setup preferences remain hidden truth inputs.
This packet exposes only the current contextual tolerance outputs.

---

## Racecraft-facing base outputs

## `RacecraftBaseOutputs`

Canonical event-facing quality outputs derived from the same shared driver truth and context.

These outputs exist so that starts, traffic, overtakes, defense, and issue-management events can consume shared runtime signals without introducing new permanent first-layer stats.

```text
record RacecraftBaseOutputs {
  float startReactionQuality;
  float restartReactionQuality;
  float trafficAdaptationQuality;
  float attackDecisionQuality;
  float defenseStabilityQuality;
  float issueManagementQuality;
}
```

### Field semantics

#### `startReactionQuality`
Normalized quality available for start-launch reaction and disciplined launch execution.

Used by:
- grid starts
- formation-to-start transitions where applicable

Higher = better.

#### `restartReactionQuality`
Normalized quality available for restart reaction and restart timing discipline.

Used by:
- rolling restarts
- safety-car restart situations
- race resumption events

Higher = better.

#### `trafficAdaptationQuality`
Normalized quality of adapting pace, line choice, and execution in traffic-heavy local contexts.

Used by:
- following another car
- navigating dense field conditions
- maintaining delivery under reduced space and compromised rhythm

Higher = better.

#### `attackDecisionQuality`
Normalized quality of judging and committing to an attack window.

Used by:
- initiating overtakes
- choosing whether the available overlap/opportunity is worth committing to
- preventing poor-quality lunges from being treated as clean racecraft attempts

Higher = better.

#### `defenseStabilityQuality`
Normalized quality of maintaining composure and discipline while defending.

Used by:
- one-move discipline
- braking/positioning stability under defensive pressure
- preserving execution while contesting position

Higher = better.

#### `issueManagementQuality`
Normalized quality of managing delivery when the car is carrying a known issue or derate condition.

Used by:
- nursing a damaged or limited car
- trading raw speed for survivability/control
- event hooks tied to reliability problems

Higher = better.

### Important guardrail

These fields are **derived runtime outputs**.

They must not be reintroduced as permanent headline attributes such as:
- “Overtaking = 82”
- “Defending = 77”
- “Wet Start Skill = 91”

Persistent truth remains compact.
Event-facing racecraft behavior is derived.

---

## Update cadence

### Minisector cadence

The following groups must be derivable at minisector cadence:
- `phaseExecution`
- `mistakeExposure`
- `tireInteraction`
- `balanceInteraction`

These outputs should be considered the standard per-minisector packet.

### Event-trigger cadence

The following group must be derivable whenever the event layer requires it:
- `racecraftBase`

This may happen:
- at race/session start
- during restarts
- when overtake/defense/traffic checks are triggered
- when issue-management event hooks are evaluated

### Lap-summary cadence

A lap-level summary may aggregate selected minisector outputs for telemetry or AI inspection.

Such summaries are secondary and must never replace the canonical minisector/event derivation pass.

---

## Canonical derivation order

This document does not lock formulas, but it does lock the high-level derivation order.

### Step 1 — Read hidden truth and current local context
Assemble:
- profile truth
- dynamic state
- current vehicle/setup context
- current tire condition context
- current runtime intent and minisector context

### Step 2 — Derive neutral execution envelope
Produce the base phase execution qualities:
- entry
- apex
- exit
- straight

This should reflect what the driver can currently realize before downstream wet/mental modifier passes.

### Step 3 — Derive neutral mistake exposure
Produce:
- small-mistake tendency by phase
- large-mistake escalation tendency by phase

These are derived from the same truth plus the current context.
They are not computed in a separate parallel driver model.

### Step 4 — Derive tire interaction outputs
Produce:
- entry slip demand
- apex scrub demand
- exit traction slip demand
- condition adaptation quality

These must be derived from the same driver truth and current tire-aware context used in Step 1.

### Step 5 — Derive balance interaction outputs
Produce:
- entry balance mismatch tolerance
- apex balance mismatch tolerance
- exit balance mismatch tolerance

### Step 6 — Derive racecraft-facing base outputs when requested
Produce the `racecraftBase` group only when:
- the event layer needs it
- or telemetry/debug capture explicitly requests it

### Step 7 — Publish the canonical shared packet
Publish a `DriverDerivedOutputs` object for downstream consumption.

---

## Downstream modifier rule

Downstream layers may modify the shared outputs, but they must do so against the field names defined here.

### Allowed downstream behavior

A subsystem such as wet or mental may:
- reduce `entryExecutionQuality`
- increase `smallMistakeTendencyApex`
- reduce `conditionAdaptationQuality`
- reduce `defenseStabilityQuality`

### Disallowed downstream behavior

A subsystem must not introduce parallel primary fields such as:
- `wetExitExecutionQuality`
- `pressureSpecificDefenseStat`
- `rainTrafficSkill`
- `mentalApexMistakeChance`

If a distinction must exist at the primary runtime-output level, this spec must be extended.

### Consumption rule

The pace, mistake, tire, and racecraft subsystems should consume the **final current packet** after any downstream modifier passes scheduled earlier in the runtime order.

The master orchestration document will lock the exact cross-layer ordering.

---

## Derived values and fast-access aliases

The following aliases are allowed as non-authoritative convenience values:

### `activePhaseExecutionQuality`
The execution-quality field corresponding to the current `MinisectorPhase`.

### `activePhaseSmallMistakeTendency`
The small-mistake tendency corresponding to the current `MinisectorPhase`.

### `activePhaseLargeMistakeEscalation`
The large-mistake escalation corresponding to the current `MinisectorPhase`.

These aliases:
- may be computed on the fly
- may be cached locally inside a runtime pass
- must not replace the canonical packet structure

---

## Interaction with other subsystems

## Lap / pace resolution
Consumes primarily:
- `phaseExecution`
- `balanceInteraction`

May also reference:
- `trafficAdaptationQuality`
- `issueManagementQuality`
when the local context requires it

## Mistake resolution
Consumes primarily:
- `mistakeExposure`
- `phaseExecution`
- `balanceInteraction`

May also reference:
- `trafficAdaptationQuality`
- `issueManagementQuality`

## Tire model
Consumes primarily:
- `tireInteraction`

Together with:
- `DriverDrivingIntentContext.tirePreservationIntent`
- local vehicle/load/wet context
- current tire truth

## Wet/weather layer
Must modify or reinterpret the canonical shared fields rather than define a separate standalone driver-output model.

Typical effects:
- reducing phase execution quality
- increasing small-mistake tendency in specific phases
- reducing `conditionAdaptationQuality`
- reducing traffic or restart quality under visibility/wet stress

## Mental-state layer
Must also modify the shared fields defined here.

Typical effects:
- confidence reducing or restoring execution quality
- pressure amplifying mistake exposure
- morale and resilience influencing racecraft-facing outputs
- recovery influencing issue-management quality

## Racecraft event layer
Consumes primarily:
- `racecraftBase`
- `phaseExecution`
- `mistakeExposure`

It should not create separate permanent racecraft truth from scratch.

## Observability / reporting layer
May expose estimates or summaries of selected outputs for telemetry and engineering interpretation.

It must not treat this packet as public truth by default.

---

## Persistence / save-data implications

The canonical rule is:
- do not store `DriverDerivedOutputs` as authoritative save state

A save/load cycle must reproduce the same outputs by recomputing them from:
- driver hidden truth
- dynamic state
- current tire state
- current setup/car context
- current session context

Telemetry/replay tooling may store snapshots of derived outputs, but those are secondary artifacts.

---

## Tuning hooks

The following must remain tunable/configurable rather than hardcoded into architecture:
- how permanent skills combine into each execution-quality field
- how dynamic-state factors affect execution vs mistake exposure
- phase and speed-class weighting
- how tire condition influences `conditionAdaptationQuality`
- how setup mismatch affects phase tolerance fields
- how confidence/pressure later modify the packet
- how event-facing outputs are composed from shared truth

The following are architectural and should remain code-level structure:
- the existence of `DriverDerivedOutputs`
- the sub-packet names
- the field names inside each packet
- the positivity/negativity semantics of those fields
- the runtime-only nature of the packet
- the rule that downstream layers must reuse these outputs instead of inventing parallel ones

---

## Open questions

These are valid later design/tuning questions, but they should not block implementation of the shared packet contract.

1. Should `straightExecutionQuality` remain in the first implementation if straight behavior is mostly inherited from exit quality, or is it worth keeping explicitly for issue-management and deployment discipline?
2. Do starts and restarts require separate outputs long term, or can they later share more derivation logic while remaining distinct runtime fields?
3. Should a future version include a separate `recoveryQuality` field for how quickly a driver stabilizes after a small mistake?
4. Should `attackDecisionQuality` and `defenseStabilityQuality` later be split further for highly detailed racecraft, or is this level sufficient for the current architecture?
5. Should a future version expose optional debug-only decomposition fields showing which hidden-truth components most influenced each output?

---

## Validation cases

The implementation must pass at least the following architecture-level checks.

### 1. Deterministic derivation
Given identical:
- hidden truth
- dynamic state
- vehicle/setup context
- tire state
- minisector/event context

The derivation pass must produce identical `DriverDerivedOutputs`.

### 2. No persistence dependence
The simulation must be able to save and reload without storing this packet as primary truth.

### 3. Shared-layer enforcement
Wet, racecraft, and mental subsystems must consume or modify the fields defined here rather than create parallel primary runtime output objects.

### 4. Phase separation check
A context that worsens entry behavior must primarily affect:
- `entryExecutionQuality`
- `smallMistakeTendencyEntry`
- `largeMistakeEscalationEntry`
rather than indiscriminately degrading all phases equally.

### 5. Tire-hook readiness check
The packet must provide, without schema changes:
- `entrySlipDemand`
- `apexScrubDemand`
- `exitTractionSlipDemand`
- `conditionAdaptationQuality`

### 6. Balance-tolerance readiness check
The packet must provide, without schema changes:
- `entryBalanceMismatchTolerance`
- `apexBalanceMismatchTolerance`
- `exitBalanceMismatchTolerance`

### 7. Racecraft derivation guardrail
The event layer must be able to derive start/traffic/attack/defense behavior from `racecraftBase` without introducing permanent stored “overtaking” or “defending” attributes.

### 8. Context sensitivity check
Changes in confidence, pressure, familiarity, setup mismatch, or tire condition must be able to alter the packet without adding new persistent fields.

### 9. Alias sanity check
Any fast-access alias such as `activePhaseExecutionQuality` must always resolve to one of the canonical underlying fields and never become a separate truth source.

---

## Implementation exit criterion

A programmer can implement the shared driver-derived output layer without inventing:
- new primary runtime packet names
- parallel wet/racecraft/mental output models
- hidden assumptions about what tire or balance hooks the driver layer exposes
- permanent first-layer racecraft headline stats

If that is still necessary, the implementation is not yet aligned with this spec.
