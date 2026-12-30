# Progress Journal

## Purpose

This document is a chronological working journal of project progress.

It should record:

* what was implemented
* what changed in the design direction
* what was decided during planning discussions
* what is still incomplete
* what follow-up work is required

Unlike the **Development Roadmap**, which is ordered by planned steps, this file is ordered by actual progress over time.

Unlike the **Feature Decisions Log**, which records stable decisions, this file should capture the evolution of the project and its current state at different moments.

---

## How to Use This Document

Use this file to:

* quickly understand what happened recently
* keep track of implementation progress and planning progress
* preserve temporary context that may not belong in stable vision/spec documents
* identify unfinished work and recent blockers

When updating this file:

* add new entries rather than rewriting old ones
* keep entries date-based or milestone-based
* separate implemented progress from design/planning progress when useful
* clearly label placeholders, compromises, and unresolved items

This file should be practical and easy to scan.

---

## Suggested Entry Format

Each entry should ideally contain:

* **Date / period**
* **Area**
* **Status**
* **What changed**
* **What remains / next step**
* **Notes / risks**

Contributors do not need to follow this rigidly every time, but entries should remain readable and chronological.

---

## Status Legend

* **Implemented** = completed and present in usable form
* **In Progress** = partially done / actively being worked on
* **Planned** = agreed but not started
* **Placeholder** = temporary implementation meant to be replaced later
* **Design Locked** = design decision agreed even if implementation is not complete
* **Needs Codebase Confirmation** = expected based on planning, verify in code

---

## Entry 055 - Step 8 driver-model batch 11 implemented: bounded persistence and restore

**Area:** Race weekend simulation / driver observability / save-load lifecycle
**Status:** Implemented

### What changed

The Step 8 lifecycle boundary now persists only the state that has a real save/load need, while keeping the rest of the runtime transient:

* `SqliteGameStateDatabase` now creates bounded Step 8 persistence tables:
  * `driver_observability_state`
  * `driver_dynamic_state`
* a new `IDriverStep8StateRepository` / `SqliteDriverStep8StateRepository` now owns versioned SQLite persistence for:
  * player-team `DriverObservabilityState`
  * all-entrant `DriverDynamicState`
* `DriverInsightService` is no longer runtime-cache-only for team insights:
  * it now loads prior persisted observability state before computing `IsNew` flags and inbox dedupe
  * it now persists updated observability belief/evidence/reporting/delivery state after publishing player-team debrief output
  * `GetTeamInsightsAsync(...)` now restores the team-management surface from persisted observability rows rather than from hidden truth or same-run bridge artifacts
* `RaceWeekendService.FinalizeAsync(...)` now snapshots weekend-end `DriverDynamicState` for every simulated entrant before clearing the same-run Step 8 artifact
* `RaceWeekendSimulationContextFactory.CreateAsync(...)` now rehydrates persisted dynamic state onto newly seeded `DriverSimulationFoundation` instances for the next weekend/session flow
* deterministic coverage now proves:
  * observability state round-trips through SQLite with evidence, belief, reporting, and delivery bookkeeping intact
  * reload-safe inbox dedupe still works through persisted delivery records
  * the player-team insights surface survives a fresh service instance
  * persisted dynamic state is reapplied while familiarity/relationship state still reseeds
  * forbidden transient packets and forbidden headline skill fields are still not persisted

### What remains / next step

* `DriverRelationshipState`, `DriverFamiliarityState`, `WeekendWeatherTruth`, `Step8SessionCarryoverSummary`, and `Step8SessionRaceStateOwner` windows remain intentionally transient
* `Step8BridgeArtifactStore` remains same-run only; it is not a save payload or replay system
* there is still no mid-weekend/minisector resume path; save/load now restores bounded continuity for completed lifecycle owners, not an event replay stream
* the compatibility `DriverBeliefState` packet still exists but remains non-authoritative and non-persisted
* the next recommended batch is either:
  * relationship/familiarity persistence only if a concrete management flow now depends on it, or
  * broader consumption of the persisted observability layer on additional management surfaces without widening Step 8 race-result DTOs

### Notes / risks

* this remains a bounded persistence pass, not a persistence-everything rewrite
* hidden truth, belief state, report delivery state, and public Step 8 result DTOs remain separate
* public `SimulationBridgeResult` / `EntrantEventPerformanceProfile` surfaces remain unchanged
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 054 - Step 8 driver-model batch 10 implemented: broader report delivery surfaces and bounded orchestration

**Area:** Race weekend simulation / driver observability / management-facing delivery
**Status:** Implemented

### What changed

The observability/reporting layer now reaches broader player-facing surfaces without changing the authoritative Step 8 runtime seam:

* `DriverReportingState` now carries bounded delivery bookkeeping and latest-insight summaries in addition to warning and insight flags
* a new runtime-only `DriverInsightRuntimeStore` and `DriverInsightService` now package player-team debrief output into:
  * persisted inbox messages for concise surfacing
  * runtime-local team-management insight cards for richer follow-up review
* `RaceWeekendService.FinalizeAsync(...)` now publishes player-team debrief output into that delivery service after the same authoritative debrief is built
* `GameTeamOverview.razor` now has a live `Driver Insights` card showing:
  * latest impression headline
  * unlocked insight chips
  * active warning state
  * evidence/provenance badges
  * `New` markers for insights not previously surfaced in the current runtime session
* the existing inbox flow is now reused for Step 8 delivery:
  * only top-priority newly changed insights generate inbox items
  * duplicate spam is suppressed by surface + driver + report-type + content-hash delivery records
  * inbox items deep-link back into the existing team-management surface rather than widening Step 8 result DTOs
* deterministic coverage now proves:
  * multiple report types can be packaged into latest-insight summaries
  * new insights surface once
  * duplicate inbox spam is prevented
  * team-management surface view models consume only observability-owned outputs
  * the authoritative diagnostics -> observability -> delivery path still runs on the same single Step 8 shell

### What remains / next step

* rich driver-insight summaries remain runtime-local only; app restart/save-load still drops the team-overview card state by design
* the inbox persists concise surfaced messages, but that inbox persistence is not observability-state persistence
* dashboard action-center integration, a dedicated scouting screen, and broader historical insight browsing remain deferred
* the next recommended batch is either:
  * a bounded persistence/lifecycle pass for observability delivery state once save/resume truly needs it, or
  * broader management/report consumption on additional existing pages while keeping the same observability boundary

### Notes / risks

* this is not a persistence/save-schema pass
* public `SimulationBridgeResult` / `EntrantEventPerformanceProfile` surfaces remain unchanged
* no hidden-truth values are exposed directly through inbox or team-management delivery
* delivery bookkeeping remains separate from belief truth and hidden truth

---

## Entry 053 - Step 8 driver-model batch 9 implemented: player-facing observability, belief, and debrief reporting

**Area:** Race weekend simulation / driver model / management-facing reporting
**Status:** Implemented

### What changed

The next Step 8 execution batch is now live on top of the same single authoritative minisector shell:

* a distinct observability-owned state family now exists in `GrandPrixTycoon.Domain/Simulation/Drivers/DriverObservabilityContracts.cs`
  * `DriverObservabilityState`
  * `DriverEvidenceLedger`
  * domain-scoped `BeliefEstimate` blocks
  * `DriverReportingState`
  * `DriverVisibilityFlags`
  * confidence-limited `DriverReportOutput` structures
* the new observability layer is explicitly separate from hidden driver truth and from the older thin compatibility `DriverBeliefState`
* `RaceWeekendSimulationBridge.BuildInternal(...)` now feeds an internal observability artifact with per-entrant session summaries and minisector execution traces without widening `SimulationBridgeResult` or `EntrantEventPerformanceProfile`
* `DriverWeekendObservabilityService` now ingests evidence from the live Step 8 runtime, including:
  * session projection breakdowns
  * startup competitive context
  * qualifying-to-race carryover summaries
  * owner/runtime battle window traces
  * wet-running context
  * setup and issue-burden signals
  * bounded mental trend summaries
  * racecraft event outcomes
  * session-end official outcomes
* belief recomputation is now live with:
  * repeated-evidence confidence growth
  * contradiction-sensitive confidence reduction
  * freshness decay
  * dry-versus-wet context separation
  * visibility gating for sections/widgets
* management-facing reporting is now generated from belief state only, not from hidden truth:
  * scouting-style summary
  * session debrief
  * qualifying-to-race carryover insight
  * wet read
  * pressure read
  * setup read
  * longitudinal review
* `RaceWeekendService.FinalizeAsync(...)` now attaches a debrief-facing `WeekendDriverDebrief` payload to `WeekendCompletionResult`
* `RaceWeekendPage.razor` now renders a first live driver debrief section for the player team after results are confirmed
* MAUI DI/runtime wiring was corrected so the live app uses the same deterministic Step 8 runtime depth already assumed by the Step 8 shell/tests instead of older placeholder stage registrations
* deterministic unit/integration coverage now protects:
  * evidence provenance
  * confidence growth/contradiction/staleness behavior
  * wet gating
  * uncertainty-aware report wording
  * no raw internal packet-name leaks
  * unchanged public Step 8 result surfaces
  * same-run bridge diagnostics -> observability -> debrief integration

### What remains / next step

* observability state is still runtime/debrief-local; persistence/save-schema support remains intentionally deferred
* the first live player-facing surface is the race-weekend debrief only; broader inbox/scouting/longitudinal management surfaces remain later work
* the old thin `DriverBeliefState` compatibility packet still exists and should be retired later once no older runtime code depends on it
* the next recommended batch is a persistence/lifecycle pass for observability and selected Step 8 continuity only if the surrounding save/weekend flow now truly needs it; otherwise the next safe product-facing batch is a broader scouting/inbox/report-delivery layer built on the new observability state

### Notes / risks

* this is not a truth/persistence redesign and not a balancing pass
* the single authoritative Step 8 runtime path was preserved
* public Step 8 bridge/result DTOs remained unchanged
* no exact hidden driver truth values are exposed through the new debrief layer
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 052 - Step 8 driver-model batch 8 implemented: broader event-scoped competitive continuity and internal traceability

**Area:** Race weekend simulation / driver model / comparative race-state ownership
**Status:** Implemented

### What changed

The next Step 8 execution batch is now live on the same single authoritative minisector shell:

* broader comparative continuity is now owned upstream instead of being mostly pairwise-local:
  * `Step8SessionProjectionModel` now builds a per-session field snapshot plus per-entrant startup context rather than only scalar projected order and narrow carryover
  * startup context now includes nearby-field windows, projected opportunity/threat pressure, pack compression, and structured projection breakdowns for setup confidence, setup burden, wet readiness, issue burden, confidence, form, and recovery read
  * `Step8SessionCarryoverSummary` now keeps structured diagnostic signals explaining what carryover evidence fed the next session
* `Step8SessionRaceStateOwner` is now a stronger authoritative runtime owner of comparative context:
  * it now consumes the broader field snapshot at session start
  * it owns primary attack/defense targets, nearby-field windows, pressure/threat shaping, confrontation continuity, traffic continuity, and issue-management continuity across minisectors
  * battle and traffic shaping now react to more than one rival in the nearby field even though racecraft still consumes the existing bounded local event packets
