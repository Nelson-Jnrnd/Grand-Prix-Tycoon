# Feature Decisions Log

## Purpose

This document records important feature and system decisions that have already been made for the project.

Its goal is to prevent repeated re-debates of the same foundational topics and to preserve the rationale behind major choices.

This is not a full specification document. It is a concise decision memory.

Each entry should answer:

* what was decided
* why it was decided
* what alternatives were rejected or deferred
* what the downstream consequence is

---

## How to Use This Document

Use this file to:

* quickly restore project context in future chats
* guide coding agents so they do not undo agreed direction
* preserve rationale for architecture and gameplay choices
* distinguish between locked decisions and still-open questions

When updating:

* keep entries concise but concrete
* separate decisions by feature area
* label unresolved topics clearly
* avoid turning the file into a duplicate of full system specs

---

## Decision Status Legend

* **Locked** = decision is agreed and should be treated as current project direction
* **Provisional** = current direction, but still open to meaningful revision
* **Deferred** = deliberately postponed for later
* **Needs Codebase Confirmation** = design was agreed, but implementation state must be checked in code

---

# 1. Overall Project Direction

## 1.1 Core game fantasy

**Status:** Locked

**Decision**
The game is a motorsport management game built around real historical motorsport data, where the player acts as a team manager making high-level strategic decisions.

**Why**
This anchors the project around team leadership, organizational building, and season management rather than direct driving or excessive operational micromanagement.

**Implications**
Systems should reinforce:

* management over micromanagement
* real-world championship context
* multi-season team progression
* organizational and technical decision-making

---

## 1.2 Realism philosophy

**Status:** Locked

**Decision**
The project aims for believable motorsport realism rather than perfect engineering/accounting realism.

**Why**
The game must stay understandable, playable, and strategically meaningful.

**Rejected / avoided direction**

* false precision without gameplay value
* ultra-detailed simulation where the player has no meaningful control

**Implications**
Where realism and usability conflict, prefer systems that preserve the spirit of motorsport reality through clean management abstractions.

---

## 1.3 Architecture philosophy

**Status:** Locked

**Decision**
The project should use modular, data-driven systems with clear domain boundaries and replaceable placeholder layers.

**Why**
The game must support multiple series, evolving simulation depth, and long-term extensibility without fragile hardcoding.

**Implications**

* avoid hardcoding rules into unrelated systems
* isolate placeholder systems where possible
* prefer explicit state progression over UI-derived logic

---

# 2. Roadmap Sequencing Decisions

## 2.1 Foundation-first roadmap order

**Status:** Locked

**Decision**
The project roadmap should proceed in this broad order:

1. calendar and season progression
2. championship state and rules
3. finances
4. staff/team organization
5. car performance and development
6. advanced race simulation

**Why**
Later systems only become meaningful once earlier systems already create the right constraints and context.

**Implications**
For example:

* staff only matters fully once finances exist
* development only matters fully once finance and staff exist
* advanced race simulation should consume existing car/team systems rather than invent them all at once

---

## 2.2 Placeholder resolver strategy

**Status:** Locked

**Decision**
A placeholder weekend resolver is acceptable early, but it must remain architecturally replaceable.

**Why**
The game needed a working season loop before the final simulation was ready.

**Implications**
The resolver should not permanently absorb rules, championship logic, or deep simulation concerns that belong elsewhere.

---

# 3. Finance Decisions (Step 5)

## 3.1 Finance as a core management pillar

**Status:** Locked

**Decision**
Finances are a major pillar of team identity and player decision-making.

**Why**
Each team should have a distinct financial reality that shapes strategy.
A poor team should feel different from a rich team.

**Implications**
Finances should affect:

* staffing
* development
* contracts
* survival pressure
* long-term team growth

---

## 3.2 Team financial identity

**Status:** Locked

**Decision**
Each team should have its own financial situation as part of its basic identity.

**Why**
The player experience should differ depending on which team is chosen.

**Examples of intended consequences**

* poorer teams may rely on pay drivers
* poorer teams may depend on riskier sponsors
* richer teams can support stronger personnel and more aggressive spending

---

## 3.3 Finance abstraction level

**Status:** Locked

