# Driver Model State Ownership Spec

## Purpose

Define the canonical ownership boundaries for all driver-model state.

This document exists to answer, with implementation-facing precision:
- where each piece of truth lives
- which subsystem is allowed to mutate it
- which values are persisted versus derived
- which values belong to hidden simulation truth versus player/team belief
- how temporary, permanent, event-local, and contextual state are separated

It is the authoritative ownership reference for all later driver-model implementation specs.

---

## Scope

This document locks:
- the state ownership model for the driver simulation stack
- the canonical root containers for driver-related truth
- ownership boundaries between driver, tire, weather, vehicle, racecraft, and observability layers
- separation of permanent state, temporary state, contextual state, and event-local state
- hidden-truth versus player-knowledge separation
- actor-specific relationship state ownership
- persistence intent at the container and field-category level

---

## Non-scope

This document does **not** lock:
- exact formulas for derived outputs
- balancing coefficients
- UI presentation structures
- final serialization format names for save files
- concrete implementation language classes
- racecraft event math
- wet/tire formula details

Those belong in the subsystem specs that consume this ownership model.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`

This document is upstream of:
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Ownership principles

### 1. One field, one source of truth

Every persisted field must have exactly one canonical owner.

A value may be:
- stored in one subsystem
- read by many subsystems
- transformed into local derived outputs by many subsystems

But it must not be persisted redundantly in multiple places.

### 2. Context is not ownership

A subsystem may receive context values from another subsystem without owning them.

Example:
- the racecraft layer may consume confidence, pressure, tire support, and wet visibility context
- it does **not** own those states

### 3. Derived outputs are not persistent truth unless explicitly promoted

If a value can be recomputed reliably from current truth plus current context, it must remain derived.

Examples that should default to derived:
- current corner-entry execution quality
- current overtake readiness
- current wet confidence penalty
- current balance mismatch tolerance under pressure

### 4. Event-local state should die quickly

Event resolution may create temporary local objects, but those objects should only persist if they represent meaningful longer-lived state.

Examples:
- an overtake attempt packet is event-local
- confidence loss from a failed overtake may be written back to dynamic driver state

### 5. Player knowledge is not simulation truth

The player/team-facing belief model is a distinct state domain.

Observed or inferred values must never overwrite hidden truth.

### 6. Actor relationships are directional

Relationship state is not a generic shared blob.

Relationships must be stored as actor-specific directional states because:
- Driver A’s trust in Engineer B may differ from Engineer B’s confidence in Driver A
- teammate relations may be asymmetric
- team support and obedience interpretations may depend on actor role

---

## Canonical ownership layers

The driver model uses six ownership layers.

### Layer A — Persistent hidden truth

Long-lived hidden truths about the driver.

Owned by:
- `DriverProfileTruth`

Examples:
- core driving capacities
- human/personality descriptors
- long-lived preference/sensitivity descriptors
- baseline adaptability tendencies

### Layer B — Temporary hidden truth

Time-varying hidden truths that evolve across sessions, weekends, and season flow.

Owned by:
- `DriverDynamicState`

Examples:
- confidence
- morale
- pressure load
- fatigue if introduced later
- familiarity with car/team/track
- current form trend if used

### Layer C — External simulation truth

State owned by external subsystems that the driver layer consumes but does not own.

Owned by:
- `VehiclePerformanceState`
- `SetupBalanceState`
- `TireSetState`
- `WeatherTrackState`
- `SessionEnvironmentState`

Examples:
- car performance envelope
- current setup mismatch
- front/rear tire temperatures
- track wetness and standing water
- visibility and ambient conditions

### Layer D — Event and runtime context

Short-lived context assembled for a lap, minisector, or event resolution pass.

Owned by:
- runtime orchestration / simulation pipeline

Examples:
- current minisector phase and speed class
- dirty-air state
- traffic proximity
- restart flag
- overtake eligibility context

### Layer E — Derived internal outputs

Computed outputs generated from layers A–D for consumption by lap, wet, tire, and racecraft logic.

Owned by:
- the driver derivation pass

Examples:
- entry execution quality
- mistake exposure
- tire stress contribution
- balance mismatch tolerance

These are typically **not persisted** unless specifically cached for debugging or telemetry.

### Layer F — Player/team belief state

Estimated or inferred knowledge visible to the player/team.

Owned by:
- `DriverBeliefState`
- reporting/scouting/engineering observability systems

Examples:
- estimated braking ability
- belief confidence interval on race pace
- belief that the driver dislikes oversteer
- estimated wet composure from evidence

---

## Canonical root state containers

The following root aggregates are the canonical top-level containers.

## `DriverModelRoot`

Composite hidden simulation object for one driver.

Contains:
- `DriverIdentity`
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverRelationshipState`
- `DriverFamiliarityState` if not nested inside dynamic state

