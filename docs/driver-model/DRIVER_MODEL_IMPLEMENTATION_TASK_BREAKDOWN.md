# Driver Model Implementation Task Breakdown

## Purpose

Translate the completed driver-model implementation-spec stack into an **execution-oriented engineering work package**.

This document exists to answer the next practical question after the architecture-spec phase is complete:

**What should engineering implement first, in what order, with what boundaries, and with what definition of done?**

It locks:
- the recommended implementation sequence across the driver-model stack
- the canonical decomposition into engineering workstreams and deliverable slices
- which tasks are prerequisites vs parallelizable
- what each task must produce in code, config, tests, and telemetry
- which anti-drift checks must be in place before later layers are allowed to proceed
- the definition of done for each major implementation milestone

It is the authoritative bridge between the implementation-oriented specs and actual engineering execution.

---

## Scope

This document locks:
- implementation work packages for the driver-model stack
- sequencing and dependency logic
- the minimum engineering outputs expected from each package
- validation and observability expectations during implementation
- the recommended vertical slices for first delivery
- the distinction between blockers, enablers, and later polish work

---

## Non-scope

This document does **not** lock:
- the exact project-management tool structure (Jira, Linear, GitHub issues, etc.)
- sprint length or staffing assumptions
- the exact package/module names in the codebase if not yet decided
- final balancing numbers
- data-source acquisition for real-world calibration
- UI mockups for scouting reports or driver screens
- broader race-simulation implementation outside the driver-model boundaries

Those belong to project planning, repository architecture, balancing, UX, and the larger simulation roadmap.

---

## Dependencies

This document depends on the full implementation-spec stack:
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
- `DRIVER_MODEL_VALIDATION_PLAN.md`

This document is upstream of:
- code implementation tickets
- validation harness setup
- config authoring work
- internal telemetry/tracing hooks
- post-spec milestone planning

---

## Implementation principles

### 1. Build contracts before behavior richness

The first implementation goal is to make the architecture executable without ambiguity.

That means early work should prioritize:
- authoritative data structures
- state ownership enforcement
- orchestration plumbing
- deterministic execution order
- traceability
- contract tests

before attempting deep behavioral nuance.

### 2. Prefer thin vertical slices over isolated formula dumps

A subsystem is not considered implemented when a formula exists in isolation.
It is considered implemented when:
- its inputs can be assembled from authoritative state
- its outputs can be consumed by downstream systems
- its write-backs happen at the correct cadence
- its results can be traced and tested

### 3. Protect architecture before tuning

No implementation slice is allowed to hardcode behavior in ways that violate:
- ownership rules
- update order
- hidden truth vs belief separation
- the “small stored data, rich derived behavior” guardrail

### 4. Every layer must ship with diagnostics

A layer without traces is not implementation-complete.
Each major layer must expose structured diagnostics sufficient to:
- replay a scenario deterministically
- understand which inputs were used
- inspect derived outputs
- inspect local consequences
- verify that write-back boundaries were respected

### 5. Validation runs in parallel with implementation

Do not postpone validation harness work until after all layers are coded.
Each implementation phase must produce:
- contract validation
- deterministic scenario coverage
- non-regression assertions for its architectural guardrails

---

## Recommended implementation sequence

The recommended build order is:

1. **Foundation scaffolding**
2. **State ownership enforcement**
3. **Shared derivation layer**
4. **Tire Model V2**
5. **Wet weather modifier layer**
6. **Mental state transition layer**
7. **Racecraft event resolution layer**
8. **Player belief / observability layer**
9. **Cross-layer integration hardening**
10. **Config/tuning externalization pass**
11. **Validation expansion and regression locking**

This order intentionally differs slightly from the document-writing order.

The document-writing order placed Tire Model V2 before the shared derived outputs because that was the most urgent architecture clarification.
The code implementation order should start by establishing the **shared runtime packets and orchestration scaffolding** that Tire Model V2, wet, racecraft, and mental will all use.

---

## Workstream map

The implementation should be organized into six workstreams.

### Workstream A — Contracts and orchestration
Owns:
- canonical enums and vocabulary mappings
- authoritative packet definitions
- orchestration pipeline
- cadence boundaries
- tracing skeleton
- simulation-step runner