**Decision**
Use one treasury/cash value plus category summaries and transaction history.

**Why**
This keeps the system readable and game-realistic without turning it into detailed accounting.

**Rejected / avoided direction**

* full accounting simulation
* overly detailed bookkeeping

---

## 3.4 Financial timing model

**Status:** Locked

**Decision**
Use a hybrid cadence:

* monthly recurring processing
* event-based finance processing
* immediate one-off transactions

**Why**
This fits both a calendar-driven game structure and an event-driven championship.

**Implications**

* salaries and recurring obligations process monthly
* race/event impacts process when events complete
* approvals like development spendings can create immediate financial consequences

---

## 3.5 Finance scope for first version

**Status:** Locked

**Decision**
MVP sources and sinks should include:

**Income**

* sponsor income
* owner/support income hook if useful
* pay driver support hook if useful
* future prize money hook

**Expenses**

* driver salaries
* fixed team operating costs
* race weekend operating costs
* development spending
* future staff salary hook

**Why**
This is enough to make finances meaningful without implementing a full commercial simulation immediately.

---

## 3.6 Finance data strategy

**Status:** Locked

**Decision**
Use believable curated approximation rather than exact historical financial reconstruction.

**Why**
Exact historical finance data is usually unavailable or not worth reconstructing precisely.

**Implications**
Use series economy profiles and team financial identity data instead of pretending to have exact books.

---

## 3.7 Player financial decisions

**Status:** Locked

**Decision**
The player should manually approve most major financial actions.

**Included now / early**

* budget allocation logic
* contract financial consequences
* development spending consequences

**Planned later**

* sponsor deals
* infrastructure investments
* more advanced commercial decisions

---

## 3.8 Financial failure model

**Status:** Locked

**Decision**
Teams can become financially unsustainable, and this can eventually lead to game over for now.

**Why**
Money must matter and create real risk.

**Consequences intended**

* inability to afford mandatory race weekend operations
* salary payment problems
* future staff departure risk
* possible dismissal / game over

**Deferred**
Team switching after dismissal is a later feature.

---

# 4. Staff and Team Management Decisions (Step 6)

## 4.1 Staff as strategic organizational choices

**Status:** Locked

**Decision**
Staff should be a source of strategic organizational choices, not merely passive modifiers.

**Why**
The player should feel they are shaping an organization, not just stacking bonus percentages.

**Implications**
Staff should matter for:

* team identity
* long-term progression
* development strength
* operational quality
* affordability and tradeoffs

---

## 4.2 Staff as a pillar of team identity

**Status:** Locked

**Decision**
Staff should be a major pillar of team identity and progression, especially in non-spec series.

**Why**
Technical and organizational strength are central to motorsport team differences.

**Additional nuance**
Even in spec series, staff should still matter through operations, setup, scouting, and organizational efficiency.

---

## 4.3 Staff representation model

**Status:** Locked

**Decision**
Department heads are modeled as individual named staff members with contracts, salary, and attributes. Lower staff layers remain abstract.

**Why**
This keeps the system human and strategic without forcing the player to manage entire departments of minor employees.

**Implications**
The system should support future deeper layering, but not require it immediately.

---

## 4.4 Initial active staff roles

**Status:** Locked

**Decision**
Initial MVP roles are:

* Technical Director
* Chief Engineer / Head Engineer
* Sporting Director
* Scout / Talent Manager
* optional Team Principal if it fits cleanly

**Why**
These roles provide meaningful organizational coverage without excessive complexity.

---

## 4.5 Staff skill framework

**Status:** Locked

**Decision**
Staff use both core skills and domain skills.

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

**Why**
This supports varied staff profiles and clearer role identity than one generic rating.

---

## 4.6 Staff market

**Status:** Locked

**Decision**
Use a generated staff market for recruitment. Poaching is deferred.

**Why**
Generated staff scales better than relying on historical real-world staffing datasets.

**Deferred**

* poaching between teams
* deeper transfer politics

---

## 4.7 Staff contracts and slot occupancy

**Status:** Locked

**Decision**
Staff should use contract foundations aligned with the broader contract system and occupy unique organizational slots.