It must **not** directly embed:
- tire state truth
- weather state truth
- setup/car truth
- player belief state

Those remain separately owned and are referenced through context assembly.

---

## `DriverIdentity`

Stable identity reference object.

Owned fields include:
- `driverId`
- `displayName`
- `age` if modeled
- nationality / metadata if needed by the wider game

This object contains metadata, not performance truth.

---

## `DriverProfileTruth`

Owner of persistent hidden driver truth.

### Purpose

Store long-lived, hidden, slow-changing truths about the driver.

### Field categories owned here

#### Core driving capacities
Examples:
- braking control capacity
- rotation / mid-corner control capacity
- traction application capacity
- high-speed commitment capacity
- balance sensitivity baseline

#### Execution-style capacities
Examples:
- consistency baseline
- adaptation baseline
- recovery baseline

#### Human / personality descriptors
Examples:
- composure baseline
- discipline baseline
- aggression tendency if kept as a profile descriptor
- cooperation / obedience baseline tendency
- feedback clarity baseline

#### Long-lived preference and sensitivity descriptors
Examples:
- understeer vs oversteer comfort tendencies
- wet discomfort tendency if represented as a contextual sensitivity rather than a wet skill
- tire preservation tendency baseline

### Not owned here

Not stored here:
- confidence
- morale
- current pressure
- current familiarity
- current tire condition
- current setup fit
- current event intentions
- player-visible estimates

### Persistence

Persistent across save/load and season progression.

These fields change rarely and should usually only change due to:
- development systems explicitly designed to change driver truth
- aging/peak/decline systems if present
- major narrative or long-term progression mechanics

---

## `DriverDynamicState`

Owner of temporary hidden driver state.

### Purpose

Store time-varying driver truth that changes through use, results, pressure, environment, and relationships.

### Canonical subcontainers

#### `ConfidenceState`
Owned fields may include:
- `confidenceLevel`
- `confidenceTrend`
- `confidenceRecoveryBias`
- `recentConfidenceShock`

#### `MoraleState`
Owned fields may include:
- `moraleLevel`
- `moraleTrend`
- `teamSatisfaction`
- `roleSecurityFeeling` if modeled

#### `PressureState`
Owned fields may include:
- `pressureLoad`
- `pressureSpike`
- `pressureMode` or similar state enum
- `recentErrorBurden`

#### `FormState`
Owned fields may include:
- `formLevel`
- `formTrend`

#### `AvailabilityState`
Optional future-owned fields may include:
- `fatigueLevel`
- `minorInjuryState`
- `stressAccumulation`

### Ownership rule

Anything that answers “how is this driver currently doing psychologically or conditionally?” belongs here unless it is explicitly a relationship state or familiarity state.

### Not owned here

Not stored here:
- permanent talent truth
- tire truth
- weather truth
- player beliefs
- event-local overtake packets

### Persistence

Persistent across save/load.

These values may carry over:
- within a session
- across a weekend
- across multiple weekends where the design requires continuity

Decay and reset behavior are defined in later transition specs, not here.

