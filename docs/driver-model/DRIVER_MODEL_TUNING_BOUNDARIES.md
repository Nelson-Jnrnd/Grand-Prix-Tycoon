# Driver Model Tuning Boundaries

## Purpose

Define the canonical boundary between **architecture** and **tuning** for the driver-model implementation stack.

This document exists to prevent a common implementation failure mode: engineers silently hardcoding balancing assumptions, threshold choices, and placeholder coefficients into structural simulation code until the model becomes difficult to calibrate, difficult to inspect, and difficult to evolve.

It locks:
- which parts of the driver model are architectural and must remain code-level structure
- which parts are config-driven and expected to change during balancing
- which formulas are allowed to remain placeholders during first implementation
- which thresholds, ranges, and lookup surfaces should be externalized
- which guardrails may **not** be tuned away because they are core design decisions
- how tuning data should be organized, versioned, and validated without rewriting subsystem ownership

It is the authoritative reference for deciding whether a change belongs in:
- simulation architecture
- subsystem code
- tunable configuration
- validation data
- temporary placeholder logic awaiting calibration

---

## Scope

This document locks:
- architecture vs tuning boundaries across the driver simulation bundle
- externalization rules for coefficients, curves, thresholds, weights, and lookup tables
- the difference between canonical packet structure and tunable numeric behavior
- the definition of placeholder formulas and how they must be labeled
- the rule that implementation may ship with provisional tuning without corrupting architecture
- change-control guidance for future tuning passes
- anti-drift validation expectations related to tuning externalization

---

## Non-scope

This document does **not** lock:
- final balance targets
- the final numerical value of any coefficient
- exact file formats for the broader project config pipeline if not yet decided
- specific tooling for tuning editors, telemetry dashboards, or live reload
- the full statistical calibration workflow against real-world datasets
- the UI/UX of scouting reports or player-visible parameter explanations
- series-specific sporting-rule tuning outside the driver-model boundaries