**Why**
This keeps staffing integrated with finance and team structure rather than creating a separate disconnected subsystem.

---

## 4.8 Staff churn scope for Step 6

**Status:** Locked

**Decision**
For Step 6, contract duration and expiry matter, player hiring/replacement matters, but spontaneous departures and deep AI market behavior are deferred.

**Why**
The goal is to establish the organization-management foundation without overloading the first implementation.

---

## 4.9 Team structure variation

**Status:** Locked

**Decision**
Support a team/series structure profile so not every team or series must have identical staff depth.

**Why**
A small series operation should not be structured like a top factory team.

---

## 4.10 Team management UI direction

**Status:** Locked

**Decision**
Use a Team Management area with a Staff page/tab.

**Why**
This keeps organizational management visible and coherent within the broader management loop.

---

# 5. Car Performance and Development Decisions (Step 7)

## 5.1 Cars need technical identity, not one overall rating

**Status:** Locked

**Decision**
Cars should have distinct technical strengths and weaknesses rather than one generic performance number.

**Why**
This creates more meaningful development, simulation, and team identity.

**Implications**
Cars can feel:

* strong in fast corners but weak in traction zones
* stable but draggy
* quick but hard to unlock
* etc.

---

## 5.2 Development fantasy

**Status:** Locked

**Decision**
Development should feel like managing a pipeline of technical projects under constraints.

**Why**
The player is guiding the technical department through strategic design-direction choices, not manually engineering every detail.

**Important nuance**
The player is still involved in the design process through key decisions, not fully abstracted away from it.

---

## 5.3 Development importance by series

**Status:** Locked

**Decision**
Development should be a major differentiator in non-spec series and a lighter/shifted system in spec series.

**Spec series direction**

* weaker or locked hardware development
* stronger emphasis on setup, simulation, operations, and reliability preparation

---

## 5.4 Car attribute granularity

**Status:** Locked

**Decision**
Use a relatively granular car attribute model aligned with the planned minisector-based race simulation.

**Why**
The future simulation model needs car behavior to vary meaningfully by corner phase and speed class.

---

## 5.5 Full part system foundation

**Status:** Locked

**Decision**
Use a full part system foundation rather than only broad subsystem ratings.

**Why**
This better supports technical identity, development decisions, and future race simulation integration.

---

## 5.6 Development projects

**Status:** Locked

**Decision**
Development occurs through projects that:

* target parts or technical areas
* take time and money
* can run in parallel if capacity allows
* can optionally be named by the player
* have uncertain outcomes
* can underperform

**Why**
This gives development a strong management-loop structure.

---

## 5.7 Development uncertainty

**Status:** Locked

**Decision**
Project outcomes should not be guaranteed.

**Why**
Technical work should involve uncertainty, execution quality, and risk.

**Implications**
Staff quality and organization should influence:

* variance
* efficiency
* underperformance risk
* actual gain versus expected gain

---

## 5.8 Development constraints

**Status:** Locked

**Decision**
Development must be constrained by both money and organizational capacity.

**Why**
Money alone should not guarantee progress, and staff/organization should matter.

**Additional decisions**

* diminishing returns should exist
* poor teams may have to choose between survival and upgrades
* budget caps may matter in some series later

---

## 5.9 Staff influence on development

**Status:** Locked

**Decision**
Technical staff should heavily influence development.

**Key roles intended to matter strongly**

* Technical Director
* Chief Designer
* Chief Aero
* Head of Vehicle Performance

**Why**
Development is one of the main systems where staff should stop being descriptive and start producing technical output.

---

## 5.10 Reliability as a car attribute

**Status:** Locked

**Decision**
Reliability should exist as an explicit car attribute from the development foundation onward.

**Why**
Reliability is a meaningful tradeoff dimension and should exist before full race-failure simulation is implemented.

---

## 5.11 Dedicated Car / Development area

**Status:** Locked

**Decision**
The game should have a dedicated Car / Development section rather than burying technical systems inside general team management only.

**Why**
The technical layer is too important and too large to remain only a sub-tab of general organization management.

---

## 5.12 Step 7 implementation split

**Status:** Locked

**Decision**
Step 7 should be split into three implementation passes:

* 7A: Car Model Foundation
* 7B: Development Projects
* 7C: Car / Development UI and Management Flow

**Why**
A one-shot implementation is possible, but too risky for clean architecture. The stable car model should exist before the live project workflow, and the UI should come after the backend behavior is clear.

---

# 6. Car Attribute Model Decisions

## 6.1 Two-layer car performance model

**Status:** Locked

**Decision**
Use a two-layer model:

* stored engineering/performance attributes on the car/parts
* derived effective minisector performance later in simulation

**Why**
This avoids simulation spaghetti while keeping the car model rich and development-friendly.

---

## 6.2 Avoid fake base stats

**Status:** Locked

**Decision**
Do not use fake base attributes such as:

* Top Speed
* Acceleration
* Overall Pace
* Overall Downforce
* generic Handling / Cornering as the only model

**Why**
These should emerge from deeper factors rather than being the true stored foundation.

---

## 6.3 Official first-pass car attributes

**Status:** Locked

**Decision**
The official first-pass car attribute set is:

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

* Energy Deployment when relevant to the ruleset/series

**Why**
This is the best current balance of:

* motorsport realism
* simulation usefulness
* player readability
* part/development compatibility

---

## 6.4 Attribute naming revisions from earlier draft

**Status:** Locked

**Decision**
The following revisions were made and accepted:

* Braking Stability → Entry Stability
* Front-End Bite → Turn-In Response
* Low-Speed Rotation → Low-Speed Cornering
* Medium-Speed Downforce → Medium-Speed Cornering
* High-Speed Downforce → High-Speed Cornering
* Tire Preservation → Tire Management

**Why**
These revised names are cleaner, less misleading, and better suited to a management-game abstraction.

---

## 6.5 Attribute grouping philosophy

**Status:** Locked

**Decision**
Distinguish between:

* raw pace attributes
* pace extraction / sustainability attributes

**Raw pace attributes**

* Entry Stability
* Turn-In Response
* Low-Speed Cornering
* Medium-Speed Cornering
* High-Speed Cornering
* High-Speed Stability
* Traction
* Power Output
* Drag Efficiency
* Energy Deployment when relevant

**Pace extraction / sustainability attributes**

* Setup Window
* Tire Management
* Reliability

**Why**
This will help later formula design stay clean.

---

## 6.6 Conditional Energy Deployment

**Status:** Locked

**Decision**
Energy Deployment should be conditional and only active in series/rulesets where it is relevant.

**Why**
It should not become dead-weight complexity in categories where it does not belong.

---

## 6.7 Priority later car-attribute extensions

**Status:** Deferred

**Decision**
The first priority later extensions to the car model are:

1. Power Delivery / Driveability
2. Dirty Air Sensitivity
3. Cooling Efficiency / Thermal Robustness
4. Mechanical / Kerb Compliance

**Why**
These concepts are useful, but not required for the first-pass attribute set.

---

# 7. Simulation-Related Direction

## 7.1 Track minisector model

**Status:** Locked

**Decision**
The future race simulation should model tracks using minisectors with:

* phase: Corner Entry, Mid Corner/Apex, Corner Exit, Straight
* speed class: Low, Medium, High

**Why**
This creates a strong bridge between track design, car identity, and driver/car interaction.

---

## 7.2 Car attributes must feed the minisector model

**Status:** Locked

**Decision**
Car development and attribute design should be driven by the future minisector simulation requirements, not invented independently of them.

**Why**
This prevents technical systems from becoming disconnected from actual race behavior later.

---

## 7.3 Race simulation not yet integrated into Step 7

**Status:** Locked

**Decision**
Step 7 should prepare the car model and development system for future race simulation, but should not fully integrate into the final race weekend resolver yet.

**Why**
The simulation should be built on top of strong foundations rather than forcing premature coupling.

---

# 8. Documentation and Workflow Decisions

## 8.1 Keep continuity documents

**Status:** Locked

**Decision**
The project should maintain a small set of living documents to preserve continuity across chats and development sessions.

**Recommended core set**

* Project Vision
* Current Architecture
* Development Roadmap
* Feature Decisions Log
* Gameplay Systems Spec
* Progress Journal
* Technical Debt