---

## `DriverFamiliarityState`

Owner of familiarity and acclimatization truths.

This may either be:
- nested under `DriverDynamicState`, or
- stored as a sibling container under `DriverModelRoot`

The project should pick **one** pattern and use it everywhere.

### Recommended choice

Store as a sibling container under `DriverModelRoot` for clarity, because familiarity has a different semantic role from morale/confidence/pressure and is likely to interact with multiple systems.

### Canonical subcontainers

#### `CarFamiliarityState`
Examples:
- `carFamiliarity`
- `platformFamiliarity`
- `currentVehicleConfidence`

#### `TeamFamiliarityState`
Examples:
- `teamFamiliarity`
- `engineerCommunicationRhythm`
- `operationalTrust`

#### `TrackFamiliarityState`
Examples:
- per-track familiarity progression
- current track reference confidence
- wet-track familiarity modifier if needed as temporary context

### Ownership rule

Familiarity is hidden truth that evolves over time, but it is neither permanent talent nor pure emotion. It should therefore be isolated from both.

### Not owned here

Not stored here:
- track condition truth
- setup quality truth
- player-discovered familiarity estimate

---

## `DriverRelationshipState`

Owner of directional relationship truths involving the driver.

### Purpose

Store hidden, evolving social/working relationships that affect cooperation, confidence support, obedience, and team function.

### Relationship model

Relationships must be actor-specific and directional.

Use a keyed directional container shape conceptually equivalent to:
- `Map<RelationshipTargetKey, DirectionalRelationshipRecord>`

Where `RelationshipTargetKey` includes:
- target actor id
- target actor role
- relationship channel/type

### Canonical channels

At minimum the model should support:
- driver -> race engineer
- driver -> performance engineer if modeled separately
- driver -> team principal if modeled in this layer
- driver -> teammate
- driver -> team / organization as an abstract actor

### `DirectionalRelationshipRecord`

May include fields such as:
- `trust`
- `respect`
- `communicationQuality`
- `obedienceAlignment`
- `resentment`
- `supportFeeling`
- `stability`
- `lastMeaningfulInteractionTick` or equivalent timing marker

### Asymmetry rule

Do **not** assume symmetry.

These must be representable separately:
- Driver A trust in Engineer B
- Engineer B confidence in Driver A

If the wider management model later tracks both directions, they should be stored in separate owning actor records or mirrored relationship collections.

### Not owned here

Not stored here:
- event-local interpersonal incidents
- inferred player-visible relationship estimate

Event-local incidents may resolve into relationship deltas written back here.

### Persistence

Persistent across save/load and season flow.

---

## External subsystem-owned truth

The following state domains are **not** owned by the driver model and must remain externally owned.

---

## `VehiclePerformanceState`

Owned by the car/performance subsystem.

Examples:
- current car capability envelope
- damage / derate / power restrictions
- aerodynamic condition
- mechanical issue state

The driver model may consume these values to derive performance and mistakes, but must not duplicate them into driver truth.

---

## `SetupBalanceState`

Owned by the setup/vehicle balance subsystem.

Examples:
- entry balance
- mid-corner balance
- exit balance
- balance mismatch severity by speed class if modeled

The driver model consumes this state to derive setup fit, adaptation demand, and tolerance outcomes.

It does **not** own the truth of whether the car is understeery or oversteery in a given context.

---

## `TireSetState`

Owned by the tire subsystem.

### Purpose

Store the canonical truth of the currently mounted tire set.

### Canonical composition

`TireSetState` must own two axle-level state containers:
- `frontAxle : AxleTireState`
- `rearAxle : AxleTireState`

This front/rear split is mandatory.

A per-wheel model may exist internally later, but the driver-model contract currently requires at least front/rear truth to remain explicit.

### `AxleTireState`

Examples of owned categories:
- carcass temperature truth
- surface temperature truth
- wear / life consumption truth
- pressure state if modeled
- grip support state
- degradation condition
- wet evacuation capacity if modeled through the tire layer