### Workstream B — State model and persistence
Owns:
- root truth containers
- runtime containers
- deferred commit containers
- save/load shape
- ownership enforcement
- mutation access rules

### Workstream C — Driver-runtime derivation and tire behavior
Owns:
- shared derived outputs
- Tire Model V2 implementation
- driver-to-tire hooks
- tire-to-lap support outputs
- local tire diagnostics

### Workstream D — Context and event behavior
Owns:
- wet-weather modifier layer
- racecraft trigger evaluation
- racecraft event resolution
- local event consequences

### Workstream E — Temporary psychology and relationships
Owns:
- mental transition processing
- directional relationship updates
- carryover logic
- runtime influence outputs

### Workstream F — Player knowledge and reporting
Owns:
- evidence generation
- belief updates
- report-generation contracts
- visibility gates
- uncertainty representation

---

## Milestone structure

The implementation work should be executed through four engineering milestones.

## Milestone 1 — Executable core contracts

### Goal
Make the architecture runnable at a minimal deterministic level.

### Included tasks
- implement canonical enums and shared vocabulary mappings
- implement root state containers from the ownership spec
- implement authoritative packet definitions
- implement cadence-aware simulation-step scaffolding
- implement base trace/log schema for minisector execution
- implement contract tests for packet shape and ownership rules

### Output of the milestone
At the end of Milestone 1, engineering must be able to:
- instantiate a driver-model runtime state
- step through a minisector pipeline skeleton deterministically
- inspect empty or placeholder packets through traces
- validate that ownership boundaries and cadence boundaries are enforced

### Must not be deferred
- mutation authority checks
- packet schema tests
- deterministic stepping hooks
- structured trace IDs / step context

### Definition of done
Milestone 1 is complete when:
- the simulation pipeline can execute with placeholder behavior
- authoritative containers exist and are versionable
- traces can show each pipeline stage in order
- no later layer needs to invent missing packet shape or ownership behavior

---

## Milestone 2 — Core runtime behavior

### Goal
Implement the local driver-performance runtime loop that downstream systems will consume.

### Included tasks
- implement shared derived outputs calculation
- implement baseline phase execution derivation
- implement baseline mistake exposure derivation
- implement tire-interaction outputs
- implement balance tolerance outputs
- implement Tire Model V2 state evolution
- implement tire support outputs consumed by lap/event logic
- implement local deterministic tests for dry scenarios

### Output of the milestone
At the end of Milestone 2, engineering must be able to:
- compute canonical driver-derived runtime outputs per minisector
- update front/rear tire truth per minisector
- return tire support outputs to the local pace pipeline
- produce structured traces for derivation and tire updates

### Must not be deferred
- front vs rear tire split
- driver-to-tire interface field support
- local trace diagnostics for tire state changes
- dry deterministic scenario tests

### Definition of done
Milestone 2 is complete when:
- shared derived outputs and Tire Model V2 are both live in the runtime loop
- placeholder coefficients may still exist, but interfaces are stable
- dry-run scenarios are deterministic and diagnosable
- downstream wet/racecraft layers can consume the runtime outputs without adapter hacks

---

## Milestone 3 — Context, events, and temporary psychology

### Goal
Make the runtime loop react to environmental context, racing situations, and temporary mental state.

### Included tasks
- implement `WeatherGripContext` derivation
- implement wet output modification layer
- implement wet-to-tire and wet-to-mental hooks
- implement racecraft trigger evaluation
- implement racecraft event-resolution pipelines
- implement mental transition signal ingestion
- implement mental state update rules and deferred commits
- implement cooperation/obedience runtime realizations
- implement integration scenarios crossing wet + tire + mental + racecraft

### Output of the milestone
At the end of Milestone 3, engineering must be able to:
- run a local pipeline with dry or wet context
- resolve triggered overtake/defense/start/traffic/issue-management events
- process confidence / morale / pressure transitions at allowed boundaries
- inspect event-local and mental write-backs without violating ownership rules

### Must not be deferred
- wet as modifier/context, never stored `wetSkill`
- racecraft as event-resolution, never stored headline racecraft stats
- mental hooks as signals rather than direct writes from other layers
- integration tests for cross-layer ordering