Note: A "Claude Handoff" document was discussed but never created; CLAUDE.md and this document set fill that role.

**Why**
This reduces context loss and makes future collaboration more efficient.

---

## 8.2 Architecture documents should be codebase-completable

**Status:** Locked

**Decision**
Some documents should be written as structured templates that a coding agent can complete using actual codebase knowledge.

**Why**
This avoids inventing fake implementation detail while still preserving structure and intent.

---

# 9. Open / Deferred Topics

## 9.1 Exact effective minisector formulas

**Status:** Deferred

**Question**
Exact formulas still need to be defined for:

* per-minisector car attribute weighting
* driver/car interaction
* setup influence
* tire degradation interaction
* reliability/performance/failure interaction

**Reason deferred**
The official attribute set was locked first; the formula layer is the next dedicated design pass.

---

## 9.2 Deeper technical department layering

**Status:** Provisional / partially deferred

**Question**
The project intends to eventually support deeper technical roles such as:

* Chief Designer
* Chief Aero
* Head of Vehicle Performance
* possibly more specialized technical heads

**Reason not fully locked as an implementation detail yet**
The conceptual direction is agreed, but the exact timing and implementation depth should align with Step 7 and actual codebase progress.

---

## 9.3 Team switching after financial failure

**Status:** Deferred

**Decision**
A team-switching continuation path after dismissal/bankruptcy is a future feature, not part of the current finance foundation.

---

## 9.4 Advanced poaching and staff politics

**Status:** Deferred

**Decision**
Poaching, morale, and deeper staff-market politics are intentionally postponed until the core staff system is stable.

---

## 9.5 Final AI behavior for finance, staff, and development

**Status:** Deferred

**Decision**
Advanced AI strategy across management systems is not yet locked and should come after stable player-facing system foundations exist.

---

## 9.6 Exact implementation state of Steps 5 and 6

**Status:** Resolved

**Confirmed**
Both Step 5 (Finance) and Step 6 (Staff) are fully implemented in the codebase:

* Finance: `TeamFinanceState`, `FinancialTransaction`, `RecurringObligation`, `FinanceService`, `SqliteFinanceRepository`, `GameFinances.razor`
* Staff: `StaffMember`, `TeamStaffStructure`, `SkillSet`, `StaffService`, `SqliteStaffRepository`, `GameStaffOverview.razor`, `StaffCandidates.razor`

---

## 9.7 Exact current state of Step 7

**Status:** Resolved

**Confirmed**
* Step 7A (Car Model Foundation): Implemented — `CarSnapshot`, `PartSpec`, `CarAttribute`, `CarPerformanceCalculator`, `CarSeedService`, `SqliteCarRepository`
* Step 7B (Development Projects): Implemented — `DevelopmentProject`, `ProjectStatus`, `DevelopmentArea`, `CarDevelopmentService`
* Step 7C (Car/Dev UI): Implemented — `CarParts.razor` and `RnDProjects.razor` are live backend-driven management pages

---

## 9.11 Step 8 near-term sequencing

**Status:** Locked

**Decision**
The next Step 8 expansion order is:

1. broaden the track/minisector dataset
2. replace placeholder/generated driver inputs with a real driver model
3. deepen setup, tire, reliability, and related simulation hooks

**Why**
The current bridge/resolver contract is already in place. The main missing value now is better event-definition data and a real driver-performance layer, not more formula churn in isolation.

**Implications**

* Step 8 work should build on the existing bridge contract rather than bypassing it
* balance/tuning should follow a fuller playable simulation state rather than leading it
* automated coverage remains useful, but it is no longer the primary short-term roadmap driver

---

## 9.12 Track dataset structure for Step 8

**Status:** Locked

**Decision**
The Step 8 track dataset should use a two-layer representation:

* visual geometry layer — canonical layout geometry for minimap rendering and position projection
* simulation segmentation layer — ordered minisectors authored over distance ranges on that geometry

**Locked direction**

* the minimap and on-track car positions should be driven from explicit track centerline geometry, not inferred from minisectors alone
* minisectors should be authored against distance ranges on the layout, not only as abstract per-track weight buckets
* the simulation source of truth should remain the authored minisector semantics, not raw geometry alone
* cars should be tracked in simulation by lap progress or lap distance, with UI projecting that progress onto the layout geometry

