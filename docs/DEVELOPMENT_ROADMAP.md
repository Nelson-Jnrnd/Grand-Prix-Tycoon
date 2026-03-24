# Development Roadmap

## Purpose

This document defines the planned implementation roadmap for the project.

It should answer:

* what the current development sequence is
* why systems are being built in this order
* what each major step is meant to achieve
* which steps are foundational versus downstream
* what is currently implemented, in progress, or planned

This is not meant to be a perfect long-term prediction of all future work. It is a practical roadmap that should help maintain direction and continuity.

---

## Roadmap Philosophy

The project is being built in **layered foundations**.

The general strategy is:

1. establish core season progression and state
2. build management systems around the team
3. build technical and simulation systems on top of those foundations
4. progressively replace placeholders with richer systems

This order matters because many later systems only become meaningful when earlier systems already exist.

Examples:

* staff matters more once finances exist
* development matters more once staff and finances both exist
* race simulation matters more once cars, staff, and rules are modeled credibly

The roadmap should therefore prioritize:

* strong foundations
* modularity
* vertical slices that are meaningful but not overbuilt
* avoiding features that will immediately need full rewrite

---

## Status Legend

Use the following status meanings when maintaining this document:

* **Implemented** = present in the project in usable form
* **In Progress** = currently being built or partially merged
* **Planned** = agreed direction but not yet built
* **Placeholder** = implemented temporarily and intended to be replaced later
* **Needs Review** = uncertain status, confirm in codebase

---

## High-Level Roadmap Sequence

### Step 1 — Calendar and Date Progression System

**Status:** Implemented

Purpose:
Create the backbone of the season timeline and allow the game to move through time in a meaningful way.

Key outcomes:

* in-game date tracking
* season progression structure
* important event triggering
* race weekend trigger support
* deterministic placeholder race dates when historical dates are missing

Why it came first:
The rest of the management loop depends on a working sense of time.

---

### Step 2 — Championship Season State

**Status:** Implemented

Purpose:
Track the sporting state of a championship season.

Key outcomes:

* current round tracking
* completed and remaining races
* driver standings
* team standings
* standings update after applied official results

Why it came early:
The game needed a persistent sporting state before race resolution or management consequences could matter.

---

### Step 3 — Race Weekend Pipeline (Placeholder Resolution)

**Status:** Implemented

Purpose:
Create the pipeline that resolves a race weekend and feeds results into the championship state.

Key outcomes:

* race weekend trigger from calendar
* weekend context builder
* placeholder race resolver
* weekend result output
* integration with standings update
* race completion flow

Important note:
The current resolver is a placeholder and is intended to be replaced later by a deeper simulation model.

Why it came early:
The project needed a playable season loop before deeper simulation existed.

---

### Step 4 — Championship Rules Engine

**Status:** Implemented

Purpose:
Separate sporting rules from raw weekend outcomes.

Key outcomes:

* rules layer between resolver and standings
* scoring profiles
* weekend format support
* season and round overrides
* data-driven rules logic for multiple series

Important architecture:

```text
Resolver → Rules Engine → Official Result → Standings Update
```

Why it came before management systems:
Because standings logic had to be stable and modular before downstream systems could depend on official results.

---

### Step 5 — Team Finance and Budget Foundations

**Status:** Implemented

Purpose:
Introduce the first real economic management layer.

Implemented outcomes:

* team season cash state (`TeamFinanceState`)
* financial identity by team and series (`SeriesEconomyProfile`, `TeamFinancialTier`)
* transaction ledger (`FinancialTransaction`, `TransactionCategory`)
* recurring obligations (`RecurringObligation`)
* finance seed service with curated team approximations
* `GameFinances.razor` UI page
* dashboard finance snapshot
* `SqliteFinanceRepository` for persistence

---

### Step 6 — Staff and Team Management Foundations

**Status:** Implemented

Purpose:
Turn teams into real organizations with named key personnel and strategic staffing choices.

Implemented outcomes:

* key staff role slots (`StaffRole`, `TeamStaffStructure`)
* generated named staff members (`StaffMember`, `SkillSet`)
* core skills and domain skills framework
* staff market / recruitment flow
* hiring UI (`GameStaffOverview.razor`, `StaffCandidates.razor`, `StaffDetail.razor`)
* salary integration with finance system
* series structure profiles (`StaffStructureProfiles`, `StaffSalaryProfiles`)
* `SqliteStaffRepository` for persistence

---