### Definition of done
Milestone 3 is complete when:
- context and event layers run in the canonical order
- mental write-backs occur only through the mental layer
- racecraft resolution consumes existing packets rather than creating parallel stats
- cross-layer scenarios are deterministic and traceable

---

## Milestone 4 — Player knowledge, hardening, and regression safety

### Goal
Make the implemented stack safe to expose, calibrate, and extend.

### Included tasks
- implement evidence item generation
- implement belief-update rules
- implement report-generation contracts
- implement visibility gates and uncertainty-preserving outputs
- externalize approved tunable coefficients/config groups
- implement persistence roundtrip tests
- implement replay/regression suites
- implement architectural non-regression checks
- implement observability tests ensuring no hidden-truth leakage

### Output of the milestone
At the end of Milestone 4, engineering must be able to:
- generate player-facing belief-layer outputs from hidden simulation truth indirectly
- reload the system safely from save-state
- guard against architectural regressions during future balance work
- support ongoing tuning without changing packet shape or ownership

### Definition of done
Milestone 4 is complete when:
- player-facing reports are belief-driven and provenance-aware
- the config/tuning pass respects the tuning-boundaries spec
- replay and regression harnesses protect the full stack
- the driver-model architecture is stable enough for broader race-simulation integration

---

## Task breakdown by subsystem

## 1. Foundation scaffolding tasks

### Task A1 — Canonical enum package
Implement:
- phase enums
- speed-class enums
- cadence enums
- event-type enums
- transition-trigger enums

Must produce:
- code definitions
- serialization rules if needed for save-data or traces
- contract tests verifying value stability

### Task A2 — Canonical packet package
Implement:
- shared packet/record definitions from all implementation specs
- explicit distinction between authoritative truth packets and runtime packets

Must produce:
- code-level records/structs
- schema validation tests
- developer-facing reference comments or docstrings

### Task A3 — Step-context and tracing primitives
Implement:
- runtime step context
- session/lap/sector/minisector identifiers
- event correlation identifiers
- structured trace packet for diagnostics

Must produce:
- trace record schema
- log emission hooks
- deterministic replay compatibility

### Task A4 — Pipeline runner skeleton
Implement:
- stage registration or fixed-order runner
- cadence-aware stage execution
- deferred commit queue support

Must produce:
- executable pipeline skeleton
- stage-order contract tests
- failure diagnostics when forbidden write timing occurs

---

## 2. State ownership and persistence tasks