**Why**
Minimap rendering and believable on-track positioning need real layout geometry.
At the same time, gameplay-friendly simulation still needs human-authored minisector semantics such as phase, speed class, and stress.

**Implications**

* Step 8 track work is no longer only about expanding archetype-style demand profiles
* the next dataset pass should introduce canonical layout ids, centerline geometry, and distance-based minisector definitions
* the future tool should assist authoring and validation, but human-authored minisector meaning remains the source of truth for the first serious pass

---

## 9.13 Track authoring workflow

**Status:** Locked

**Decision**
The first serious track-data pass should use a hybrid workflow:

* human-authored canonical layout choice and minisector semantics
* tool-assisted geometry import/scaffolding, validation, normalization, and preview

**Why**
Pure automatic segmentation is likely to be brittle and hard to trust early.
Pure manual work with no tooling is too slow and error-prone once multiple layouts are covered.

**Implications**

* the first tool should optimize authoring speed and consistency, not fully automate interpretation
* automatic helpers may later suggest boundaries or import geometry, but should not replace human review in the first pass

---

## Summary

This log captures the current locked direction of the project across:

* overall project philosophy
* roadmap order
* finance foundations
* staff and team organization
* car development systems
* the official first-pass car attribute model
* documentation and workflow choices

The most important current locked themes are:

* management over micromanagement
* data-driven modular systems
* finance → staff → development → simulation sequencing
* teams as real organizations
* cars as technical identities, not single ratings
* development as project pipeline under constraints
* race simulation built later on top of those foundations

This file should be updated whenever a major design direction is agreed, changed, or deliberately deferred.

---

## 9.8 Weekend pipeline contract split

**Status:** Locked

**Decision**
Weekend resolution must be split into:

* raw resolver output
* official sporting result
* staged weekend completion side effects

**Why**
This keeps resolver replacement clean and prevents championship, finance, and UI from depending on unofficial or placeholder-shaped data.

**Implications**

* resolvers must not return points-bearing official results
* UI/debrief must read official processed results or completion envelopes, not raw resolver data
* race-weekend side effects must use explicit completion inputs with ordering/idempotency rules

---

## 9.9 Layer 4 authoritative sporting flow

**Status:** Locked

**Decision**
Layer 4 must own authoritative sporting interpretation, not only points-by-position scoring.

**Locked direction**

* resolved rules must expose explicit profile/format metadata and team-points policy
* the officializer must validate raw weekend compatibility against the resolved rules
* all championship-bearing sessions in a supported format must contribute to the official round result
* championship apply must return authoritative standings delta/read-model output for debrief consumers
* unsupported partial formats must fail explicitly instead of silently collapsing to feature-race-only behavior

**Why**
This keeps sporting truth out of UI and prevents Step 8 resolver changes from silently corrupting standings or round interpretation.

**Implications**

* the official sporting contract is now richer than a thin race classification
* multi-session support is allowed at the contract layer even if some live resolvers still lag behind
* correction/amendment workflows remain deferred, but the contract must preserve provenance and version awareness

## Layer 6 Update (2026-03-13)

Decision status correction after code verification:

* `9.2 Deeper technical department layering` should now be treated as resolved for the first active pass. `ChiefDesigner`, `ChiefAero`, and `HeadOfVehiclePerformance` are now live staff roles rather than only future intent.
* `9.7 Exact current state of Step 7` should now be treated as resolved for Step 7C as well. The Car / Development UI is implemented and staff-development integration now has a first concrete pass.

Locked first-pass interpretation:

* staff influences development through a dedicated technical-department contract rather than raw ad hoc lookups in the completion formula
* project timing and risk are determined from a launch snapshot, not from whatever staff roster exists on completion day
* `ChiefEngineer` remains part of the staff model, but narrower technical leadership is now explicit instead of being hidden behind one catch-all development role

## 9.10 Layer 7 authoritative simulation bridge contract

**Status:** Locked

**Decision**
The car-to-simulation bridge must expose a richer event-performance contract rather than only thin pace convenience fields.