### Step 7 — Car Performance and Development Foundations

**Status:** Implemented (first pass)

Purpose:
Introduce the technical identity of the car and the project-based development loop that lets teams evolve over time.

Current state:
* **Domain + Application layer: Implemented** — `CarSnapshot`, `PartSpec`, `DevelopmentProject`, `CarDevelopmentService`, `CarPerformanceCalculator`, `CarSeedService`, `SeriesDevelopmentProfile`
* **Infrastructure: Implemented** — `SqliteCarRepository`
* **UI: Implemented** — `CarParts.razor` and `RnDProjects.razor` are live backend-driven management pages
* **Staff integration: Implemented first pass** — technical staff now influence development speed, efficiency, quality, variance, and capacity through the technical-department evaluation layer

Remaining work:
* tune formulas and series/profile variation now that the full management loop is live
* decide how quickly the same staff-development model should apply to AI teams
* keep the explanation/readability layer aligned with the underlying calculations

Why this step comes after staff and finance:
Because development should be constrained by both money and organizational capacity.

---

### Step 8 — Advanced Race Simulation

**Status:** In Progress

Purpose:
Replace the placeholder weekend resolver with a deeper simulation model driven by the systems built earlier.

Intended outcomes:

* car performance influence based on the technical model
* driver performance influence based on ratings/attributes
* track-specific behavior
* minisector-based lap/performance logic
* more credible competitive differentiation

Important design direction:
Track simulation is planned around minisectors defined by:

* phase: Corner Entry, Mid Corner/Apex, Corner Exit, Straight
* speed class: Low, Medium, High

This step should consume:

* driver attributes
* car attributes
* setup effects later
* tire state later
* weather later
* rules context where relevant

Current first-pass implementation:

* `AdvancedRaceWeekendResolver` is now the live resolver behind `IRaceWeekendResolver`
* `RaceWeekendSimulationBridge` produces event-specific pace and risk outputs from current car state
* `GrandPrixTycoon.Domain/Simulation/Drivers` now owns canonical driver-model contracts and minisector enums
* `SimulationEntrant` now carries a `DriverSimulationFoundation` packet instead of scalar generated driver inputs
* a 12-stage minisector `DriverSimulationPipeline` is now wired into the live bridge with real shared derived outputs, real Tire Model V2 dry behavior, a real deterministic wet modifier layer, real deterministic mental runtime/transitions, and real deterministic racecraft event resolution
* series simulation profiles, track-demand profiles, and bounded external driver-context refs are in place
* setup mismatch and reliability/issue context now propagate more meaningfully through the live runtime without widening the public bridge result family
* weekend weather truth is now resolved once per weekend through a dedicated Step 8 weather resolver and projected session-locally into `WeatherTrackState` when qualifying and feature-race shell runs are assembled
* issue-management follow-through is now part of the live shell rather than only a passive baseline penalty
* lap, session, and weekend mental commits are now richer through explicit runtime cadence summaries
* `Step8SessionRaceStateOwner` now owns local battle/traffic/issue continuity upstream of racecraft so the bridge no longer has to be the main synthetic author of local confrontation context
* setup follow-through is now deeper across extraction, phase execution, tire stress, mistake exposure, and racecraft-relevant behavior
* reliability/issue breadth is now deeper across preservation behavior, pace realization, battle willingness, and mental/cadence follow-through
* qualifying can now feed bounded setup/reliability/form/battle context into the next Step 8 session through internal carryover summaries without widening the public result family or introducing persistence
* Step 8 comparative continuity is now broader than a narrow single synthetic duel:
  * `Step8SessionProjectionModel` now builds a per-session field snapshot with startup diagnostics and broader nearby-field comparative context
  * `Step8SessionRaceStateOwner` now owns nearby-field pressure/threat shaping, bounded attack/defense target continuity, traffic continuity, and issue-management continuity across minisectors
  * internal diagnostics for startup carryover, projection breakdowns, and owner window traces now exist for deterministic validation without widening the public bridge/result family
* a first player-facing observability/reporting layer is now live on top of that same runtime:
  * hidden truth, evidence, belief, visibility gates, and player-facing reporting are now structurally separated
  * `DriverWeekendObservabilityService` consumes internal Step 8 diagnostics and execution traces to build evidence-ledger, belief-state, gating, and report output
  * `RaceWeekendService.FinalizeAsync(...)` now attaches a `WeekendDriverDebrief` payload to `WeekendCompletionResult`
  * `RaceWeekendPage.razor` now renders the first live management-facing driver debrief for the player team
