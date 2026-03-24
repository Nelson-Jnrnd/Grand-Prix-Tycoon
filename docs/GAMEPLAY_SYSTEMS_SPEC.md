# Gameplay Systems Spec

## Purpose

This document describes the major gameplay systems of the project from a functional design point of view.

It is intended to sit between:

* the **Project Vision**, which defines what the game is trying to be
* the **Development Roadmap**, which defines the order of implementation
* the **Current Architecture**, which describes the technical structure

This file should answer:

* what each major gameplay system does
* what player-facing purpose it serves
* how it interacts with other systems
* what its current status is
* what is currently implemented, placeholder, planned, or deferred

This is not a code-level implementation document. It is a gameplay/system design reference.

---

## How to Use This Document

Use this file to:

* preserve the intended behavior of major systems
* guide future implementation work
* give coding agents and future chats a stable design reference
* make dependencies between systems explicit

When updating this document:

* describe systems in gameplay terms first
* distinguish clearly between current implementation and future intent
* keep system interactions explicit
* avoid duplicating low-level architecture details already covered elsewhere

---

## Status Legend

* **Implemented** = available in usable form
* **In Progress** = partially implemented / actively being built
* **Planned** = agreed design direction, not yet built
* **Placeholder** = temporary implementation intended to be replaced later
* **Needs Codebase Confirmation** = design agreed, implementation status must be confirmed

---

# 1. Core Season Progression Systems

## 1.1 Save and Team Selection

**Status:** Implemented

### Purpose

This system establishes the player’s active game context.

It determines:

* which save is being played
* which team the player controls
* which season/championship context is active

### Player-facing role

This is the entry point into the management experience.

The player should feel they are choosing not only a team, but also:

* a challenge
* a financial reality
* an organizational starting point
* a technical baseline
* a competitive context

### Key responsibilities

* save creation/loading
* active team selection
* initialization of active season context
* handoff into the dashboard/management loop

### Interactions

* initializes calendar progression
* initializes finance/team state
* initializes staff/team context
* initializes car/technical state later

---

## 1.2 Calendar and Date Progression

**Status:** Implemented

### Purpose

This system provides the time backbone of the game.

It allows the season to progress through meaningful dates and events rather than existing as disconnected menus.

### Player-facing role

The player advances from one meaningful point to the next in the championship year.

This should create the feeling of moving through:

* a season calendar
* important events
* race weekends
* management intervals between races

### Key responsibilities

* track the in-game date
* identify the next meaningful event
* progress time deterministically
* trigger race weekends
* support other date-driven systems

### Current known behavior

* historical race dates are not always stored
* deterministic placeholder dates are generated when missing

### Interactions

* triggers race weekend resolution
* triggers recurring finance processing
* will later trigger development project progression
* will later interact with contract expiry, staffing, and season transitions

### Notes

This is one of the core backbone systems of the game. Many later systems depend on it.

---

## 1.3 Championship Season State

**Status:** Implemented

### Purpose

This system stores the sporting progression of the active season.

### Player-facing role

It answers questions such as:

* what round are we on
* who leads the championship
* how many races remain
* where does my team stand

### Key responsibilities

* current round tracking
* completed races tracking
* remaining races tracking
* driver standings
* team standings

### Interactions

* consumes official race results
* updates dashboard and season overview
* later may feed prize money, expectations, reputation, and long-term story systems

---

## 1.4 Season Transition / End-of-Season Handling

**Status:** Planned

### Purpose

This system will handle the end of a season and carry consequences into future seasons.

### Intended role

It should eventually support:

* championship finalization
* season-end rewards and summaries
* carryover of team state
* future season initialization

### Dependencies

* championship state
* finance
* contracts
* staffing
* car/development systems

---

# 2. Sporting Resolution Systems

## 2.1 Race Weekend Trigger and Context

**Status:** Implemented

### Purpose

This system turns a scheduled event on the calendar into an active race weekend gameplay object/context.

### Player-facing role

This is the point where the season transitions from management time to event resolution.

### Key responsibilities

* detect when a race weekend should begin
* construct a weekend context
* pass control to the race resolution pipeline

### Interactions

* consumes calendar state
* feeds the weekend resolver
* later should connect more deeply with car state, staff, and simulation systems