### Task B1 — Root truth container implementation
Implement:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverRelationshipState`
- external references to car/setup/tire/weather ownership
- observability-side root containers

Must produce:
- root aggregate structures
- constructor/initialization rules
- tests asserting authoritative ownership placement

### Task B2 — Mutation authority enforcement
Implement:
- controlled update paths
- subsystem-specific mutation functions or services
- forbidden-write diagnostics

Must produce:
- ownership guard tests
- mutation-path documentation in code comments or architecture notes

### Task B3 — Save/load and versioning scaffold
Implement:
- persistence shape for durable truth
- exclusion of runtime-only packets from saves unless explicitly required
- state-versioning placeholders

Must produce:
- roundtrip save/load tests
- persistence inventory
- migration placeholders if needed

---

## 3. Shared derived outputs tasks

### Task C1 — Driver derivation input assembly
Implement:
- canonical assembly of derivation inputs from truth, context, and allowed runtime state

Must produce:
- input assembler component
- validation tests for missing/illegal inputs

### Task C2 — Phase execution derivation
Implement:
- entry execution outputs
- apex execution outputs
- exit execution outputs
- phase-consistent quality semantics

Must produce:
- deterministic derivation traces
- scenario tests for expected directional behavior

### Task C3 — Mistake and balance interaction derivation
Implement:
- small/large mistake exposure outputs
- tire stress outputs
- balance mismatch tolerance outputs
- racecraft base outputs

Must produce:
- output-shape tests
- trace diagnostics showing contributing factors

---

## 4. Tire Model V2 tasks

### Task C4 — Tire truth containers and compound definitions
Implement:
- `TireCompoundDefinition`
- `AxleTireState`
- `TireSetState`

Must produce:
- initialization rules
- lifecycle rules
- serialization decisions for durable tire truth

### Task C5 — Tire input assembly
Implement:
- driver-to-tire interaction packet assembly
- local context input assembly
- weather/tire integration fields

Must produce:
- input validation
- dry/wet assembly traces

### Task C6 — Minisector tire update logic
Implement:
- front/rear temperature evolution
- wear evolution
- condition window behavior
- grip/support derivation
- stability exposure outputs

Must produce:
- deterministic update tests
- dry and wet scenario fixtures
- trace snapshots before/after axle updates

---

## 5. Wet weather behavior tasks

### Task D1 — Weather grip context derivation
Implement:
- local wetness-related context packet
- standing-water severity hook
- visibility severity hook
- line-sensitivity context

Must produce:
- context-derivation tests
- traces showing weather context fields

### Task D2 — Wet modifier application
Implement:
- wet-adjusted driver outputs
- wet-to-tire interface modifiers
- wet-to-mental signals
- wet-to-racecraft context enrichments

Must produce:
- deterministic dry-vs-wet comparison tests
- assertions that no stored `wetSkill` exists or is required

---

## 6. Mental layer tasks

### Task E1 — Mental signal ingestion
Implement:
- signal packet ingestion from performance, wet, and racecraft layers
- signal normalization/aggregation rules where needed

Must produce:
- signal-source traceability
- tests proving other layers cannot directly rewrite dynamic mental truth

### Task E2 — Dynamic state transitions
Implement:
- confidence transitions
- morale transitions
- pressure transitions
- resilience/recovery behavior
- cadence-aware deferred commit behavior

Must produce:
- deterministic state-transition scenarios
- boundary tests for allowed write timings

### Task E3 — Relationship updates and runtime realizations
Implement:
- directional relationship deltas
- cooperation outputs
- obedience outputs
- carryover logic across sessions/weekends

Must produce:
- directional-update tests
- persistence carryover tests

---

## 7. Racecraft tasks

### Task D3 — Racecraft trigger evaluation
Implement:
- trigger checks for overtaking, defending, starts/restarts, traffic, and issue management
- precondition validation
- trigger-point integration into the step pipeline

Must produce:
- trigger scenario tests
- traces showing trigger decision reasons

### Task D4 — Event resolution
Implement:
- event-local input packet assembly
- resolution scoring/consequence logic
- timing, spacing, stability, and mental-hook outputs

Must produce:
- deterministic event fixtures
- event consequence assertions
- no-headline-stat architectural non-regression checks

---

## 8. Observability and reporting tasks

### Task F1 — Evidence generation
Implement:
- evidence item creation from scouting/testing/sessions/events/interactions
- provenance tagging
- coverage tagging
- freshness metadata

Must produce:
- evidence-generation tests by source
- traces showing evidence emission without truth leakage

### Task F2 — Belief-state update engine
Implement:
- domain-scoped belief updates
- contradiction handling
- uncertainty maintenance
- freshness decay

Must produce:
- belief-update tests
- assertions that hidden truth is not directly copied into belief state

### Task F3 — Report generation layer
Implement:
- report request handling
- confidence-limited wording selection hooks
- optional numeric summarization where allowed
- visibility gating

Must produce:
- report snapshot tests
- provenance-aware output tests
- no-raw-packet-leak tests

---

## Cross-cutting implementation tasks

## 1. Config and tuning externalization

### Task X1 — Tuning inventory
Create an inventory of all tunable values introduced by the runtime implementation.

Must classify each item as:
- hard architecture
- tunable config
- placeholder formula
- derived telemetry only

### Task X2 — Externalization pass
Move approved tunable values out of structural code.

Must produce:
- config grouping by subsystem
- fallback/default handling
- validation of config ranges

---

## 2. Diagnostics and replay

### Task X3 — Structured simulation traces
Every layer must emit enough structured data to reconstruct:
- local inputs
- derived outputs
- local modifiers
- write-backs
- event decisions

### Task X4 — Replay harness
Implement deterministic replay for selected scenario fixtures.

Must produce:
- replay checksum or equivalence checks
- trace comparison support

---

## 3. Architectural non-regression suite

### Task X5 — Guardrail assertions
Implement automated checks ensuring the architecture does not drift.

Must include checks for:
- no stored `wetSkill`
- no stored generic overtake/defense/start/traffic headline stats
- no direct mental writes from non-mental layers
- no hidden-truth leakage into player reports
- no broken front/rear tire split
- no ownership violations
- no illegal update-order rearrangements

---

## Parallelization guidance

The following tasks may run in parallel **after** Milestone 1 scaffolding is stable:
- shared derived outputs implementation
- Tire Model V2 core logic
- save/load scaffold refinement
- tracing improvements

The following tasks may partially overlap once Milestone 2 contracts are live:
- wet layer implementation
- mental signal ingestion
- racecraft trigger plumbing

The following tasks should **not** start before their prerequisites are stable:
- belief/reporting implementation before evidence contracts exist
- racecraft consequence tuning before event packet shapes are stable
- full config externalization before runtime contracts have stopped moving
- broad regression automation before deterministic fixture selection is finalized

---

## Recommended vertical slices

To avoid a “big bang” integration failure, implement in the following vertical slices.

### Slice 1 — Dry deterministic local loop
Includes:
- contracts
- ownership
- derivation
- tire update
- traces

Excludes:
- wet
- racecraft
- mental transitions
- observability

### Slice 2 — Wet local loop
Adds:
- weather grip context
- wet modifiers
- wet-tire integration
- wet-related mental hooks

### Slice 3 — Mentalized local loop
Adds:
- confidence/morale/pressure updates
- relationship updates
- cooperation/obedience realizations

### Slice 4 — Event-capable local battle loop
Adds:
- trigger evaluation
- racecraft event resolution
- event consequences

### Slice 5 — Player-knowledge loop
Adds:
- evidence
- belief updates
- reporting outputs

This slicing ensures the architecture is exercised progressively without requiring the whole stack to exist on day one.

---

## Acceptance gates before broader integration

Before the driver model is considered ready to integrate more deeply into the larger race simulation, the following gates must be satisfied:

### Gate 1 — Contract safety
- packet shape stable
- ownership stable
- update order stable

### Gate 2 — Deterministic runtime safety
- dry local loop reproducible
- wet local loop reproducible
- racecraft fixtures reproducible
- mental transition fixtures reproducible

### Gate 3 — Persistence safety
- save/load roundtrip passes
- runtime-only state does not corrupt persistence

### Gate 4 — Knowledge-separation safety
- reports come from belief state
- hidden truth does not leak directly
- contradiction/uncertainty behavior remains intact

### Gate 5 — Architectural non-regression safety
- guardrail assertions automated
- anti-drift suite green

---

## Suggested engineering deliverables

For each milestone or major task package, engineering should produce:
- implementation PR(s)
- subsystem trace examples
- deterministic scenario fixtures
- contract or regression tests
- a short implementation note documenting any still-placeholder formulas
- a short tuning inventory update if new coefficients were introduced

This keeps the implementation effort honest and prevents silent architecture drift through “temporary” code.

---

## Definition of complete implementation for the driver-model stack

The driver-model implementation is considered complete enough for broader project integration when:
- all canonical records and state containers exist in code
- the runtime pipeline executes in the canonical order
- Tire Model V2, wet, mental, and racecraft layers are live and integrated
- observability/reporting uses the belief/evidence model rather than hidden truth
- tuning-sensitive behavior has been externalized where appropriate
- deterministic fixture coverage exists for every major layer
- architectural non-regression assertions are automated
- placeholder formulas, if any remain, are explicitly labeled and isolated behind stable interfaces

That is the target state at which the driver-model architecture can safely move from “spec-complete” to “implementation-complete enough to expand.”

---

## Open questions

These questions do **not** block starting implementation, but they should be resolved during execution:
- whether the codebase prefers immutable records plus reducers or mutable domain objects with controlled mutation surfaces
- the exact serialization format for save-data and config assets
- the preferred internal trace transport (logs, JSON traces, debug bus, in-memory replay objects, etc.)
- whether racecraft fixtures should be expressed as handcrafted scenarios, golden traces, or both
- how aggressively to externalize placeholder formulas in the first pass vs a later calibration pass

---

## Validation cases

The implementation breakdown is valid only if it supports the following outcomes:
- a new engineer can identify where to start coding without inventing architecture
- each subsystem team can see what must exist before they begin
- later balancing work can proceed without reopening core ownership and orchestration questions
- integration can happen progressively through vertical slices rather than one large merge
- architecture drift becomes visible early through automated checks

