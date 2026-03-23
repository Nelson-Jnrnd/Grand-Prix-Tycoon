# Driver Simulation Update Order Spec

## Purpose

Define the canonical orchestration order for the driver simulation stack across all runtime cadences.

This document exists to make the already-specified subsystems run as one coherent simulation pipeline instead of a set of individually correct but operationally inconsistent modules.

It locks:
- the canonical runtime order of the driver-model passes
- which data must be available before each pass runs
- which updates occur per minisector, per lap, per session, per weekend, or only on event triggers
- the write-back boundaries between shared derived outputs, wet behavior, tire behavior, racecraft, and mental transitions
- the rule that each subsystem updates only its owned truth while other layers consume emitted packets or request write-backs

It is the authoritative reference for when each driver-related subsystem is evaluated and when its outputs become visible to later passes.

---

## Scope

This document locks:
- orchestration order across all driver-model subsystems already specified
- cadence categories and the minimum required update frequency of each major packet
- preconditions and postconditions for each major simulation pass
- the canonical minisector pipeline
- lap-boundary and session-boundary update rules relevant to the driver model
- event-trigger insertion points for racecraft and mental transition processing
- write-back timing for temporary state, tire truth, and runtime-only packets

---

## Non-scope

This document does **not** lock:
- the global sporting-rule engine for every series
- the full race-state scheduler outside the driver-facing boundaries defined here
- final coefficient values or balancing constants
- full save-file schema for non-driver systems
- UI update timing or telemetry visualization policy
- exact threading / multithreading implementation strategy
- future systems not yet specified such as detailed damage, media pressure, or long-horizon fatigue if they are not already part of the driver-model bundle

Those belong to broader race simulation, technical architecture, performance engineering, observability/UI, and future subsystem specs.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`

This document is upstream of:
- `DRIVER_MODEL_TUNING_BOUNDARIES.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Design intent

The project already locks several strict architectural decisions:
- small stored state, rich derived behavior
- wet as a deterministic modifier/context layer rather than a parallel stored skill model
- racecraft as an event-resolution layer rather than a persistent headline-stat layer
- mental behavior as a state-transition layer rather than a second permanent talent sheet
- tire truth owned by the tire subsystem with explicit driver-to-tire and tire-to-lap interfaces

The orchestration layer exists to preserve those decisions during implementation.

Without a master update-order spec, engineers can accidentally create drift such as:
- racecraft consuming pre-wet rather than wet-adjusted outputs
- mental state mutating shared derived outputs directly instead of emitting owned runtime influence packets
- tire state updating before final driver-to-tire demands are assembled
- confidence or relationship write-backs happening too early or too often
- one pass reading stale packets from a previous minisector or lap

This document prevents that drift by locking **when** each packet becomes authoritative.

---

## Core orchestration rules

### 1. Every pass reads from authoritative upstream owners only

A subsystem may only read:
- canonical truth from the owning subsystem
- runtime packets emitted by previously-completed passes in the same update chain
- persistent state already written back at an earlier cadence boundary

It must not infer ownership by convenience.

### 2. Runtime packets are ephemeral unless explicitly written back

The following categories are normally ephemeral for one update chain unless otherwise stated:
- shared derived outputs
- wet-adjusted outputs
- racecraft event-local outputs
- local stability and timing modifiers
- mental runtime influence outputs

They may be cached for performance, but they do not become durable truth unless the owning subsystem explicitly writes back owned state.

### 3. Later passes may consume outputs, not rewrite upstream ownership

Examples:
- wet may modify runtime driver outputs, but not `DriverProfileTruth`
- racecraft may emit mental hooks, but not directly change `DriverDynamicState`
- mental may produce runtime influence outputs, but not rewrite tire truth
- lap resolution may consume tire support outputs, but not own tire persistence

### 4. Minisector order is canonical

For any simulated minisector, the ordering defined in this document is authoritative.

Implementations may optimize or batch internally, but the observable semantics must remain equivalent.

### 5. Cross-cadence write-backs must be delayed to their defined boundary

Not every output should be written immediately.