---

## 2.2 Race Weekend Resolver

**Status:** Implemented (first pass) / In Progress

### Purpose

This system produces the sporting outcome of a race weekend.

### Current role

At present, the live runtime path is a first-pass advanced resolver that already consumes track/car event-performance inputs, but several deeper simulation inputs remain placeholder or simplified.

### Current known behavior

* qualifying and race classification are no longer pure random shuffles
* weekend outcome now reflects car-track fit, bounded driver differentiation, and first-pass reliability/setup/tire hooks
* placeholder/generated driver inputs and neutral/default hook values still limit the overall depth of the current simulation

### Intended future role

Later this should be replaced by a much richer simulation driven by:

* driver performance
* car performance
* track characteristics
* rules context
* technical development
* possibly weather, tires, and setup later

### Important design rule

The resolver should remain replaceable and should not absorb responsibilities that belong to rules, standings, or long-term management systems.

---

## 2.3 Rules Engine

**Status:** Implemented

### Purpose

This system transforms raw weekend outcomes into official sporting results according to series rules.

### Player-facing role

It ensures that different championships behave according to their proper format, scoring system, and event structure.

### Key responsibilities

* apply points systems
* apply format rules
* support season/round overrides
* interpret event structures such as sprint logic where relevant

### Core pipeline role

```text
Resolver → Rules Engine → Official Result → Championship Update
```

### Interactions

* consumes raw weekend results
* produces official results
* feeds championship state
* later may feed finance and reputation systems more directly

### Notes

This is one of the most important modularity wins of the project so far.

---

## 2.4 Post-Weekend Debrief / Result Presentation

**Status:** Implemented / Improving

### Purpose

This system presents the outcome of an event to the player in a readable management-game format.

### Player-facing role

The player should understand:

* finishing positions
* points gained
* changes in standings
* team-level impact of the weekend

### Important recent design direction

The UI should expose points gained from the official processed result rather than recomputing them in presentation logic.

### Interactions

* consumes official result and championship update data
* now also consumes observability-owned driver insight reporting for player-team debrief, inbox delivery, and team-management follow-up
* later may also surface finance effects and development consequences

---

# 3. Finance and Budget Systems

## 3.1 Team Finance State

**Status:** Implemented

### Purpose

This system models the active financial state of the player-controlled team for a season.

### Player-facing role

It should make teams feel economically distinct and force real management tradeoffs.

### Key concepts

* current cash/treasury
* cumulative income and expenses
* category summaries
* financial warning/failure state

### Design direction

The finance system should use:

* one treasury value
* category summaries
* transaction history

It should avoid turning into a full accounting simulator.

---

## 3.2 Financial Identity by Team and Series

**Status:** Implemented

### Purpose

This system gives each team and series a believable economic profile.

### Player-facing role

Choosing a team should also mean choosing a financial challenge.

### Intended consequences

* poorer teams may rely on pay drivers or unstable sponsors
* stronger teams can support better personnel and stronger development
* different series have different budget scales and economic realities

### Data direction

Use curated approximation rather than exact historical accounting.

---

## 3.3 Financial Flows and Timing

**Status:** Implemented

### Purpose

This system governs when and how money enters or leaves the team.

### Locked timing model

* monthly recurring processing
* event-based financial processing
* immediate one-off financial transactions

### Expected examples

**Recurring**

* salaries
* fixed operations
* sponsor support

**Event-based**

* race weekend cost
* event-related rewards or bonuses later

**Immediate**

* development spending
* some contract effects

---

## 3.4 Financial Decision Layer

**Status:** Implemented

### Purpose

This system makes money an active management lever instead of passive flavor.

### Intended player decisions

* approve development spending
* absorb contract salary consequences
* allocate resources conservatively or aggressively
* later choose sponsor/commercial options and infrastructure spending

---

## 3.5 Financial Risk and Failure

**Status:** Planned (domain modeled, failure consequences not yet enforced in the progression loop)

### Purpose

This system ensures money creates real stakes.

### Intended consequences

* inability to fund mandatory operations
* salary pressure
* future staff departure risk
* possible dismissal / game over for now

### Deferred

Team switching after dismissal is intentionally postponed.

