# Driver Model Validation Plan

## Purpose

Define the canonical validation scaffolding for the driver-model implementation stack.

This document does **not** attempt to prove that the model is already balanced or realistic.
Its purpose is to make the implementation safe to build, safe to refactor, and safe to tune by defining:
- what kinds of tests must exist
- what invariants must hold across subsystems
- what scenario matrices must be exercised deterministically
- what non-regression checks must protect the locked architectural guardrails
- what observability and instrumentation the validation harness requires
- what constitutes “implementation-ready confidence” before wider balancing begins

It is the authoritative reference for validating the architecture already locked in the simulation contract, ownership spec, tire spec, wet spec, racecraft spec, mental spec, update-order spec, tuning-boundary spec, and observability/reporting spec.

---

## Scope

This document locks:
- the validation philosophy for the full driver-model stack
- the required categories of tests
- the canonical layer-by-layer validation surfaces
- deterministic scenario-test expectations
- architectural non-regression checks
- subsystem contract validation expectations
- cross-layer integration validation expectations
- observability/reporting validation expectations
- save/persistence validation expectations relevant to the driver model
- minimum instrumentation requirements for simulation replay and failure diagnosis

---

## Non-scope

This document does **not** lock:
- final balance values
- final real-world calibration targets
- esports-grade competitive fairness criteria
- final telemetry UI tooling
- exact CI tooling or test-runner framework choices
- statistical model-fitting workflows against historical motorsport datasets
- the broader project’s end-to-end gameplay validation outside the driver-model scope

Those belong to balancing, production pipeline, tools, and broader gameplay validation work.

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
- `DRIVER_MODEL_TUNING_BOUNDARIES.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`

This document is downstream of the full implementation-spec bundle and is intended to be the final validation contract before implementation work decomposes into engineering tasks.

---

## Validation philosophy

The validation strategy is built around five principles.

### 1. Validate architecture first, tuning later

A model can be numerically plausible while still being architecturally wrong.
Therefore the first validation priority is:
- ownership correctness
- packet correctness
- cadence correctness
- write-back correctness
- guardrail preservation

Only after those are stable should balancing and realism become the dominant concern.

### 2. Prefer deterministic scenarios for subsystem validation

Every core layer must be testable in deterministic harnesses with explicitly controlled inputs.
Randomness, sampling noise, and emergent race situations are valuable later, but they must not be the first or only way to discover architectural defects.

### 3. Validate both local correctness and cross-layer coherence

Each layer must be validated in isolation **and** in integrated flows.
For example:
- the tire model must be correct on its own
- the wet layer must be correct on its own
- the combination of shared derived outputs + wet modifiers + tire update order must also be correct

### 4. Protect design guardrails explicitly

The architecture contains intentional guardrails:
- no stored `wetSkill`
- no stored generic overtake/defense/start/traffic racecraft stats
- no second permanent mental skill sheet
- no direct leak from hidden truth to player reports
- no authority inversion across subsystem ownership

These are not documentation niceties.
They must be backed by automated non-regression tests.

### 5. Make failures diagnosable

A failed test must produce enough structured trace information to identify:
- which cadence boundary failed
- which packet was wrong
- which subsystem wrote or consumed the wrong value
- whether the issue was structural, tuning-related, or due to stale persistence

Validation without diagnosability will slow implementation and encourage accidental redesign.

---

## Required validation layers

The driver-model stack must be validated at five layers.

### Layer A — Static contract validation
Checks that code and config still conform to the locked packet shapes, enums, ownership boundaries, and range conventions.

### Layer B — Deterministic subsystem validation
Checks that each subsystem behaves correctly when isolated behind controlled inputs.

### Layer C — Cross-layer integration validation
Checks that adjacent subsystems interact in the correct order and through the correct authoritative packets.

### Layer D — Scenario regression validation
Checks that important gameplay-relevant situations remain behaviorally coherent over time as implementation evolves.

### Layer E — Architectural non-regression validation
Checks that future refactors or tuning changes do not silently violate the project’s design guardrails.

---

## Validation artifact categories

The validation plan expects the implementation to provide at least the following artifact classes.

### 1. Contract tests
Tests for packet shape, enum values, field presence, authority rules, and range conventions.

### 2. Deterministic scenario tests
Fixed-input simulations with reproducible expected outputs or bounded expected envelopes.

### 3. Integration tests
Short deterministic pipelines spanning multiple subsystems.

### 4. Replay tests
Recorded simulation traces re-run to ensure stable behavior across refactors.

### 5. Snapshot / golden-master tests
Approved textual or structured summaries of known scenarios, used carefully for high-value flows where output shape and event order matter.