* broader delivery/productization is now live on top of that same observability layer:
  * persisted inbox messages can now surface top-priority new driver insights without widening public Step 8 result DTOs
  * `GameTeamOverview.razor` now exposes a `Driver Insights` management card for the player team
  * player-team observability state now persists through save/load, including evidence, belief, reporting state, delivery bookkeeping, and latest-insight summaries
  * all-entrant `DriverDynamicState` now persists through save/load and is rehydrated into the next seeded Step 8 foundation
  * delivery deduplication now uses persisted observability-owned reporting state plus a bounded runtime cache rather than hidden truth or public bridge DTO changes
  * public Step 8 bridge/result DTOs remain unchanged
* Step 8 structural hardening is now implemented on the same live path:
  * a single validated `Step8DriverModelTuning` root now externalizes bounded tuning surfaces into app-shipped JSON without making structure or stage order configurable
  * misleading live placeholder names have been retired from the authoritative stages/default builders
  * the remaining thin internal belief compatibility packet has been renamed to `DriverBeliefEstimateState` / `BeliefEstimateState` and kept explicitly non-persisted
  * deterministic regression protection now includes shipped-config equivalence, production-stage wiring checks, stage-order protection under custom tuning, and a stable `Step8BridgeBuildArtifact` snapshot fixture

Remaining Step 8 depth:

* broaden and improve the curated track-demand dataset
* calibration/balancing is still a later pass now that the structural hardening layer is in place
* keep the persistence boundary bounded until a concrete lifecycle requires more:
  * `DriverRelationshipState`, `DriverFamiliarityState`, `WeekendWeatherTruth`, `Step8SessionCarryoverSummary`, and `Step8SessionRaceStateOwner` continuity still remain transient
  * mid-weekend/minisector resume is still deferred
* extend the current fixed per-session weather model later with intra-session evolution only when the surrounding lifecycle justifies it
* decide later whether broader relationship/familiarity continuity now has a real management-loop need

Current Step 8 phase read:

* the major structural implementation phase for the current Step 8 driver-model architecture is effectively complete
* remaining work is mostly tuning, data breadth, and explicitly justified lifecycle expansion rather than another architectural pass

Why it comes later:
A strong simulation depends on the existence of rules, teams, finances, staff, and car development foundations.

---

## Supporting Design Passes and Cross-Cutting Tracks

### Cross-Cutting Architecture Hardening Before Step 8

**Status:** Implemented first pass

Purpose:

* reduce orchestration fragility before deeper progression and simulation work
* keep read-model services from absorbing hidden business ownership
* make placeholder and profile assumptions more explicit

Implemented outcomes:

* persisted workflow-state tracking for high-risk time progression operations
* dashboard-entry bootstrap service replacing page-owned seeding side effects
* explicit unavailable/placeholder dashboard projection states
* validator pattern extended from rules into simulation and development profile families

Still deferred:

* richer resume/recovery semantics if future progression workflows justify them
* any broad persistence rewrite or generic transaction framework

---

In addition to the numbered implementation steps, several cross-cutting design tracks should continue in parallel.

### A. Car Attribute and Simulation Model

**Status:** Design work underway / partially defined

Purpose:
Define the technical car attribute model and how it feeds race simulation.

Current agreed first-pass car attributes:

* Entry Stability
* Turn-In Response
* Low-Speed Cornering
* Medium-Speed Cornering
* High-Speed Cornering
* High-Speed Stability
* Traction
* Power Output
* Drag Efficiency
* Setup Window
* Tire Management
* Reliability
* Energy Deployment where relevant

Next follow-up work:

* effective minisector formulas
* driver/car combination formulas
* setup influence
* tire degradation influence
* reliability interaction with performance and failures

---

### B. Driver Rating / Driver Performance Model

**Status:** Planned / Design work ongoing

Purpose:
Define how drivers are represented in the future race simulation and management systems.

Likely later outcomes:

* driver skill model for pace and racecraft
* interaction with car characteristics
* scouting and recruitment implications

This should align with Step 8 but may need partial groundwork earlier.

---

### C. Data Expansion and Quality Improvement

**Status:** Ongoing

Purpose:
Improve the quality and completeness of the world data that supports the game.

Examples:

* historical race date improvements
* series coverage improvements
* team metadata improvement
* better baseline financial/technical/staff approximations