Examples:
- local racecraft outcomes may apply instantly to spacing/timing
- confidence shocks may be accumulated as signals during the lap and written through the mental subsystem at the defined trigger boundary
- session morale changes should not be committed every minisector

### 6. The driver-model orchestration must remain deterministic for identical inputs

Given identical authoritative truth and identical context inputs, the same orchestration order must produce the same sequence of intermediate packets and write-backs.

---

## Canonical cadence categories

The following cadence labels are authoritative.

### `StaticLoad`
Loaded once when the relevant simulation scope is entered.

Examples:
- driver profile truth
- long-lived familiarity baselines
- track metadata
- tire compound definitions
- car setup baseline for the run

### `WeekendBoundary`
Runs when entering or leaving a race weekend, or at equivalent championship-event boundaries.

Examples:
- carryover of morale state
- broader relationship persistence
- familiarity progression across the event

### `SessionBoundary`
Runs at session start and session end.

Examples:
- initialize session-local pressure baseline
- finalize session performance summary for mental transitions
- commit session-level relationship delta summaries if applicable

### `LapBoundary`
Runs once at lap start and/or lap end.

Examples:
- assemble lap context
- clear lap-local accumulators
- evaluate lap summary signals
- apply lap-level tire degradation accumulation outputs if modeled that way

### `SectorBoundary`
Optional aggregation boundary used only if a system needs sector-local summaries.

This cadence may exist for reporting or some mid-lap orchestration helpers, but it must not replace minisector authority.

### `MinisectorStep`
The primary local runtime cadence for pace, tire interaction, wet interaction, and racecraft trigger checks.

### `EventTrigger`
Runs only when a specific event condition becomes true.

Examples:
- overtake attempt
- restart phase onset
- issue-management intervention need
- meaningful mistake or outcome shock causing a mental transition trigger

### `DeferredCommit`
A write-back boundary where accumulated signals are converted into owned persistent temporary truth.

Used especially for:
- mental state transitions
- relationship deltas
- session summaries

---

## Canonical subsystem cadence map

### Driver profile truth
- Read at `StaticLoad`
- Read-only during race/session runtime
- Never written by the orchestration described here

### Driver dynamic state
- Read at lap start and minisector start when needed
- May emit runtime influence products during the chain
- May only be mutated by the mental subsystem on allowed triggers / boundaries

### Relationship state
- Read when cooperation/obedience or contextual trust matters
- Mutated only by the mental subsystem on defined event/session/weekend triggers

### Shared derived outputs
- Recomputed at `MinisectorStep`
- Recomputed again whenever a fresh local context must be evaluated after a meaningful event boundary
- Not persistent truth

### Wet-weather outputs
- Recomputed at `MinisectorStep`
- May also be recomputed when weather state changes intra-lap or on event-local off-line excursions
- Not persistent truth

### Tire truth
- Updated at `MinisectorStep`
- Persisted by the tire subsystem immediately after the tire update pass
- Read again by later minisectors and future laps

### Racecraft outputs
- Evaluated only at `EventTrigger`
- Local consequences may apply immediately to timing / spacing / stability context
- Mental consequences emitted as hooks and not directly persisted by racecraft

### Mental transitions
- May run on:
  - selected `EventTrigger` points
  - `LapBoundary`
  - `SessionBoundary`
  - `WeekendBoundary`
- Must respect ownership and update only `DriverDynamicState` and `DriverRelationshipState`

---

## Canonical top-level flow by scope

## 1. Weekend initialization flow

When entering a weekend, the orchestration must:
1. load authoritative persistent truth
2. load cross-weekend carryover state
3. initialize event-specific familiarity and expectation context
4. initialize session-independent relationship snapshots used during the weekend
5. reset runtime-only packets and transient caches

### Weekend-start required inputs
- `DriverProfileTruth`
- carried `DriverDynamicState`
- carried `DriverRelationshipState`
- team / engineer assignment context
- track identity and weekend structure
- baseline weather forecast context if available

### Weekend-start outputs
- valid hidden-truth weekend state
- initialized familiarity and expectation context
- cleared runtime caches

---

## 2. Session start flow