---

# 4. Staff and Team Organization Systems

## 4.1 Team Structure and Role Slots

**Status:** Implemented

### Purpose

This system gives teams an organizational structure rather than treating them as flat entries.

### Player-facing role

The player manages a real organization, not just a list of drivers and a budget.

### Core design direction

Teams should have role slots for key personnel, and not all teams or series must have identical structure depth.

### Initial intended active roles

* Technical Director
* Chief Engineer / Head Engineer
* Sporting Director
* Scout / Talent Manager
* optional Team Principal if appropriate

---

## 4.2 Staff Members as Individuals

**Status:** Implemented

### Purpose

This system models key staff as named individuals with attributes and contracts.

### Player-facing role

Staffing becomes a meaningful part of team building.

### Core design direction

* key department heads are individual people
* lower staff layers remain abstract
* the system must support future deeper structure without requiring it immediately

---

## 4.3 Staff Skill System

**Status:** Implemented

### Purpose

This system defines what makes one staff member stronger or weaker than another.

### Locked skill structure

**Core skills**

* Leadership
* Analysis
* Discipline
* Communication
* Composure
* Creativity

**Domain skills**

* Aerodynamics
* Vehicle Dynamics
* Power Unit
* Strategy
* Simulation
* Operations
* Logistics
* Finance
* Media
* Branding

### Design intent

Different roles should value different combinations of these skills.

---

## 4.4 Staff Recruitment and Market

**Status:** Implemented

### Purpose

This system lets the player recruit and replace key personnel.

### Locked direction

* use a generated staff market
* poaching is deferred
* the player compares current staff vs candidate staff
* contracts and salaries matter

### Player-facing role

Staffing should become a strategic upgrade path and a financial tradeoff.

---

## 4.5 Staff Contracts and Salaries

**Status:** Implemented

### Purpose

This system ties staffing into the broader management economy.

### Locked direction

* staff should use aligned contract foundations where possible
* staff occupy unique slots
* salary and duration matter

### Interactions

* finance system
* team management UI
* future development and operations systems

---

## 4.6 Staff Contribution Hooks

**Status:** Implemented (first pass)

### Purpose

This system defines how staff quality affects downstream gameplay systems.

### Intended early downstream uses

* development quality and efficiency
* operations quality
* scouting quality
* organizational strength

### Notes

The first live downstream integration is now car development through the technical-department evaluation and execution-plan model. Further operational/scouting uses remain future work.

---

# 5. Car Performance and Development Systems

## 5.1 Team Car Technical Identity

**Status:** Implemented

### Purpose

This system gives each team a distinct car profile rather than one generic rating.

### Player-facing role

The player should feel that their team’s car has strengths and weaknesses that shape competitiveness and development priorities.

### Design direction

Cars should differ in meaningful ways such as:

* cornering profile
* straight-line profile
* traction
* setup sensitivity
* tire behavior
* reliability

---

## 5.2 Official First-Pass Car Attribute Model

**Status:** Implemented (domain model exists as `CarAttribute`, `CarSnapshot`; `CarPerformanceCalculator` derives attributes from parts)

### Purpose

This system defines the core stored performance attributes of the car.

### Official first-pass attributes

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

### Important rule

Do not treat fake outputs like Top Speed, Acceleration, or Overall Pace as the true base car model.
Those should be derived later.

---

## 5.3 Full Part System Foundation

**Status:** Implemented (domain: `PartSpec`, `PartCategory`; application: `PartAttributeMapping`, `CarSeedService`)

### Purpose

This system gives the car a real internal technical structure.

### Player-facing role

Development should target meaningful car parts or technical areas, not just a generic upgrade bar.

### Locked direction

Use a full part system foundation, while still keeping the game at a management abstraction level rather than a low-level engineering tool.

---

## 5.4 Development Projects

**Status:** Implemented — `DevelopmentProject`, `CarDevelopmentService`, and the live `RnDProjects.razor` management page are all in place

### Purpose

This system is the core of the car progression loop.

### Player-facing role

The player manages a pipeline of technical projects under constraints.

### Locked project behavior

Projects:

* target parts or technical areas
* take time and money
* can run in parallel if capacity allows
* can optionally be named
* have uncertain outcomes
* can underperform

