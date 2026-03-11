# Current Architecture

## Purpose

This document describes the current technical architecture of the project.

It is intended to serve two goals:

1. give humans and future AI agents a shared understanding of how the game is structured today
2. provide a place where a coding agent with direct knowledge of the codebase can complete the concrete implementation details

This document should be updated as the project evolves. It should describe the architecture as it currently exists, not as it is ideally imagined.

---

## How to Use This Document

This file should contain:

* the actual current architectural structure
* the major modules and their responsibilities
* the current domain boundaries
* the main data flow between systems
* the most important integration points
* known temporary compromises and weak spots

When a section is not yet fully known from design discussion alone, it should be completed by inspecting the codebase.

Contributors should prefer:

* concrete names when known
* real code/module references when known
* concise explanations of responsibilities
* explicit mention of temporary or placeholder systems

Avoid filling this document with vague aspirations. If something is not implemented yet, label it clearly as planned or placeholder.

---

## Architecture Overview

At a high level, the game currently follows a management-game pipeline built around season progression.

The core implemented flow is:

```text
Save / Team Selection
    ↓
Game Start / Active Team Context
    ↓
Calendar Progression
    ↓
Race Weekend Trigger
    ↓
Weekend Resolution
    ↓
Rules Engine
    ↓
Official Result
    ↓
Standings / Season State Update
    ↓
Finance / Team State Update
    ↓
Dashboard / Management Flow
```

This architecture is intended to remain modular, with major systems connected through explicit state changes rather than hidden UI logic.

---

## Architectural Principles

The current architecture is intended to follow these principles:

* modular systems with clear responsibilities
* explicit domain state rather than implicit UI-derived state
* data-driven configuration where possible
* support for multiple series, seasons, and rulesets
* replaceable placeholder systems that can later be upgraded
* minimal hardcoding of series-specific behavior into unrelated systems

This section should be updated with any codebase-specific architectural conventions actually in use.

### Codebase conventions in practice

**To be completed from codebase inspection:**

* project / solution structure
* naming conventions
* service/repository patterns
* dependency injection conventions
* state management patterns
* frontend/backend split if applicable

---

## High-Level Module Map

This section should list the main existing modules/subsystems and what each is responsible for.

### 1. Historical Data / World Data

Responsibility:

* stores and exposes historical motorsport data
* provides series, seasons, races, drivers, teams, and results as the world foundation

Expected contents:

* series data
* season data
* race data
* driver data
* team/team-season data
* historical result data

**To be completed from codebase inspection:**

* actual module/package names
* database structure / ORM entities / repositories
* ingestion or import boundaries

### 2. Encyclopedia / Exploration UI

Responsibility:

* allows browsing of motorsport world data
* acts as an in-game motorsport encyclopedia

Expected surfaces:

* series browsing
* season browsing
* race details
* driver pages
* team pages
* team season pages

**To be completed from codebase inspection:**

* actual UI routes/pages/components
* data access pattern
* whether this is separated cleanly from gameplay state

### 3. Save / Game Start Context

Responsibility:

* manages save selection, team selection, and the active game context
* establishes which team and season the player is currently controlling

**To be completed from codebase inspection:**

* save model
* active game/session context objects
* persistence format
* initialization flow

### 4. Calendar and Timeline System

Responsibility:

* drives in-game date progression
* identifies upcoming important events
* triggers race weekends and other time-based systems

Known implemented responsibilities:

* in-game date tracking
* event-driven timeline progression
* placeholder race date generation when needed
* deterministic progression through a season

**To be completed from codebase inspection:**

* actual services/classes used
* event model / timeline model
* date progression entry points
* how deterministic placeholder dates are generated and stored

### 5. Championship Season State

Responsibility:

* tracks sport progression of an active championship season
* stores current round, completed races, standings, and remaining season state

Known implemented responsibilities:

* driver standings
* team standings
* round progression
* completed/remaining races

**To be completed from codebase inspection:**

* season state aggregate(s)
* standings update flow
* where official results are persisted/applied

### 6. Race Weekend Resolution Pipeline

Responsibility:

* handles the transition from scheduled event to resolved sporting result

Known implemented responsibilities:

* race weekend trigger
* weekend context builder
* placeholder/randomized resolution
* result output
* standings integration

Important note:
The resolver is currently a replaceable placeholder and should remain architecturally isolated enough to be replaced by a deeper race simulation later.

**To be completed from codebase inspection:**

* resolver interfaces
* weekend context model
* result model(s)
* orchestration flow
* where placeholder randomness lives

### 7. Rules Engine

Responsibility:

* transforms resolved sporting results into official championship outcomes according to rules

Known implemented responsibilities:

* series rules profile support
* scoring profile application
* weekend/race format interpretation
* season/round overrides

Important architectural role:
The rules engine sits between raw weekend outcome and standings update.