### 6. Property / invariant tests
Tests that check broad truth conditions rather than exact numeric answers.
Examples:
- a subsystem never writes to state it does not own
- belief certainty never increases without new evidence
- wet context never creates a hidden stored `wetSkill`

### 7. Persistence tests
Save/load and cross-session continuity tests for owned state.

---

## Minimum validation harness requirements

The implementation must expose a test harness capable of:
- constructing canonical input packets without UI dependencies
- forcing a chosen cadence boundary
- running one minisector, one sector, one lap, one session slice, or one event pipeline deterministically
- seeding any stochastic components explicitly
- collecting structured trace packets before and after each subsystem step
- comparing actual outputs against either exact expected values, bounded envelopes, or invariant assertions

The harness must be able to run:
- isolated subsystem tests
- integrated pipeline tests
- save/load roundtrip tests
- observability/report generation tests

The harness should not require the full game loop, full AI stack, or UI state to validate the driver-model layers.

---

## Canonical validation matrix by subsystem

## 1. Simulation contract validation

### Goal
Validate that the canonical vocabulary and structural assumptions remain intact.

### Required checks
- phase enum values exist and are stable
- speed-class enum values exist and are stable
- canonical subsystem boundaries remain distinct
- hidden truth vs player belief remains structurally separated
- “capacity”, “delivery”, and “mistake” retain their locked meanings at the code-contract level
- persistent vs derived philosophy is still reflected in authoritative state containers

### Failure examples
- a refactor merges belief state into driver truth
- a new permanent skill is introduced that duplicates derived racecraft behavior
- a system writes direct player-facing reports from hidden truth packets

---

## 2. State ownership validation

### Goal
Validate that truth ownership and mutation rights remain correct.

### Required checks
- `DriverProfileTruth` is only mutated at allowed progression/update points
- `DriverDynamicState` is only mutated by the mental/state-transition authority at allowed boundaries
- `DriverRelationshipState` remains directional and actor-specific
- tire truth is only mutated by the tire subsystem
- external truth owned by setup/car/weather remains external
- belief/reporting state does not rewrite hidden truth
- front/rear tire split remains present and authoritative

### Required invariant tests
- no subsystem writes to a field outside its declared ownership
- no event layer writes directly into permanent truth
- no observability/reporting function writes back into simulation truth

### Failure examples
- wet layer modifying permanent driver talent
- racecraft event directly adjusting profile-level talent
- scouting result directly rewriting hidden driver truth rather than player belief

---

## 3. Tire Model V2 validation

### Goal
Validate the tire subsystem’s state progression, interfaces, and outputs.

### Required deterministic tests
- clean baseline dry minisector update with nominal temperatures and no major stress
- repeated high-slip entry scenario increases wear/heat/stability exposure in expected direction
- repeated apex scrub scenario disproportionately stresses the correct tire-support pathway
- repeated traction-slip exit scenario affects exit support and degradation in expected direction
- condition adaptation quality reduces stress generation relative to poor adaptation in the same context
- preservation intent reduces local stress generation at the cost of local support/delivery where applicable
- front/rear asymmetry is preserved when input demand differs by axle

### Required contract checks
- all tire packets exist with locked field semantics
- persistent vs derived tire fields remain correctly separated
- per-minisector update order matches the tire spec
- tire outputs returned to the lap model use authoritative post-update truth

### Required regression tests
- thermal runaway scenario remains bounded by explicit rules and does not create impossible states
- stale/invalid ranges are rejected or clamped in a controlled way
- compound-specific coefficients are applied through config, not structural branching hacks

### Failure examples
- `entrySupportFactor` computed from pre-update truth when the spec requires post-update truth
- adaptation quality ignored entirely in wet conditions
- front/rear state accidentally collapsed into one aggregate tire state

---

## 4. Shared derived outputs validation

### Goal
Validate the canonical runtime packet consumed by downstream layers.

### Required deterministic tests
- phase execution outputs change in the expected direction when relevant profile/context inputs change
- mistake exposure outputs separate small-exposure vs large-escalation semantics
- tire interaction outputs remain runtime-derived and not persisted
- balance mismatch tolerance responds to mismatch context rather than creating stored hidden stats
- racecraft base outputs are derivable from canonical truth/context rather than new permanent ratings

### Required invariant tests
- no downstream layer invents a parallel authoritative runtime packet replacing this one
- shared derived outputs are recomputed at allowed cadence boundaries rather than persisted as truth

### Failure examples
- mental layer bypasses shared outputs and writes directly into racecraft event resolution packets as a new authority layer
- wet layer computes an incompatible alternative execution packet instead of modifying the canonical one