### Strategic role

This is where staff, money, and technical ambition begin to produce visible on-car consequences.

---

## 5.5 Development Constraints and Capacity

**Status:** Implemented

### Purpose

This system prevents development from becoming a simple spend-to-win button.

### Locked direction

Development must be constrained by:

* money
* time
* staff / organizational capacity
* diminishing returns

### Intended team differentiation

A rich but badly organized team should not automatically outperform a well-run team.

---

## 5.6 Staff Influence on Development

**Status:** Implemented (first pass)

### Purpose

This system turns technical staff into real performance contributors.

### Intended key roles

* Technical Director
* Chief Designer
* Chief Aero
* Head of Vehicle Performance

### Intended effects

* project efficiency
* project speed
* project quality
* variance / underperformance risk

### Current implemented behavior

* technical leadership feeds a `TechnicalDepartmentSnapshot`
* launch-time execution plans freeze expected timing, cost efficiency, gain range, and risk
* completion outcomes resolve against that frozen launch snapshot rather than live completion-day staff state

---

## 5.7 Reliability and Sustainability Tradeoffs

**Status:** Implemented in model (Reliability exists as a `CarAttribute`; tradeoff mechanics exposed via development constraints)

### Purpose

This system ensures car progress is not only about raw pace.

### Locked direction

Reliability must exist as an explicit car attribute and part of development tradeoffs even before detailed race-failure simulation is implemented.

---

## 5.8 Spec vs Non-Spec Technical Behavior

**Status:** Implemented in model (`SeriesDevelopmentProfile` carries spec/non-spec configuration)

### Purpose

This system lets the same architecture support championships with very different technical freedom.

### Locked direction

**Non-spec series**

* strong hardware development

**Spec series**

* limited/locked hardware development
* greater emphasis on setup, simulation, operations, reliability preparation, and platform exploitation

### Important design rule

This should be handled through configuration/profiles, not separate disconnected architectures.

---

## 5.9 Car / Development UI

**Status:** Implemented

### Purpose

This system makes the car and development layer understandable and actionable.

### Locked direction

Use a dedicated Car / Development section.

### Intended player loop

* inspect current car profile
* identify strengths/weaknesses
* review active work
* launch project
* absorb financial/staff/time constraints
* review project result
* continue season progression

---

# 6. Future Race Simulation Systems

## 6.1 Track Minisector Model

**Status:** Design direction locked / Planned

### Purpose

This system will form the basis of the future advanced race simulation.

### Locked direction

Tracks should be modeled in two related layers:

* canonical layout geometry for minimap rendering and lap-position projection
* ordered minisectors defined over distance ranges on that layout

The simulation-facing minisector layer remains:

Tracks are broken into minisectors with:

* phase: Corner Entry, Mid Corner/Apex, Corner Exit, Straight
* speed class: Low, Medium, High

### Why it matters

This creates a strong bridge between:

* track layout
* car attributes
* driver attributes
* setup effects later
* tire and race behavior later

It also allows the game to later show:

* a proper minimap of the layout
* cars moving around the lap based on lap progress rather than fake static markers

### Authoring direction

For the first serious pass, layout geometry should be tool-assisted while minisector meaning remains human-authored:

* tool-assisted: import/draw centerline, normalize points, compute cumulative distance, validate coverage
* manual: choose the canonical layout variant, cut the lap into meaningful minisectors, assign phase/speed/stress semantics

Current implementation note:

* the first-pass separate Windows desktop authoring tool now exists for this workflow
* the authored JSON contract, validation, normalization, projection preview helpers, and derived demand-summary builder now exist in shared code
* the live runtime simulation path still needs a follow-up pass to load authored layout files instead of only the embedded fallback profiles

---

## 6.2 Effective Minisector Performance Layer

**Status:** Implemented (first pass) / In Progress

### Purpose

This system will derive actual simulated performance from stored car and driver attributes.

### Design direction

Use a two-layer approach:

* stored engineering/performance attributes on the car
* derived effective minisector performance during simulation

### Why

This avoids both fake single-rating models and unmanageable simulation spaghetti.

### Near-term follow-up