* `RaceWeekendSimulationBridge` now orchestrates around the owner and session field snapshots without retaining the older synthetic comparative helper path
* management-facing internal traceability is now richer without widening the public bridge/result family:
  * new internal diagnostic records now capture session projection breakdowns, startup carryover, startup comparative context, and owner window traces through the simulated session
  * `RaceWeekendSimulationBridge.BuildInternal(...)` now exposes those internal diagnostics to deterministic tests while `Build(...)` still returns the unchanged public `SimulationBridgeResult`
* deterministic coverage now proves:
  * broader nearby-field continuity and startup context
  * owner authority over comparative continuity
  * stable internal diagnostics without public-surface expansion
  * unchanged public contracts and existing non-persistence guardrails

### What remains / next step

* persistence/save-schema support for driver dynamic state, relationship state, session race-state continuity, session carryover summaries, and weekend weather truth remains intentionally deferred
* Step 8 still does not expose the new comparative diagnostics publicly; player-facing observability/reporting remains a later layer
* the runtime-owned comparative continuity remains event-scoped only; it is not a campaign-memory or full race-control persistence system
* the next recommended batch is either:
  * a player-facing observability/reporting pass that consumes the new internal diagnostics cleanly, or
  * a persistence/lifecycle pass once the surrounding weekend/save flow genuinely requires long-lived continuity

### Notes / risks

* this is still not a balancing pass
* the canonical 12-stage minisector order, single authoritative runtime path, unchanged public bridge/result family, and current wet/tire/mental/racecraft ownership boundaries were preserved
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 051 - Step 8 driver-model batch 7 implemented: deeper setup/reliability breadth and bounded session carryover

**Area:** Race weekend simulation / driver model / session continuity
**Status:** Implemented

### What changed

The next Step 8 execution batch is now live on the same single authoritative minisector shell:

* setup follow-through is materially deeper without becoming permanent driver truth:
  * `DriverPerformanceProfileFactory` now seeds setup mismatch from a richer combination of car characteristics, track demand, driver execution style, and current session context
  * setup mismatch and setup confidence now influence local extraction, phase execution, balance tolerance, tire stress generation, mistake exposure, and racecraft-base decision quality more coherently across the shell
  * setup quality is now interpreted at session level through runtime-only carryover rather than stopping at isolated local penalties
* reliability and issue-management breadth is now more session-shaped:
  * active issue severity now more strongly affects preservation behavior, pace realization, mistake exposure, battle willingness, defense stability, and attack commitment
  * repeated issue burden now feeds existing mental/cadence hooks more coherently instead of acting only as isolated local penalties
  * issue context now changes comparative session projection and race-state startup behavior inside the same Step 8 event
* Step 8 now has richer bounded session-to-session competitive context inside one event:
  * new internal `Step8SessionProjectionModel` logic builds deterministic projected-order scoring and a bounded `Step8SessionCarryoverSummary`
  * qualifying now feeds forward setup confidence, issue burden, battle intensity, wet adaptation read, and comparative form into the next session's starting runtime context
  * `RaceWeekendSimulationBridge` now resets session-external runtime state per session while carrying dynamic mental/relationship state plus the bounded carryover summary
  * `Step8SessionRaceStateOwner` now consumes the same projection/carryover logic when seeding opening local order, threat, and confrontation continuity
* public Step 8 bridge/result surfaces remain unchanged
* deterministic coverage now proves:
  * stronger setup propagation through shared outputs, tire demand, local baseline resolution, and racecraft-relevant behavior
  * broader issue-burden follow-through through local behavior, mental hooks, and session projection
  * bounded qualifying-to-race carryover through runtime-owned containers only
  * unchanged public result shapes, canonical order preservation, and forbidden-stat guardrails

### What remains / next step

* persistence/save-schema support for driver dynamic state, relationship state, session race-state continuity, session carryover summaries, and weekend weather truth remains intentionally deferred
* Step 8 still does not expose richer internal continuity or burden diagnostics on the public bridge/result family
* the runtime-owned carryover summary is event-scoped only; it is not a campaign-memory system
* the next recommended batch is broader full-grid competitive continuity and management-facing validation/traceability on top of the existing shell, while keeping persistence and public-surface expansion deferred unless the surrounding lifecycle genuinely requires them

### Notes / risks

* this is still not a balancing pass
* the canonical 12-stage minisector order, single authoritative runtime path, upstream weather truth architecture, and current ownership boundaries were preserved
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 050 - Step 8 driver-model batch 6 implemented: cadence-aware mental commits and upstream session race-state ownership

**Area:** Race weekend simulation / driver model / session runtime ownership
**Status:** Implemented

### What changed

The next Step 8 execution batch is now live on the existing single authoritative shell:

* mental lifecycle depth is no longer mostly immediate local reaction:
  * minisector processing still applies bounded acute local shocks immediately where appropriate
  * `DriverMentalLifecycleCoordinator` now accumulates minisector-level mental evidence into lap summaries
  * lap summaries now commit at lap boundary, session summaries now commit at session boundary, and weekend carryover now commits once after qualifying plus race
  * confidence, pressure, recovery, form, morale, and limited relationship write-backs now respond differently at minisector, lap, session, and weekend cadence boundaries
* Step 8 now has a stronger upstream runtime owner for local confrontation continuity:
  * new `Step8SessionRaceStateOwner` owns projected nearby order, local opponent pairing, ongoing attack/defense carryover, traffic pressure carryover, and issue-management continuity across minisectors within the same session shell run
  * `RacecraftContinuityContext` is now part of the internal racecraft context packet so owned continuity can flow into racecraft deterministically
* `RaceWeekendSimulationBridge` is no longer the main ad hoc author of local battle state:
  * the bridge now orchestrates the shell and session boundaries
  * local confrontation context is requested from the session race-state owner instead of being invented inline each minisector
  * qualifying-to-race carryover is now bounded session mental carryover rather than accidental weather-state leakage
* the public Step 8 bridge/result family remains unchanged
* deterministic coverage now proves:
  * lap accumulation and lap commits
  * session-summary mental effects
  * weekend carryover preparation
  * acute-shock vs slower-trend separation
  * battle / traffic / issue continuity across minisectors
  * race-state owner authority as the source for racecraft continuity

### What remains / next step

* persistence/save-schema support for driver dynamic state, relationship state, session race-state continuity, and weekend weather truth remains intentionally deferred
* the session race-state owner is runtime-only and local to the current shell run; it is not yet a broader full-grid race-control system
* broader relationship-management depth remains conservative
* the next recommended batch is broader Step 8 session breadth on top of the new cadence and race-state ownership layer:
  * deeper setup and reliability follow-through
  * richer session-to-session competitive context where it materially improves management-facing realism
  * persistence only when the surrounding lifecycle genuinely requires it

### Notes / risks

* this is still not a balancing pass
* the canonical 12-stage minisector order, existing public bridge/result surfaces, weekend weather truth ownership, and single authoritative Step 8 path were preserved
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 049 - Step 8 driver-model batch 5 implemented: mental runtime, racecraft events, and richer issue follow-through

**Area:** Race weekend simulation / driver model / bridge runtime
**Status:** Implemented (bounded first real behavior pass)

### What changed

The next real Step 8 driver-model batch is now live on the existing single authoritative minisector shell:

* placeholder-compatible mental stages were replaced by deterministic runtime mental behavior:
  * `DeterministicMentalRuntimeInfluenceStage` now produces non-neutral delivery, adaptation-trust, mistake-escalation, risk-compression, pressure-execution, and recovery-momentum modifiers from current dynamic state plus runtime context
  * `DeterministicMentalTransitionStage` now owns bounded confidence, pressure, recovery, form, and limited morale transitions from wet hooks, racecraft hooks, issue burden, and local execution summaries
  * permanent `DriverProfileTruth` still remains immutable; mental effects continue to modify realization rather than talent truth
* placeholder-compatible racecraft stages were replaced by deterministic event-driven resolution:
  * `DeterministicRacecraftTriggerStage` now authorizes one event at a time from the existing trigger family instead of always returning `None`
  * `DeterministicRacecraftResolutionStage` now resolves overtakes, defense, starts/restarts, traffic interactions, and issue-management interventions from shared outputs, wet context, tire support, local geometry, issue context, and mental runtime influence
  * racecraft outputs remain event-local only: timing, spacing/position, stability exposure, and mental hooks
* issue-management follow-through is now materially richer on the live shell:
  * active issues and issue severity now compress execution and racecraft willingness more explicitly
  * issue-management quality now matters in issue-event resolution, local pace follow-through, and mental burden signaling
  * issue burden now flows into mental pressure/recovery handling instead of stopping at baseline pace penalties
* `RaceWeekendSimulationBridge` now synthesizes a temporary internal local battle/traffic context per minisector/session run so the existing Step 8 shell can resolve real racecraft events without widening public bridge results or introducing a second path
* the bridge aggregation still returns the same `SimulationBridgeResult` / `EntrantEventPerformanceProfile` family, but its effective performance now reads the immediate adjusted execution coming out of the single Step 8 shell
* deterministic coverage was expanded to prove confidence shock/recovery, pressure growth under wet/issue/battle stress, overtakes/defense/traffic outcomes, issue-management mental hooks, canonical order preservation, public contract stability, and forbidden-stat guardrails

### What remains / next step

* relationship write-backs are now minimally live only for narrow engineer-support continuity; broader interaction-driven relationship management remains intentionally conservative
* the synthetic local battle/traffic context inside `RaceWeekendSimulationBridge` is a temporary internal source until a richer upstream race-state feed exists
* persistence/save-schema work for driver dynamic state, relationship state, and weekend weather truth remains intentionally deferred
* bridge/result surfaces remain unchanged and still do not expose racecraft/mental diagnostics publicly
* the next recommended batch is Step 8 lifecycle depth:
  * lap/session/weekend mental commit cadence
  * broader ongoing battle continuity
  * deeper race-state ownership upstream of the current synthetic local context

### Notes / risks

* this is still not a balancing pass
* the pipeline order, wet/tire ordering, and single authoritative Step 8 path were preserved
* no persisted `wetSkill`, `overtakeSkill`, `defenseSkill`, `trafficSkill`, or `startSkill` were introduced

---

## Entry 048 - Step 8 driver-model batch 4 implemented: upstream weekend weather truth

**Area:** Race weekend simulation / driver model / weekend context assembly
**Status:** Implemented

### What changed

The Step 8 runtime now has one deterministic upstream owner for weekend/session weather truth:

* `WeekendWeatherTruth` and `SessionWeatherTruth` now live in the Step 8 application layer under `Application/Game/RaceWeekend/Weather/`
* `IWeekendWeatherTruthResolver` is now resolved once during `RaceWeekendSimulationContextFactory.CreateAsync`, producing hidden per-session weather truth for the currently simulated Step 8 sessions
* `RaceWeekendSimulationContext` now carries optional hidden `WeekendWeatherTruth`; driver truth containers were not widened and do not own weather truth
* `SessionWeatherTrackStateProjector` now maps one `SessionWeatherTruth` onto the existing baseline `WeatherTrackState` when a specific session shell run is assembled
* `RaceWeekendSimulationBridge` now runs the existing single driver-model shell separately for qualifying and feature race, projecting session-local weather and session driving mode onto a fresh entrant clone for each run
* the shared bridge-facing result family remains unchanged:
  * qualifying pace now comes from the qualifying shell run
  * race pace plus shared authoritative performance/modifier outputs remain feature-race-authoritative