At session start, the orchestration must:
1. load session context
2. instantiate session-local runtime containers
3. derive or initialize session pressure baseline
4. attach active vehicle/setup state and active tire set state
5. clear lap-local and event-local accumulators

### Session-start required inputs
- weekend state
- session type and conditions
- active car/setup truth
- active tire-set truth
- active weather/track truth

### Session-start outputs
- valid `SessionContext`
- session-local mental baseline
- active tire set binding
- clean runtime accumulators for lap/event processing

---

## 3. Lap start flow

At lap start, the orchestration must:
1. create `LapContext`
2. snapshot the active driver dynamic state needed for lap-local derivation
3. bind current vehicle, tire, and weather truth
4. clear lap-local event summaries and mental signal accumulators
5. prepare minisector iteration order

### Lap-start outputs
- authoritative lap-local context packet
- cleared lap-local accumulators
- valid first-minisector preconditions

---

## 4. Minisector runtime pipeline

This is the canonical local execution order.

### Step A — Load authoritative local context

Load the current minisector-local authoritative truth and context:
- current `MinisectorContext`
- current `DriverProfileTruth`
- current `DriverDynamicState`
- current vehicle/setup truth
- current tire truth from `TireSetState`
- current weather/track truth
- current lap and race order context where relevant

#### Output of Step A
A fully assembled local input basis for derivation.

---

### Step B — Build base shared derived outputs

Run the shared driver derivation pass using the authoritative local context.

This produces the canonical non-wet-adjusted local packet, including at minimum:
- phase execution outputs
- mistake exposure outputs
- tire interaction outputs
- balance interaction outputs
- racecraft-base outputs

#### Rules
- this pass consumes truth and current context only
- it must not yet apply wet-context modifications
- it must not yet mutate tire truth
- it must not yet resolve racecraft events

#### Output of Step B
`DriverDerivedOutputs`

---

### Step C — Apply mental runtime influence where required

If the implementation materializes mental runtime influence as a distinct packet before final wet adjustment, fold the currently active mental runtime influence products into the base derived outputs here.

This step exists only if the mental implementation uses an explicit runtime influence packet rather than having those influences already represented inside the dynamic-state inputs consumed by Step B.

#### Rules
- this step may affect realization-oriented runtime outputs
- it must not rewrite `DriverProfileTruth`
- it must not persist state by itself

#### Output of Step C
An updated shared runtime packet still considered the canonical pre-wet driver output basis.

---

### Step D — Resolve wet-weather modifier layer

Run the wet-weather behavior pass using:
- authoritative weather/track truth
- current tire truth if needed by wet context assembly
- pre-wet derived outputs from Steps B/C
- current session/lap/minisector context

This produces:
- `WeatherGripContext`
- wet-adjusted driver outputs
- wet-to-tire interface outputs
- wet-to-mental hooks
- wet-to-racecraft context

#### Rules
- wet modifies runtime outputs, not stored driver talent
- wet must finish before final tire-input assembly
- wet may emit hooks/signals but does not own mental persistence

#### Output of Step D
`WetWeatherBehaviorOutput`

---

### Step E — Assemble final tire model input

Assemble the canonical `TireModelInput` from:
- authoritative current tire truth
- driver-to-tire interaction demands from the current runtime packet
- wet-to-tire interface outputs if present
- current vehicle/setup/load context
- current track/weather truth

This is the first point where the final current-minisector slip and stress demands are considered authoritative for tire updating.

#### Rules
- no later pass may retroactively change the tire demand for the already-resolved minisector
- driver intent, wet context, and current state must already be incorporated here

#### Output of Step E
`TireModelInput`

---

### Step F — Update tire subsystem

Run Tire Model V2 using the assembled `TireModelInput`.

This updates owned tire truth and returns the current minisector tire-side support outputs.

The tire layer returns at minimum:
- updated `TireSetState`
- `TireModelOutput`
- phase support factors
- stability exposure factor
- thermal / wear / condition outputs as defined by the tire spec

#### Rules
- tire truth becomes authoritative immediately after this pass
- later local resolution for this minisector may consume tire outputs from this update
- the next minisector must see the updated tire truth

#### Output of Step F
Updated tire truth + `TireModelOutput`

---

