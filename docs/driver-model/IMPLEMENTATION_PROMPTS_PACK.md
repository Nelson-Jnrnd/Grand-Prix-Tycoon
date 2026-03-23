# Implementation Prompts Pack

This document translates the driver-model implementation-spec stack into reusable prompts for coding agents such as Claude Code and Codex.

The purpose of this pack is not to restate the design. The purpose is to give an engineer high-signal prompts that can be dropped into implementation sessions with minimal rewriting.

These prompts assume the repository already contains the implementation-oriented spec documents listed in the bundle index.

---

## How to use this pack

### Recommended usage model

Use one prompt per implementation session or per tightly scoped work package.

Do not ask the coding agent to build the whole driver-model stack in one pass.

Prefer this sequencing:

1. contracts and shared packets
2. orchestration shell
3. shared derived outputs
4. tire model
5. wet layer
6. mental transitions
7. racecraft event resolution
8. observability and reporting
9. validation and hardening

### Required repository assumptions

Before using the prompts, provide the coding agent with:

- the relevant spec files from this bundle
- the current repository architecture docs
- the target language/framework conventions
- the current persistence model conventions
- the test framework conventions
- the logging/diagnostics conventions

### General agent instructions to prepend

Use the following preamble before any task-specific prompt when helpful:

> You are implementing a bounded slice of the driver simulation model. Follow the provided spec files strictly. Do not redesign the architecture unless there is a contradiction in the specs. Prefer stable interfaces, strong typing, explicit packet shapes, deterministic update order, and diagnostic visibility. Do not balance the model. Implement architecture, plumbing, validation hooks, and placeholder formulas only where the specs allow. Protect all guardrails, especially: no stored wet skill, no stored generic racecraft headline stats, no parallel mental model, no ownership drift, and no hidden change to update order.

---

## Prompt 01 — Contracts and packet scaffolding

### Goal

Create the shared code scaffolding for the driver-model stack so the later subsystems can compile against stable packet and enum definitions.

### Prompt

> Implement the contract and packet scaffolding for the driver-model stack based on these specs:
> - `DRIVER_SIMULATION_CONTRACT.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
> - `DRIVER_MODEL_TUNING_BOUNDARIES.md`
>
> Scope:
> - Add the canonical enums, identifiers, packet types, and root state containers required by the specs.
> - Add code-level ownership boundaries for permanent truth, dynamic state, relationship state, observability state, and external subsystem inputs.
> - Add clear module boundaries for driver core, tire, wet, racecraft, mental, observability, and orchestration.
> - Add placeholder-safe interfaces where formulas are not implemented yet.
> - Add architecture tests that assert packet presence, ownership boundaries, and forbidden stored fields.
>
> Constraints:
> - Do not implement balancing.
> - Do not invent extra headline stats.
> - Do not collapse belief state into hidden truth.
> - Do not merge racecraft or wet into permanent driver attributes.
>
> Deliverables:
> - compile-ready packet/type definitions
> - root namespaces/modules
> - minimal construction helpers where appropriate
> - architecture tests or assertions
> - a short implementation note listing any spec ambiguities found
>
> Acceptance criteria:
> - downstream subsystems can depend on the shared packets without redefining them
> - no forbidden persistent stats are introduced
> - packet naming and ownership match the specs
> - tests clearly fail if ownership drift is introduced later

---

## Prompt 02 — Simulation orchestration shell

### Goal

Create the runtime pipeline shell that enforces the canonical update order before detailed subsystem formulas are filled in.

### Prompt

> Implement the driver simulation orchestration shell based on:
> - `DRIVER_SIMULATION_CONTRACT.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
>
> Scope:
> - Implement the cadence boundaries defined by the specs: static load, weekend boundary, session boundary, lap boundary, sector boundary, minisector step, event trigger, deferred commit.
> - Implement the canonical per-minisector runtime pipeline as an explicit orchestration flow.
> - Stub the subsystem insertion points for shared derived outputs, wet behavior, tire model, racecraft event resolution, and mental transitions.
> - Add structured diagnostics/tracing so each minisector can report the stage execution order.
>
> Constraints:
> - The orchestration layer owns order, not formulas.
> - Preserve deterministic execution.
> - Keep persistence write-backs only at the allowed stages.
>
> Deliverables:
> - orchestrator/service entrypoints
> - cadence boundary handlers
> - explicit pipeline stage calls
> - structured tracing or debug timeline output
> - tests asserting stage order and write-back timing
>
> Acceptance criteria:
> - the pipeline can run end to end with placeholder subsystem implementations
> - execution order matches the spec exactly
> - racecraft and mental hooks are inserted only at allowed boundaries