* the existing wet modifier layer is now activatable through the real weekend/session assembly path instead of only by manually supplied non-neutral weather test inputs
* deterministic coverage now protects resolver determinism, per-session variation, runtime projection, wet activation through the unchanged shell, architectural separation from driver truth, contract stability, and controlled dry-neutral fallback

### What remains / next step

* intra-session weather evolution remains deferred
* player-facing forecast/reporting remains deferred
* persistence/save-schema support for weekend weather truth remains deferred
* mental and racecraft still remain the main placeholder-compatible Step 8 behavior layers
* the next recommended batch is deeper mental/racecraft and issue-management follow-through on the same Step 8 seam, now that live weather sourcing exists

### Notes / risks

* this is still an ownership/integration pass, not a weather gameplay redesign
* only the currently simulated Step 8 session types (`Qualifying`, `FeatureRace`) receive resolved hidden truth in this MVP
* `DriverPerformanceProfileFactory` still seeds neutral baseline weather as a defensive fallback, but it is no longer the production owner of wet-activation truth

---

## Entry 047 - Step 8 driver-model batch 3 implemented: wet layer + richer setup/reliability follow-through

**Area:** Race weekend simulation / driver model / bridge runtime
**Status:** Implemented

### What changed

The next real behavior layer is now live on top of the existing Step 8 driver-model shell:

* `RaceWeekendSimulationContextFactory` now resolves track and series simulation profiles before entrant assembly and passes both into `IDriverPerformanceProfileFactory`
* `DriverPerformanceProfileFactory` no longer seeds mostly flat runtime setup/reliability refs:
  * `SetupBalanceState` is now deterministically seeded from car `SetupWindow`, track minisector mix, driver balance sensitivities, comfort biases, and stable keys
  * `VehiclePerformanceState` is now deterministically seeded from car reliability plus track/series reliability stress, including first runtime use of `HasActiveIssue` and `IssueSeverity`
  * the live factory still seeds dry-neutral `WeatherTrackState` because no upstream weekend-weather source exists yet
* the old wet no-op stage was replaced by a real deterministic wet modifier layer through `DeterministicWetWeatherResolutionStage` and `DriverSimulationDeterministicWetModel`
* wet behavior now modifies shared execution outputs, mistake exposure, balance tolerance, tire interaction context, wet mental hooks, and racecraft-base context through the existing canonical packets rather than creating a second simulation path
* tire-input assembly and baseline local pace/mistake resolution now carry wet/setup/reliability context through the live runtime:
  * setup mismatch now has stronger local extraction, balance-tolerance, and mistake-exposure consequences
  * active issues and non-neutral reliability now affect local execution, tire demand shaping, preservation intent, reliability buffer, and mistake exposure
* the 12-stage minisector order, the single authoritative runtime path, and the existing Step 8 bridge result family were preserved
* deterministic regression coverage was expanded for wet behavior, setup seeding/propagation, reliability follow-through, and bridge integration on the unchanged result surface

### What remains / next step

* mental and racecraft stages are still placeholder-compatible beyond consuming richer wet/setup/reliability-aware base context
* the live factory still has no upstream weather source, so wet behavior is only active when non-neutral `WeatherTrackState` is supplied to the shell
* drying-line/off-line wet sophistication remains deferred because the live weather contracts do not yet expose the required packet detail
* persistence for driver-model truth/runtime state remains intentionally deferred

### Notes / risks

* this remains an implementation pass, not a balancing pass
* the wet layer is real, but it is intentionally constrained to the current canonical weather/tire packet shapes

---

## Entry 016 - Step 8 driver-model foundation batch

**Area:** Race weekend simulation / driver model / track layout contracts
**Status:** Implemented

### What changed

The first executable driver-model foundation batch is now live in code:

* `GrandPrixTycoon.Domain/Simulation/Drivers` now owns the canonical minisector enums plus the first stable driver-model contract families for truth, dynamic state, familiarity, directional relationships, player belief, shared derivation packets, wet/tire/racecraft/mental packets, and runtime outputs
* `SimulationEntrant` now carries a `DriverSimulationFoundation` packet instead of the earlier scalar `DriverBridgeInput` placeholder
* `DriverPerformanceProfileFactory` now seeds deterministic driver truth/runtime containers and neutral external refs rather than emitting headline scalar execution stats
* the new `DriverSimulationPipeline` makes the 12-step minisector order explicit in code and returns traceable stage outputs
* placeholder wet, tire, racecraft, and mental stages are wired as neutral deterministic adapters so the shell compiles and runs without claiming final behavior
* `RaceWeekendSimulationBridge` now executes the driver shell across track minisectors and aggregates the results back into the existing `EntrantEventPerformanceProfile` contract
* track-layout application/tool/test code now consumes the shared domain minisector enums instead of Application-local duplicates
* deterministic unit tests were added for contract ownership separation, canonical pipeline order, neutral no-op execution, and bridge integration
* the unrelated `TrackLayoutToolViewModelTests` preview tuple blocker was repaired as part of the verification pass

### What remains / next step

* replace the neutral wet/tire/racecraft/mental placeholder stages with real behavior implementations batch by batch
* decide when driver-model truth/dynamic state should be persisted into save-state repositories
* deepen authored track-demand usage and later session/lap lifecycle wiring on top of the new shell

### Notes / risks

* the shell is architectural scaffolding, not a balancing pass
* placeholder outputs are intentionally neutral and should not be mistaken for tuned gameplay behavior

---

## Entry 015 - Cross-cutting architecture hardening pass

**Area:** Architecture / progression / dashboard / validation
**Status:** Implemented

### What changed

The project added a focused hardening pass ahead of deeper Step 8 work:

* `TimeProgressionService` now persists lightweight workflow state through `ITimeProgressionWorkflowRepository`
* progression failures now distinguish retry-safe failures from blocked/manual-recovery-required failures after side effects may already have run
* dashboard-entry seed orchestration moved out of `Dashboard.razor` into `GameSessionBootstrapService`
* dashboard car/finance reads now use explicit unavailable states instead of fake zero-value fallbacks
* simulation and development profile families now have validator classes, not only rules profiles
* regression coverage was extended for progression workflow persistence and profile validation

### What remains

* progression workflow state is still first-pass hardening, not a full resume/replay framework
* dashboard driver/form metrics remain explicit placeholders until a proper driver model exists
* JSON session persistence is still a save/session shell alongside SQLite-backed authoritative state

### Notes / risks

This was intentionally implemented as a narrow hardening pass, not a broad transaction or infrastructure rewrite.

---

# Journal Entries

## Entry 001 — Historical world data foundation established

**Area:** Data / world model
**Status:** Implemented / Needs Codebase Confirmation for exact coverage

### What changed

The project established a real historical motorsport world-data foundation built from scraped Wikipedia data.

Known covered concepts include:

* series
* seasons
* races
* drivers
* team entries
* race results

Coverage is understood to span roughly **2000–2025**.

### Why it matters

This created the real-world base identity of the game and enabled both encyclopedia-style browsing and the future management layer.

### What remains

* confirm exact coverage and gaps in code/database
* improve data quality over time
* extend metadata where later systems require it

### Notes / risks

The project intentionally uses curated/approximate system layers on top of this real world-data base rather than attempting perfect reconstruction in every subsystem.

---

## Entry 002 — Database exploration / encyclopedia UI available

**Area:** UI / world exploration
**Status:** Implemented / Needs Codebase Confirmation for exact screen set

### What changed

The game includes an exploration interface that lets the player browse the motorsport database.

Known browse targets include:

* series
* seasons
* races
* drivers
* teams
* team seasons
* race details

### Why it matters

This reinforces the project’s identity as a game rooted in real motorsport history.

### What remains

* confirm exact routes/pages/components
* keep this separate from active gameplay state where appropriate
* improve presentation and link depth over time if needed

---

## Entry 003 — Base game start flow established

**Area:** Save / active game context
**Status:** Implemented / Needs Codebase Confirmation for exact structure

### What changed

The project established basic game flow for:

* save selection
* team selection
* game start
* base dashboard access

### Why it matters

This created the playable entry point into the management loop.

### What remains

* confirm exact persistence/session model in code
* expand team identity loading as more systems come online

---

## Entry 004 — Step 1 completed: calendar and date progression backbone

**Area:** Core season progression
**Status:** Implemented

### What changed

A calendar and date progression system was implemented to move the game through a championship season.

Known implemented concepts:

* in-game date tracking
* event-driven timeline progression
* season calendar support
* progression to next important event
* race weekend triggers
* season start/end event hooks or support

### Important compromise

Historical race dates are not always stored.
When missing, the game uses generated placeholder dates.

### Locked design direction

If historical dates exist, use them. Otherwise:

* generate mock race dates
* distribute them across the year based on race order
* add small randomization
* keep generation deterministic per save

### Why it matters

This is the backbone of the management loop and a dependency for finance, development, and event resolution.

### What remains

* improve historical race-date data when available
* confirm exact event model and progression flow in code

---

## Entry 005 — Step 2 completed: championship season state

**Area:** Sporting state
**Status:** Implemented

### What changed

A championship season state system was implemented to track sporting progression.

Known tracked state includes:

* current round
* completed races
* remaining races
* driver standings
* team standings

### Why it matters

The game now has a persistent sporting context rather than isolated event outcomes.

### What remains

* confirm exact aggregate/model structure in code
* later connect more downstream systems to official championship progression

---

## Entry 006 — Step 3 completed: race weekend pipeline with placeholder resolver

**Area:** Weekend resolution
**Status:** Implemented with Placeholder resolver

### What changed

A race weekend pipeline was implemented to create a playable season loop before the final simulation exists.

Known implemented elements:

* race weekend trigger from calendar
* weekend context builder
* placeholder race resolver
* result output
* championship integration
* race completion flow
* result screen/debrief support

### Important compromise

The current resolver uses placeholder/randomized logic.
Known placeholder behavior includes randomized qualifying and race classification.

### Locked design direction

The resolver is intended to be replaceable and should not become the permanent location for championship rules or deep simulation logic.

### What remains

* later replace with advanced race simulation
* confirm exact code boundaries so placeholder logic stays isolated

---

## Entry 007 — Step 4 completed: championship rules engine

**Area:** Sporting rules
**Status:** Implemented

### What changed

A rules layer was introduced between raw weekend resolution and standings updates.

Core architecture:

```text
Resolver → Rules Engine → Official Result → Standings Update
```

Known implemented concepts:

* series rules profiles
* weekend format definitions
* scoring profiles
* season overrides
* round overrides

Supported initial series direction discussed:

* Formula 1
* Formula 2
* Formula 3
* Formula E
* IndyCar

### Why it matters

This separated sporting interpretation from raw event outcome and made the architecture significantly cleaner and more extensible.

### What remains

* confirm exact supported series and config loading in code
* expand rules datasets over time

