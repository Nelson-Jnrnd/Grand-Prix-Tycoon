# Technical Debt & Known Limits

## Purpose

This document records the project’s current technical debt, temporary compromises, architectural weak points, and known system limits.

Its goal is to make sure short-term decisions remain visible over time instead of silently becoming permanent architecture.

This file should answer:

* what is temporary or placeholder
* what is incomplete or fragile
* what is intentionally simplified for now
* what may need refactor or redesign later
* what risks future implementation work should be careful about

This is a practical maintenance document, not a blame document.

---

## How to Use This Document

Use this file to:

* preserve awareness of known shortcuts and tradeoffs
* guide future refactors
* help coding agents avoid building new systems on unstable assumptions
* separate “good enough for now” from “safe to build on long term”

When updating this file:

* prefer concrete issues over vague concerns
* distinguish confirmed debt from suspected debt
* label whether a problem is architectural, data-related, UI-related, or gameplay-related
* note whether a debt item is acceptable for now or becoming dangerous

This document should be reviewed regularly as major systems are added.

---

## Status / Severity Legend

### Status

* **Confirmed** = known and accepted debt/limit
* **Suspected** = likely issue, confirm in codebase
* **Resolved** = fixed; keep for historical trace if useful
* **Deferred** = intentionally postponed

### Severity

* **Low** = acceptable for now, little immediate risk
* **Medium** = should be tracked, could slow later work
* **High** = likely to create real implementation friction or rework
* **Critical** = actively dangerous to future architecture or correctness

---

# 1. Core Architectural Debt

## 1.0 Update after cross-cutting hardening pass

Recent hardening work reduced several risks:

* progression now records explicit workflow failure state instead of leaving partial failure entirely implicit
* dashboard car/finance failures now surface explicit unavailable states instead of fake valid-looking values
* simulation and development profiles now have validator-backed governance

The remaining debt is therefore more about recovery depth and placeholder replacement than about total absence of safeguards.

---

## 1.1 Placeholder systems must remain replaceable

**Status:** Confirmed
**Severity:** High

### Issue

The project intentionally contains placeholder systems, especially around race weekend resolution.

### Why this matters

Placeholder systems are acceptable early, but dangerous if later systems start depending on their shortcuts as if they were final architecture.

### Main risk

Temporary logic becomes deeply coupled to:

* standings flow
* UI assumptions
* future simulation inputs
* finance or progression side effects

### Current affected areas

* placeholder weekend resolver
* possibly placeholder/generated race dates
* any temporary UI based on placeholder output assumptions

### Desired direction

Keep placeholder layers isolated and replaceable.
Do not let them become the hidden source of truth for long-term systems.

---

## 1.2 Risk of roadmap-layer systems being built on unstable boundaries

**Status:** Confirmed
**Severity:** High

### Issue

The project is being built in layers, which is correct, but later layers can easily create coupling if they are implemented too early or too broadly.

### Why this matters

Systems like finance, staff, development, and race simulation must interact strongly, but should still remain cleanly separated by ownership and explicit integration.

---

## 1.3 Driver-model shell is live, but remaining behavior depth is still partial

**Status:** Confirmed
**Severity:** Medium

### Issue

The live driver-model shell now includes real shared derived outputs, Tire Model V2 dry behavior, a real wet-weather modifier layer, cadence-aware mental commits, deterministic racecraft event resolution, deeper setup follow-through, broader issue-management follow-through, a runtime-owned session race-state continuity layer, a bounded in-event session carryover model, a broader event-scoped comparative field snapshot/owner model, and deterministic internal traceability for comparative startup and key runtime windows. The main remaining incompleteness is no longer shallow setup/reliability or narrow pairwise continuity, but public observability/reporting consumption, intentionally deferred persistence, and deciding how much farther event-scoped race-control breadth should go before it stops improving management decisions.

### Why this matters

The new contracts and ownership boundaries are now safe to build on, and the live shell is no longer mostly neutral outside the dry path. The remaining risk is that later work could still treat the runtime-only carryover/session-race-state layers or the fixed-session weather MVP as if they were already persisted long-term systems or final player-facing reporting surfaces.

### Main risk

