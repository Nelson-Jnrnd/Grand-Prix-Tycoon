# CLAUDE.md

## Project overview

This project is a **motorsport management game** built around **real historical data** and a **team management fantasy**.

The player experience should feel like:
- managing a motorsport team across real championships and seasons
- making high-level strategic and business decisions
- relying on real data and believable simulation
- avoiding excessive micromanagement of every small operational detail

The game is **not** meant to be a hardcore engineering simulator or a minute-by-minute race command game. It should stay focused on **management decisions with meaningful consequences**.

---

## Core design vision

### Main fantasy
The player is a **team manager / decision-maker**, not a race engineer constantly issuing low-level commands.

The game should prioritize:
- team building
- contracts and staffing
- season planning
- finances and long-term progression
- car development choices at a strategic level
- race preparation and high-level race decisions
- historical immersion through real data

The game should de-emphasize:
- low-level staff micromanagement
- overly detailed operational busywork
- simulation depth that creates complexity without improving decision quality

### Design principles
- **Data-driven first**: reuse real motorsport data wherever possible
- **Management over micromanagement**: decisions should be important, not frequent for their own sake
- **Realistic but selective abstraction**: realism matters, but only where it improves gameplay
- **Modular systems**: systems should be extendable without forcing rewrites
- **Playable vertical slices first**: prefer end-to-end usable systems over disconnected scaffolding
- **Clear architecture**: separate domain/state, application logic, infrastructure, and UI concerns cleanly

---

## Current implemented state

At the time of writing, the project already includes:

- scraped Wikipedia-based historical data for:
  - series
  - seasons
  - race results
  - drivers
  - team entries
  - covering roughly **2000 to 2025**
- UI to browse the historical database:
  - series
  - teams
  - drivers
  - races
  - seasons
- a base dashboard
- save selection
- team selection and game start flow
- a basic contract negotiation structure with:
  - salary
  - clauses
  - duration
- no negotiation AI yet

This means the project already has:
- a strong **data foundation**
- a strong **browsing / encyclopedia foundation**
- the beginning of the **game flow**
- the beginning of a **management subsystem**

What is still missing is the playable season-management backbone.

---

## Current gameplay priority

The current priority is to build the game toward a **playable season loop**.

The rough intended loop is:

1. Start or load a save
2. Select / manage a team
3. Progress through a season timeline
4. Reach race weekends
5. Make high-level decisions
6. Simulate results
7. Update standings / team state
8. Continue to the next event
9. Complete a season
10. Transition into future seasons later

When working on features, prefer things that help create this loop before adding secondary depth.

---

## Architecture expectations

When adding or modifying code, prefer these principles:

### 1. Respect existing code before rewriting
- Inspect the current structure first
- Reuse existing models and services when appropriate
- Do not rewrite unrelated systems just because a different design might be cleaner in theory
- Keep refactors local and justified

### 2. Keep boundaries clear
Prefer separating code into concerns such as:
- **domain/state**: core models and game state
- **application/use cases/services**: progression and business logic
- **infrastructure**: data access, persistence, mapping from scraped/historical data
- **UI/presentation**: screens, view models, page composition

### 3. Avoid god classes
Do not put too much behavior into one giant manager/service if smaller focused types are clearer.

### 4. Prefer extensible simple systems
Build systems that solve the current problem well, but do not trap the codebase.  
Avoid both:
- under-structured hacks that will obviously collapse later
- overengineered abstractions for features that do not exist yet

### 5. End-to-end usability matters
A partially scaffolded architecture is less valuable than a simple feature that actually works through the UI and save flow.

---

## Data philosophy

Historical data is one of the project’s strongest assets.

When implementing features:
- treat existing historical season/race/team/driver data as the source of truth where possible
- avoid duplicating the same concept in separate disconnected data models unless necessary
- prefer mapping/adapting historical data into gameplay systems rather than manually recreating it

Examples:
- calendars should ideally come from existing season/race data
- standings updates should build on known results structures where relevant
- team/driver references should remain consistent across systems

---

## Simulation philosophy

The game should feel believable, but it does not need to simulate everything in microscopic detail.

### Good simulation depth
- enough for trade-offs to matter
- enough for player strategy to feel grounded
- enough for the world to feel coherent over a season

### Bad simulation depth
- tracking details the player cannot meaningfully influence
- forcing the player through repetitive low-value decisions
- complexity that obscures strategy instead of enriching it

When in doubt, prefer:
- fewer systems
- clearer consequences
- stronger integration between systems

over:
- more knobs
- more data points
- more realism for its own sake

---

## Feature design guidance

When building a new feature, try to align it with these questions:

### 1. Does it support the playable season loop?
If not, it may be lower priority.

### 2. Does it create meaningful management decisions?
If it only adds information without decision-making, it may need to be reframed.

### 3. Does it fit the “high-level team manager” fantasy?
If it pushes the player into excessive operational micromanagement, it is probably off-target.

### 4. Can it integrate with real data already present?
Prefer data-driven integration over isolated fake systems.

### 5. Is it structured so related future systems can connect to it?
Features should act as foundations where appropriate.

---

## Coding expectations for agent work

When making changes:
- inspect first
- understand the existing flow before implementing
- make the smallest coherent set of changes that delivers the feature
- keep naming clear and consistent
- avoid speculative abstractions unless they clearly improve the design
- keep TODOs limited and meaningful
- do not silently introduce breaking conceptual rewrites

When finishing work:
- summarize what was implemented
- list files changed
- mention assumptions
- mention obvious next steps if relevant

---

## Near-term roadmap direction

The current development direction is approximately:

1. **Calendar and date progression backbone**
2. **Season progression and standings**
3. **Race weekend flow / event resolution**
4. **Finances and budget**
5. **Staff roster and contract integration**
6. **Negotiation logic / market behavior**
7. **Car performance and development**
8. **Longer-term multi-season progression**

This order can be adapted based on the codebase, but work should generally move toward a full playable season loop.

---

## Current feature focus

The immediate feature focus is the **Calendar and Date Progression system**.

Its purpose is to become the backbone for:
- season flow
- race weekend triggering
- later finance events
- later contract deadlines
- later development completion
- later sponsor or board events

The intended model is:
- **event-driven progression**
- not a day-by-day micromanagement game
- grounded in real season/race dates
- simple first version, extensible structure

If you are reading this while implementing that feature, prefer:
- clean integration with existing save/game start flow
- reuse of real season/race data
- a modular dated-event framework
- an end-to-end usable result through the dashboard or season hub

---

## Final note

Optimize for building a **good management game**, not for simulating motorsport administration in exhaustive detail.

The game should feel:
- credible
- strategic
- data-rich
- replayable
- grounded in real motorsport history

But above all, it should remain **clear, playable, and focused on meaningful management decisions**.