---

## 5. Wet/weather behavior validation

### Goal
Validate wet behavior as a modifier/context layer rather than a stored-skill layer.

### Required deterministic tests
- dry baseline and wet baseline differ in expected phase penalties under identical driver truth
- standing water increases mistake exposure and/or support loss in the expected direction
- visibility reduction influences wet mental/risk hooks where specified
- drying-line advantage behaves differently on-line vs off-line
- poor adaptation in wet conditions worsens slip/stress generation relative to good adaptation
- wet-to-tire interface outputs alter tire load/stress/support pathways as specified

### Required architectural regression tests
- no stored `wetSkill` field exists in hidden truth or derived persistent containers
- wet layer does not modify permanent truth
- wet layer runs before final tire-input assembly in the orchestration pipeline

### Comparative scenario tests
- same driver, same car, same setup, same track, dry vs damp vs wet vs standing-water conditions
- same wet conditions, good vs poor adaptation quality
- same wet conditions, racing line vs off-line battle path

### Failure examples
- wet penalty implemented as a hidden permanent driver attribute
- wet layer applied after tire truth update when the spec requires pre-tire modification
- confidence penalties written directly instead of emitted as hooks/signals

---

## 6. Racecraft event-resolution validation

### Goal
Validate racecraft as event-driven resolution consuming local context and shared outputs.

### Required deterministic tests
- overtake attempt pipeline executes only when trigger preconditions are met
- defense pipeline consumes local geometry and timing context rather than generic permanent defense stats
- start/restart events use the correct trigger points and event-local context
- traffic interaction affects timing/stability in bounded, explainable ways
- issue-management event hooks produce event-local consequences without mutating permanent truth

### Required invariant tests
- no stored `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` exists as a first-layer authority
- racecraft events do not function as continuous pace modifiers outside trigger windows
- event outputs remain event-local consequences and hooks, not hidden truth rewrites

### Scenario regression tests
- attacker advantage vs defender advantage cases
- dirty-air / traffic compression cases
- wet overtake vs dry overtake comparison
- start grid launch cases with varying pressure states
- restart bunching cases
- issue-management cases under calm vs pressured mental states

### Failure examples
- an overtake outcome is decided from a generic stored “overtake” rating
- traffic interaction silently becomes a persistent pace modifier layer
- racecraft events trigger outside the allowed orchestration insertion points

---

## 7. Mental state-transition validation

### Goal
Validate confidence, morale, pressure, recovery, and directional relationships as temporary state transitions.

### Required deterministic tests
- positive performance sequence increases confidence within bounded rules
- negative shock sequence increases pressure and can reduce confidence/morale according to transition rules
- recovery over allowed boundaries reduces acute pressure where specified
- cooperation/obedience runtime realization changes when directional relationship inputs change
- teammate/team/engineer relationship updates remain directional and actor-specific
- cross-session and cross-weekend carryover follows the specified persistence logic

### Required architectural regression tests
- no second permanent mental skill sheet is introduced
- wet and racecraft only emit hooks/signals and do not directly mutate final mental truth outside allowed mental authority
- confidence, morale, and pressure remain distinct state concepts

### Scenario regression tests
- confidence collapse and staged recovery
- repeated team friction reducing cooperation without rewriting permanent talent
- high-pressure qualifying failure followed by later rebound
- pressure-sensitive racecraft event outcomes with stable underlying talent

### Failure examples
- morale update directly altering permanent execution talent
- engineer relation accidentally stored as non-directional shared scalar
- event layer directly writing pressure state outside the mental transition authority

---

## 8. Update-order validation

### Goal
Validate the canonical runtime order and boundary semantics.

### Required deterministic pipeline tests
- full minisector step trace verifies locked order:
  1. load local truth/context
  2. derive shared outputs
  3. fold mental runtime influence if materialized separately
  4. resolve wet layer
  5. assemble final tire input
  6. update tire truth
  7. resolve baseline local pace/mistake exposure
  8. evaluate racecraft triggers
  9. resolve racecraft if triggered
  10. apply immediate local consequences
  11. emit/process mental triggers at allowed boundaries
  12. finalize minisector
- lap boundary write-backs occur only at allowed cadence points
- session and weekend boundary transitions occur in the correct authority order
- deferred mental commits happen only when specified

### Required invariant tests
- no subsystem is executed twice in one cadence boundary unless explicitly allowed
- no downstream subsystem reads a packet before its authoritative producer has run
- no write-back occurs earlier than the spec allows