### Step G — Resolve local pace and baseline mistake exposure

Resolve the non-racecraft local pace realization for the minisector using:
- wet-adjusted driver outputs
- current tire support outputs
- current setup/vehicle context
- current event-local constraints if any exist before a dedicated racecraft event

This stage produces the baseline local result for the minisector before optional event-resolution overrides or consequences are applied.

Typical products include:
- realized local timing contribution
- local delivery loss realization
- baseline small-mistake result if sampled here
- large-mistake escalation exposure if sampled here
- local stability status for later event gating

#### Rules
- if mistake checks are sampled here, their resulting signals may feed racecraft trigger viability and mental hooks
- this stage is still not the racecraft layer

#### Output of Step G
Baseline minisector resolution packet

---

### Step H — Evaluate racecraft trigger gates

Using the local state after baseline pace/tire/wet resolution, evaluate whether any racecraft event may trigger at this minisector.

This gate may consume:
- local spacing and geometry
- local comparative pace opportunity
- local stability status
- current attack/defense intent
- restart/start context
- traffic context
- issue-management need context

#### Rules
- no racecraft event should be resolved unless preconditions defined in the racecraft spec are satisfied
- multiple racecraft triggers must be arbitrated deterministically according to broader race-sim rules

#### Output of Step H
Zero or one authoritative event-resolution call, unless the broader simulation explicitly supports multiple ordered event passes for the same local step

---

### Step I — Resolve racecraft event if triggered

If Step H authorizes an event, run `RACECRAFT_EVENT_RESOLUTION_SPEC.md` using:
- shared/wet-adjusted runtime outputs
- tire support outputs
- current local geometry
- current race order and intent context
- current stability / issue context

Racecraft may return:
- timing consequences
- spacing / position consequences
- stability / mistake exposure consequences
- mental hooks

#### Rules
- racecraft applies only event-local consequences it owns
- racecraft does not directly persist confidence, morale, pressure, or relationships
- racecraft may request immediate race-state changes through the broader orchestration layer

#### Output of Step I
Optional `RacecraftEventResolutionOutput`

---

### Step J — Apply immediate local consequences

Apply local consequences from baseline resolution and optional racecraft resolution to the authoritative broader simulation state where appropriate.

Examples:
- minisector timing contribution
- local spacing change
- position swap request/result if confirmed by the broader race-state system
- local off-line state for the following minisector
- local issue-management status

#### Rules
- only immediate local consequences are applied here
- mental persistence remains deferred to the mental subsystem

---

### Step K — Emit and process mental transition triggers

Collect mental hooks/signals generated by:
- wet uncertainty or off-line punishment
- local mistakes or recoveries
- racecraft outcomes
- issue-management stress
- extraordinary local success/failure

Then run the mental subsystem **only if** an allowed trigger boundary is reached.

Allowed immediate cases include:
- major error shock
- major overtake/defense/start outcome shock if the mental spec says it is immediate
- acute issue-management stress event

Otherwise, accumulate the signals for the later lap/session boundary commit.

#### Rules
- wet and racecraft emit hooks only
- mental owns conversion into persistent temporary truth
- implementations must avoid over-updating confidence every single trivial minisector

#### Output of Step K
Either:
- deferred mental signals only, or
- updated `DriverDynamicState` / `DriverRelationshipState` through mental transition ownership

---

### Step L — Finalize minisector

Finalize the local step by:
- clearing expired runtime-only packets
- preserving only allowed carry-forward local context
- advancing the iterator to the next minisector

Carry-forward examples may include:
- updated tire truth
- off-line state
- battle continuation state
- local instability continuation flag if modeled
- accumulated mental signals waiting for later commit

---

## 5. Sector boundary flow

If the implementation uses sectors as aggregation boundaries, the sector boundary may:
- aggregate minisector timing contributions
- summarize local error counts
- summarize battle continuation state
- emit non-authoritative telemetry/report packets

It must not replace the authoritative minisector pipeline.

Sector boundary is optional and primarily organizational.

---

## 6. Lap end flow