---

## Entry 008 — Post-weekend points visibility issue identified and addressed in design

**Area:** Results presentation / UI
**Status:** Needs Codebase Confirmation

### What changed

A problem was identified where the post-weekend result screen did not clearly show points gained.

### Agreed fix direction

The UI should display:

* finishing position
* points gained
* team points gained
* standings impact

The fix should expose points from the processed official result rather than recomputing them in presentation logic.

### Why it matters

This keeps result presentation aligned with the rules engine and avoids duplicating business logic.

### What remains

* confirm whether this is already implemented in code
* improve debrief readability further if needed

---

## Entry 009 — Finance system direction locked (Step 5)

**Area:** Finance / team economy
**Status:** Design Locked

### What changed

The design direction for the finance system was defined in detail.

Locked direction includes:

* finances are a major pillar of team identity
* each team has its own financial situation
* a single treasury value plus category summaries and transaction history
* hybrid cadence:

  * monthly recurring processing
  * event-based processing
  * immediate one-off transactions
* believable curated approximation rather than exact historical accounting
* the player should approve most major financial actions manually
* financially unsustainable teams can eventually fail / trigger game over for now

### Why it matters

This is the first major management layer that makes later contracts, staff, and development economically meaningful.

### What remains

* confirm actual implementation state in code
* complete Step 5 if not already complete
* document real entities/services once code is inspected

---

## Entry 010 — Staff and team management direction locked (Step 6)

**Area:** Staff / team organization
**Status:** Design Locked

### What changed

The design direction for staff and team management was defined in detail.

Locked direction includes:

* staff should be a source of strategic organizational choices
* staff is a pillar of team identity and progression
* key department heads are individual named people with contracts, salary, and attributes
* lower staff layers remain abstract
* generated staff market rather than reliance on historical datasets
* unique organizational role slots
* initial key roles:

  * Technical Director
  * Chief Engineer / Head Engineer
  * Sporting Director
  * Scout / Talent Manager
  * optional Team Principal
* staff use both core skills and domain skills
* team structure should vary by series/team profile
* Team Management area should include a Staff page/tab

### Why it matters

This turns teams into organizations rather than flat competitive entries.

### What remains

* confirm implementation state in code
* complete Step 6 if not already done
* later expand technical hierarchy as needed for car development

---

## Entry 011 — Step 7 direction locked: car performance and development foundations

**Area:** Technical / car development
**Status:** Design Locked

### What changed

The high-level direction for car performance and development was defined.

Locked direction includes:

* cars need technical identity rather than one overall rating
* development is a pipeline of projects under constraints
* the player guides the technical department through key decisions
* a full part system foundation should be used
* projects take time and money
* multiple projects can run if capacity allows
* project outcomes are uncertain and can underperform
* staff should heavily influence development
* development is constrained by money and organizational capacity
* non-spec series should have stronger hardware development
* spec series should shift toward setup/simulation/operations/reliability-style technical progression
* a dedicated Car / Development section should exist

### Why it matters

This is the step where finances and staff begin producing real competitive technical differentiation.

### What remains

* implement Step 7 in staged passes
* keep design aligned with future race simulation

---

## Entry 012 — Step 7 split into 7A / 7B / 7C

**Area:** Technical roadmap
**Status:** Design Locked

### What changed

A deliberate implementation split was chosen for Step 7 rather than attempting everything in one go.

### Locked split

* **7A — Car Model Foundation**
* **7B — Development Projects**
* **7C — Car / Development UI and Management Flow**

### Why

A one-shot implementation was judged possible but risky for architecture quality.
The stable car model should exist before project lifecycle logic, and the UI should come after the backend behavior is stable enough.

### What remains

* confirm whether any part of 7A/7B/7C is already implemented in code
* use the prepared coding prompts as execution guidance

---

## Entry 013 — Official first-pass car attribute model locked

**Area:** Car model / simulation foundation
**Status:** Design Locked

### What changed

After refinement and critique, the official first-pass car attribute set was locked.

### Final locked first-pass set

**Core pace / extraction**

* Entry Stability
* Turn-In Response
* Low-Speed Cornering
* Medium-Speed Cornering
* High-Speed Cornering
* High-Speed Stability
* Traction
* Power Output
* Drag Efficiency

**Management / sustainability**

* Setup Window
* Tire Management
* Reliability

**Conditional**

* Energy Deployment when relevant to the series/ruleset

### Important related decisions

Do not store fake base stats such as:

* Top Speed
* Acceleration
* Overall Pace
* Overall Downforce

These should later emerge as derived outputs.

### Why it matters

This is the core technical language for future car parts, development, and track simulation.

### What remains

* define effective minisector formulas
* implement this model in Step 7A

---

## Entry 014 — Future race simulation direction clarified

**Area:** Advanced simulation
**Status:** Design Locked

### What changed

The future race simulation direction was clarified around a minisector-based model.

### Locked track representation

Tracks should be divided into minisectors with:

* phase: Corner Entry, Mid Corner/Apex, Corner Exit, Straight
* speed class: Low, Medium, High

### Locked car-model relationship

The car attribute system should be built to feed that future minisector model, not invented independently of it.

### Why it matters

This ensures that car development, track behavior, and simulation remain aligned.

### What remains

* define the exact effective minisector formulas
* later integrate driver, setup, tire, and reliability interactions

---

## Entry 015 — Step 7 Claude prompts written

**Area:** Implementation support / workflow
**Status:** Completed (documentation support)

### What changed

Coding prompts were written for:

* full Step 7
* Step 7A
* Step 7B
* Step 7C

### Why it matters

This makes staged implementation with a coding agent easier and reduces context loss.

### What remains

* execute the chosen implementation passes in code
* refine prompts later if the codebase reveals constraints

---

## Entry 017 — Step 5 completed: finance system implemented

**Area:** Finance / team economy
**Status:** Implemented

### What was implemented

A complete finance system was built across all layers:

* **Domain:** `TeamFinanceState`, `FinancialTransaction`, `RecurringObligation`, `TransactionCategory`, `FinancialHealth`, `SeriesEconomyProfile`, `TeamFinancialTier`
* **Application:** `FinanceService`, `FinanceSeedService`, `SeriesEconomyProfiles` (curated approximation data), `FinanceViewModels`
* **Infrastructure:** `SqliteFinanceRepository`
* **UI:** `GameFinances.razor` — finance page available in-game

### What this delivers

Teams now have a real economic state. Finance identities vary by team and series. The dashboard shows a finance snapshot.

### What remains / next step

* Financial failure consequences are not yet enforced in the progression loop
* Sponsor negotiation system is deferred
* More advanced commercial decisions are deferred

---

## Entry 018 — Step 6 completed: staff management implemented

**Area:** Staff / team organization
**Status:** Implemented

### What was implemented

A complete staff management system across all layers:

* **Domain:** `StaffMember`, `TeamStaffStructure`, `SkillSet`, `CoreSkill`, `DomainSkill`, `StaffRole`, `Person`
* **Application:** `StaffService`, `StaffSeedService`, `StaffNameGenerator`, `StaffSkillGenerator`, `StaffSalaryProfiles`, `StaffStructureProfiles`, `StaffViewModels`
* **Infrastructure:** `SqliteStaffRepository`
* **UI:** `GameStaffOverview.razor`, `StaffCandidates.razor`, `StaffDetail.razor`, `StaffSlotCard.razor`, `StaffSlotRow.razor`, `HireConfirmDialog.razor`, `SkillBar.razor`

### What this delivers

Teams have named key personnel with skills, salaries, and role slots. The player can view current staff, browse candidates, and hire replacements.

### What remains / next step

* Staff contribution hooks not yet wired into development calculations
* Poaching and deeper staff politics are deferred
* Spontaneous departures are deferred

---

## Entry 019 — Step 7A/7B completed: car/R&D domain and application layer implemented

**Area:** Technical / car development
**Status:** Implemented (backend) / Placeholder (UI)

### What was implemented

Domain and application layers for car development:

* **Domain:** `CarAttribute`, `CarSnapshot`, `DevelopmentArea`, `DevelopmentProject`, `PartCategory`, `PartSpec`, `ProjectStatus`, `SeriesDevelopmentProfile`
* **Application:** `CarDevelopmentService`, `CarPerformanceCalculator`, `CarSeedService`, `PartAttributeMapping`, `SeriesDevelopmentProfiles`, `CarViewModels`
* **Infrastructure:** `SqliteCarRepository`

### What this delivers

The full car model and development project pipeline exist in code. `CarPerformanceCalculator` derives car attributes from parts. `CarDevelopmentService` manages development projects. Season-start car initialization is handled by `CarSeedService`.

### Placeholder UI

* `CarParts.razor` and `RnDProjects.razor` exist as placeholder pages but are not connected to the backend.
* The `CarDevNavTabs.razor` component handles tab navigation between them.

### What remains / next step

* **Step 7C: Connect the UI pages to `CarDevelopmentService`** — this is the immediate next target
* Staff influence on development calculations needs to be wired in
* Effective minisector formula layer still needs design

---

## Entry 020 — Contract and negotiation system implemented

**Area:** Contracts / negotiations
**Status:** Implemented

### What was implemented

A complete contract and negotiation system:

* **Domain:** `Contract`, `ContractTerms`, `BonusClause`, `ExitClause`, `ExtensionClause`, `PerformanceCondition`, `Negotiation`, `NegotiationProposal`
* **Application:** `ContractManagementService`, `NegotiationService`, `ContractSeedService`, `ConditionFormatter`
* **UI:** Full contract/negotiation workflow — `ContractDetail.razor`, `ContractsIndex.razor`, `NegotiationsHub.razor`, `NegotiationDetail.razor`, `OfferBuilderPage.razor`, `FinalSigningPage.razor`, `GameRosterOverview.razor`

### Notes

This system was implemented alongside Steps 5–7 and enables meaningful driver and staff contract management.

---

## Entry 021 — Documentation pass completed: statuses aligned with codebase

**Area:** Documentation / workflow
**Status:** Completed

### What changed

A full documentation quality and accuracy pass was performed against the actual codebase. Key fixes:

* DEVELOPMENT_ROADMAP.md: Steps 5, 6 updated to Implemented; Step 7 updated to In Progress
* GAMEPLAY_SYSTEMS_SPEC.md: All Finance, Staff, and Car system statuses corrected
* FEATURE_DECISIONS_LOG.md: Entries 9.6 and 9.7 resolved from "Needs Codebase Confirmation" to confirmed state
* TECHNICAL_DEBT.md: Debt items 4.1 and 5.1 marked resolved; Car UI placeholder debt added; test project absence documented
* CURRENT_ARCHITECTURE.md: All "To be completed" sections filled with actual file and class names
* CLAUDE.md: Current direction section rewritten to reflect actual codebase state; startup checklist tightened

---

## Entry 016 — Project continuity documentation set created

**Area:** Documentation / workflow
**Status:** In Progress

### What changed

A structured documentation set was started to preserve continuity beyond this chat.

Documents created so far:

* Project Vision
* Current Architecture
* Development Roadmap
* Feature Decisions Log
* Gameplay Systems Spec
* Progress Journal (this file)

### Why it matters