### Ownership rule

The driver model may generate **tire stress inputs** or **slip contributions**, but it does not own tire state mutation.

Write path:
- driver-derived/tire-interface logic emits stress/slip demand
- tire subsystem updates `TireSetState`
- downstream systems consume resulting tire outputs

### Not owned here

Not stored in the driver model:
- copied tire temperatures
- copied tire wear
- copied tire grip state

Those must always be referenced from the tire subsystem output/context.

---

## `WeatherTrackState`

Owned by the weather/track environment subsystem.

Examples:
- rain intensity
- track wetness
- standing water
- visibility
- ambient temperature
- track temperature
- wind if modeled
- grip evolution due to drying line or rubber state

The driver model consumes this state to derive adaptation demand, confidence penalties, and mistake exposure.

It does **not** own weather truth.

---

## `SessionEnvironmentState`

Owned by the session/race orchestration layer.

Examples:
- session type
- elapsed time
- lap count
- safety car state
- restart state
- session pressure context
- championship pressure context if assembled externally

This state is contextual input, not driver-owned truth.

---

## Runtime context containers

These containers are assembled at runtime and are not long-lived owners of truth.

---

## `DriverDerivationContext`

Short-lived context object used to derive shared driver outputs.

Contains references or snapshots from:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverFamiliarityState`
- `DriverRelationshipState`
- `VehiclePerformanceState`
- `SetupBalanceState`
- `TireSetState`
- `WeatherTrackState`
- current lap/minisector/session context

### Ownership rule

This container owns nothing persistent.

It exists only to support deterministic derivation.

---

## `RacecraftEventContext`

Short-lived context packet for overtakes, defense, starts, restarts, traffic interactions, or issue-management checks.

Contains:
- event trigger information
- local participants
- relevant derived outputs
- relevant environment and tire support values

### Ownership rule

This packet does not own persistent truth.

Only event consequences that are explicitly promoted should write back into hidden dynamic state or relationship state.

---

## `DriverDerivedOutputs`

Owner of the shared derived outputs produced by the driver pass.

### Purpose

Expose the internal outputs that lap simulation, tire logic, wet modifiers, and racecraft events consume.

### Typical categories

Examples:
- `entryExecutionQuality`
- `apexExecutionQuality`
- `exitExecutionQuality`
- `smallMistakeExposureEntry`
- `smallMistakeExposureApex`
- `smallMistakeExposureExit`
- `largeMistakeEscalationRisk`
- `tireStressEntryFront`
- `tireStressApexFront`
- `tireStressExitRear`
- `balanceMismatchTolerance`
- `wetAdaptationReadiness`

### Ownership rule

This object is the owner of shared derived outputs for the current runtime slice.

These values are:
- computed
- consumed
- discarded or telemetry-cached

They are not canonical persistent truth.

### Persistence

Default: not persisted.

Optional exception:
- debug/telemetry traces
- replay systems
- validation harness outputs

---

## Player/team belief containers

These containers are distinct from hidden truth and must never overwrite it.

---

## `DriverBeliefState`

Owner of player/team-visible or player/team-inferred knowledge about the driver.

### Purpose

Represent what the player’s organization believes to be true, with uncertainty.

### Field categories

Examples:
- estimated skill bands
- estimated trait labels
- confidence scores on estimates
- evidence counts
- last observation source
- uncertainty/variance values

### Important rule

A belief field must not reuse the same container as hidden truth, even if it appears structurally similar.

Example:
- `DriverProfileTruth.brakingControlCapacity`
- `DriverBeliefState.estimatedBrakingControl`

These must remain separate and may diverge.

### Ownership sources

This state is updated by:
- scouting systems
- simulator/testing sessions
- race engineering reports
- event observations
- telemetry interpretation if part of the design

### Not owned here

Not stored here:
- actual hidden capacities
- actual confidence level
- actual setup sensitivity

Only beliefs, estimates, and evidence-derived confidence belong here.

---

## `DriverReportHistory`

Optional observability-owned history container.

May store:
- generated reports
- evidence snapshots
- scouting updates
- engineering conclusions

This is useful for auditability and player-facing reporting pipelines, but it is not part of hidden truth.

---

## Ownership matrix

The following matrix locks the canonical owner for each state category.

| State category | Canonical owner | Persistent | Hidden truth | Notes |
|---|---|---:|---:|---|
| Core driving capacities | `DriverProfileTruth` | Yes | Yes | Long-lived driver truth |
| Personality / composure baselines | `DriverProfileTruth` | Yes | Yes | Not player belief |
| Long-lived setup/tire sensitivities | `DriverProfileTruth` | Yes | Yes | Preference/sensitivity layer |
| Confidence | `DriverDynamicState` | Yes | Yes | Temporary evolving truth |
| Morale | `DriverDynamicState` | Yes | Yes | Temporary evolving truth |
| Pressure load/state | `DriverDynamicState` | Yes | Yes | Temporary evolving truth |
| Form | `DriverDynamicState` | Yes | Yes | Optional but same ownership class |
| Car familiarity | `DriverFamiliarityState` | Yes | Yes | Temporary progressive truth |
| Team familiarity | `DriverFamiliarityState` | Yes | Yes | Separate from relationship but related |
| Track familiarity | `DriverFamiliarityState` | Yes | Yes | Per-track progression |
| Engineer / teammate relations | `DriverRelationshipState` | Yes | Yes | Directional, actor-specific |
| Car performance condition | `VehiclePerformanceState` | Yes | Yes | External subsystem-owned |
| Setup balance truth | `SetupBalanceState` | Usually yes | Yes | External subsystem-owned |
| Front axle tire truth | `TireSetState.frontAxle` | Yes | Yes | Mandatory explicit container |
| Rear axle tire truth | `TireSetState.rearAxle` | Yes | Yes | Mandatory explicit container |
| Weather / wetness / visibility truth | `WeatherTrackState` | Session-dependent | Yes | External subsystem-owned |
| Session flags / restart / lap count | `SessionEnvironmentState` | Runtime/session | Yes | External orchestration-owned |
| Overtake attempt packet | `RacecraftEventContext` | No | Runtime only | Event-local only |
| Entry/apex/exit execution outputs | `DriverDerivedOutputs` | No | Internal only | Derived at runtime |
| Tire stress contributions | `DriverDerivedOutputs` | No | Internal only | Emitted to tire subsystem |
| Player estimate of driver skill | `DriverBeliefState` | Yes | No | Belief, not truth |
| Generated reports/evidence | `DriverReportHistory` | Optional | No | Reporting audit trail |

---

## Mutation authority rules

Ownership also defines who may mutate what.

### `DriverProfileTruth`

May be mutated only by:
- profile generation
- explicit progression/aging systems
- special narrative or long-term development systems

Must **not** be mutated by:
- normal lap simulation
- event resolution
- routine weather/tire updates

### `DriverDynamicState`

May be mutated by:
- mental transition rules
- session results
- mistakes and recoveries
- pressure events
- confidence-supporting or confidence-damaging outcomes

Must not be directly mutated by:
- UI/report generation
- tire subsystem
- weather subsystem

### `DriverFamiliarityState`

May be mutated by:
- running laps
- working with a team/car over time
- track exposure
- practice/testing systems

Must not be mutated by:
- single event-local racecraft packets unless the design explicitly routes learning through them

### `DriverRelationshipState`

May be mutated by:
- explicit interaction outcomes
- cooperation/conflict systems
- team decisions
- repeated positive/negative working outcomes

Must not be mutated by:
- generic lap simulation without a defined relationship trigger

### `TireSetState`

May be mutated only by:
- tire subsystem update logic

The driver layer may only influence it indirectly through inputs.

### `WeatherTrackState`

May be mutated only by:
- weather/track environment simulation

### `DriverBeliefState`

May be mutated only by:
- observability/reporting/scouting systems
- evidence interpretation systems

It must never be overwritten by direct reads from hidden truth except where the design intentionally grants exact knowledge.

---

## Hidden truth vs player knowledge separation

This is a mandatory architectural boundary.

### Rule

For every player-observable driver concept, the architecture must support two distinct representations when uncertainty exists:

1. hidden simulation truth
2. player/team belief about that truth

### Example pairs

| Hidden truth | Belief-side representation |
|---|---|
| `DriverProfileTruth.balanceSensitivityBaseline` | `DriverBeliefState.estimatedBalanceSensitivity` |
| `DriverDynamicState.confidenceLevel` | `DriverBeliefState.currentConfidenceRead` or a report-derived mood label |
| `DriverProfileTruth.feedbackClarityBaseline` | `DriverBeliefState.estimatedFeedbackQuality` |
| `DriverFamiliarityState.trackFamiliarity[trackId]` | `DriverBeliefState.estimatedTrackComfort[trackId]` |

### Forbidden pattern

Do **not** use one field with a “visibility flag” to represent both truth and belief. That causes architecture leakage and makes imperfect information hard to maintain correctly.

---

## Permanent vs temporary separation

This is the second mandatory architectural boundary.

### Permanent state

Permanent state answers:
- who is this driver in general?

Container owner:
- `DriverProfileTruth`

### Temporary state

Temporary state answers:
- how is this driver currently performing or feeling?

Container owner:
- `DriverDynamicState`
- `DriverFamiliarityState`
- `DriverRelationshipState`

### Forbidden pattern

Do **not** place temporary values inside permanent profile structures for convenience.

Examples of incorrect design:
- storing `currentConfidence` inside `DriverProfileTruth`
- storing `currentTrackComfort` beside permanent pace capacities with no separation

---

## Actor-specific relationship rules

Relationship state must be modeled so the owning driver can hold different directional states toward different actors.

### Minimum actor targets

The spec requires support for at least:
- one race engineer
- one teammate
- the team as an abstract organization actor

Additional actor types may be added later.

### Directionality examples

Supported cases must include:
- a driver obeys a trusted engineer more readily than an unfamiliar one
- a driver feels supported by the team but distrusts the teammate
- teammate rivalry is strong in one direction and mild in the other

### Storage implication

Relationship state must be keyed by both:
- target actor identity
- relationship channel/type

A flat single “team chemistry” field is insufficient for the full model.

---

## Front / rear tire ownership rules

The spec requires front/rear tire truth to be explicit.

### Mandatory split

`TireSetState` must expose:
- `frontAxle : AxleTireState`
- `rearAxle : AxleTireState`

### Reason

The driver model needs to interface with tires differently by phase:
- entry tends to stress the front axle differently
- apex scrub tends to emphasize lateral tire load characteristics
- exit traction slip tends to stress the rear axle differently

Without explicit front/rear ownership, the driver-to-tire interface becomes ambiguous.

### Driver interaction rule

The driver model owns **demand generation**, not **tire truth**.

Examples:
- entry slip demand -> emitted by derived output layer
- rear traction slip demand -> emitted by derived output layer
- actual front/rear temperature and wear update -> owned by tire subsystem

---

## Derived-only categories

The following categories should default to derived and should not become persisted state without explicit justification.

Examples:
- current clean pace potential by minisector
- current entry execution quality
- current large-error escalation tendency for this corner
- current overtake readiness
- current defense effectiveness in dirty air
- current wet adaptation readiness under visibility loss
- current balance mismatch tolerance at high speed
- current front tire stress contribution for this minisector

This rule protects the architecture from stat sprawl.

---

## Persistence / save-data implications

### Persist by default

Persist these state domains:
- `DriverIdentity`
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverFamiliarityState`
- `DriverRelationshipState`
- `DriverBeliefState` if observability progression is part of the game loop
- optionally `DriverReportHistory` if report history matters to gameplay or auditability