The current bridge should evolve from archetype-style track demand profiles toward geometry-backed, distance-based layout definitions that derive the demand profile automatically from authored minisectors.

---

## 6.3 Driver Performance Model

**Status:** Planned

### Purpose

This system will define how drivers influence lap-time and racing behavior.

### Intended role

Drivers should eventually combine with:

* car strengths/weaknesses
* track demands
* setup and exploitation systems later

### Notes

This is a major future pillar but has not yet been fully locked in this document.

---

## 6.4 Tire / Setup / Reliability Interaction

**Status:** Implemented first pass / In Progress

### Purpose

This system adds richer race behavior on top of the car and driver foundation through the live Step 8 shell.

### Current implemented behavior

* setup mismatch now affects extracted pace, phase execution, balance tolerance, tire stress generation, mistake exposure, and racecraft-relevant local behavior
* setup mismatch is runtime/session context only; it does not mutate permanent driver truth
* reliability and active issue severity now affect preservation behavior, pace realization, battle willingness, defensive stability, attack commitment, and mental/cadence pressure hooks
* qualifying can now feed bounded setup/reliability/form/battle context into the next Step 8 session through internal event-scope carryover

### Still deferred

* tire management over stints
* broader full-grid race-control continuity
* public diagnostics/reporting for internal Step 8 burden/carryover state
* persistence of setup/reliability/session-breadth runtime state across saves or longer-term campaign boundaries

### Notes

This belongs after the car attribute and development foundations are stable.

---

# 7. UI and Management Flow Systems

## 7.1 Dashboard

**Status:** Implemented / evolving

### Purpose

This is the main management hub for the player.

### Player-facing role

The dashboard should act as the central overview of team and season state.

### Expected long-term role

It should summarize:

* current season situation
* standings snapshot
* finance snapshot
* staffing or technical issues
* upcoming events
* current action priorities

---

## 7.2 Team Management Area

**Status:** Implemented — `GameTeamOverview.razor` (team overview), `GameStaffOverview.razor` (staff management), `GameRosterOverview.razor` (contract visibility)

### Purpose

This area groups team-organization systems together.

### Intended content

* staff page/tab
* organizational overview
* contract visibility for key team personnel
* latest player-team driver insight review fed from the observability/reporting layer

### Notes

This keeps organizational gameplay coherent instead of scattering it across unrelated screens.

---

## 7.3 Finance Page

**Status:** Implemented — `GameFinances.razor`

### Purpose

This page should expose the finance system clearly enough for strategic use.

### Intended content

* treasury / cash
* category summaries
* recent transactions
* recurring obligations
* warning/risk state

---

## 7.4 Car / Development Area

**Status:** Placeholder — `CarParts.razor` and `RnDProjects.razor` are placeholder UI pages; backend is ready (Step 7C)

### Purpose

This area should expose the technical side of the team.

### Intended content

* current car profile
* strengths/weaknesses
* current parts / technical state
* active projects
* completed project history
* launch project flow

---

## 7.5 Encyclopedia / Exploration UI

**Status:** Implemented

### Purpose

This system allows browsing the historical motorsport database as an in-game encyclopedia.

### Player-facing role

It reinforces the real-world data identity of the project and supports player curiosity, immersion, and reference use.

---

# 8. Data and Configuration Systems

## 8.1 Historical World Data

**Status:** Implemented

### Purpose

This system provides the real-world motorsport foundation of the game.

### Covered content

* series
* seasons
* races
* drivers
* teams
* team seasons
* race results

### Notes

This is one of the project’s core identity pillars.

---

## 8.2 Rules Profiles

**Status:** Implemented

### Purpose

These define how championships behave by series/era.

### Expected contents

* weekend format
* scoring system
* sprint/reverse-grid logic where relevant
* season and round overrides

---

## 8.3 Economy Profiles

**Status:** Planned

### Purpose

These define the financial scale and behavior of series and teams.

### Intended role

Support series variation and believable economic identity without pretending to have exact accounting data.

---

## 8.4 Team Structure Profiles

**Status:** Planned

### Purpose

These define the organizational depth and role structure available to teams/series.

### Intended role

Support variation between small operations and top-level factory structures.

---

## 8.5 Development Profiles

**Status:** Planned

### Purpose

These define how technical development behaves by series.