---

## Prompt 03 — Shared derived outputs layer

### Goal

Implement the driver-derived runtime packet that downstream layers consume.

### Prompt

> Implement the shared derived outputs layer using:
> - `DRIVER_DERIVED_OUTPUTS_SPEC.md`
> - `DRIVER_SIMULATION_CONTRACT.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
>
> Scope:
> - Implement `DriverDerivationInput` and `DriverDerivedOutputs` plus all nested structures defined in the spec.
> - Implement the canonical derivation pipeline for phase execution, mistake exposure, tire interaction outputs, balance interaction outputs, and racecraft-facing outputs.
> - Keep formulas placeholder-friendly but typed and deterministic.
> - Add targeted tests for field ranges, derivation order, and packet completeness.
>
> Constraints:
> - This layer is shared infrastructure for wet, tire, racecraft, and mental integration.
> - Do not let strategy intent fields migrate into authoritative derived outputs if the spec forbids it.
> - Do not create parallel racecraft or mental packet families.
>
> Deliverables:
> - derivation service/module
> - nested output packets
> - deterministic placeholder formulas or calculation hooks
> - tests for packet shape and invariant ranges
>
> Acceptance criteria:
> - downstream layers can consume a stable runtime output packet
> - no unauthorized persistence fields are created
> - packet semantics stay aligned with the spec language

---

## Prompt 04 — Tire Model V2 implementation

### Goal

Implement the tire subsystem against the already-created shared packets and orchestration shell.

### Prompt

> Implement Tire Model V2 from:
> - `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
> - `DRIVER_DERIVED_OUTPUTS_SPEC.md`
>
> Scope:
> - Implement the canonical tire-side state containers and input/output packets.
> - Implement persistent vs derived tire fields exactly as specified.
> - Implement the per-minisector update pipeline and lap-boundary behavior.
> - Implement the driver-to-tire interface points and tire-to-lap outputs.
> - Add deterministic tests for front/rear split behavior, cadence handling, and support-factor output generation.
>
> Constraints:
> - Keep formulas architecture-safe and easy to tune later.
> - Do not move tire truth into the driver state containers.
> - Preserve front axle / rear axle split explicitly.
>
> Deliverables:
> - tire state models
> - tire update service
> - unit tests and deterministic scenario tests
> - diagnostics for tire state evolution by minisector and lap
>
> Acceptance criteria:
> - tire state updates are deterministic and cadence-correct
> - tire outputs are available to the lap model without hidden side effects
> - tests catch axle-ownership mistakes and invalid write timing

---

## Prompt 05 — Wet weather behavior layer

### Goal

Implement wet behavior as a context/modifier layer rather than a parallel driver model.

### Prompt