This reduces project memory loss across future chats and helps coding agents resume work more reliably.

### What remains

Suggested next documents:

* Claude Handoff
* Technical Debt & Known Limits
* Data Model Reference
* Series Rules & Economy Profiles

---

# Current Snapshot

## Confirmed implemented systems (as of latest codebase inspection)

* Historical world data (SQLite — series, seasons, races, teams, drivers)
* Encyclopedia-style browsing (data browser pages)
* Save and team selection
* Dashboard with bottom navigation
* Calendar progression (`TimeProgressionService`, `CalendarResolver`, `SimulatedCalendarGenerator`)
* Championship season state (driver + team standings, round tracking)
* Placeholder weekend resolver (`PlaceholderRaceWeekendResolver`)
* Rules engine (`ChampionshipRulesResolver`, `ResultScorer`, `ScoringProfiles`)
* Finance system — full stack implemented (`TeamFinanceState`, `FinanceService`, `GameFinances.razor`)
* Staff management — full stack implemented (`StaffMember`, `StaffService`, `GameStaffOverview.razor`)
* Car/R&D — domain + application implemented; UI placeholder (`CarDevelopmentService`, `CarParts.razor` stub)
* Contract and negotiation system — full stack implemented

## Placeholder / in progress

* Car/R&D UI pages (`CarParts.razor`, `RnDProjects.razor`) — backend ready, UI not connected
* Staff contribution hooks in development calculations — models exist, integration pending
* Financial failure consequences enforced in progression loop — modeled, not yet triggered

## Immediate next practical task

**Step 7C — Connect Car/R&D UI to the implemented backend**

## Open follow-up items

1. **Simulation formula pass** — define minisector weighting, driver/car interaction, setup influence, tire degradation, reliability interaction
2. **Test projects** — no tests exist; add coverage for rules engine, finance processing, car performance calculation
3. **Staff contribution hooks** — wire staff quality into development calculations
4. **Season transition flow** — end-of-season handling is not yet implemented

## Still intentionally deferred

* Advanced AI staffing/finance/development behavior
* Poaching and staff politics
* Team switching after dismissal
* Advanced race simulation (Step 8)

---

## Maintenance Notes

When adding future entries:

* append rather than rewrite history
* record both implementation progress and important planning progress
* mark clearly whether something is coded, planned, or only discussed
* if a decision changes, add a new entry describing the change instead of silently rewriting the past

This file should stay chronological and practical.

---

## Summary

So far, the project has built a strong season-management backbone and has now locked the design direction for the next major management and technical layers.

The current state can be summarized as:

* core season and sporting flow exists
* placeholder weekend resolution is acceptable for now
* finance and staff foundations are fully designed conceptually
* the car development direction is locked and split into manageable substeps
* project continuity documents are now being created to preserve progress and reduce future context loss

## Entry 022 — Step 7C completed: Car / Development UI and management flow implemented

**Area:** Technical / car development
**Status:** Implemented

### What was implemented

The placeholder car and R&D pages were replaced with backend-driven management screens:

* **Application:** `CarDevelopmentService` now produces player-facing car summaries, grouped technical areas, treasury-aware launch options, blocked launch reasons, and recent upgrade visibility
* **Application support:** `FinanceService` exposes a focused finance snapshot for development availability checks; `ICarRepository` / `SqliteCarRepository` now expose part history for upgrade-delta summaries
* **UI:** `CarParts.razor` now shows the live car profile, strengths, weaknesses, grouped areas, recent upgrades, and installed part context; `RnDProjects.razor` now shows active projects, project history, launchable opportunities, blocked opportunities, and snackbar feedback

### What this delivers

The car/development layer is now a usable management pillar. Players can inspect the car, understand weak points, launch projects, see why projects are blocked, and observe completed development work on the car profile.

### What remains / next step

* Staff influence formulas still need deeper integration beyond the current capacity/quality hooks
* Effective minisector formulas still need design for Step 8
* dedicated unit/integration coverage still needs to be expanded further

---

## Entry 023 — Step 8 simulation bridge feature spec defined

**Area:** Advanced simulation / feature design
**Status:** Design Locked

### What changed

A dedicated Step 8 simulation bridge specification was written in `docs/STEP_8_SIMULATION_BRIDGE_SPEC.md`.

### Defined design direction

* a dedicated bridge layer will sit between `CarSnapshot` and the future advanced `IRaceWeekendResolver` implementation
* track behavior will use curated `TrackDemandProfile` data built from minisectors rather than inferred track character
* the bridge will map car attributes into event-specific entry/apex/exit/straight effectiveness using weighted formulas
* `SetupWindow`, `TireManagement`, and `Reliability` are defined as extraction/sustainability modifiers rather than simple raw pace stats
* Step 8 is now explicitly split into bridge foundations, advanced resolver replacement, reliability/extraction pass, and later driver integration

### Why it matters

This closes the main design gap between the implemented car model and the planned advanced race simulation without overloading `CarPerformanceCalculator` or the placeholder resolver.

### What remains / next step

* implement Step 8A bridge foundations
* define the first curated track-demand dataset
* begin the first advanced resolver pass behind `IRaceWeekendResolver`

---

## Entry 024 — Step 8 first pass implemented: simulation bridge + advanced resolver

**Area:** Advanced simulation / race weekend resolution
**Status:** Implemented (first pass)

### What changed

The placeholder weekend shuffle was replaced in the application layer with a first-pass Step 8 simulation flow.

### What was implemented

* a dedicated simulation context and bridge layer in `GrandPrixTycoon.Application/Game/RaceWeekend`
* curated track-demand profiles with race-id, track-name, and generic fallback behavior
* lightweight internal driver-performance profiles used only by race simulation
* weighted minisector-based qualifying and race pace derivation from current car attributes
* setup-window extraction, tire-retention, and reliability/retirement hooks in the first-pass resolver
* DI wiring switched from `PlaceholderRaceWeekendResolver` to `AdvancedRaceWeekendResolver`

### What this delivers

Weekend results are no longer pure random shuffles. Car-track fit, lightweight driver differentiation, and reliability pressure now influence qualifying and race classification while preserving the existing rules-engine and championship pipeline.

### What remains / next step

* deepen the curated track-demand dataset beyond the first heuristic/profile pass
* decide whether to expose any post-weekend simulation detail in the UI
* deepen the driver model when player-facing driver systems are ready
* expand durable automated coverage around progression orchestration, finance persistence, and weekend completion recovery

---

## Entry 025 â€” Layer 1 strengthened: checkpoint-driven time progression

**Area:** Core season progression / orchestration
**Status:** Implemented

### What changed

The time progression layer was refactored into a checkpoint-driven orchestrator.

Implemented changes:

* `TimeProgressionService` now owns canonical date advancement for both standard progression and post-race progression
* explicit `TimeCheckpoint` / `TimeCheckpointType` models were added for season start, month boundaries, contract deadlines, project completions, race weekends, financial review, and season end
* recurring finance now processes on explicit month-boundary checkpoints with year-safe month tracking
* `RaceWeekendService.FinalizeAsync` no longer advances the session date itself; it delegates post-race progression back to `TimeProgressionService`
* development completion and contract expiry now participate in date-driven progression
* `AdvanceResult` now carries processed checkpoint summaries, finance summary, completed projects, contract alerts, warnings, and navigation/debrief hints
* the advance UI now surfaces a lightweight outcome summary after non-race advances

### What this delivers

Layer 1 is now a stronger management backbone rather than only a race-calendar jump service.
Between-event progression can now surface financial pressure, completed development work, expired contracts, and season-end warnings through one deterministic path.

### What remains / next step

* season transition is still first-pass only; it provides closure/warnings but not full next-season carryover
* financial failure now surfaces warnings and inbox items, but not a full dismissal/game-over flow
* contract expiry is enforced, but deeper renewal/extension automation is still limited

### Testing

`GrandPrixTycoon.Tests` now includes orchestration coverage for:

* crossed-checkpoint time progression
* race weekend finalize delegating date progression
* existing Step 8 bridge/resolver checks

---

## Entry 026 — Layer 2 strengthened: championship season state backbone

**Area:** Sporting state / season backbone  
**Status:** Implemented

### What changed

The championship layer was upgraded from a thin standings ledger to an authoritative season-state backbone.

Implemented changes:

* explicit official-result contracts (`OfficialRoundResult`, driver/team result entries)
* explicit season-state model (`ChampionshipSeasonState`, season status, last applied round, season summary)
* SQLite persistence for official rounds, official driver results, official team results, and season state
* legacy migration path from the old `championship_completed_races` / `championship_driver_results` tables
* season progress/read-model expansion (`CurrentRound`, `RemainingRounds`, `NextRound`, completion/finalization flags, round summaries)
* championship validation now enforces season match, calendar match, sequential round application, and no amendment support in v1
* `RaceWeekendService` now submits an official round result to the championship layer instead of pushing a thin race payload
* season finalization is now explicit and season transition consumes championship summary data

### What this delivers

Layer 2 is now the authoritative sporting source of truth for the active save.
Standings, completed/remaining rounds, race access sequencing, and season-end sporting summaries are now derived from one championship backbone instead of split assumptions between standings tables and `GameSession.CurrentRound`.

### What remains / next step

* result amendments/corrections are still explicitly unsupported in v1
* team-result scoring is still aggregated from driver points in current race-weekend flow, though the contract now supports explicit team-result inputs
* prize money, expectations, reputation, and next-season initialization still need to consume the new championship summary contracts

### Testing

`GrandPrixTycoon.Tests` now includes Layer 2 coverage for:

* official round application and season-state projection
* non-sequential round rejection

---

## Entry 027 â€” Weekend pipeline boundaries strengthened

**Area:** Weekend resolution / orchestration / debrief  
**Status:** Implemented

### What changed

The weekend pipeline now has explicit raw, official, and completion stages instead of one overloaded result object.

Implemented changes:

* `IRaceWeekendResolver` now returns `RawWeekendOutcome` with session-oriented raw results and no points fields
* `WeekendResultOfficializer` now converts raw weekend output into `OfficialWeekendResult` and the championship payload
* race weekend entry now goes through `TimeProgressionService.PrepareRaceWeekendAsync` before the race page opens
* `RaceWeekendService.FinalizeAsync` now returns a `WeekendCompletionResult` envelope and coordinates championship apply, finance effects, and post-race progression as staged work
* race-weekend finance now uses explicit event date/reference input and idempotent transaction references
* `SqliteRaceWeekendCompletionRepository` now persists weekend completion stage state for retry/recovery visibility
* `RaceWeekendPage.razor` now reads debrief team points from authoritative official results instead of recomputing them from unofficial session data

### What this delivers

Resolver replacement is now cleaner: Step 8-facing simulation internals are less coupled to championship, finance, and UI consumers.

### What remains / next step

* live session production still only emits qualifying + feature-race data even though the contract is now safer for richer formats
* progression-stage failure is now explicit, but still conservative: it blocks silent retry rather than providing a richer resume workflow
* long-lived persisted post-weekend read models are still deferred; the authoritative immediate source is the completion envelope

---

## Entry 028 â€” Layer 4 hardened: official sporting result flow strengthened