### Intended role

Support spec vs non-spec variation and conditional technical behavior.

---

# 9. Placeholder and Transitional Systems

## 9.1 Placeholder race dates

**Status:** Placeholder

### Current role

When historical race dates are missing, the game uses deterministic generated dates.

### Intent

Good enough for season progression now, but should improve as world data quality improves.

---

## 9.2 Transitional race resolver

**Status:** Implemented (first pass) / In Progress

### Current role

The current weekend outcome system now provides a first-pass advanced simulation path while still leaving room for deeper driver, setup, tire, and reliability systems.

### Intent

This should deepen through the existing Step 8 bridge/resolver contracts rather than being replaced by unrelated ad hoc simulation layers.

---

## 9.3 Transitional team/car/finance/staff systems

**Status:** Partially resolved

### Current state

* Finance: fully implemented
* Staff: fully implemented
* Car/R&D: fully implemented in first-pass playable form, including the live UI
* Race Weekend Resolver: live runtime path is `AdvancedRaceWeekendResolver`; Step 8 now runs through a real driver-model shell with shared derived outputs, wet/setup/reliability/mental/racecraft behavior, and bounded in-event session carryover on unchanged public results

### Still placeholder / deferred

* broader track/minisector dataset coverage
* broader full-grid continuity and race-control depth
* public Step 8 diagnostics/reporting
* season transition / multi-season carryover depth

---

# 10. Cross-System Design Rules

## 10.1 Management over micromanagement

**Status:** Locked principle

Every gameplay system should ask:

* does this create meaningful strategic decisions
* or is it only adding busywork

### Application examples

* finances should create tradeoffs, not bookkeeping chores
* staffing should create organizational choices, not HR busywork
* development should create pipeline strategy, not low-level CAD tasks

---

## 10.2 Data-driven series variation

**Status:** Locked principle

Major differences between championships should be handled through configuration/profiles where possible rather than deep hardcoded forks.

---

## 10.3 Placeholder systems should remain replaceable

**Status:** Locked principle

Temporary systems should not be allowed to silently become permanent architecture if they block long-term goals.

---

## 10.4 Systems should interact through explicit state changes

**Status:** Locked principle

Gameplay systems should integrate through clear state and orchestration rather than implicit UI recalculation or ad hoc side effects.

---

# 11. Current Most Important Open Follow-Ups

## 11.1 Steps 5 and 6 implementation state

**Status:** Resolved — both steps are confirmed implemented in the codebase (see progress journal entries for details)

---

## 11.2 Deepen Step 8 in staged passes

**Status:** In Progress

Current agreed near-term split:

* 8A: broaden the track/minisector dataset
* 8B: replace placeholder/generated driver inputs with a real driver model
* 8C: deepen setup, tire, reliability, and bounded in-event session continuity on top of the existing bridge hooks
* 8D: broaden full-grid continuity and validation/traceability without redesigning public Step 8 surfaces

---

## 11.3 Define effective minisector formulas

**Status:** Deferred design work

The official car attribute set is locked, but the formula layer that maps those attributes into effective simulated performance is the next major simulation-design task.

---

## 11.4 Define deeper driver simulation model

**Status:** Planned / deferred design work

The driver model must eventually be specified in enough detail to combine properly with the car and track systems.

---

## Summary

The gameplay systems of the project are organized around a layered motorsport management loop:

* season progression
* sporting resolution
* financial management
* organizational management
* technical development
* future race simulation

The current most important design direction is that each of these systems should be:

* meaningful to the player
* modular in structure
* believable in motorsport terms
* integrated with the others through clear state progression

The strongest near-term focus is to deepen the existing Step 8 simulation foundation so the management systems already in place feed a fuller on-track model.

## Layer 2 Update (2026-03-12)

Championship season state is now stronger than the original Step 2 implementation.

Current behavior update:

* Layer 2 owns explicit season sporting state, not only standings rows
* official round application now requires an `OfficialRoundResult` contract with separate driver/team result entries
* completed rounds, remaining rounds, next round, season completion, and season finalization are exposed through the championship snapshot
* standings remain derived projections, but they are now derived from authoritative official round records and explicit season-state metadata
* result amendments/corrections are explicitly unsupported in v1 rather than silently ambiguous
* future season-end systems now have a championship season summary contract to consume