Those belong to balancing, tools, pipeline, observability, and validation implementation work.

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
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`

This document is upstream of:
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Design intent

The project is intentionally separating two kinds of decisions:

1. **Structural simulation decisions**
   - what subsystems exist
   - who owns which truth
   - the canonical runtime order
   - what packets are exchanged
   - what is persistent vs derived
   - what design guardrails must remain true

2. **Behavior-shaping decisions**
   - how strong a modifier is
   - where thresholds sit
   - how fast transitions accumulate or decay
   - how sensitive event resolution is to local context
   - how much a tire state affects local support

The first category is architecture.
The second category is tuning.

This distinction is critical because the model is still in an implementation-spec phase.
The immediate goal is not “perfect realism” or “perfect balance.”
The immediate goal is a codebase whose behavior can be iterated safely **without** re-opening ownership, packet boundaries, or orchestration rules every time balance changes.

---

## Core architectural rules

### 1. Architecture defines shape; tuning defines behavior within that shape

Architecture decides:
- which records exist
- which fields are authoritative
- which subsystems run in which order
- which subsystem owns write-back rights
- what kind of outputs a subsystem may emit

Tuning decides:
- coefficients
- weights
- response curves
- threshold values
- accumulation / decay rates
- lookup surfaces
- event score conversion strength

A tuning change must not change the canonical shape of the simulation.

### 2. Guardrails are not tunable

The following design decisions are architectural guardrails and may not be removed or functionally bypassed through tuning:
- the model stays **small in stored data, rich in derived behavior**
- wet behavior is implemented as a context/modifier layer, not a stored `wetSkill` stat
- racecraft is implemented as event resolution, not stored generic overtake/defense/traffic/start headline stats
- mental behavior is implemented as temporary state transitions, not a second permanent skill sheet
- tire truth is owned by the tire subsystem and exposed through explicit interfaces
- player knowledge remains distinct from hidden truth
- directional relationships remain directional

No config change may turn the model into a different architecture in disguise.

### 3. Packet semantics are architectural

Field names, ownership meaning, range conventions, and packet responsibility are structural.

Examples:
- `entrySupportFactor` remaining a tire-to-lap runtime output is architectural
- `conditionAdaptationQuality` being a driver-to-tire/runtime concept is architectural
- `confidenceShock` being a signal and not durable truth until processed by the mental layer is architectural

The numerical mapping of those packets to outcomes is tunable.

### 4. Placeholder formulas are allowed, but only behind stable interfaces

During early implementation, some formulas may remain provisional.
That is acceptable only if:
- the authoritative inputs are already correct
- the authoritative outputs are already correct
- the ownership boundary is already correct
- the placeholder is clearly labeled as provisional
- the placeholder can later be replaced without changing save-data shape or subsystem contracts

### 5. Configurability is preferred for balance-sensitive numbers, not for structural branching

A coefficient should be externalized if it is likely to be tuned repeatedly.

A structural branch should stay in code if it is part of the model’s canonical semantics.

Good config candidates:
- decay rates
- threshold values
- weight splits
- curve coefficients
- event score conversion bands
- compound-specific tire coefficients

Bad config candidates:
- whether wet is a stored stat or modifier layer
- whether racecraft is event-driven or continuous stored skill
- whether mental write-backs happen through the mental subsystem
- whether tire truth is split front/rear

---

## Canonical decision test

When deciding whether a parameter or rule belongs in code or config, apply the following test.

### It belongs to architecture/code if changing it would alter:
- ownership of truth
- packet shape
- persistence shape
- orchestration order
- subsystem boundaries
- the model’s stated design philosophy
- player-facing hidden-truth principles

### It belongs to tuning/config if changing it would alter only:
- strength
- sensitivity
- rate
- threshold
- interpolation surface
- scaling curve
- weighting within an already-approved architecture

### It is a placeholder if:
- the interface is correct
- the semantic role is correct
- the numeric mapping is known to be provisional
- replacement is expected in future calibration passes

---

## Boundary by subsystem

## 1. Simulation contract layer

### Architectural
- global vocabulary
- canonical enums such as phase and speed class
- core subsystem split
- persistent vs derived philosophy
- hidden truth vs player knowledge distinction
- definition of capacity, delivery, and mistake

### Tunable
- none in the contract itself except optional future enum-mapping metadata if used for reporting

### Must not be tuned away
- the conceptual meaning of the canonical vocabulary

---

## 2. State ownership layer

### Architectural
- which subsystem owns which truth
- root state containers
- front/rear tire split
- directional relationship structure
- permanent vs temporary vs runtime vs belief separation
- mutation authority rules

### Tunable
- none at the ownership level

### Must not be tuned away
- ownership boundaries themselves

---

## 3. Tire Model V2

### Architectural
- existence of `TireCompoundDefinition`, `AxleTireState`, `TireSetState`
- split between persistent tire truth and runtime outputs
- driver-to-tire interface fields
- tire-to-lap output fields
- per-minisector update ordering
- front axle vs rear axle distinction

### Tunable/config-driven
- compound base coefficients
- temperature response surfaces
- wear accumulation rates
- overheating/cooling response rates
- grip-window penalty curves
- pressure or load sensitivity coefficients if used
- axle response asymmetry coefficients
- how strongly slip demand contributes to degradation or heat
- how strongly condition adaptation mitigates wet penalties or stress

### Allowed placeholders
- provisional temperature-to-support curves
- provisional stress-to-degradation conversion functions
- provisional stability exposure mapping so long as packet semantics stay stable

### Must not be tuned away
- tire state persistence
- tire truth ownership
- driver-to-tire interface existence
- tire-to-lap interface existence

---

## 4. Driver derived outputs layer

### Architectural
- existence and role of shared derived outputs
- packet families for phase execution, mistake exposure, tire interaction, balance interaction, and racecraft base outputs
- requirement that downstream layers consume or modify this layer rather than creating parallel base models

### Tunable/config-driven
- weighting from permanent capacities + temporary state + familiarity + setup mismatch into phase execution outputs
- translation from derived execution state into baseline mistake exposure
- mapping from setup mismatch to tolerance penalties
- normalization curves for output ranges if required

### Allowed placeholders
- provisional aggregation formulas across driver factors
- provisional decomposition between small-mistake tendency and escalation risk

### Must not be tuned away
- the existence of a shared derived layer as the canonical internal runtime packet

---

## 5. Wet weather behavior layer

### Architectural
- wet modeled as a modifier/context layer
- existence of `WeatherGripContext`
- wet-adjusted outputs as runtime derivatives, not permanent truth
- wet-to-tire hooks
- wet-to-mental hooks
- wet-to-racecraft context

### Tunable/config-driven
- phase-specific wet penalties
- sensitivity to standing water
- visibility penalty strength
- off-line punishment coefficients
- drying-line recovery strength
- hydroplane risk thresholds if modeled
- wet confidence-shock signal strengths
- adaptation-quality mitigation curves

### Allowed placeholders
- provisional standing-water aggregation logic
- provisional visibility influence curves
- provisional off-line punishment scaling

### Must not be tuned away
- no stored `wetSkill`
- no parallel wet driver sheet
- wet operating through context/runtime packets rather than permanent mutation

---

## 6. Racecraft event-resolution layer

### Architectural
- racecraft as event-driven resolution
- canonical event types and trigger concepts
- existence of event-local input/output packets
- overtake, defense, start/restart, traffic, and issue-management pipelines
- timing/position/stability/mental-hook consequence categories

### Tunable/config-driven
- trigger thresholds for event eligibility
- score weighting inside event resolution
- conversion of event score to success bands
- space-loss and time-loss magnitudes
- stability-risk amplification in marginal battles
- dirty-air / disturbed-flow severity coefficients if modeled
- restart sensitivity coefficients
- issue-management execution difficulty multipliers

### Allowed placeholders
- provisional event score composition formulas
- provisional tie-break handling formulas
- provisional battle geometry sensitivity curves

### Must not be tuned away
- no persistent generic `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` first-layer stats
- no conversion of racecraft into a continuously-running parallel pace model

---

## 7. Mental state-transition layer

### Architectural
- mental modeled as a state-transition subsystem
- ownership of temporary state and directional relationship write-backs
- hook/signal ingestion from wet, racecraft, results, and management context
- cooperation/obedience as runtime realizations
- cross-session and cross-weekend carryover boundaries

### Tunable/config-driven
- confidence gain/loss rates
- morale drift and recovery rates
- pressure accumulation and decay rates
- resilience damping strength
- relationship delta magnitudes
- signal-to-transition thresholds
- shock saturation curves
- recovery half-life style parameters if used

### Allowed placeholders
- provisional morale aggregation from session summaries
- provisional relationship delta stacking rules
- provisional confidence-collapse rebound logic

### Must not be tuned away
- mental write-backs only through the mental subsystem
- no permanent talent mutation from mental events
- no flattening of directional relationships into symmetric single values

---

## 8. Update-order layer

### Architectural
- cadence categories
- canonical per-minisector pass order
- event-trigger insertion points
- deferred commit boundaries
- write-back timing authority

### Tunable/config-driven
- none for the order itself
- optional batching/performance thresholds may exist in engine code but must preserve semantic equivalence

### Must not be tuned away
- authoritative ordering semantics

---

## Tuning categories

For implementation purposes, tunable data should be grouped by intent rather than by whichever engineer last touched the code.

### Category A — Static definition data
Used for entities whose coefficients are expected to differ by content object.

Examples:
- tire compound parameters
- track wetness response metadata
- series or car-class metadata if later required within the driver model

### Category B — Global model coefficients
Used for normalized coefficients that should apply consistently across all content unless explicitly overridden.

Examples:
- default confidence decay rate
- baseline event-score weighting coefficients
- setup mismatch penalty strength
- generic mistake escalation multipliers

### Category C — Curve / lookup surfaces
Used when behavior is nonlinear and should be inspected or tuned as a shape rather than a single scalar.

Examples:
- temperature-to-support curves
- wetness-to-grip loss curves
- pressure-state-to-execution loss curves
- confidence recovery response curves

### Category D — Threshold sets
Used where state changes or event triggers depend on boundary crossings.

Examples:
- event eligibility thresholds
- confidence state band thresholds
- hydroplane or instability thresholds
- restart aggression eligibility thresholds

### Category E — Placeholder calibration groups
Used only during early implementation when a stable interface exists but a proper calibration pass has not happened yet.

Every placeholder group must be clearly labeled as provisional and must reference the subsystem it affects.

---

## Externalization rules

### Rule 1. Frequently tuned numbers should live outside hardcoded subsystem logic

If a number is expected to change during balancing more than once or twice, it should generally be externalized.

### Rule 2. Curves should be externalized as data, not hidden piecewise code when practical

Nonlinear behavior is often where balancing time is spent.
If practical, keep those curves inspectable.

### Rule 3. Structural condition routing stays in code

Examples:
- the fact that wet processing runs before final tire input assembly
- the fact that mental hooks are processed by the mental subsystem
- the fact that racecraft triggers are evaluated after baseline local pace is resolved

Those are architectural semantics, not tuning knobs.

### Rule 4. Externalization must preserve sane defaults

A config-driven model still needs safe defaults so that incomplete tuning data does not crash or silently corrupt behavior.

### Rule 5. Tunable values must retain explicit units and normalized conventions

Every externalized numeric value must declare or inherit:
- unit or dimensionless convention
- valid range
- default/fallback
- whether higher means more or less of the effect

---

## Placeholder policy

A placeholder formula is acceptable only if it is tagged in one of the following states.

### `PlaceholderStable`
The interface and role are considered final, but the numeric mapping is provisional.

### `PlaceholderNeedsReview`
The interface is likely correct, but the formula is a temporary simplification and should be reviewed during the first dedicated calibration milestone.

### `ExperimentalDoNotBalance`
The formula exists only to complete integration or testing and must not be treated as a balance truth.

### Mandatory placeholder metadata
Any placeholder formula or coefficient group should be traceable with at least:
- subsystem name
- affected outputs
- placeholder state
- expected future replacement scope
- validation cases most at risk

---

## What must remain code-level structure

The following classes of logic are architectural and should remain in code-level implementation rather than being delegated to tuning files.

- ownership routing
- authoritative packet assembly
- update cadence orchestration
- write-back authorization
- persistence boundary definitions
- trigger scheduling semantics
- deferred commit semantics
- signal vs state distinction
- hidden truth vs player belief separation

Config may influence the strength of outcomes, but must not own the control flow that defines model meaning.

---

## What should usually be config-driven

The following classes of values should generally be externalized unless there is a very strong implementation reason not to.

- sensitivity coefficients
- decay / accumulation rates
- threshold values
- band boundaries
- content-specific response surfaces
- coefficient multipliers used repeatedly across scenarios
- nonlinear lookup curves
- calibration defaults for provisional formulas

---

## Save-data implications

Tuning changes should ideally not invalidate save data unless they alter architectural persistence contracts.

### Safe to change without save-schema migration
- coefficients
- curves
- thresholds
- event scoring weights
- decay rates
- wet penalty strengths
- relationship delta magnitudes

### Requires stronger review before change
- adding/removing persistent state fields
- changing authoritative owners of truth
- changing packet semantics that downstream systems serialize against
- changing runtime order in a way that alters deterministic replay expectations

If a change would require rewriting saved truth or replay assumptions, it is probably architectural rather than purely tunable.

---

## Observability implications

Tuning data should remain inspectable internally even if the player never sees it directly.

The engineering-facing observability layer should be able to answer:
- which coefficient group influenced this outcome
- which threshold was crossed
- which curve band applied
- whether a placeholder formula was active
- whether the value came from default config, content override, or temporary fallback

This is required for meaningful balancing later.

---

## Change-control guidance

### Changes that may proceed as tuning-only
- adjusting coefficient values
- replacing a placeholder curve with a calibrated curve while keeping interface and ownership intact
- changing threshold magnitudes
- refining aggregation weights within an existing packet contract

### Changes that require architectural review
- introducing a new stored headline stat to solve a behavior gap
- moving ownership of a truth field to another subsystem
- changing runtime order between major layers
- collapsing a derived layer into permanent state
- replacing event resolution with continuous parallel stat models
- exposing hidden truth directly to the player-belief layer

A useful sanity check:
If the proposed “tuning” change needs a new persistent field, a new owner, or a new subsystem pass, it is not just tuning.

---

## Recommended tuning data organization

The exact file format is project-dependent, but the logical organization should remain stable.

### Suggested logical groupings
- `global/driver_derived_outputs`
- `global/tire_model`
- `global/wet_weather`
- `global/racecraft_events`
- `global/mental_transitions`
- `content/tire_compounds`
- `content/tracks/wet_response`
- `placeholder_registry`

Each grouping should make it obvious whether a value is:
- global default
- content override
- placeholder
- deprecated

---

## Validation cases

The following validation cases exist specifically to protect the architecture/tuning boundary.

### Case 1 — No architecture leak into config
A tuning-file change must not be capable of redefining ownership or runtime pass order.

### Case 2 — No hidden hardcoded balance constants in structural code paths
Critical balance-sensitive coefficients should be traceable to config or clearly-labeled placeholder groups.

### Case 3 — No reintroduction of forbidden stored stats
Validation should fail if tuning or content definitions try to introduce effective first-layer headline stats such as:
- `wetSkill`
- `overtakeSkill`
- `defenseSkill`
- `trafficSkill`
- `startSkill`

### Case 4 — Placeholder formulas are discoverable
Engineering tooling or debug output must reveal when a placeholder formula is currently active.

### Case 5 — Save-data compatibility under tuning-only changes
A pure coefficient or curve change should not require schema migration.

### Case 6 — Equivalent architecture under calibration replacement
Replacing a placeholder formula with a calibrated formula must preserve authoritative inputs, outputs, and write-back ownership.

### Case 7 — Determinism preserved under tuning data changes
For a fixed code version and fixed config snapshot, the runtime behavior must remain deterministic.

---

## Open questions

- What is the preferred project-level file format for tunable curves and coefficient groups?
- Should placeholder metadata live next to each config group or in a central registry only?
- Will the project support live reload of tuning data during simulation testing, or only reload at session start?
- How much of the tuning stack should be visible in internal debug telemetry vs hidden behind higher-level summaries?
- Is there a need for series-level override layers within the driver model, or should those remain outside this stack for now?

---

## Summary rule

When in doubt:
- keep **structure** in code
- keep **strength** in config
- keep **placeholders** behind stable interfaces
- keep **guardrails** non-negotiable

That is the boundary that lets the driver model be implemented now and balanced later without architectural backtracking.