**Area:** Rules engine / official sporting flow / debrief  
**Status:** Implemented

### What changed

Layer 4 was strengthened from a thin scorer into a more authoritative sporting interpretation layer.

Implemented changes:

* rules resolution now carries explicit profile/format metadata, team-points policy, and championship-bearing session support
* static rules config now has validator-backed integrity checks for weekend formats, scoring profiles, and round overrides
* raw weekend contracts now carry entrant identity and explicit classification status rather than only position + boolean interpretation
* `WeekendResultOfficializer` now validates raw output against the resolved rules and can accumulate points across multiple championship-bearing sessions
* `OfficialRoundResult` now carries rules provenance plus per-session championship contribution breakdown
* `ChampionshipService.ApplyOfficialRoundResultAsync` now returns an authoritative `ChampionshipApplyResult` with driver/team standings deltas and pre/post snapshots
* weekend completion persistence now stores championship-apply output for recovery/retry-safe debrief use
* `RaceWeekendPage.razor` now renders scored sessions generically and surfaces standings movement from the championship-apply contract instead of only inferring impact from refreshed tables

### What this delivers

The sporting interpretation layer is now safer for downstream systems to rely on.
Sprint and multi-session scoring can be handled authoritatively when the resolver produces the required sessions, and unsupported partial raw outputs now fail explicitly instead of degrading silently.

### What remains / next step

* the live advanced resolver still emits qualifying + feature-race only, so F2/F3/F1 sprint weekends are now validated and will fail until resolver support is added
* amendment/correction workflows are still deferred beyond contract metadata and explicit rejection
* constructor/team scoring policy is explicit now, but only the simple sum-of-drivers policy is implemented

### Testing

`GrandPrixTycoon.Tests` now includes Layer 4 coverage for:

* rules-profile validation
* multi-session officialization and point accumulation
* rejection of incomplete championship-bearing session output
* championship apply delta output alongside existing sequencing and orchestration checks

---

## Entry 029 â€” Layer 5 strengthened: finance consequences enforced in progression

**Area:** Finance / progression / management pressure  
**Status:** Implemented

### What changed

Layer 5 was strengthened from a treasury + warning ledger into a more enforceable management-pressure system.

Implemented changes:

* `FinanceService` now returns richer checkpoint and weekend finance outcomes, including before/after treasury, itemized deltas, restriction state, and operations-failed state
* finance snapshots now include committed development spend and whether discretionary spending is currently restricted
* contract salary obligations now use stable reference IDs and are synchronized on renew/sign/create/remove paths instead of drifting independently from contracts
* driver salary obligations are no longer only a seeded aggregate; contract-linked salary obligations can now be updated authoritatively
* staff hiring and development launch now enforce finance restrictions instead of checking only raw current treasury in isolated places
* project-completion finance is now recorded against the actual checkpoint date rather than the pre-advance session date
* `TimeProgressionService` now escalates finance failure into an actual failed save state and blocks further progression/race entry for failed sessions
* race-weekend debrief and finance UI now surface authoritative finance consequences instead of leaving weekend costs mostly off-screen

### What this delivers

Finance is now a real gameplay constraint before further deeper systems are added.
Low reserves can restrict discretionary actions, contract-linked salary obligations stay synchronized, and outright operational failure now ends the save rather than only producing warning text.

### Testing

`GrandPrixTycoon.Tests` now includes Layer 5 coverage for:

* progression marking the save failed on finance failure
* contract salary obligation synchronization
* blocking discretionary spend under critical finance pressure

## Entry 025 â€” Layer 6 strengthened: staff now materially drives development

**Area:** Staff / technical development integration
**Status:** Implemented (first pass)

### What changed

The staff system and car development system are now connected through a dedicated technical-department model instead of thin ad hoc hooks.

### What was implemented

* new technical roles in the live staff model: `ChiefDesigner`, `ChiefAero`, `HeadOfVehiclePerformance`
* series staff structures and salary profiles updated so technical coverage varies by series
* `TechnicalDepartmentEvaluator` and `TechnicalDepartmentSnapshot` added as the stable contract between staff and development
* `CarDevelopmentService` now computes launch-time `DevelopmentExecutionPlan` records with projected speed, cost, expected gain range, and risk
* development completion now resolves from the frozen launch snapshot and stores `DevelopmentOutcomeBreakdown`
* R&D and car pages now expose technical role coverage, department strengths/risks, launch explanations, and post-project explanations
* regression tests added for strong-vs-weak staff, missing specialist leadership, and frozen in-flight project snapshots

### What this delivers

Staff is no longer mostly descriptive in the technical loop. Technical leadership now changes project timing, capacity, efficiency, expected quality, and downside risk in a player-readable way.

### What remains / next step

* balance and tune the new formulas across more series/team-quality scenarios
* decide how much of the same model AI teams should use immediately versus later
* continue Step 8 bridge/simulation refinement on top of this stronger management layer

## Entry 030 â€” Layer 7 strengthened: simulation bridge contract hardened

**Area:** Advanced simulation / car-to-simulation bridge  
**Status:** Implemented (hardening / refactor pass)

### What changed

The existing first-pass Step 8 bridge was refactored into a stronger Layer 7 event-performance layer instead of remaining a thin convenience model.

### What was implemented

* `RaceWeekendSimulationContext` now carries explicit `SeriesSlug`, `SeriesSimulationProfile`, and entrant hook inputs for driver/setup/tire/reliability
* `SeriesSimulationProfileProvider` now defines per-series simulation behavior such as energy deployment activation, hardware-differentiation strength, setup influence, tire influence, reliability influence, and spec-series compression
* `TrackDemandProfile` / `MinisectorDefinition` now include tire stress, reliability stress, energy relevance, and aggregate demand summaries
* `RaceWeekendSimulationBridge` now produces richer `EntrantEventPerformanceProfile` output with:
  * base car attributes
  * authoritative per-minisector effective performance
  * separated modifier channels
  * separated session-pace outputs
  * explanation/debug summaries
* `AdvancedRaceWeekendResolver` now consumes the bridge contract through session-pace and risk/exposure outputs rather than legacy thin fields

### What this delivers

The bridge is now a clearer intermediate layer between stored car/development state and deeper race simulation.
Future Step 8 work can add setup, tire, reliability, and driver depth without reaching back into raw car formulas or scattering bridge logic into the resolver.

### Testing

`GrandPrixTycoon.Tests` now also covers:

* energy-deployment conditionality by series profile
* spec-series hardware-spread compression
* bridge explanation output reflecting track-fit strengths
* setup-hook pace extraction without mutating stored car attributes

---

## Entry 031 â€” Test architecture strengthened: conventional unit/integration projects added

**Area:** Automated validation / engineering foundations  
**Status:** Implemented (first pass)

### What changed

The repo now has a conventional automated test structure alongside the original executable smoke harness.

### What was implemented

* added `GrandPrixTycoon.Tests.Unit` for deterministic xUnit unit coverage
* added `GrandPrixTycoon.Tests.Integration` for SQLite-backed xUnit integration coverage
* added `GrandPrixTycoon.Tests.Support` for shared temp-database and helper infrastructure
* retained `GrandPrixTycoon.Tests` as a smoke/regression runner so existing coverage was not lost during migration
* added dedicated unit coverage for `CalendarResolver`
* added dedicated unit coverage for `CarPerformanceCalculator`
* added repository-backed integration coverage for `SqliteFinanceRepository`
* added repository-backed integration coverage for `SqliteRaceWeekendCompletionRepository`

### What this delivers

The project no longer depends on one monolithic `Program.cs` test harness for all automated validation.
New coverage can now be added in a scalable structure while keeping the high-signal smoke scenarios that already protect recent architecture work.

### What remains / next step

* add repository-backed orchestration tests for `TimeProgressionService`
* add recovery/idempotency integration tests around `RaceWeekendService.FinalizeAsync`
* expand config/profile validation coverage beyond the current rules and bridge smoke paths
* gradually migrate high-value legacy harness scenarios into the conventional test projects without dropping coverage

---

## Entry 032 — Documentation sync and Step 8 priority update

**Area:** Documentation / roadmap / simulation planning
**Status:** Implemented

### What changed

The project documents were synchronized with the current codebase and near-term design direction:

* outdated base sections that still described Step 7C as placeholder work were corrected
* outdated base sections that still described staff-development integration as pending were corrected
* outdated Step 8 notes that still treated the live resolver path as purely placeholder were corrected
* near-term roadmap priority was updated away from treating deeper integration-test expansion as the main next milestone
* the agreed next Step 8 sequence is now:
  * broaden the track/minisector dataset
  * replace placeholder/generated driver inputs with a real driver model
  * deepen setup, tire, and reliability systems through the existing hook contracts

### Why it matters

The docs now reflect the real state of the codebase and the current product direction more clearly.
This reduces the risk of future work being steered by stale Step 7C or pre-bridge assumptions.

### What remains / next step

* define the concrete track-layout/minisector authoring approach for the next Step 8 dataset pass
* decide how much of the simulation explanation/debug payload should remain internal versus become player-facing later

---

## Entry 033 — Step 8 track dataset direction clarified

**Area:** Simulation / track data / tool planning
**Status:** Design Locked

### What changed

The next Step 8 dataset pass is now clarified around a geometry-plus-semantics model:

* track data should use a two-layer structure:
  * canonical layout geometry for minimap rendering and position projection
  * ordered minisectors authored over distance ranges on that geometry
* cars should later be projected onto the minimap from lap progress / lap distance rather than storing UI-facing x/y as simulation state
* the current archetype-style demand profiles are now understood as a bridge-stage placeholder, not the long-term layout source of truth
* the first serious authoring workflow should be hybrid:
  * tool-assisted geometry import/drawing, normalization, validation, and preview
  * human-authored minisector boundaries and phase/speed/stress interpretation

### Why it matters

This aligns the Step 8 track dataset with two goals at once:

* stronger on-track simulation semantics
* future UI support for a real layout minimap with cars moving around the lap

### What remains / next step

* define the concrete data model for layout geometry and distance-based minisectors
* create the separate specification for the authoring/preview tool

---

## Entry 034 â€” Step 8 layout contract and desktop tool direction locked

**Area:** Simulation / track data / internal tooling
**Status:** Design Locked

### What changed

The Step 8 track-layout pass now has a concrete authored-content contract and a concrete authoring-tool direction.

Locked outcomes:

* Step 8 track data uses one authored JSON document per canonical layout
* canonical layout identity is `TrackId + VariantSlug`, not race-specific ids and not free-form name matching
* authored geometry is stored as normalized centerline points with cumulative lap distance in meters
* authored minisectors are stored as ordered distance ranges with explicit `Phase`, `SpeedClass`, `TireStress`, `ReliabilityStress`, and `EnergyRelevance`
* derived `TrackDemandProfile` summaries remain runtime-generated and are no longer treated as authored source truth
* the authored files are intended to live under app raw content at `Resources/Raw/data/tracks/layouts/*.json`
* the first serious authoring workflow is now locked to a separate desktop utility rather than an internal in-app editor page

### Why it matters

This turns the Step 8 track-layout direction into an implementation-ready content model instead of a loose conceptual plan.
It also clarifies the migration path from the current code-embedded archetype track profiles toward a geometry-backed dataset without pretending the existing bridge contract should be discarded.