Future work could accidentally treat the runtime-only `Step8SessionRaceStateOwner`, `Step8FieldSnapshot`, and bounded `Step8SessionCarryoverSummary` diagnostics as if they were already persisted long-term systems or player-facing truth, or could start tuning aggressively around first-pass event-scope continuity formulas before player-facing reporting and lifecycle persistence are designed.

### Current affected areas

* `DriverSimulationPipeline`
* deterministic mental/racecraft stage implementations and helper models under `Application/Game/RaceWeekend/DriverModel`
* `Step8SessionRaceStateOwner`, which now owns broader event-scoped comparative continuity upstream of racecraft
* `RaceWeekendSimulationBridge`, which now orchestrates around the owner and internal session carryover projection and must remain only an orchestrator rather than regaining comparative authority
* internal `Step8SessionProjectionModel` carryover/projection logic plus `Step8CompetitiveContextDiagnostics`, which are safe inside the Step 8 event scope but must not silently become a persistence or player-belief contract
* `DriverPerformanceProfileFactory`, which now only retains neutral weather as a defensive baseline rather than the production owner of weather truth
* weekend weather resolver/projector wiring under `Application/Game/RaceWeekend/Weather`
* current race-weekend bridge aggregation, which now depends on real dry/wet/setup/reliability/weather/mental/racecraft outputs plus boundary commits while still keeping public result shapes unchanged

### Desired direction

Keep replacing unfinished breadth incrementally behind the existing contracts.
The next safe work is a player-facing observability/reporting layer that consumes the new internal diagnostics without leaking hidden truth, or a persistence/lifecycle pass once the surrounding weekend/save flow genuinely requires long-lived continuity.

## 1.3A Step 8 bounded persistence is now live, but broader continuity and resume depth remain deferred

**Status:** Confirmed
**Severity:** Medium

### Issue

The Step 8 observability/evidence/belief/reporting layer now persists for player-team drivers, and weekend-end `DriverDynamicState` now persists for all entrants. The remaining debt is the intentionally deferred lifecycle outside that narrow boundary: event-local race-state windows, session carryover summaries, relationship/familiarity continuity, weather truth, and true mid-weekend resume are still not durable.

### Why this matters

The architecture is safer because player-facing reporting now restores from persisted observability state instead of hidden truth shortcuts, and the next weekend can restore bounded hidden continuity from persisted dynamic state. The remaining limit is that broader campaign memory and active-event resume still do not exist, and future work could still over-persist transient Step 8 helpers by convenience.

### Main risk

Future work could assume that:

* all Step 8 runtime continuity now persists just because observability and dynamic state do
* the internal bridge artifact store, `Step8SessionRaceStateOwner`, or `Step8SessionCarryoverSummary` are now long-lived lifecycle contracts
* persisted inbox messages are equivalent to persisted observability state
* the retained internal `DriverBeliefEstimateState` compatibility/helper packet could still be misused as if it were the future player-facing knowledge source

### Desired direction

Keep the new observability aggregate as the only authoritative player-knowledge source.
Keep persistence bounded to the explicit approved owners, keep that persistence separate from hidden driver truth and public Step 8 result DTOs, and do not let inbox persistence or bridge artifacts become shortcut replacements for the persisted observability boundary.

## 1.3B Step 8 structural hardening is in place, but the last bounded compatibility helper still exists

**Status:** Confirmed
**Severity:** Low

### Issue

The major Step 8 structural hardening pass is now implemented: bounded tuning is externalized, misleading live placeholder names are gone, and regression coverage is materially stronger. The remaining transitional element is the internal `DriverBeliefEstimateState` / `BeliefEstimateState` helper packet, which the live shell still mutates for bounded belief-only behavior.

### Why this matters

This is no longer architectural authority, but it is still present inside the live path. Future work could accidentally treat it as durable truth, as the player-facing knowledge source, or as permission to widen persistence around it.

### Main risk

* helper belief packets could be mistaken for authoritative observability state
* future work could try to persist or expose that packet directly for convenience
* later calibration work could start tuning around the helper packet rather than around the real observability aggregate

### Desired direction

Keep `DriverBeliefEstimateState` explicitly internal, non-persisted, and non-public.
Use `DriverObservabilityState` as the only player-knowledge authority.
Only retire the helper packet when the remaining live shell dependencies can be removed without reopening the current Step 8 architecture.