```text
Resolver → Rules Engine → Official Result → Standings Update
```

**To be completed from codebase inspection:**

* rules profile structures
* scoring logic location
* override model
* supported series configuration loading

### 8. Finance System

Responsibility:

* manages team cash state and financial progression over time
* applies recurring, event-based, and one-off financial effects

Known intended/implemented responsibilities:

* team season finance state
* transaction ledger
* recurring monthly processing
* event-based financial updates
* contract financial consequences
* dashboard/finance visibility

**To be completed from codebase inspection:**

* finance aggregates/entities
* transaction model
* recurring finance processing entry points
* integration with calendar and contracts
* failure/warning state handling

### 9. Staff and Team Management

Responsibility:

* models key organizational staff and team structure
* supports team role slots, staff contracts, and hiring/replacement flow

Known intended/implemented responsibilities:

* named key staff members
* staff role slots
* salary/contract linkage
* team structure profile concept
* finance integration for staff salaries

**To be completed from codebase inspection:**

* actual staff entities/models
* contract reuse or extension pattern
* market/candidate generation location
* service boundaries for hiring/replacement

### 10. Car / Technical Development Foundations

Responsibility:

* models team car state, car attributes, parts, and development progression

Known design direction:

* team-season car state
* part-based technical model
* project-based development
* finance/staff/calendar integration
* future compatibility with minisector race simulation

Current implementation state:
**To be completed from codebase inspection** and updated based on what is actually already merged.

---

## Layered View of the Architecture

This section should describe the architecture by layer rather than by feature.

### Data / Persistence Layer

Purpose:

* stores world data, gameplay state, and configuration

**To be completed from codebase inspection:**

* database technology
* ORM or persistence stack
* migration approach
* repositories / query services / direct DbContext usage / equivalent
* config file structure if relevant

### Domain Layer

Purpose:

* holds the core gameplay entities, state transitions, rules, and orchestration-relevant domain logic

**To be completed from codebase inspection:**

* actual domain module names
* distinction between entities, services, aggregates, value objects
* where orchestration vs business rules live

### Application / Service Layer

Purpose:

* coordinates gameplay flows across domains
* provides use-case level operations for UI or command handling

**To be completed from codebase inspection:**

* application services / handlers / facades
* orchestration entry points
* command/query separation if any

### UI / Presentation Layer

Purpose:

* exposes the management and exploration experience to the player

**To be completed from codebase inspection:**

* UI technology stack
* page/screen structure
* view model/state management patterns
* routing/navigation structure

---

## Current Core Gameplay Flow

This section should describe the main live gameplay flow in concrete architectural terms.

### 1. Save and Team Selection

Player chooses or loads a save, then selects/continues a team.

**To be completed from codebase inspection:**

* actual entry point classes/components
* save loading sequence
* active team context initialization

### 2. Active Season Context Initialization

The game establishes the active season/team/championship context and loads the necessary state.

**To be completed from codebase inspection:**

* objects/services responsible
* what state is eagerly loaded vs lazy loaded

### 3. Calendar Progression

The calendar advances to the next meaningful point in time and triggers relevant systems.

Known likely integrations:

* race weekends
* finance checkpoints
* development progression
* contract/state updates later

**To be completed from codebase inspection:**

* progression service entry point
* event dispatching / triggering pattern

### 4. Weekend Resolution

A scheduled race weekend is resolved through the current resolver pipeline.

**To be completed from codebase inspection:**

* weekend context construction
* placeholder resolution path
* official result conversion path

### 5. Result Application

Official result is applied to championship state and downstream systems.

Known likely downstream consumers:

* standings
* finance
* dashboard summaries
* future reputation/development systems

**To be completed from codebase inspection:**

* ordering of these updates
* transaction/consistency handling

### 6. Return to Management Loop

The player returns to dashboard/management screens with updated team and season state.

**To be completed from codebase inspection:**

* dashboard data sources
* refresh/update mechanism

---

## Domain Boundaries and Ownership

This section should clarify which system owns which responsibilities.

### Historical Data Domain

Owns:

* real-world motorsport reference data

Should not own:

* active save progression logic
* mutable management state

### Save / Active Game Domain

Owns:

* current player-controlled context
* current gameplay progression state

### Calendar Domain

Owns:

* time progression
* upcoming event identification
* date-driven triggering

Should not own:

* finance rules themselves
* standings logic themselves
* race simulation logic themselves

### Weekend Resolution Domain

Owns:

* turning a scheduled event into a sporting outcome

Should not own:

* championship scoring rules
* long-term financial rules

### Rules Domain

Owns:

* sporting interpretation of results
* scoring systems
* weekend/race format rules

### Championship State Domain

Owns:

* standings and sport progression for the active season

### Finance Domain

Owns:

* treasury/cash state
* transaction ledger
* recurring/event/one-off money flows