### Failure examples
- racecraft event evaluating against stale pre-wet outputs
- tire update running after pace resolution
- mental transition commit firing before event-local hooks are emitted

---

## 9. Tuning-boundary validation

### Goal
Validate that configuration changes do not mutate architecture.

### Required checks
- configurable coefficients are loaded externally where designated
- structural packet shape does not depend on tuning files
- placeholder formulas are labeled and remain behind stable interfaces
- config changes cannot enable forbidden stored-skill substitutions

### Required architectural non-regression tests
- removing or altering tuning data cannot create a fallback path that rewrites subsystem ownership
- no config option can convert wet behavior into stored `wetSkill`
- no config option can convert racecraft into stored generic event ratings
- no config option can convert mental transitions into permanent skill truth

### Failure examples
- a tuning file introduces a “useStoredWetSkill” branch
- a missing config file causes a subsystem to bypass the canonical packet interface

---

## 10. Observability and reporting validation

### Goal
Validate the separation of hidden truth, player belief, evidence, and report output.

### Required deterministic tests
- new evidence updates belief in the correct domain scope
- stale evidence decays in influence or freshness confidence where specified
- contradictory evidence is handled according to the belief rules
- report output wording reflects confidence and provenance rather than hidden truth certainty
- visibility gates prevent unavailable domains from appearing in reports
- scouting/testing/wet-session/racecraft-related evidence is recorded with correct source tagging

### Required invariant tests
- reporting output never reads hidden truth directly for player-facing claims
- evidence acquisition does not mutate hidden truth
- belief certainty never increases without a valid evidence path or approved propagation rule
- raw internal packet names are not leaked as user-facing report strings by default

### Scenario regression tests
- same hidden truth, low evidence vs high evidence produces different report certainty
- contradictory scouting vs practice evidence produces bounded uncertain reporting rather than false certainty
- wet-specific capability remains partially observable and context-dependent rather than perfectly known after one event

### Failure examples
- report says a driver “has 0.84 apexExecutionQuality” directly from hidden truth
- one wet session instantly reveals perfect stable knowledge of the driver’s wet behavior profile
- belief state writes back into actual driver truth during report generation

---

## 11. Persistence and save/load validation

### Goal
Validate continuity of owned state and non-persistence of transient runtime packets.

### Required checks
- permanent truth survives save/load unchanged
- dynamic mental state survives only where the ownership spec says it persists
- directional relationship state survives with directionality intact
- tire truth survives if saving mid-session/weekend as intended by the broader game architecture
- shared derived outputs do not become authoritative saved truth unless explicitly cached as disposable replay/debug data
- observability belief/evidence state survives according to the reporting/knowledge spec

### Required roundtrip tests
- save at session boundary, reload, continue, and compare to uninterrupted run
- save during active weekend with directional relationships and temporary confidence state
- save after evidence acquisition and verify belief state survives without leaking hidden truth

### Failure examples
- runtime-only derived packet serialized as authoritative truth
- relationship state loses directionality on deserialize
- belief state omitted and reconstructed incorrectly from hidden truth on load

---

## Cross-layer scenario suites

The validation plan requires a curated set of high-value integrated scenario suites.

## Suite 1 — Dry baseline competence
Purpose: verify dry pace execution, tire support, and stable derived outputs under normal conditions.

Must vary:
- low/medium/high speed-class minisectors
- low vs high mismatch tolerance
- calm vs pressured mental state

Expected focus:
- stable order
- plausible support outputs
- bounded mistake exposure

## Suite 2 — Tire stress accumulation
Purpose: verify that repeated aggressive driving styles create expected thermal/wear/support consequences.

Must vary:
- entry-heavy aggression
- apex-heavy aggression
- exit-heavy aggression
- preservation intent on/off

Expected focus:
- front/rear split integrity
- condition adaptation effects
- support degradation path

## Suite 3 — Wet adaptation
Purpose: verify wet layer interaction with derived outputs, tire model, and mental hooks.

Must vary:
- dry / damp / wet / standing water
- good vs poor adaptation quality
- line vs off-line pathing
- low vs poor visibility

Expected focus:
- no stored `wetSkill`
- correct phase penalties
- correct wet-to-tire and wet-to-mental hooks

## Suite 4 — Battle and traffic resolution
Purpose: verify local event-driven racecraft resolution.

Must vary:
- attacker advantage / defender advantage
- clean air / dirty air / traffic compression
- dry vs wet
- calm vs high pressure

Expected focus:
- trigger correctness
- event-local consequences
- no persistent generic racecraft stats

## Suite 5 — Confidence collapse and recovery
Purpose: verify mental state transitions over multiple cadence boundaries.