### Do not persist by default

Do not persist these runtime-only domains unless a replay/debug system requires them:
- `DriverDerivationContext`
- `RacecraftEventContext`
- `DriverDerivedOutputs`

### Persist elsewhere, not in driver root

These may be persisted by their own subsystems, but not duplicated under the driver root:
- `TireSetState`
- `VehiclePerformanceState`
- `SetupBalanceState`
- `WeatherTrackState`

---

## Interaction with other subsystems

### Tire subsystem

Consumes:
- driver-generated slip/stress demand

Provides:
- updated front/rear tire truth
- tire support outputs for downstream pace and mistake logic

### Weather subsystem

Provides:
- wetness, visibility, standing water, ambient context

Does not own:
- driver confidence response to wetness

### Mental/personality subsystem

Owns transitions for:
- confidence
- morale
- pressure
- relationship deltas where triggered by human factors

### Racecraft subsystem

Consumes:
- derived outputs
- dynamic state context
- tire/weather/session context

Writes back only:
- explicitly modeled consequences such as confidence shock, pressure spike, or relationship delta

### Observability subsystem

Consumes:
- hidden truth and event evidence via controlled reporting interfaces

Owns:
- `DriverBeliefState`
- report generation artifacts

---

## Tuning hooks

This document does not lock coefficient values, but it does lock where tuning hooks are allowed.