At lap end, the orchestration must:
1. finalize lap timing and local event summaries
2. run any deferred lap-boundary mental transition processing
3. commit lap-summary updates that belong to owned subsystems
4. prepare persistent context for the next lap

### Lap-end typical mental processing inputs
- mistake summary
- recovery summary
- battle success/failure summary
- issue-management summary
- consistency summary if used
- expectation-vs-outcome summary if used by confidence

### Lap-end write-back rules
- tire truth is already authoritative from minisector updates
- confidence/pressure shocks accumulated during the lap may now be converted into `DriverDynamicState`
- relationship changes should usually remain deferred unless a meaningful interaction threshold was reached

---

## 7. Session end flow

At session end, the orchestration must:
1. finalize session performance summary
2. run session-boundary mental transition processing
3. write back session-level confidence/morale/pressure changes
4. write back relationship deltas if the session generated meaningful interactions
5. archive observability-relevant evidence for the separate reporting layer

### Session-end design rule
Session-end processing is where broader interpretation happens.

Examples:
- confidence boost after outperforming expectation
- morale drop after repeated errors and poor outcome
- engineer/driver trust improvement after successful adaptation execution

These should not all be forced into lap-level updates.

---

## 8. Weekend end flow

At weekend end, the orchestration must:
1. finalize weekend summaries
2. run weekend-boundary mental carryover processing
3. persist the long-lived temporary states that survive into the next event
4. discard runtime-only packets and stale event-local caches

### Weekend-end write-back examples
- morale carryover
- broader confidence trend carryover
- relationship carryover
- familiarity progression carryover if owned outside the mental subsystem

---

## Event-trigger insertion rules

## 1. Racecraft trigger insertion point

Racecraft trigger evaluation occurs **after**:
- shared derivation
- mental-runtime folding if present
- wet adjustment
- tire update
- baseline local pace/stability resolution

This ensures racecraft sees the current realized opportunity and risk context.

## 2. Immediate mental trigger insertion point

Immediate mental triggers occur **after** local outcome truth exists.

Therefore they may happen after:
- a major mistake result
- a major racecraft result
- a severe issue-management stress event

They must not fire on hypothetical pre-outcome context.

## 3. Deferred mental processing insertion points

Deferred mental processing occurs at:
- lap end
- session end
- weekend end

This is the default path for most low- and medium-significance signals.

---

## Ordering rules between specified subsystems

### Shared derived outputs vs wet
Shared derived outputs are produced first.
Wet then adjusts them.

### Wet vs tire
Wet must complete before final tire input assembly.

### Tire vs racecraft
Tire update must complete before racecraft event resolution, because racecraft needs current support/stability context for the same local step.

### Racecraft vs mental
Racecraft may emit mental hooks, but mental owns state persistence.

### Mental vs next minisector derivation
If a mental transition is committed immediately at an event trigger, the next minisector may read the updated `DriverDynamicState`.

If it is deferred, the next minisector still reads the old persisted dynamic state plus any runtime influence packet already active by architecture.

---

## Write-back matrix

| Product / state | Owner | Produced at | Becomes authoritative at | Persistence |
|---|---|---:|---:|---|
| `DriverDerivedOutputs` | Driver derivation layer | Minisector | Immediately for downstream same-step reads | Runtime only |
| Wet-adjusted runtime outputs | Wet layer | Minisector | Immediately for downstream same-step reads | Runtime only |
| `TireModelOutput` | Tire subsystem | Minisector | Immediately after tire update | Runtime only + paired with updated tire truth |
| `TireSetState` | Tire subsystem | Minisector | Immediately after tire update | Persistent hidden truth |
| `RacecraftEventResolutionOutput` | Racecraft layer | Event trigger | Immediately for local consequence application | Runtime only |
| Mental hooks/signals | Wet / racecraft / local resolution / broader sim | Event or lap | When consumed by mental layer | Runtime only unless converted |
| `DriverDynamicState` updates | Mental subsystem | Event / lap / session / weekend | On mental commit boundary | Persistent temporary hidden truth |
| `DriverRelationshipState` updates | Mental subsystem | Event / session / weekend | On mental commit boundary | Persistent temporary hidden truth |

---

## Persistence / save-data implications