### What remains / next step

* extend `RaceWeekendContext` so the runtime can resolve layouts by `TrackId`
* implement the authored layout loader/validator and derive bridge-facing `TrackDemandProfile` data from it
* build the separate desktop authoring utility around the locked JSON contract

### Notes / risks

No runtime code was changed in this pass.
The current `TrackDemandProfileProvider` remains an explicit fallback until authored layout coverage exists for the active track set.

## Entry 035 — Step 8 track layout utility and shared authored-layout layer implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (first pass)

### What changed

The repo now includes a first-pass separate desktop authoring utility and the shared authored-layout code it depends on.

Implemented changes:

* added `GrandPrixTycoon.TrackLayoutTool`, a Windows-only WPF utility for Step 8 layout authoring
* added shared application-layer layout contracts under `Application/Tracks/Layouts/`
* added deterministic JSON serialization for the authored layout schema
* added validator coverage for schema failures and content warnings
* added geometry normalization and cumulative-distance rebuilding
* added lap-distance projection helpers for minimap/sample-position preview
* added a derived `TrackDemandProfile` preview builder from authored minisectors
* added a workspace/file helper for canonical layout creation, naming, save, reopen, and duplication
* added unit/integration coverage for serializer, validator, normalizer, projection, demand-summary derivation, and workspace file flow

### What this delivers

The Step 8 layout workflow is no longer only a design direction.
The repo now has a usable internal tool for creating/editing canonical layout JSON and a shared content layer that the future runtime loader can reuse directly.

### What remains / next step

* the live simulation path still uses the existing `TrackDemandProfileProvider` fallback and does not yet resolve authored layout JSON
* `RaceWeekendContext` / runtime lookup still need the follow-up `TrackId`-based authored-layout loading pass
* marker editing, richer import formats, and stronger review ergonomics remain later tool improvements

## Entry 036 — Step 8 geometry import workflow specified

**Area:** Simulation / track data / authoring workflow  
**Status:** Design Locked

### What changed

The missing “how do we actually get the geometry” step is now specified explicitly.

Locked outcomes:

* geometry sourcing is now tiered into preferred direct point/vector inputs and assisted raster-image fallback
* a dedicated geometry-import scaffold JSON format is now defined for import-only use
* CSV point-list import is explicitly allowed as a lightweight fallback
* raster track-map extraction is now defined as a review-first centerline generation workflow, not authoritative truth
* provenance capture is now part of the expected import workflow

### Why it matters

The layout tool is much more practical once the repo has a documented answer to:

* where geometry should come from
* how images can be used when point data is unavailable
* how imported geometry differs from the final authored layout document

### What remains / next step

* implement the richer import modes described by the new spec
* keep the current direct CSV/JSON import path aligned with the new scaffold-format expectations
* decide how much first-pass raster preprocessing should be exposed in the UI before overbuilding image-processing complexity

## Entry 037 â€” Step 8 structured geometry import pass implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (structured import first pass)

### What changed

The Step 8 track tool now has a real structured import workflow instead of a thin local point-list helper:

* added shared application-layer geometry scaffold models and services under `Application/Tracks/Layouts/`
* added scaffold JSON deserialization and validation for import-only geometry documents
* added CSV point-list import supporting both `x,y` and `sequence,x,y` rows with optional headers
* moved the WPF tool off its local geometry importer onto the shared import service
* added an import review dialog for provenance, coordinate-space selection for CSV, lap-length hint review, and warning visibility
* imported lap-length and start/finish hints now flow into the live editor state
* authoring metadata now captures import provenance instead of dropping it during handoff
* added unit coverage for scaffold JSON/CSV import plus view-model import handoff behavior

### What this delivers

The geometry-import workflow is no longer only specified on paper.
The tool can now accept spec-aligned scaffold inputs, preserve provenance, and hand them off into the existing normalization/preview/editor pipeline safely.

### What remains / next step

* raster-image extraction is still deferred
* runtime Step 8 still does not load authored layouts yet; the live simulation path still uses the fallback `TrackDemandProfileProvider`
* richer import ergonomics such as image preprocessing and centerline cleanup remain later follow-up work

---

## Entry 038 - Step 8 raster geometry import pass implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (raster import first pass)

### What changed

The Step 8 track tool now supports review-first raster-map import in addition to scaffold JSON and CSV:

* added shared raster-import request models plus post-extraction validation and point simplification helpers under `Application/Tracks/Layouts/`
* added WPF-local raster preprocessing support for crop, rotate, invert, threshold, and brightness controls
* added a dedicated raster import review window with source preview, start/finish click selection, extraction-mode selection, loop-direction selection, warning visibility, and accept/reject flow
* added first-pass candidate centerline extraction for both `SingleStroke` and `TrackBand` raster workflows
* raster imports now preserve provenance and append preprocessing/extraction notes into authored metadata before entering the normal layout editor pipeline
* added deterministic unit coverage for raster validation heuristics, synthetic bitmap extraction, and raster provenance handoff into the main layout view model

### What this delivers

The geometry import workflow now covers the full intended first-pass source hierarchy:

* structured point-list import when clean geometry already exists
* assisted raster extraction when only a track-map image is available

The tool can now generate a reviewable candidate centerline from a raster map without changing the canonical authored layout JSON contract.

### What remains / next step

* runtime Step 8 still does not load authored layouts yet; the live simulation path still uses the fallback `TrackDemandProfileProvider`
* raster cleanup remains intentionally conservative; it favors explicit review over aggressive automation
* marker authoring and stronger batch review ergonomics remain later tool improvements

---

## Entry 039 - Step 8 raster loop extraction hardened

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (robustness pass)

### What changed

The first-pass raster import path was strengthened after review showed frequent open-ended loop extraction:

* raster centerline extraction is now graph-based instead of using a greedy local point walk
* `SingleStroke` and `TrackBand` no longer share one effectively identical extraction branch
* short spur branches are now pruned before final path extraction
* small loop gaps can now be auto-repaired during review-stage extraction when the candidate is clearly near-closed
* track-band extraction now has a stronger cleanup path and can recover the dominant cycle even when residual branch artifacts remain
* extraction diagnostics now flow into the review/import result, including branch counts, endpoint counts, pruning counts, and gap-repair flags
* raster validation now warns explicitly when auto-bridging or heavy spur pruning occurred
* unit coverage now includes broken-loop, spur, noisy-band, and genuinely fragmented raster fixtures plus a repaired-loop import handoff test

### What this delivers

Raster track-map import is much less likely to produce an accidentally open scaffold for otherwise usable loop images.
The workflow remains review-first, but the candidate geometry is now materially more reliable before manual cleanup.

### What remains / next step

* runtime gameplay still does not load authored layout JSON
* raster extraction is still scaffold-oriented rather than authoritative truth
* richer manual repair tools and marker ergonomics remain future improvements

---

## Entry 040 - Step 8 raster review cleanup and open-scaffold save boundary implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (workflow hardening)

### What changed

The track layout tool now keeps scaffold-state and canonical authored-state separate more explicitly:

* `MainWindowViewModel` now preserves `Geometry.IsClosedLoop` as real editor state instead of rebuilding every imported geometry as closed
* canonical authored-layout save is now blocked when geometry is still open
* canonical authored-layout save is now also blocked when preview validation detects self-crossing geometry
* the raster review window now has narrow cleanup actions over the imported point list:
  * remove selected range
  * delete selected points
  * trim an open tail to the nearest endpoint
  * explicitly close the loop
* raster review cleanup now rebuilds the import result through the shared simplification/validation path before acceptance
* unit coverage now protects open-scaffold persistence/save blocking and the new raster review cleanup actions

### What this delivers

The raster import workflow is now more coherent:

* open scaffolds can survive import into the editor for further cleanup
* invalid scaffold state no longer silently becomes canonical closed runtime content
* the raster review step now has a real minimal cleanup layer instead of only regenerate-or-accept behavior

### What remains / next step

* cleanup remains intentionally narrow and ordered-point-based rather than branch-aware
* runtime gameplay still does not consume authored layouts yet
* broader multi-layout review ergonomics and marker authoring remain later follow-up work

---

## Entry 041 - Step 8 raster preview manual point editing implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (review ergonomics pass)

### What changed

The raster import review window now supports direct scaffold editing on the preview image:

* added preview interaction modes for start/finish marking, point selection, point insertion, and point dragging
* added nearest-point and nearest-segment hit-testing on the raster preview overlay
* users can now insert a new scaffold point by clicking on the preview and move an existing point by dragging it
* preview edits now rebuild the reviewed `TrackGeometryImportResult` through the same validation path as the existing cleanup actions
* accepted raster imports now append manual preview-edit actions into import notes/provenance
* unit coverage now protects preview-stage point insertion, movement, deletion, and note-building behavior

### What this delivers

Bad raster auto-detection no longer forces the user to accept the scaffold first and fix the geometry later in the main editor.
The review step can now correct obvious missing or misplaced points before the import enters the canonical layout-edit pipeline.

### What remains / next step

* raster preview editing is still intentionally narrow and ordered-point-based
* v1 does not support branch-aware repair, freeform redraw, or arbitrary point reordering
* runtime gameplay still does not consume authored layouts yet

---

## Entry 042 - Step 8 raster preview smoothing controls implemented

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented

### What changed

The raster import review window now has a reversible smoothing pass for noisy imported scaffolds:

* added a dedicated raster-preview smoothing service in the track-layout tool layer instead of reusing point simplification
* smoothing now runs in image-pixel space and preserves ordered point count rather than deleting points
* the review window now exposes a live smoothing strength slider plus explicit apply and reset actions
* preview-only smoothing no longer commits automatically; accept is blocked until the user either applies or resets the preview
* starting a manual point edit while smoothing preview is active now restores the unsmoothed editable scaffold first
* unit coverage now protects smoothing preview count preservation, closed-loop closure, finalized apply behavior, and smoothing provenance notes

### What this delivers

Raster-map cleanup now has a lightweight geometry-straightening step that is useful for noisy straights without forcing destructive simplification or an immediate commit.

### What remains / next step

* smoothing is still a simple ordered-point straightening pass rather than a branch-aware repair tool
* the review workflow still depends on explicit manual acceptance for especially messy source images
* runtime gameplay still does not consume authored layouts yet

---

## Entry 043 - Step 8 raster import hardened for common PNG track maps

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (robustness and review pass)

### What changed

The raster import path was hardened around the failure mode where common PNG track maps collapsed into a tiny edge candidate instead of the circuit:

* raster preprocessing now treats transparent pixels as background by default instead of ignoring alpha
* raster preprocessing now supports explicit foreground polarity plus an auto-polarity mode for common transparent/dark-background maps
* raster extraction now supports an `Auto` mode that picks `SingleStroke` vs `TrackBand` from mask density
* candidate scoring now penalizes border-heavy and frame-like components instead of ranking mostly by closed-loop + point count
* raster diagnostics now expose component count, border-touch ratio, bounding-box coverage, raw extracted point count, simplified point count, transparency ratio, and applied polarity
* raster simplification now has a minimum safety floor so closed loops do not silently collapse to triangle-like geometry
* the raster review window now exposes foreground polarity, alpha threshold, richer preview diagnostics, and a one-click opposite-polarity retry path
* unit coverage now includes transparent-background and dark-background PNG fixtures plus simplification-floor regression checks