### Staff Domain

Owns:

* key staff members
* team role slots
* staffing-related contracts/assignments

### Car / Development Domain

Owns:

* team car technical state
* parts
* development projects
* technical progression

**To be completed from codebase inspection:**

* whether current code boundaries actually match this design
* where violations or cross-domain leakage exist today

---

## Data-Driven Configuration

The architecture relies or is expected to rely on configuration-driven behavior in several areas.

### Current or intended configuration-driven areas

* series rules profiles
* scoring profiles
* weekend format definitions
* economy profiles
* team structure profiles
* development profiles

**To be completed from codebase inspection:**

* where configuration lives today
* whether it is code-based, JSON/data files, DB tables, or mixed
* which systems are already truly data-driven vs only conceptually designed that way

---

## Integration Points Between Major Systems

This section should make the main cross-system connections explicit.

### Calendar ↔ Weekend Resolution

The calendar identifies when a race weekend should trigger.

### Weekend Resolution ↔ Rules Engine

Weekend outcome is passed to rules processing to produce official results.

### Rules Engine ↔ Championship State

Official result updates standings and round progression.

### Calendar ↔ Finance

Time progression should trigger recurring finance checkpoints.

### Contracts ↔ Finance

Salary and contract obligations should feed financial processing.

### Staff ↔ Finance

Staff salaries should be reflected as recurring financial obligations.

### Staff ↔ Development

Technical staff quality should influence development speed/quality.

### Calendar ↔ Development

Project progress and completion should advance via calendar progression.

### Development ↔ Car State

Completed projects should update parts and therefore the derived car profile.

### Car State ↔ Future Race Simulation

Car attributes should later feed the minisector-based race simulation.

**To be completed from codebase inspection:**

* exact service calls/events used
* whether integrations are direct, event-based, or mediated through orchestration services

---

## Current Placeholder and Transitional Systems

This section is important because the project intentionally contains temporary systems that must later be replaced.

### Placeholder race dates

Current status:

* real historical race dates are not always present
* mock dates are generated deterministically

### Placeholder weekend resolver

Current status:

* weekend sporting outcome is currently randomized placeholder logic
* intended to be replaced by advanced simulation later

### Incomplete/partial development systems

Current status:

* update this section based on actual merged state in codebase

### Incomplete/partial staffing logic

Current status:

* update this section based on actual merged state in codebase

### UI gaps or temporary screens

Current status:

* update this section based on actual merged state in codebase

**To be completed from codebase inspection:**

* real list of placeholders
* which ones are architecturally safe vs risky

---

## Known Architectural Strengths

This section should be updated with actual observed strengths from the implementation.

Likely strengths based on current design direction:

* clear season progression backbone
* rules separated from raw result generation
* data-driven thinking already present
* replaceable simulation direction
* strong conceptual modularity

**To be completed from codebase inspection:**

* confirm which of these are actually true in code
* add concrete examples

---

## Known Architectural Weaknesses / Risks

This section should document real current risks.

Likely categories to inspect:

* placeholder systems that leaked too deeply into stable domains
* duplicated logic between UI and backend
* insufficient separation between world data and active gameplay state
* hidden coupling between calendar and specific feature systems
* overuse of direct queries instead of stable domain/application services
* weak configuration boundaries
* insufficient test coverage around orchestration-heavy flows

**To be completed from codebase inspection:**

* concrete examples
* severity/priority if useful

---

## Testing and Validation Strategy

This section should describe how the current architecture is validated.

**To be completed from codebase inspection:**

* unit test coverage by subsystem
* integration tests around season flow
* validation for rules engine
* persistence tests
* UI tests if any
* where test gaps are currently most dangerous

---

## Important Files / Entry Points

This section should become one of the most useful parts of the document once completed.

It should include:

* main project/solution files
* core gameplay entry points
* key services/classes per subsystem
* major UI routes/pages
* configuration file locations
* database context / model definitions

**To be completed from codebase inspection:**

* actual file and class names
* brief explanation of why each is important

---

## Recommended Maintenance Rules for This Document

When updating this file:

* describe what exists now, not only what is planned
* prefer concrete names over abstract wording when known
* clearly label placeholder systems
* update architectural diagrams/flows when major pipelines change
* keep future intent in separate roadmap/spec documents when possible

This file should stay focused on **current architecture**, not become a dumping ground for all future design ideas.

---

## Summary

The project currently appears to be structured around a season-driven management loop with separate systems for:

* world data
* calendar progression
* weekend resolution
* rules processing
* championship state
* finance
* staffing
* technical development

The most important architectural idea is that these systems should remain modular and integrated through explicit state progression rather than ad hoc UI logic.

This document should now be completed and refined by a coding agent with direct knowledge of the codebase so that it becomes the authoritative reference for the project’s actual current structure.