### Main risk

* cross-domain leakage
* duplicated business logic
* UI-driven state instead of domain state
* direct coupling between temporary and stable systems

### Desired direction

When in doubt, prefer:

* stable domain foundations first
* explicit orchestration/services
* later UI and simulation integration after backend ownership is clear

---

## 1.3 Current architecture documentation may lag behind codebase reality

**Status:** Confirmed
**Severity:** Medium

### Issue

The project now has architecture and spec documents, but some of them intentionally contain design guidance and placeholders for codebase inspection.

### Why this matters

If they are not completed and maintained against real code, they can drift from reality.

### Desired direction

A coding agent with codebase access should regularly complete/update:

* Current Architecture
* implementation statuses in system specs
* important file/entry point references

---

## 1.4 Progression workflow hardening is first-pass, not full recovery infrastructure

**Status:** Confirmed
**Severity:** Medium

### Issue

`TimeProgressionService` now persists explicit workflow state for high-risk progression attempts, but it still blocks unsafe retry rather than offering true resume/replay semantics.

### Why this matters

This is the right level of hardening for now, but deeper progression complexity could still surface recovery scenarios that need richer tooling later.

### Desired direction

Keep the current lightweight model unless concrete resume/recovery requirements emerge from future workflows.

---

## 1.5 Dashboard placeholder values are safer, but still temporary

**Status:** Confirmed
**Severity:** Medium

### Issue

Dashboard car/finance failures now surface explicit unavailable states, but driver/form indicators remain marked placeholders until the real underlying systems exist.

### Why this matters

This is much safer than fake valid-looking values, but the placeholders still need to remain visibly temporary and must not become hidden UI truth.

### Desired direction

Replace dashboard placeholders only when the authoritative underlying model exists.

---

# 2. Data and Historical World Limitations

## 2.1 Historical race dates are incomplete

**Status:** Confirmed
**Severity:** Medium

### Issue

Historical race dates are not always available in the current dataset.

### Current workaround

The game generates deterministic placeholder race dates when needed.

### Why this matters

This is acceptable for season flow, but it weakens historical fidelity and may later affect:

* realistic calendar timing
* finance cadence realism
* offseason boundaries
* event timing assumptions

### Desired direction

Improve world data quality over time and replace generated dates when reliable historical dates are available.

---

## 2.2 Real-world historical data coverage may be broad but uneven

**Status:** Suspected
**Severity:** Medium

### Issue

The world data foundation is strong in concept, but historical motorsport datasets often contain uneven coverage, inconsistent metadata, or missing contextual information.

### Why this matters

Later systems may require metadata not needed by the original scraping effort, such as:

* better team-season identity continuity
* more exact event structure data
* improved race date coverage
* more precise championship metadata

### Desired direction

Treat world data quality as a continuous improvement track rather than assuming the dataset is already sufficient for all future systems.

---

## 2.3 Curated approximation layers are necessary but must stay explicit

**Status:** Confirmed
**Severity:** Low

### Issue

Several systems intentionally use curated approximations instead of exact historical reconstruction, including:

* finances
* staff quality
* technical baselines
* development potential

### Why this matters

This is the correct design choice, but if hidden poorly it can create confusion about what is “historical truth” versus gameplay abstraction.

### Desired direction

Keep curated approximation systems explicit and well documented.

---

# 3. Sporting / Weekend Resolution Debt

## 3.1 Weekend resolver is still placeholder/randomized

**Status:** Confirmed
**Severity:** High

### Issue

The current weekend resolver is intentionally placeholder-based rather than driven by the future full simulation model.

### Why this matters

This is acceptable early, but it limits how meaningful current sporting outcomes are relative to team, driver, staff, and car systems.

### Main risk

If too many later systems start assuming placeholder-style outcomes, replacing the resolver becomes harder.

### Desired direction

Keep the resolver interface stable if possible, but plan for the internals to be replaced by the advanced simulation layer.

---

## 3.3 `WetTireInterfaceOutputs` is a scope-reduced subset of the spec

**Status:** Confirmed
**Severity:** Medium

### Issue

