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

**Status:** Planned / In Progress depending on codebase state

Purpose:
Introduce the first real economic management layer.

Intended outcomes:

* team season cash state
* financial identity by team and series
* recurring monthly finance processing
* event-based finance effects
* contract financial consequences
* dashboard and finance visibility
* warning/failure states for unsustainable teams

Why this step matters:
It makes later systems such as staff and development economically meaningful.

Recommended implementation split if needed:

* finance domain foundation
* recurring/event processing
* dashboard and finance UI

---

### Step 6 — Staff and Team Management Foundations

**Status:** Planned / In Progress depending on codebase state

Purpose:
Turn teams into real organizations with named key personnel and strategic staffing choices.

Intended outcomes:

* key staff role slots
* generated named staff members
* staff contracts and salaries
* staff market / recruitment flow
* team management UI for staff
* finance integration for staffing cost
* contribution hooks for later systems

Initial active roles:

* Technical Director
* Chief Engineer / Head Engineer
* Sporting Director
* Scout / Talent Manager
* optional Team Principal if cleanly supported

Why this step follows finance:
Because staffing decisions only become meaningful when salaries and budgets exist.

---

### Step 7 — Car Performance and Development Foundations

**Status:** Planned

Purpose:
Introduce the technical identity of the car and the project-based development loop that lets teams evolve over time.

Intended outcomes:

* team-season car state
* full part system foundation
* official first-pass car attribute model
* development project system
* uncertainty / underperformance
* technical staff integration
* finance/calendar integration
* dedicated Car / Development area
* support for spec vs non-spec series behavior

Current agreed sub-roadmap:

#### Step 7A — Car Model Foundation

Purpose:

* establish team car state
* establish part system foundation
* derive car attributes from parts
* initialize season-start technical baseline
* create series development profile skeleton

#### Step 7B — Development Projects

Purpose:

* launch and progress development projects
* consume money, time, and capacity
* integrate staff influence
* complete projects into updated part/car state

#### Step 7C — Car / Development UI and Management Flow

Purpose:

* expose the technical system to the player through a dedicated management area
* show car strengths/weaknesses, active projects, results, and project launch flow

Why this step comes after staff and finance:
Because development should be constrained by both money and organizational capacity.

---

### Step 8 — Advanced Race Simulation

**Status:** Planned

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

Why it comes later:
A strong simulation depends on the existence of rules, teams, finances, staff, and car development foundations.

---

## Supporting Design Passes and Cross-Cutting Tracks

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

Assuming the currently discussed roadmap remains valid, the next practical order should be:

1. confirm actual state of Step 5 in codebase
2. complete Step 5 if incomplete
3. confirm actual state of Step 6 in codebase
4. complete Step 6 if incomplete
5. implement Step 7A
6. implement Step 7B
7. implement Step 7C
8. begin formal design/implementation bridge for Step 8 simulation

If Step 5 and Step 6 are already substantially merged, then the immediate next actionable development target is:

* **Step 7A — Car Model Foundation**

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

Includes:

* Step 5
* Step 6

Outcome:
Teams become real management entities with finances and organizational structure.

### Milestone 3 — Technical Identity and Progression

Includes:

* Step 7A
* Step 7B
* Step 7C

Outcome:
Teams gain distinct cars and an evolving technical development loop.

### Milestone 4 — Competitive Simulation Upgrade

Includes:

* Step 8
* related driver/simulation model work

Outcome:
The placeholder resolver is replaced by a more credible motorsport simulation system.

---

## Current Priorities

This section should be updated regularly.

### Immediate priority

**To be updated based on current codebase state.**

Suggested default:

* verify completion status of Step 5 and Step 6
* if stable enough, begin Step 7A

### Secondary priority

* maintain continuity documents and handoff quality
* continue simulation model design in parallel

### Longer-term priority

* build the bridge from the technical model to advanced race simulation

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

The next major target is expected to be the completion of finance/staff foundations if needed, followed by the staged implementation of **Step 7 — Car Performance and Development Foundations**.