> Implement the wet-weather behavior layer using:
> - `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
> - `DRIVER_DERIVED_OUTPUTS_SPEC.md`
> - `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
>
> Scope:
> - Implement `WeatherGripContext` and the wet-adjusted runtime packets defined by the spec.
> - Implement wet-to-tire interface outputs and wet-to-mental / wet-to-racecraft hooks.
> - Implement standing-water, visibility, drying-line, and off-line penalty hooks at the correct interface boundaries.
> - Add deterministic dry-vs-wet comparison tests and architecture tests forbidding stored `wetSkill` or equivalent fields.
>
> Constraints:
> - Wet modifies runtime context and outputs; it does not rewrite hidden truth.
> - Wet must execute before final tire input assembly where the orchestration spec requires it.
>
> Deliverables:
> - wet context calculator/service
> - wet-adjusted packet transformers
> - tests for dry/wet divergence and forbidden persistence drift
> - structured diagnostics for wet modifiers applied per minisector
>
> Acceptance criteria:
> - dry and wet runs can be compared deterministically
> - no stored wet headline stat is introduced
> - tire and racecraft receive the intended wet-context hooks

---

## Prompt 06 — Mental transitions layer

### Goal

Implement the mental layer as a state-transition owner with clean hooks in and out.

### Prompt