`WetTireInterfaceOutputs` currently exposes four fields: `EntrySlipModifier`, `ApexScrubModifier`, `ExitTractionSlipModifier`, `SupportLossFactor`.

The locked spec (`WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`) defines nine fields, including: `carcassHeatGenerationWetMultiplier`, `surfaceHeatGenerationWetMultiplier`, `coolingAssistWetFactor`, `standingWaterStressSpikeFactor`, `aquaplaneRiskFactor`, `lineSensitivityFactor`.

The five missing fields cover thermodynamic wet behavior and aquaplaning-style instability.

### Why this matters

The reduction is safe while the tire model is a placeholder. Once the real tire model is implemented, if these fields are not added at that point, the wet-to-tire interface will be permanently incomplete. The tire model will be blind to wet thermal assumptions and aquaplaning risk signals even though the spec explicitly requires it to consume them.

### Main risk

The missing fields are forgotten at tire model implementation time and the incomplete interface silently becomes the permanent architecture.

### Desired direction

When the real tire model is implemented, restore the full nine-field `WetTireInterfaceOutputs` contract as defined in the spec. The wet model already derives the necessary intermediate values to produce them.

---

## 3.4 `WetMentalHooks` are computed but not yet consumed by `MentalTransitionStage`

**Status:** Confirmed
**Severity:** Medium

### Issue

`DeterministicWetWeatherResolutionStage` correctly computes and emits `WetMentalHooks` (confidence strain, pressure increase, adaptation relief, visibility stress signals) every minisector.

`MentalTransitionStage.Process()` currently receives only `DriverImmediateConsequenceOutput` and `RacecraftEventResolutionOutput`. It does not receive `WetWeatherBehaviorOutput` and therefore ignores all wet mental hooks.

This is safe while `MentalTransitionStage` is a placeholder, because the placeholder produces neutral output regardless of inputs. It is not safe once the real mental transition logic is implemented.

### Why this matters

If the wet hooks are not wired in when the mental transition stage is implemented, the mental state will be weather-blind. Drivers will never accumulate confidence strain or pressure from difficult wet conditions, and the adaptation relief signal will be permanently discarded.

### Main risk

The mental transition stage is implemented without noticing the missing wet hook input. The model appears to work correctly in dry conditions, and the wet-weather gap is only visible through comparative wet/dry confidence behavior.

### Desired direction

When `MentalTransitionStage` is replaced with real behavior, `WetWeatherBehaviorOutput` must be added as an input, and all four `WetMentalHooks` signals must be consumed by the mental transition formulas. The `DriverSimulationPipeline.cs` wiring at lines 109–113 must be updated at the same time.

---

## 3.2 Potential risk of UI logic recomputing official sporting consequences

**Status:** Confirmed conceptually / Needs Codebase Confirmation
**Severity:** Medium

### Issue

A known issue was identified where post-weekend UI did not clearly show points gained, and the agreed fix direction was to expose processed official result data rather than recomputing points in the UI.

### Why this matters

Recomputing sporting results in presentation logic creates correctness drift and duplication.

### Desired direction

UI should consume official processed result data wherever possible.

---

# 4. Finance System Debt and Limits

## 4.1 Finance implementation state

**Status:** Resolved

Step 5 is fully implemented: `TeamFinanceState`, `FinancialTransaction`, `RecurringObligation`, `FinanceService`, `SqliteFinanceRepository`, `GameFinances.razor`. No remaining uncertainty.

---

## 4.2 Financial realism intentionally simplified

**Status:** Confirmed
**Severity:** Low

### Issue

The finance system is intentionally not a full accounting simulation.

### Why this matters

This is good design, but it means some real-world financial complexities are intentionally omitted.

### Known limits

* no deep accounting model
* no debt/loan system yet
* no full sponsor negotiation system yet
* no detailed infrastructure spending system yet

### Desired direction

Keep the abstraction readable while expanding only where gameplay value is clear.

---

## 4.3 Financial failure path is intentionally incomplete

**Status:** Deferred
**Severity:** Medium

### Issue

The game intends to support dismissal/game over if a team becomes financially unsustainable, but more advanced continuation paths (such as team switching) are deferred.

### Why this matters

This means financial failure may exist before the broader career-continuation design is ready.

### Desired direction

Treat current failure handling as a first-pass consequence model, not the final long-term career structure.