Must vary:
- isolated mistake shock
- repeated poor outcomes
- supportive vs poor relationships
- recovery time available vs no recovery window

Expected focus:
- confidence / morale / pressure separation
- cross-boundary write-backs
- cooperation runtime realization effects

## Suite 6 — Observability uncertainty
Purpose: verify player knowledge remains partial and source-dependent.

Must vary:
- little vs abundant evidence
- stale vs fresh evidence
- contradictory evidence
- hidden wet-specific behavior with limited wet evidence

Expected focus:
- confidence-limited reports
- no hidden-truth leak
- belief update correctness

---

## Architectural non-regression assertions

The following assertions should exist as explicit automated checks wherever practical.

### Guardrail assertions
- there is no stored `wetSkill` in authoritative driver truth
- there are no stored generic first-layer `overtake`, `defense`, `traffic`, or `start` headline stats
- there is no second permanent mental skill sheet replacing temporary transitions
- observability state remains separate from hidden truth
- directional relationships remain directional
- front and rear tire truth remain distinct authorities
- wet, racecraft, and mental layers remain downstream/contextual relative to the core truth model and shared outputs

### Ownership assertions
- only the tire subsystem mutates tire truth
- only mental transition authority mutates dynamic mental state and relationship write-backs
- reporting does not mutate simulation truth
- racecraft emits consequences and hooks rather than rewriting permanent talent

### Order assertions
- wet resolution occurs before final tire-input assembly
- tire update occurs before final local support usage where required by the spec
- mental write-backs occur only at allowed boundaries
- event resolution only runs at allowed trigger points

---

## Expected validation data style

Validation data should use small, explicit scenario definitions rather than opaque giant fixtures.

A good validation case should declare:
- driver truth slice relevant to the scenario
- dynamic state slice relevant to the scenario
- local weather/track context
- tire truth slice
- local battle context if applicable
- cadence boundary being exercised
- explicit expected outputs and/or invariants

This is preferred over giant serialized save-state fixtures when validating subsystem semantics.

Large replay fixtures remain useful, but only after core deterministic scenarios are already readable and trusted.

---

## Acceptance criteria for implementation readiness

The driver-model stack should be considered implementation-ready for broader development only when:
- contract tests pass for all authoritative packets and enums
- subsystem deterministic tests exist for tire, wet, racecraft, mental, and observability layers
- at least one integrated pipeline test exists for each major cross-layer interaction:
  - shared outputs → wet → tire
  - shared outputs → racecraft
  - racecraft/wet hooks → mental transitions
  - hidden truth/evidence → belief/report output
- save/load roundtrip tests exist for the owned persistent state relevant to the driver model
- architectural non-regression assertions exist for all locked guardrails
- failures produce enough trace detail to diagnose order, packet, and ownership errors quickly

Passing these criteria does **not** mean the model is balanced.
It means the model is implementable, testable, and safe to iterate.

---

## Recommended rollout order for validation work

The validation harness should be built in the following order.

### Phase 1 — Contract and ownership checks
- packet shape checks
- enum stability checks
- ownership mutation checks
- persistence-shape checks

### Phase 2 — Core deterministic subsystem tests
- Tire Model V2
- shared derived outputs
- wet layer
- mental transitions
- observability belief updates

### Phase 3 — Event and orchestration tests
- racecraft event pipelines
- update-order tests
- hook propagation tests
- deferred mental commit tests

### Phase 4 — Replay and regression suites
- curated scenario replays
- golden summaries for high-value integrated cases
- architecture anti-drift assertions in CI

This rollout order matches the project’s current stage: architecture first, then deterministic subsystem validation, then integrated event behavior, then regression protection.

---

## Open questions

The following questions may be resolved during implementation without invalidating this plan, provided the architectural guardrails remain intact:
- exact test-runner framework
- exact replay serialization format
- exact tolerance model for bounded numeric comparisons
- exact random-seed handling conventions if stochastic layers are added later
- exact telemetry trace schema used by the harness
- whether some scenario suites are implemented as snapshot tests, property tests, or both

These are implementation choices, not architecture choices.

---

## Final note

This validation plan is intentionally strict because the driver model is being designed as a layered, derived, context-sensitive system rather than a flat stat sheet.

That design gives the project more expressive power, but it also increases the risk of silent architectural drift during implementation.
The purpose of this document is to make that drift visible immediately.

If this validation scaffolding is respected, engineers should be able to implement the full driver-model stack, replace placeholder formulas, tune coefficients, and iterate on realism **without** accidentally re-opening the core architecture that has now been locked.