> Implement the mental state transition layer using:
> - `MENTAL_STATE_TRANSITIONS_SPEC.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
> - `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
> - `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
>
> Scope:
> - Implement the transition input/output packets and trigger taxonomy.
> - Implement owned mutations for dynamic psychological state and directional relationships.
> - Implement cooperation/obedience runtime realizations as derived outputs, not permanent stats.
> - Implement allowed carryover across session and weekend boundaries.
> - Add tests for confidence collapse/recovery, morale shifts, pressure escalation, and directional relationship updates.
>
> Constraints:
> - Wet and racecraft emit hooks; they do not mutate mental truth directly.
> - The mental layer may produce runtime influence outputs, but it must not become a separate parallel driver model.
>
> Deliverables:
> - mental transition service/module
> - relationship update logic
> - runtime influence output generator
> - deterministic transition tests and persistence-boundary tests
>
> Acceptance criteria:
> - dynamic mental state mutates only through owned transitions
> - carryover rules match the spec
> - relationship updates remain directional and actor-specific

---

## Prompt 07 — Racecraft event resolution layer

### Goal

Implement racecraft as an event-driven resolver consuming shared context and producing local consequences.

### Prompt

> Implement the racecraft event resolution layer using:
> - `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
> - `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
> - `DRIVER_DERIVED_OUTPUTS_SPEC.md`
> - `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
> - `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
>
> Scope:
> - Implement the event taxonomy, trigger points, input packet, and output packet defined by the spec.
> - Implement resolution pipelines for overtake, defense, start/restart, traffic interaction, and issue-management events.
> - Implement timing, spacing/position, stability, and mental-hook consequences.
> - Add deterministic event tests for clean pass, failed pass, defensive hold, restart behavior, traffic disturbance, and issue-management scenarios.
>
> Constraints:
> - Racecraft is event-driven and local, not continuous pace modeling.
> - Do not introduce stored overtake/defense/traffic/start headline stats.
> - Consume wet-adjusted outputs and tire support outputs instead of bypassing them.
>
> Deliverables:
> - racecraft resolver/service
> - event trigger wiring
> - event-local consequence application helpers
> - deterministic scenario tests
>
> Acceptance criteria:
> - racecraft events resolve through the specified packet interfaces
> - outputs are local consequences, not hidden persistent stat mutations
> - tests prove event order and consequence categories are correct

---

## Prompt 08 — Observability and reporting layer

### Goal

Implement the player-knowledge system separately from simulation truth.

### Prompt

> Implement the observability and reporting layer using:
> - `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
> - `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
> - `DRIVER_SIMULATION_CONTRACT.md`
> - `DRIVER_MODEL_TUNING_BOUNDARIES.md`
>
> Scope:
> - Implement belief state, evidence ledger, reporting state, and report request/output packets.
> - Implement evidence ingestion from scouting, simulator, test/practice, qualifying, races, wet sessions, battles, and relationship interactions.
> - Implement belief updates with freshness decay, contradiction handling, context coverage, and visibility gating.
> - Implement report generation from belief state only, with confidence-limited wording and optional numeric widgets where allowed.
> - Add tests preventing hidden-truth leakage.
>
> Constraints:
> - Observability never rewrites hidden simulation truth.
> - Reports must not expose internal packet names or exact hidden values unless the design explicitly allows that.
>
> Deliverables:
> - evidence ingestion service/module
> - belief update logic
> - report generator
> - tests for leakage prevention, contradiction handling, and confidence-limited output
>
> Acceptance criteria:
> - player-facing knowledge remains partial and source-dependent
> - reports are generated from belief state, not hidden truth
> - tests fail on direct truth leakage

---

## Prompt 09 — Validation harness and regression suite

### Goal

Turn the validation plan into executable tests and replay-safe diagnostics.

### Prompt

> Implement the driver-model validation harness and regression scaffold using:
> - `DRIVER_MODEL_VALIDATION_PLAN.md`
> - all subsystem specs in this bundle
>
> Scope:
> - Create test suites for contract compliance, deterministic subsystem scenarios, cross-layer integrations, persistence roundtrips, observability behavior, and architectural non-regression guardrails.
> - Add replay-friendly scenario fixtures.
> - Add diagnostic output that makes failures attributable to a subsystem, stage, or boundary.
> - Add explicit assertions for forbidden drift such as stored wet skill, stored generic racecraft headline stats, observability truth leakage, and ownership/order violations.
>
> Constraints:
> - Favor deterministic fixtures over probabilistic smoke tests.
> - Keep the validation scaffold readable and expandable.
>
> Deliverables:
> - test project/module structure
> - fixtures and scenario builders
> - deterministic replay helpers
> - regression assertions for architectural guardrails
>
> Acceptance criteria:
> - each subsystem has isolated tests and integrated pipeline coverage
> - failures are diagnosable
> - architectural guardrails are enforced automatically in CI

---

## Prompt 10 — Final hardening and implementation review

### Goal

Review the integrated stack after implementation and identify architecture drift, unfinished placeholders, and missing diagnostics.

### Prompt

> Review the implemented driver-model stack against the spec bundle.
>
> Scope:
> - Compare code structure to the spec-defined ownership, update order, packet shapes, and subsystem boundaries.
> - Identify architecture drift, hidden coupling, premature balancing, missing tests, and placeholder formulas that are not clearly marked.
> - Check whether diagnostics are sufficient to debug minisector-level execution and cross-boundary writes.
> - Propose a prioritized remediation list.
>
> Output format:
> - findings grouped by severity
> - exact files/modules affected
> - why each issue violates a spec or guardrail
> - concrete remediation actions
> - whether each issue blocks further balancing work
>
> Acceptance criteria:
> - the review is spec-grounded, not opinion-driven
> - the output distinguishes architecture issues from tuning concerns
> - the remediation list is implementation-ready

---

## Suggested prompt-pack execution order

Run the prompts in this order unless repository constraints force a different entry point:

1. Contracts and packet scaffolding
2. Simulation orchestration shell
3. Shared derived outputs layer
4. Tire Model V2 implementation
5. Wet weather behavior layer
6. Mental transitions layer
7. Racecraft event resolution layer
8. Observability and reporting layer
9. Validation harness and regression suite
10. Final hardening and implementation review

---

## Notes for parallelization

Limited parallel work is safe after shared contracts exist.

Recommended parallelization windows:

- Wet and tire can overlap once shared packets and orchestration shell are stable.
- Mental and racecraft can partially overlap once their shared inputs and hook contracts are stable.
- Observability can begin once packet ownership and source events are stable enough to emit evidence.
- Validation can start early for architecture assertions, then expand as subsystems land.

Avoid parallelizing foundational packet design, authoritative update order, and ownership decisions.

---

## Suggested next step

The next logical artifact after this prompt pack is a repository-facing work-order document, for example:

- `DRIVER_MODEL_ENGINEERING_TASK_BOARD.md`
- or a milestone-aligned ticket pack with one ticket per work package and explicit dependencies.