---

# 5. Staff System Debt and Limits

## 5.1 Staff implementation state

**Status:** Resolved

Step 6 is fully implemented: `StaffMember`, `TeamStaffStructure`, `SkillSet`, `StaffService`, `SqliteStaffRepository`, `GameStaffOverview.razor`, `StaffCandidates.razor`. No remaining uncertainty.

---

## 5.2 Staff system is intentionally abstract below department-head level

**Status:** Confirmed
**Severity:** Low

### Issue

Only key department heads are modeled as individuals. The rest of the organization remains abstract.

### Why this matters

This is the correct current abstraction level, but it limits some future organizational depth unless extension points remain clean.

### Desired direction

Do not prematurely model dozens of employees, but keep room for future deeper department layering where it adds value.

---

## 5.3 Poaching, morale, and staff politics are deferred

**Status:** Deferred
**Severity:** Low

### Issue

The first-pass staff system intentionally excludes:

* poaching between teams
* morale systems
* spontaneous resignation behavior
* deeper political dynamics

### Why this matters

This is acceptable for foundation building, but means the staff market will initially be cleaner and less dynamic than a mature version.

---

# 6. Car Development System Debt and Limits

## 6.1 Car / Development layer is live, but now depends on explanation and formula consistency

**Status:** Confirmed
**Severity:** Medium

### Issue

Step 7C is now implemented, so the main risk is no longer missing UI. The live car/development loop now depends on explanation payloads, projected launch values, and completion outcomes staying aligned as formulas evolve.

### Why this matters

This is now a visible management surface. If the calculations, forecast language, and outcome summaries drift apart, the player-facing technical layer will become harder to trust even if the formulas are internally correct.

### Desired direction

Keep launch forecasts, execution plans, outcome breakdowns, and UI summaries derived from the same authoritative calculation contracts.

---

## 6.2 Car attribute model is locked, but effective simulation formulas are not yet defined

**Status:** Confirmed
**Severity:** High

### Issue

The official first-pass car attribute set is defined, but the next simulation layer is still missing.

### Missing layer

Still needs dedicated design for:

* minisector weighting formulas
* driver/car interaction
* setup influence
* tire degradation interaction
* reliability interaction with pace/failures

### Why this matters

Without this bridge, the car model is well-structured but not yet connected to final race simulation.

---

## 6.3 Risk of overbuilding technical detail before gameplay loop is stable

**Status:** Confirmed
**Severity:** Medium

### Issue

Car development invites complexity very easily.

### Why this matters

It would be easy to drift into:

* low-level engineering simulation
* excessive part complexity
* manufacturing/logistics systems too early
* infrastructure subgames without core management value

### Desired direction

Keep the system at a management-game abstraction level, even with a full part system foundation.

---

## 6.4 Spec vs non-spec variation must stay configuration-driven

**Status:** Confirmed
**Severity:** Medium

### Issue

The same development architecture is intended to support both spec and non-spec series, with behavior shifted through configuration.

### Why this matters

If implemented carelessly, spec-series handling could fork into a separate disconnected subsystem.

### Desired direction

Protect the shared architecture and use profile/config-driven differences wherever practical.

---

## 6.5 Additional technical staff roles may expand Step 6 assumptions

**Status:** Confirmed
**Severity:** Medium

### Issue

Step 7 design assumes strong technical influence from roles such as:

* Chief Designer
* Chief Aero
* Head of Vehicle Performance

These are deeper than the original minimal Step 6 role list.

### Why this matters

There is a coordination risk between the staff foundation and the development foundation if the staff model is not extended carefully.

### Desired direction

Extend the staffing model deliberately rather than patching development logic around missing organizational concepts.

---

# 7. UI / UX Limits

## 7.1 UI may lag behind backend system maturity

**Status:** Confirmed
**Severity:** Medium

### Issue

Backend/domain work can advance faster than clean player-facing presentation.

### Why this matters

A management game only works if the player understands:

* current state
* consequences
* tradeoffs
* changes over time

### Main risk

Systems become technically present but not meaningfully usable because the UI does not surface them clearly.

### Areas to watch

* finance clarity
* staff comparison clarity
* project/development clarity
* post-weekend debrief clarity

---