Typical tuning surfaces include:
- decay rates within `DriverDynamicState`
- familiarity growth rates in `DriverFamiliarityState`
- relationship delta magnitudes in `DriverRelationshipState`
- uncertainty update rates in `DriverBeliefState`

Tuning must not violate ownership boundaries by introducing duplicate cached truths.

---

## Open questions

These questions remain intentionally open for later subsystem specs:

1. Should `FormState` remain a dedicated temporary state or be folded into confidence/morale effects?
2. Should `DriverFamiliarityState` be a sibling container or nested under `DriverDynamicState` in the final implementation?
3. How much of engineer-to-driver relationship state should live in the driver system versus a broader staff relationship system?
4. Does the broader game require report-history persistence, or can reporting remain ephemeral?
5. Will a per-wheel tire model later exist internally behind the front/rear contract?

These are implementation-detail choices that must remain compatible with the ownership rules above.

---

## Validation cases

### Case 1 — Hidden truth and belief divergence

Given:
- driver hidden braking capacity is high
- player belief estimate is still mediocre due to weak scouting

Expect:
- both values coexist without collision
- belief updates do not overwrite truth

### Case 2 — Confidence loss after mistake

Given:
- driver makes a large mistake event

Expect:
- confidence delta writes to `DriverDynamicState`
- no mutation occurs in `DriverProfileTruth`

### Case 3 — Tire wear after aggressive exit

Given:
- driver generates high rear traction slip on corner exit

Expect:
- driver layer emits rear stress/slip demand only
- tire subsystem mutates `TireSetState.rearAxle`
- driver root does not store copied rear wear

### Case 4 — Relationship asymmetry

Given:
- driver distrusts engineer after repeated bad calls
- engineer still rates driver highly

Expect:
- asymmetry is representable
- separate directional relationship records exist

### Case 5 — Familiarity progression

Given:
- driver completes many laps with a new car on a known circuit

Expect:
- `carFamiliarity` increases
- track familiarity changes little if already established
- permanent pace capacities remain unchanged

### Case 6 — Event-local data cleanup

Given:
- an overtake attempt resolves

Expect:
- `RacecraftEventContext` is discarded after resolution
- only explicit consequences persist

### Case 7 — No duplicate setup truth

Given:
- car is strongly unstable on high-speed entry

Expect:
- setup instability remains owned by `SetupBalanceState`
- driver derivation consumes it
- no duplicated “current setup instability” truth is written into `DriverDynamicState`