**Locked direction**

* bridge inputs must include explicit series simulation profile plus bounded hook inputs for driver/setup/tire/reliability
* bridge outputs must include:
  * base car attributes
  * authoritative per-minisector effective performance
  * separated modifier channels
  * separated session-pace outputs
  * explanation/debug payloads
* energy deployment must be activated or disabled through series simulation profiles, not hidden formula assumptions
* spec vs non-spec simulation behavior must be profile-driven rather than architecture forks

**Why**
This keeps Step 8 from depending on raw car internals or thin temporary bridge fields and creates a cleaner path for later driver/setup/tire/reliability systems.

**Implications**

* the advanced resolver should consume bridge-owned pace/exposure outputs rather than re-owning bridge formulas
* future driver, setup, tire, and reliability systems should plug into the hook contracts instead of bypassing the bridge

## 9.14 Authored Step 8 layout file contract

**Status:** Locked

**Decision**
The Step 8 track source of truth is one authored JSON document per canonical layout, keyed by `TrackId + VariantSlug`.

**Locked contract**

Required authored fields:

* `SchemaVersion`
* `LayoutId`
* `TrackId`
* `VariantSlug`
* `TrackName`
* `VariantName`
* `LapLengthMeters`
* `StartFinishDistanceMeters`
* `Geometry`
* `Minisectors`

Optional:

* `Country`
* `Locality`
* `Markers`
* `AuthoringMetadata`

Geometry is locked to:

* `CoordinateSpace = Normalized2D`
* `IsClosedLoop`
* ordered points with `Sequence`, `X`, `Y`, `DistanceMeters`

Minisectors are locked to:

* ordered `Sequence`
* `Label`
* `StartDistanceMeters`
* `EndDistanceMeters`
* `Phase`
* `SpeedClass`
* `TireStress`
* `ReliabilityStress`
* `EnergyRelevance`
* optional `Notes`

**Why**
This gives Step 8 one explicit authored content contract that supports both minimap projection and simulation semantics without promoting derived runtime summaries to source truth.

**Implications**

* derived `TrackDemandProfile` summaries are runtime outputs, not authored source data
* geometry supports projection and validation, but does not replace human-authored minisector meaning
* layout files should live under app raw content rather than as code-embedded profile declarations

## 9.15 Step 8 runtime lookup boundary

**Status:** Locked

**Decision**
The runtime Step 8 path must resolve layouts by `TrackId` plus a default or explicit `VariantSlug`, not only by track-name matching.

**Locked direction**

* `RaceWeekendContext` must carry `TrackId`
* the current `ITrackDemandProfileProvider` path should evolve into a layout-backed resolver
* name-based matching is allowed only as a temporary compatibility fallback
* the current code-embedded archetype profiles remain fallback-only until authored layouts exist for the active track set

**Why**
Track names are not a strong enough long-term identity for canonical layout reuse, variant support, or deterministic authored content lookup.

**Implications**

* `CalendarItem.TrackId` should flow into race-weekend simulation context creation
* authored layout coverage can expand incrementally without breaking the existing bridge contract
* the archetype provider is now explicitly transitional

## 9.16 Separate Step 8 layout desktop utility

**Status:** Locked

**Decision**
The first serious Step 8 layout authoring workflow should use a separate desktop utility, not an internal page in the main game app.

**Locked direction**

* the tool reads and writes the same JSON documents used by runtime code
* the tool owns geometry authoring/import, minisector authoring, validation, and preview
* the tool should expose three core views:
  * geometry canvas
  * lap-distance minisector timeline/editor
  * validation and derived-summary preview
* the tool may reuse shared schema and validation logic, but runtime gameplay UI must not depend on editor UI concerns

**Why**
This keeps the main game focused on runtime management flow while still allowing a strong internal authoring workflow for the Step 8 dataset.

**Implications**

* the content format should stay human-readable and git-diffable
* the tool should save the exact runtime JSON contract rather than inventing a second compiled format in v1
* any preview/cache artifacts remain non-authoritative

## 9.17 Step 8 geometry source and raster extraction workflow

**Status:** Locked

**Decision**
Step 8 geometry import should use a tiered workflow:

* prefer direct point-list or vector-like geometry sources
* support raster track-map images as an assisted centerline-extraction fallback
* treat imported geometry as editable scaffold, not authoritative runtime truth

**Locked direction**

* the final authoritative file remains the authored layout JSON under `Resources/Raw/data/tracks/layouts/`
* a separate lightweight geometry-import scaffold JSON is allowed for import-only workflows
* CSV point-list import is allowed as a lightweight fallback
* raster extraction may generate a candidate centerline, but human review remains mandatory before authored save
* source provenance should be carried into authoring metadata where practical

**Why**
Historical layout work will often have only a visual map available.
At the same time, pure image extraction is not reliable enough to replace reviewed authored geometry.

**Implications**

* the layout tool should grow import capabilities without changing the authored layout source-of-truth contract
* raster/image import should help the author get to a clean centerline faster, not automate minisector meaning
* source acquisition and import format are now explicitly part of the Step 8 authoring workflow, not informal ad hoc work

## 9.18 Bounded Step 8 persistence boundary

**Status:** Locked

**Decision**
Step 8 persistence remains explicitly bounded. The approved durable state is:

* player-team `DriverObservabilityState`, including evidence ledger, belief state, reporting state, delivery bookkeeping, and latest-insight summaries
* all-entrant `DriverDynamicState`

The following remain intentionally non-durable for now:

* `DriverRelationshipState`
* `DriverFamiliarityState`
* `WeekendWeatherTruth`
* `Step8SessionCarryoverSummary`
* `Step8SessionRaceStateOwner` windows and other session race-state helpers
* minisector/lap/session runtime packets
* `Step8BridgeBuildArtifact` diagnostics
* compatibility `DriverBeliefEstimateState`

**Locked direction**

* save/load restores player-facing knowledge only from persisted observability state, never by rereading hidden truth directly
* save/load restores bounded hidden continuity only by overlaying persisted `DriverDynamicState` onto the normal seeded driver foundation
* public `SimulationBridgeResult` and `EntrantEventPerformanceProfile` stay unchanged
* the same single authoritative Step 8 runtime path remains in place; no persistence-specific simulation path is added
* broader event resume, replay, and relationship/familiarity durability remain deferred until a concrete lifecycle requires them

**Why**

The save/load lifecycle now genuinely needs durable observability/report delivery state and bounded post-weekend dynamic continuity, but it still does not justify persisting every runtime helper packet or collapsing hidden truth, observability, and public bridge surfaces together.

**Implications**

* `DriverInsightService` is allowed to own durable observability delivery continuity for the player team
* `RaceWeekendService` may persist finalized dynamic state for entrants after weekend completion
* `Step8BridgeArtifactStore` remains same-run only
* future persistence expansion must justify each additional state family explicitly rather than treating the current boundary as permission to persist everything

## 9.19 Step 8 tuning boundary implementation

**Status:** Locked

**Decision**
The Step 8 driver-model tuning boundary is now implemented through a single validated tuning root, `Step8DriverModelTuning`, loaded from app-shipped JSON and normalized before the live runtime is wired.

**Locked direction**

* Step 8 structure stays in code:
  * ownership boundaries
  * the canonical 12-stage update order
  * the single authoritative runtime path
  * public `SimulationBridgeResult` / `EntrantEventPerformanceProfile` seams
* tuning config is allowed to own bounded strengths only:
  * coefficients
  * weights
  * thresholds
  * clamps
  * bounded curve-surrogate values
* live deterministic stages must use accurate names instead of lingering placeholder names once they carry real behavior
* the retained internal `DriverBeliefEstimateState` helper remains non-public and non-persisted; it is not permission to reopen truth/observability ownership

**Why**

Step 8 is now deep enough that hardcoded live coefficients had become maintainability and calibration debt, but the architecture is also mature enough that config must not be allowed to redefine ownership or execution order.

**Implications**

* shipped default tuning must reproduce current behavior as closely as possible
* missing or invalid tuning config must safely fall back to validated defaults
* regression coverage must protect default-config equivalence, stage-order invariance, and no-leakage boundaries
* future balancing work should tune through the bounded root rather than scattering new literals back through structural code