## 7.2 Dashboard scope may become overloaded over time

**Status:** Suspected
**Severity:** Medium

### Issue

As more systems are added, the dashboard may drift into becoming an overloaded catch-all screen.

### Why this matters

The game needs strong dedicated areas for:

* finance
* staff
* development
* world exploration

### Desired direction

Use the dashboard as a hub/summary layer, not as the only serious management surface.

---

# 8. Documentation and Workflow Debt

## 8.1 Companion documents not yet created

**Status:** Deferred
**Severity:** Low

### Issue

Several companion documents were discussed but never created:

* Data Model Reference (entity/schema details)
* Series Rules & Economy Profiles (data catalog)

### Why this matters

As series coverage grows and the data model becomes more complex, a reference document for data structure would reduce context re-discovery work.

### Desired direction

These are low priority given the current comprehensive doc set. Create them only if concrete need arises.

---

## 8.2 Design documents and codebase state must be synchronized

**Status:** Confirmed
**Severity:** Medium

### Issue

The project now has strong design documents, but some implementation statuses are still “Needs Codebase Confirmation.”

### Why this matters

If design and code drift apart, future work will become less reliable.

### Desired direction

After each major coding pass, update:

* implementation status in roadmap/specs
* progress journal
* current architecture
* key debt items if resolved or worsened

---

# 9. Testing and Validation Risks

## 9.0 Automated test structure is still incomplete

**Status:** Confirmed
**Severity:** Medium

### Issue

The solution now has:

* `GrandPrixTycoon.Tests` executable smoke harness
* `GrandPrixTycoon.Tests.Unit`
* `GrandPrixTycoon.Tests.Integration`
* `GrandPrixTycoon.Tests.Support`

This is a real improvement, but coverage is still incomplete and split across old and new structures.

### Why this matters

Orchestration-heavy systems (season progression, finance progression, weekend completion, development persistence) are still the most likely sources of subtle regression bugs. The project now has safety nets, but the highest-risk cross-layer paths are not yet protected deeply enough.

### Desired direction

Current next additions should focus on:

* repository-backed `TimeProgressionService` integration coverage
* `RaceWeekendService.FinalizeAsync` recovery and idempotency coverage
* broader finance repository/progression interaction coverage
* migration of high-value smoke scenarios into the conventional test projects over time

---

## 9.1 Orchestration-heavy systems are likely under-tested until confirmed otherwise

**Status:** Confirmed
**Severity:** High

### Issue

Systems such as season flow, rules application, finance processing, and later development progression involve orchestration across multiple domains.

### Why this matters

These are exactly the systems where subtle bugs can appear even if each subsystem seems individually correct.

### Desired direction

Pay special attention to test coverage or validation for:

* calendar progression
* weekend resolution to official result conversion
* standings update correctness
* finance processing cadence
* project progression over time once Step 7 exists

---

## 9.2 Placeholder systems can hide validation debt

**Status:** Confirmed
**Severity:** Medium

### Issue

Placeholder systems often make it easy to postpone proper validation because outcomes are temporary anyway.

### Why this matters

Even placeholder pipelines should be validated for:

* consistency
* integration order
* correctness of downstream effects

### Desired direction

Do not assume “placeholder” means “not worth testing.”

---

# 10. Known Intentional Limits (Not Bugs)

## 10.1 The game is not aiming for full engineering realism

**Status:** Confirmed
**Severity:** None / Intentional limit

### Limit

The project deliberately does not aim to become a full engineering/CAD/CFD simulation.

### Why it is acceptable

The target is believable management realism, not exhaustive low-level technical simulation.

---

## 10.2 The game is not aiming for full accounting realism

**Status:** Confirmed
**Severity:** None / Intentional limit

### Limit

The finance model is intentionally simplified into a management-game economy layer.

### Why it is acceptable

This preserves readability and decision quality.

---

## 10.3 The game is not trying to micromanage every team employee

**Status:** Confirmed
**Severity:** None / Intentional limit

### Limit

Only key staff are modeled as individuals; broader staff layers remain abstract for now.

### Why it is acceptable

The project is focused on strategic organizational management, not HR simulation.

---

## 10.4 The project accepts staged placeholders as long as they remain replaceable