The orchestration layer itself should not become a save-data owner.

However it must preserve the distinction between:
- durable hidden truth
- durable temporary truth
- runtime-only packets
- deferred accumulators that must survive a paused/resumed simulation if the lap/session is resumable

### Minimum persistence implication
If the simulation supports mid-session save/resume, the following must be serializable or reconstructable without semantic drift:
- current `DriverDynamicState`
- current `DriverRelationshipState`
- current `TireSetState`
- current session/lap/minisector position in the iterator
- unresolved deferred mental signal accumulators
- battle continuation / off-line continuation state if active

---

## Tuning hooks

This document does not lock final numbers, but the following areas are expected to be tunable through config/data rather than orchestration rewrites:
- whether certain mental triggers commit immediately or defer to lap end
- thresholds for racecraft trigger eligibility
- weighting of lap-end vs session-end mental summaries
- minimum significance threshold for relationship delta commits
- optional use of sector-boundary summaries
- whether some confidence effects are represented as runtime influence packets before full state commits

The orchestration order itself is **not** a tuning hook.

---

## Open questions

The following items may later need tighter architectural decisions, but this spec keeps the current boundaries safe:
- whether baseline small-mistake sampling should occur fully in Step G or be split between Step G and certain racecraft events
- whether immediate mental commits should be allowed for all large mistakes or only for a subset of severe outcome classes
- how much sector-boundary aggregation is useful versus unnecessary complexity
- whether some strategic instruction changes may inject runtime influence packets intra-lap without waiting for lap end
- how resumable mid-lap saves should store or reconstruct volatile comparison context for ongoing battles

These questions affect detailed implementation choices, but they do not change the canonical subsystem ordering locked here.

---

## Validation cases

The following validation cases must pass for an implementation to comply with this orchestration spec.

### 1. Wet-before-tire validation
Given a wet-context modifier that increases exit slip demand, the same minisector tire input must reflect the wet-adjusted demand before tire update.

### 2. Tire-before-racecraft validation
A same-step overtake attempt must consume the tire support/stability output produced by the current minisector tire update, not the previous minisector output.

### 3. Racecraft-no-direct-mental-write validation
A racecraft event may emit mental hooks, but `DriverDynamicState` must remain unchanged until the mental subsystem consumes those hooks at an allowed trigger boundary.

### 4. Immediate mental-commit validation
If a severe event is configured for immediate mental transition, the next minisector must read the updated dynamic state.

### 5. Deferred mental-commit validation
If a moderate event is configured for lap-end commit only, the next minisector must not see a persisted confidence change yet.

### 6. Tire-persistence validation
Tire truth updated in one minisector must be the authoritative tire truth read by the next minisector and the next lap.

### 7. Shared-derived-output refresh validation
Shared derived outputs must be recomputed for each minisector from current truth and context rather than reused unchanged across the lap.

### 8. No parallel ownership validation
No subsystem other than the tire layer may persist tire truth; no subsystem other than the mental layer may persist dynamic/relationship state.

### 9. Deterministic-order validation
For a fixed seed and identical authoritative inputs, the same sequence of minisector/event/lap updates must produce identical outputs and write-backs.

### 10. Cross-cadence carryover validation
Session-end and weekend-end write-backs must survive into the next session/weekend exactly through the owning hidden-truth containers rather than through stale runtime packets.

---

## Summary

The canonical driver-model update order is:
1. load authoritative local truth and context
2. derive shared driver outputs
3. fold in mental runtime influence if the architecture materializes it separately
4. resolve wet-context modifiers
5. assemble final tire model input
6. update tire truth and obtain tire support outputs
7. resolve baseline local pace and mistake exposure
8. evaluate racecraft trigger gates
9. resolve racecraft event if triggered
10. apply immediate local consequences
11. emit/process mental transition triggers at allowed boundaries
12. finalize the minisector and carry forward only allowed state

At higher boundaries:
- laps aggregate and commit deferred lap-local mental effects
- sessions aggregate and commit broader confidence/morale/relationship consequences
- weekends carry forward only durable temporary truth and discard runtime packets

That ordering is the canonical orchestration contract for the current driver-model implementation bundle.