This track is continuous and supports all systems.

---

### D. UI / UX Consistency Track

**Status:** Ongoing

Purpose:
Ensure that as systems are added, the management experience remains readable and coherent.

Examples:

* dashboard evolution
* team management navigation
* finance and staff visibility
* car/development management flow
* post-weekend debrief clarity

---

## Recommended Near-Term Implementation Order

Steps 5, 6, and 7 are now implemented in usable first-pass form. Step 8 has also started with a hardened bridge/resolver foundation. The recommended next sequence is:

1. **Expand the Step 8 track-demand dataset** — move from a narrow curated set toward geometry-backed layout data with distance-based minisectors
2. **Deepen the live driver model on top of the bridge hooks** — shared derived outputs and Tire Model V2 dry-path behavior now exist, so the next work is wet, racecraft, mental, and richer setup/reliability follow-through
3. **Deepen setup and reliability systems** — use the existing hook contracts rather than bypassing the bridge
4. Continue season-transition planning once the fuller competitive loop is clearer in play

Near-term clarification for Step 8A:

* the track dataset should now be read as a geometry-backed layout dataset, not only a small set of abstract demand archetypes
* a separate internal tool/task should support centerline authoring or import, distance-based minisector definition, validation, and preview for the minimap/simulation pipeline

Implementation update:

* the first-pass separate desktop authoring utility now exists as `GrandPrixTycoon.TrackLayoutTool`
* shared schema/validation/normalization/projection logic now exists in the application layer for authored layout JSON
* runtime authored-layout loading is now implemented: `AuthoredTrackDemandProfileProvider` resolves authored layouts by TrackId, falling back to archetype profiles for uncovered tracks
* the next follow-up is expanding the authored layout dataset to cover more active calendar tracks

---

## Why the Roadmap Is Split This Way

### Why finance comes before staff and development

Without finances:

* staffing has weak consequences
* development has weak tradeoffs
* team identity is flatter

### Why staff comes before development

Without staff:

* development becomes a pure money button
* organizational strength has no real technical output

### Why car development comes before advanced race simulation

Without car development:

* race simulation lacks evolving team technical identity
* staff and finance do not feed on-track competitiveness credibly

### Why advanced simulation comes later

The placeholder resolver is acceptable early, but the final simulation should sit on top of stronger foundations rather than inventing them all at once.

---

## Milestone View

This section groups the roadmap into broader milestones.

### Milestone 1 — Season Backbone

Includes:

* Step 1
* Step 2
* Step 3
* Step 4

Outcome:
A functional season progression loop with placeholder weekend resolution and proper rules/standings processing.

### Milestone 2 — Team Management Foundations

**Status:** Implemented

Includes:

* Step 5 (Finance) — Implemented
* Step 6 (Staff) — Implemented

Outcome:
Teams are now real management entities with finances and organizational structure.

### Milestone 3 — Technical Identity and Progression

**Status:** Implemented (first pass)

Includes:

* Step 7A (Car Model Foundation) — Backend Implemented
* Step 7B (Development Projects) — Backend Implemented
* Step 7C (Car/Dev UI) — Implemented

Outcome:
Teams now have distinct cars, a live development loop, and first-pass staff-driven technical progression.

### Milestone 4 — Competitive Simulation Upgrade

Includes:

* Step 8
* related driver/simulation model work

Outcome:
The placeholder resolver is replaced by a more credible motorsport simulation system.

---

## Current Priorities

### Immediate priority

* **Choose the next Step 8 lifecycle/productization pass without reopening architecture**: race-weekend debrief, inbox delivery, and team-management insight review are now live on top of the existing shell; the next immediate Step 8 decision is whether to persist observability/delivery state for save-resume flows or broaden the same reporting layer onto more existing management surfaces

### Secondary priority

* expand authored track layout coverage so more active calendar tracks use authored minisector data instead of archetype fallback
* deepen setup and reliability behavior through the existing simulation bridge hooks
* keep documentation synchronized with code and current design direction

### Longer-term priority

* complete season transition / end-of-season flow once the fuller sporting-management loop is in better shape

---

## Known Roadmap Risks

### Risk 1 — Placeholder systems leaking into long-term architecture

The placeholder resolver and generated/mock systems must remain replaceable.

### Risk 2 — Building downstream systems before foundations stabilize

Development and simulation become fragile if finance/staff/car models are rushed.

### Risk 3 — Overbuilding complexity too early

The game should avoid implementing deep systems before the player-facing management value is clear.