**Status:** Confirmed
**Severity:** None / Intentional limit

### Limit

Some systems are intentionally temporary during foundational development.

### Why it is acceptable

This allows a working game loop before final simulation depth exists.

---

# 11. Priority Debt to Revisit Soon

## Immediate priorities

1. **Expand layered test coverage** — use the new unit/integration structure to protect progression orchestration, finance persistence, and weekend completion
2. **Keep placeholder and bridge boundaries isolated** — do not let downstream systems depend on smoke-harness assumptions or resolver shortcuts
3. **Deepen repository-backed validation** — especially `TimeProgressionService`, `RaceWeekendService`, and finance side effects
4. **Tune and validate simulation bridge datasets** — now that the contract is hardened, the remaining risk is drift and weak profile coverage
5. **Keep documentation synchronized** — older “no tests exist” claims should not linger after architecture changes

---

# 12. Maintenance Rules for This File

When updating this document:

* add new debt items as they are discovered
* reduce severity or mark resolved when appropriate
* do not silently remove historical debt unless truly obsolete
* keep intentional design limits separate from accidental technical problems
* prefer clarity over exhaustiveness

This file should stay practical and honest.

---

## Summary

The project’s current main technical debt comes from three sources:

1. Intentional first-pass simulation placeholders and narrow datasets used to maintain a playable loop before final systems exist
2. Missing deep orchestration coverage — the new test structure exists, but the highest-risk cross-layer flows still need broader integration protection
3. Dataset/profile breadth — several profile-driven systems are now live and need stronger validation as series coverage expands

The most important near-term architectural priorities are:

* **Broaden the Step 8 track-demand dataset** — the bridge contract is live, but the data breadth behind it is still limited
* **Deepen remaining Step 8 behavior layers** — wet, racecraft, mental, setup, and reliability are still the main unfinished runtime hooks
* **Expand repository-backed orchestration tests** where cross-layer regressions become a proven blocker
* **Keep bridge/resolver boundaries isolated** — do not couple future systems to smoke-harness or placeholder-shaped assumptions
* **Keep documentation synchronized** with code after each major pass

## Test Coverage Update (2026-03-13)

Debt status correction after implementation:

* the repo no longer has zero automated coverage or zero test projects
* the new primary risk is no longer absence of structure, but incomplete migration and uneven depth across high-risk orchestration paths

Main remaining debt in this area:

* `TimeProgressionService` still needs stronger repository-backed integration coverage
* `RaceWeekendService.FinalizeAsync` still needs recovery/idempotency tests beyond repository round-trip validation
* finance persistence is now covered at repository level, but progression-wide interaction coverage remains thin
* the legacy executable harness is still useful, but it should not remain the only home for long-term regression protection

## Layer 1 Note (2026-03-12)

Layer 1 has now been strengthened with checkpoint-driven orchestration and a lightweight automated test harness.

Updated debt picture:

* the repo no longer has zero automated coverage, but finance persistence, contract expiry integration, and season transition still need broader tests
* financial failure now surfaces warnings and inbox items through time progression, but it is still only a first-pass consequence model
* season-end handling is stronger than before, but it is not yet a full multi-season transition system

## Layer 2 Note (2026-03-12)

Championship season state debt changed materially:

* the old split between standings storage assumptions and `GameSession.CurrentRound` has been reduced; championship state is now authoritative and the session round is synchronized as a projection
* the old championship tables are now legacy migration debt rather than the live architecture
* result amendments remain an explicit deferred item instead of an undocumented missing behavior
* team-result inputs are now supported by contract, but current race-weekend flow still derives them from driver points; this remains an acceptable but visible simplification
* lightweight automated coverage now includes championship application and validation, but correction/replay scenarios and full season-finalization integration still need broader tests

## Weekend Boundary Note (2026-03-12)

Weekend-pipeline debt changed materially:

* the old raw/scored/debrief overload around weekend results has been reduced; resolver output is now raw and officialization is explicit
* race-weekend finance no longer depends on implicit session-date reads, but completion-stage recovery is still only first-pass
* sprint/multi-race weekend support is safer at the contract level, but the live resolver/officalization path still only produces qualifying + feature-race sessions today
* weekend completion failure is no longer silent, but progression-stage failure currently blocks automatic retry rather than providing a richer resume flow