### What this delivers

The raster workflow is materially more reliable for common imported circuit images, especially:

* transparent PNG track maps where the old path treated the empty canvas as black foreground
* dark-background maps where the old path could prefer an image-edge/frame-like component

### What remains / next step

* raster extraction is still heuristic and review-first; especially messy source images can still require manual cleanup
* runtime gameplay still does not consume authored layouts yet
* broader branch-aware repair and richer freeform redraw remain deferred

---

## Entry 044 - Step 8 track-band raster extraction moved to medial-axis workflow

**Area:** Simulation / track data / internal tooling  
**Status:** Implemented (centerline-quality pass)

### What changed

The `TrackBand` raster import path no longer relies only on thinning + greedy graph walking:

* `TrackBand` extraction now builds a cleaned band mask, computes a distance field, derives a medial-ridge candidate, and fuses that with the thinned support mask
* the extracted graph is now pruned partly by local radius instead of only fixed branch-length thresholds
* closed-loop scoring now considers geometry and radius stability, not only topology
* final track-band centerlines are resampled and smoothed before entering the review/import pipeline
* raster diagnostics now capture extraction family, medial-axis pixel count, radius stats, dominant-cycle score, and final resampled point count

### What this delivers

The authoring tool now targets the actual track centerline more directly for filled/outlined band images instead of only recovering a plausible skeleton loop.
This is materially better for top-down stylized track maps with visible track width.

### What remains / next step

* the medial-axis implementation is still an in-house approximation built on the current raster tool stack, not a dedicated image-processing library
* especially messy artistic source images can still require manual cleanup and polarity/crop review
* runtime gameplay still does not consume authored layouts yet

---

## Entry 045 - Step 8A runtime authored layout loading implemented

**Area:** Simulation / track data / runtime integration
**Status:** Implemented

### What changed

The runtime simulation now loads and consumes authored track layout JSON files instead of relying exclusively on hardcoded archetype profiles:

* `RaceWeekendContext` now carries `int? TrackId`, populated from `CalendarItem.TrackId`
* new `IAuthoredTrackLayoutProvider` interface in the Application layer defines runtime access to authored layout documents
* new `MauiAuthoredTrackLayoutProvider` in the App layer eagerly loads layout JSON from `Resources/Raw/data/tracks/layouts/` at startup using the existing MAUI resource pattern
* new `AuthoredTrackDemandProfileProvider` decorator implements `ITrackDemandProfileProvider` with a two-tier resolution: authored layout first (by TrackId), archetype fallback second (by name matching)
* the existing `TrackLayoutSerializer` and `TrackLayoutDemandProfileBuilder` are reused without modification
* DI wiring updated in `MauiProgram.cs` to compose the decorator chain

### What this delivers

The authoring-to-simulation loop is now closed. Tracks with authored layout JSON (currently Monza TrackId=14 and track 1043) will use their authored minisector data in the simulation. Tracks without authored layouts continue to use the existing archetype name-matching fallback.

### What remains / next step

* expand the authored layout dataset to cover more active calendar tracks
* polish Monza's placeholder stress values (currently all 0.5) with believable authored values
* the code-embedded archetype profiles remain active as fallback until authored layout coverage is broad enough

---

## Entry 046 - Step 8 driver-model batch 2 implemented: real shared outputs + Tire Model V2 dry path

**Area:** Race weekend simulation / driver model / tire model
**Status:** Implemented

### What changed

The next live driver-model execution batch is now implemented behind the existing Step 8 shell:

* `PlaceholderSharedDriverDerivationStage` now produces real deterministic shared runtime outputs instead of neutral placeholders
* phase execution quality now reacts to permanent truth, confidence/pressure/form, familiarity, current phase/speed class, current tire condition awareness, and setup mismatch tolerance
* mistake exposure now reacts deterministically to execution loss pressure, mismatch severity, tire-condition strain, composure/discipline/consistency, and local speed class
* tire interaction outputs now produce real entry slip, apex scrub, exit traction-slip, and condition-adaptation signals rather than flat neutral values
* Tire Model V2 dry-path behavior is now live: front and rear axle state update per minisector, temperatures/wear/condition evolve deterministically, and aggregate entry/apex/exit support plus stability exposure are now derived from post-update axle truth
* `PlaceholderBaselineDriverPerformanceStage` now uses real tire support and tire stability exposure so the live bridge aggregation path responds to the new dry-path outputs instead of treating them as neutral
* deterministic unit coverage was expanded for shared derived outputs, dry tire behavior, pipeline integration, and architectural non-regression around forbidden persistent stats

### What this delivers

The Step 8 bridge no longer runs through a dry-path no-op for driver-derived execution and tire behavior.
The live runtime now has:

* real shared driver-derived outputs
* real Tire Model V2 dry-path state progression
* deterministic bridge-visible consequences from starting tire condition and local driver demand

without changing the canonical contracts, the 12-stage update order, or the existing Step 8 bridge-facing result family.

### What remains / next step

* wet-weather, racecraft, and mental stages are still placeholder/compatibility layers
* setup mismatch seeding is still neutral in the live factory path even though the runtime now honors non-neutral mismatch inputs
* driver-model truth/runtime persistence is still intentionally deferred
* the next recommended batch is remaining wet/racecraft/mental depth plus richer setup/reliability follow-through on the same Step 8 seam

### Notes / risks

* this is still a first real behavior pass, not a balancing pass
* the live formulas are intentionally isolated as deterministic first-pass code so later tuning/config work can replace coefficients without reopening architecture

---

## Entry 047 - Step 8 driver-model structural hardening implemented

**Area:** Race weekend simulation / driver model / architecture hardening
**Status:** Implemented

### What changed

The major structural hardening pass for the live Step 8 driver-model stack is now implemented without changing the public race-result surfaces:

* Step 8 now has a bounded validated tuning root in code: `Step8DriverModelTuning`
* the app now ships `Resources/Raw/data/simulation/step8-driver-model-tuning.json`, loaded once at startup and normalized through the same validator used by tests
* the first-pass externalized tuning surfaces now include:
  * driver-profile seeding ranges and default state seeds
  * setup mismatch and reliability seeding coefficients
  * bridge carryover/projection/modifier weights and thresholds
  * deterministic dry, wet, mental, lifecycle, racecraft, and observability coefficients / thresholds
* authoritative live stages were renamed to match their actual responsibility:
  * `DeterministicSharedDriverDerivationStage`
  * `DeterministicTireInputAssemblyStage`
  * `DeterministicTireModelStage`
  * `DeterministicBaselineDriverPerformanceStage`
* the old neutral defaults helper is now named `DriverSimulationNeutralDefaults`
* the old thin internal belief compatibility packet was retained for one more cycle but renamed to `DriverBeliefEstimateState` / `BeliefEstimateState` so it no longer looks like a player-facing source of truth
* public `SimulationBridgeResult` and `EntrantEventPerformanceProfile` remained unchanged

### Regression / hardening coverage added

The Step 8 test surface is now stronger against future drift:

* default/missing/invalid tuning config fallback coverage
* normalization/clamping coverage for bounded tuning values
* shipped JSON resource equivalence coverage against code defaults
* canonical 12-stage order protection even under custom tuning
* renamed production-stage wiring coverage on the default pipeline
* deterministic default-tuning vs explicit-config bridge equivalence coverage
* deterministic `Step8BridgeBuildArtifact` snapshot fixture coverage
* stricter observability gating coverage under custom thresholds without hidden-truth leakage
* persistence regression coverage updated for the renamed belief-estimate boundary and forbidden stat persistence checks

### What this delivers

Step 8 is now materially safer to maintain and calibrate:

* structure and ownership still live in code
* strengths, thresholds, and weights can now be tuned without reopening the architecture
* misleading placeholder naming on live behavior is gone
* the single authoritative runtime path remains intact
* bounded persistence and hidden-truth / belief separation remain intact

### What remains / next step

* the internal `DriverBeliefEstimateState` packet still exists as a bounded compatibility layer for the live shell, but it remains non-persisted and non-authoritative next to the observability aggregate
* broader Step 8 persistence, relationship/familiarity durability, weather-truth durability, and mid-weekend resume remain intentionally deferred
* future Step 8 work is now primarily calibration/balancing, data breadth, and later lifecycle-driven expansion rather than major structural rewiring

---

## Entry 048 - World data extraction rebuilt in WorldData/

**Area:** Data / world model
**Status:** First version implemented. Not connected to the app, which still reads `fia_drivers.sqlite`.

### What changed

`WorldData/` replaces the scraper of `DataScrapping/`. It reads the source text of the season pages, 40 per request, keeps it on disk, and
rebuilds the whole database offline. Each driver, team and circuit has one identity, and every season is checked against itself.

Coverage: 26 championships, 315 seasons, 2000 to 2026. Race dates exist for 97% of the races; the first database had none.

### What remains

* the first database has 95 championships: the minor ones are not in `series.json` yet
* part of the Wikidata items are still to be read, run `python -m worlddata fetch` again
* 1 season has no standings on its page (Japanese Formula 3, 2008)

---

## Entry 049 - Small championships, audit and explorer for WorldData

**Area:** Data / world model
**Status:** Implemented. Still not connected to the app.

### What changed

* 84 championships instead of 26, down to national Formula 4 and Formula Renault: 805 seasons instead of 315
* `audit` measures at any time what is missing and what looks wrong, and compares the results with the career tables of driver pages
* `export` and `explorer/index.html` show the whole database on a phone or a computer
* corrected: 37 drivers present twice, 10 wrong birth dates, 9 seasons without dates, races counted although they gave no points

### What remains

* birth dates of the drivers of small championships: run `python -m worlddata fetch --careers`, then `build`, `audit` and `export`
* the seasons that `WorldData/data/AUDIT.md` lists as incomplete, most of them because Wikipedia has no page or no table for them

---

## Entry 050 - WorldData completed: more junior championships, champions, careers outside the base

**Date / period**: 30 December 2026
**Area**: World data
**Status**: Implemented

**What changed**
- 137 championships and 1,084 seasons, up from 84 and 805. New ones are mostly small national championships: Formula Ford, Formula Palmer Audi, Barber Dodge, Formula Renault of a dozen countries, Formula Masters, Formula Master, Eurocup-3 and others. 9,750 drivers, 330,181 results.
- Table `elsewhere`: 28,308 seasons of GT, endurance and other racing, from the pages of the drivers, and the champion of 87 years that have no season page.
- New check: the champion of each season against the list on the page of the championship. All 790 compared are the same.
- Drivers written in two ways or linked to a page that does not exist are joined; 139 more birth dates come from Wikipedia in other languages.
- `fetch --dump` reads the monthly dump of Wikipedia, without the speed limit of the site.

**What remains / next step**
- 102 seasons have no page on Wikipedia, and small pages often lack an entry list. `WorldData/data/AUDIT.md` lists them.
- Drivers without a page have no birth date: 54 % of season entries have one.