### Risk 4 — Losing data-driven modularity

As more series and systems are added, hardcoded exceptions could weaken maintainability.

### Risk 5 — UI falling behind backend systems

A strong management game needs the player to understand consequences. Backend progress alone is not enough.

---

## Maintenance Rules for This Roadmap

When updating this document:

* keep statuses accurate
* move steps from Planned to In Progress to Implemented as appropriate
* record major changes in step sequencing or scope
* keep detailed feature design in separate spec documents when needed
* avoid turning this into a generic idea list

This document should remain focused on **ordered development direction**.

---

## Summary

The project roadmap is structured around progressive layers:

* season progression
* rules and standings
* team management systems
* technical development systems
* advanced race simulation

The current long-term direction is to move from a functional season-management backbone toward a richer team-building and technical-performance simulation, while preserving modularity and avoiding premature overengineering.

The current state: Milestone 1 (season backbone) and Milestone 2 (team management) are complete. Milestone 3 (technical identity) is implemented in first-pass playable form. Step 8 is now in progress with a live bridge/resolver foundation, runtime authored-layout loading, a real shared driver-derived output layer, a real Tire Model V2 dry path, a real wet modifier layer, real upstream weekend weather sourcing, richer setup/reliability follow-through, cadence-aware mental commits, and a runtime-owned session race-state continuity layer. The next immediate target is to deepen broader Step 8 session breadth without replacing the established Step 8 seam or opening persistence prematurely.

## Step 8 Update (2026-03-23)

Roadmap status correction after the latest driver-model batch:

* the live Step 8 shell no longer has placeholder wet, mental, or racecraft runtime stages; those layers are now real deterministic behavior on the existing pipeline
* setup mismatch and reliability/issue context are no longer mostly flat in the live runtime path; the factory now seeds richer runtime refs and the shell follows them through into local execution, racecraft, issue-management behavior, and mental pressure/recovery
* upstream weekend weather sourcing is now live through the main weekend/session context path; the wet layer no longer depends on manually supplied runtime weather to activate in production
* the main remaining bounded placeholders are lifecycle depth and upstream race-state ownership, not neutral event/runtime stages
* the next Step 8 priority is no longer "make mental/racecraft real at all", but "carry the now-live shell forward into stronger lap/session/weekend continuity and replace the temporary synthetic local battle context when a broader race-state feed exists"
## Layer 2 Note (2026-03-12)

Step 2 should no longer be read as permanently complete just because standings exist.

The championship season state layer has now been strengthened beyond the original Step 2 delivery:

* explicit official-result contracts
* authoritative season-state persistence
* unified completed/current/remaining round projection
* season completion/finalization readiness
* season summary output for future transition systems

Future work on prize money, expectations, reputation, and multi-season carryover should build on this stronger Layer 2 foundation rather than bypassing it.

## Layer 6 Update (2026-03-13)

Roadmap status correction after code verification:

* Step 7C should no longer be read as placeholder work. `CarParts.razor` and `RnDProjects.razor` are now live backend-driven management pages.
* The next foundation-strengthening milestone after Step 7C is no longer "connect the UI", but "keep tuning and validating staff influence on development".
* Layer 6 strengthening now has a first implemented pass: staff roles feed development speed, efficiency, quality, variance, and capacity through a technical-department evaluation contract.
* The immediate strategic priority before more Step 8 depth is balancing and validating the new management loop, then continuing the car-to-simulation bridge.

## Layer 7 Update (2026-03-13)

Roadmap status correction after code verification:

* the car-to-simulation bridge is no longer only a design task; a hardened first implementation now exists
* the bridge now has explicit simulation profiles, richer track-demand definitions, bounded hook inputs for driver/setup/tire/reliability, and explanation-ready outputs
* the next work in this track is no longer "invent the bridge", but tune the profiles/datasets and deepen downstream Step 8 systems on top of the stabilized contract

## Test Coverage Update (2026-03-13)

Roadmap priority correction after implementation:

* the repo no longer relies only on a single executable smoke harness for automated coverage
* a conventional test structure now exists alongside it:
  * `GrandPrixTycoon.Tests.Unit`
  * `GrandPrixTycoon.Tests.Integration`
  * `GrandPrixTycoon.Tests.Support`
* the immediate foundation-strengthening priority before deeper Step 8 work is now to expand this layered coverage around progression orchestration, finance persistence, weekend completion recovery, and contract/config invariants