## Layer 4 Note (2026-03-12)

Layer 4 debt changed materially:

* the old feature-race-only sporting shortcut has been reduced; officialization can now accumulate multi-session championship points when the resolver supplies the required sessions
* rules config is now validator-checked, which reduces silent scoring/profile drift
* authoritative standings-delta output now exists, which reduces pressure for UI-side sporting inference
* the main remaining Layer 4 debt is now at the resolver boundary: supported sprint/multi-session rule sets can fail cleanly because the live resolver still emits only qualifying + feature-race output
* amendment/correction workflows remain explicit deferred debt rather than undocumented behavior

## Layer 5 Note (2026-03-12)

Layer 5 debt changed materially:

* finance failure is no longer only a warning/inbox concept; it now produces real restriction and failed-save consequences
* contract-linked salary obligation drift has been reduced through stable finance obligation references and sync hooks on major contract lifecycle paths
* weekend finance is more visible to the player, which reduces the old “money changed off-screen” problem
* the main remaining Layer 5 debt is now around breadth rather than absence: bonus-clause payouts, prize money, sponsor events, and richer staged recovery/bailout options are still deferred
* finance restriction policy is intentionally still simple and conservative; it protects operations rather than trying to model a full debt/recovery economy
## Layer 6 Update (2026-03-13)

Debt status correction after code verification:

* Car/R&D UI is no longer placeholder debt.
* Staff contribution hooks are no longer unwired; a first active integration now exists in production code.
* A lightweight automated test project now exists and includes direct coverage for staff-development integration scenarios.

Main remaining debt in this area:

* formula and balance tuning across more series/team-quality combinations
* deciding how much of the same staff-development model AI teams should consume in the short term
* avoiding explanation drift between the launch forecast, completion outcome, and future UI refinements

## Layer 7 Update (2026-03-13)

Debt status correction after code verification:

* the bridge is no longer missing a stable contract; a stronger event-performance contract now exists in production code
* energy deployment conditionality is no longer implicit-only; it is now expressed through series simulation profiles
* test coverage now includes bridge profile variation, explanation output, and setup-hook extraction behavior

Main remaining debt in this area:

* the curated track-demand dataset is still small and embedded in code rather than being a larger maintained data set
* permanent driver truth is still deterministically seeded scaffolding rather than a persisted/player-facing management system
* live setup, reliability, and weekend weather sourcing are now richer, but deeper mental/racecraft behavior is still unfinished
* the bridge explanation payload now exists, but future UI/read-model work still needs to decide how much of it to surface to players

## Track Tool Update (2026-03-14)

Debt status correction after raster-import implementation:

* raster track-map import is no longer fully deferred; the tool now has a first review-first image import path in production code
* geometry provenance is now safer because raster imports append explicit source and preprocessing notes before authored save
* alpha-blind preprocessing is no longer a known blocker; transparent-background PNGs are now masked correctly and common dark-background maps now use polarity-aware preprocessing plus border/frame-aware candidate scoring
* the main remaining debt in the authoring workflow is no longer "no raster path exists" or "common PNG imports collapse to the canvas edge", but "the raster path is intentionally conservative and still needs manual review"

Main remaining debt in this area:

* runtime gameplay still does not consume authored layouts, so the content pipeline is stronger than the live Step 8 runtime path
* raster extraction is now substantially more robust around loop closure, and the review window now has narrow cleanup actions plus reversible smoothing preview, but the cleanup model is still ordered-point-based rather than branch-aware for especially messy historical source images
* auto-polarity and auto-mode heuristics are much safer for common PNG maps, but they are still heuristics and can still need manual opposite-polarity retry on unusual source art
* the new track-band centerline path is now distance-field / medial-axis-driven rather than only thinning-driven, but it is still an in-house approximation rather than a dedicated imaging-library implementation of full medial axis
* direct raster preview editing now exists for point insertion, movement, and smoothing, but it is still intentionally limited to ordered scaffold edits rather than freeform redraw or point reordering
* marker authoring and broader multi-layout review ergonomics remain deferred
* canonical save is now correctly blocked for open scaffolds and self-crossing geometry, but that also means especially rough imports may require more cleanup passes before they can become authored runtime content