## Weekend Pipeline Update (2026-03-12)

Sporting resolution behavior is now more explicitly staged:

* race weekend entry now goes through a progression-owned prepare step instead of pure UI navigation
* resolver output is now raw/session-oriented and no longer carries scored points as part of the resolver contract
* official scoring/interpretation is now produced by a dedicated officialization step before championship apply
* post-weekend debrief now uses official processed team/driver results rather than recomputing points in the UI
* weekend completion now returns a richer envelope that includes official sporting output, finance effect summary, and post-race progression outcome

## Layer 4 Update (2026-03-12)

Rules and official-result gameplay behavior is now stronger than the earlier thin Step 4 scorer.

Current behavior update:

* supported rule sets now validate their own profile/config integrity rather than relying on static files staying correct by convention
* the official-result flow can now aggregate championship points across multiple scored sessions in the same weekend
* incomplete raw outputs for declared scoring formats now fail clearly instead of silently producing partial championship interpretation
* post-weekend debrief now has an authoritative standings-impact payload from championship apply rather than only a refreshed standings table

Current limit:

* multi-session scoring is now supported by Layer 4 contracts, but the live resolver still needs richer session output before sprint weekends can complete successfully end-to-end

## Layer 5 Update (2026-03-12)

Finance and budget gameplay behavior is now stronger than the earlier Step 5 foundation.

Current behavior update:

* finance still uses one treasury value plus obligations and transactions, but it now also produces authoritative restriction/failure outputs for progression and debrief consumers
* staff hiring and new development commitments are no longer purely treasury-button actions; they now respect finance restriction state when reserves become too weak
* salary obligations are now intended to stay synchronized with contract identity rather than only existing as loosely related recurring rows
* race weekends now surface their finance impact to the player in debrief, not only through later treasury drift on the finance page
* full accounting realism is still intentionally out of scope, but operational failure is now more than warning text: it can end the save when the team can no longer continue

## Layer 6 Update (2026-03-13)

Status corrections after code verification:

* `4.6 Staff Contribution Hooks` is no longer only planned. A first active downstream integration now exists in car development.
* `5.1 Team Car Technical Identity`, `5.4 Development Projects`, `5.5 Development Constraints and Capacity`, and `5.9 Car / Development UI` should all now be read as implemented.
* `5.6 Staff Influence on Development` is now implemented first pass. The live system uses `TechnicalDepartmentEvaluator`, `TechnicalDepartmentSnapshot`, launch-time `DevelopmentExecutionPlan`, and completion-time `DevelopmentOutcomeBreakdown`.

Current implemented behavior:

* `TechnicalDirector`, `ChiefDesigner`, `ChiefAero`, and `HeadOfVehiclePerformance` now materially affect development.
* Staff changes influence project speed, efficiency, quality, variance control, and staff-driven capacity.
* Project execution is frozen at launch rather than recalculated from live staff at completion.
* Spec vs non-spec differences still come through shared profiles, but staff emphasis now shifts more credibly by series context.
* The UI surfaces role coverage, department strengths/risks, launch forecasts, and project outcome explanations.

## Layer 7 Update (2026-03-13)

Status correction after code verification:

* `6.2 Effective Minisector Performance Layer` is no longer only planned at a conceptual level. A hardened first implementation now exists.

Current implemented behavior:

* the bridge now consumes explicit series simulation profiles and real driver-model runtime packets rather than only scalar bridge hooks
* track demand profiles now include minisector tire stress, reliability stress, energy relevance, and aggregate summaries
* bridge output is now richer than a thin pace number: it includes per-minisector effective performance, separated modifier channels, separated session-pace outputs, and explanation/debug payloads
* energy deployment is now conditionally active through series simulation profiles instead of always behaving as if it belongs everywhere
* the live Step 8 shell now includes real shared derived outputs, dry tire behavior, wet-weather behavior, setup/reliability follow-through, mental cadence effects, racecraft event resolution, session race-state continuity, and bounded qualifying-to-race carryover

Current limit:

* broader full-grid continuity, public diagnostics/reporting, and persistence of runtime/weekend continuity remain intentionally deferred
