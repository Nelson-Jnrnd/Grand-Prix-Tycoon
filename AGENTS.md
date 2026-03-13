# AGENTS.md

## Role of this file

This file is the **operational entry point** for AI agents working on the project.

It should:
- define the core working rules
- tell the agent which project documents to read
- explain when documentation must be updated
- prevent accidental rewrites of already-locked design direction

This file is **not** the full design source of truth.  
Detailed project memory lives in `docs/`.

---

## Project identity

This project is a **motorsport management game** built on **real historical motorsport data**.

Target fantasy:
- the player is a **team manager**
- the player makes **high-level strategic decisions**
- the game focuses on **finance, staff, car development, season progression, and sporting outcomes**
- the game favors **believable management realism** over excessive micromanagement

The project is **not** trying to be:
- a driving game
- a full race engineer simulator
- a full accounting simulator
- a low-level engineering sandbox
- an HR simulator

---

## Non-negotiable working principles

When making changes, preserve these principles:

1. **Management over micromanagement**  
   Add meaningful decisions, not busywork.

2. **Believable realism over exhaustive realism**  
   Prefer systems that feel credible and useful to the player.

3. **Data-driven first**  
   Reuse real motorsport data and config where practical.

4. **Modular architecture**  
   Keep responsibilities separated. Avoid oversized manager classes and hidden coupling.

5. **Stable foundations before deep simulation**  
   Do not jump ahead to advanced simulation if team-management foundations are not stable.

6. **Placeholders must remain replaceable**  
   Temporary systems are acceptable, but must not silently become permanent architecture.

---

## Documentation source of truth

The project memory is stored in `docs/`.

Core files:

- `docs/PROJECT_VISION.md`
- `docs/CURRENT_ARCHITECTURE.md`
- `docs/DEVELOPMENT_ROADMAP.md`
- `docs/FEATURE_DECISIONS_LOG.md`
- `docs/GAMEPLAY_SYSTEMS_SPEC.md`
- `docs/PROGRESS_JOURNAL.md`
- `docs/TECHNICAL_DEBT.md`

Treat these as the source of truth for project direction.  
Do not re-decide major design topics without checking them first.

---

## Required reading rules

### Before any significant implementation work
Always read:

1. `AGENTS.md` (this file — current direction and principles)
2. `docs/DEVELOPMENT_ROADMAP.md` (step statuses, what is next)
3. `docs/PROGRESS_JOURNAL.md` (what was recently implemented)
4. `docs/FEATURE_DECISIONS_LOG.md` (locked decisions — nothing to re-debate)

### Before architecture or integration changes
Also read:

- `docs/CURRENT_ARCHITECTURE.md`
- `docs/TECHNICAL_DEBT.md`

### Before implementing or modifying a gameplay system
Also read:

- `docs/GAMEPLAY_SYSTEMS_SPEC.md` (system design and statuses)

### Before any significant design or vision decision
Also read:

- `docs/PROJECT_VISION.md` (only if you need to ground a design choice in project identity)

---

## Default workflow for an agent

Before coding:
1. inspect the codebase
2. confirm current implementation state
3. check whether the design is already locked in `docs/FEATURE_DECISIONS_LOG.md`
4. check roadmap priority in `docs/DEVELOPMENT_ROADMAP.md`
5. read architecture/debt docs if the work affects system boundaries

When coding:
1. make the smallest coherent change set that delivers the feature
2. preserve domain boundaries
3. reuse existing structures when reasonable
4. avoid speculative abstraction unless it clearly improves future extensibility
5. do not rewrite unrelated working systems

After coding:
1. summarize what changed
2. list important files touched
3. state assumptions
4. mention obvious next steps
5. update the relevant docs if project state changed materially

---

## Documentation update rules

Update docs whenever implementation or design state changes in a meaningful way.

### Update `docs/PROGRESS_JOURNAL.md` when:
- a feature is implemented
- a step starts or completes
- important implementation progress is made

### Update `docs/FEATURE_DECISIONS_LOG.md` when:
- a major design decision is made
- a previous decision changes
- something is explicitly deferred

### Update `docs/DEVELOPMENT_ROADMAP.md` when:
- roadmap order changes
- a step changes status
- implementation is split or reprioritized

### Update `docs/CURRENT_ARCHITECTURE.md` when:
- actual code structure changes materially
- a new subsystem is introduced
- system boundaries change
- placeholders are replaced
- codebase inspection can fill previously unknown details

### Update `docs/GAMEPLAY_SYSTEMS_SPEC.md` when:
- a gameplay system changes behavior materially
- a system moves from planned to implemented in a meaningful way
- interactions between systems change

### Update `docs/TECHNICAL_DEBT.md` when:
- a shortcut or known limitation is introduced
- a risky temporary decision is accepted
- a debt item is resolved
- a limitation becomes more serious

### Update `docs/PROJECT_VISION.md` rarely
Only update if the high-level game identity or design pillars change.

---

## Documentation discipline

When editing docs:
- describe **what exists now**, not only what is intended
- clearly label: implemented / in progress / planned / placeholder / deferred
- do not silently rewrite history when a direction changes
- if docs and code disagree, inspect code first, then update docs
- only fill “Needs Codebase Confirmation” sections after actually verifying the code

---

## Architecture guardrails

Prefer clear separation between:
- domain/state
- application/use cases/services
- infrastructure/persistence/config
- UI/presentation

Avoid:
- god services
- business logic duplicated in UI
- series-specific hardcoding in unrelated systems
- placeholder logic becoming source-of-truth logic
- vague “overall strength” shortcuts when richer domain state is intended

---

## Data rules

Historical data is one of the project’s main strengths.

When implementing:
- treat real historical data as the world-data foundation
- keep team/driver/season/race/series references consistent
- map real data into gameplay systems rather than recreating parallel fake models
- use curated approximation only where exact historical data is unavailable or not worth reconstructing

Curated approximation is acceptable for:
- finances
- staff quality
- technical baselines
- development potential

But keep that explicit.

---

## Simulation rules

Do not add simulation depth unless it creates better management decisions.

Prefer:
- stronger interaction between systems
- fewer, clearer variables
- management-level abstraction with believable consequences

Avoid:
- simulation detail the player cannot influence
- realism theater
- deep complexity before the surrounding management loop is ready

---

## Current roadmap priority rule

If the next task is unclear:

1. check `docs/DEVELOPMENT_ROADMAP.md`
2. check `docs/PROGRESS_JOURNAL.md`
3. check `docs/FEATURE_DECISIONS_LOG.md`
4. inspect code to confirm actual state
5. continue the next stable layer, not the most exciting future layer

General rule:
- do not jump to advanced race simulation before finance, staff, and car foundations are stable
- do not treat placeholders as final systems
- do not overbuild a subsystem before its lifecycle and UI are clear

---

## Current implementation state

**Confirmed implemented (verified in codebase):**
- historical world data (SQLite)
- encyclopedia browsing (series, seasons, races, teams, drivers)
- save/team selection and game start
- dashboard with bottom nav
- calendar progression (`TimeProgressionService`, `CalendarResolver`)
- championship season state (standings, round tracking)
- advanced first-pass weekend resolver / simulation bridge (`AdvancedRaceWeekendResolver`, `RaceWeekendSimulationBridge`)
- rules engine (`ChampionshipRulesResolver`, `ResultScorer`)
- finance system (`TeamFinanceState`, `FinanceService`, `GameFinances.razor`)
- staff management (`StaffMember`, `StaffService`, `GameStaffOverview.razor`)
- contract and negotiation system (full domain, application, UI)
- car/R&D domain + application layer (`CarDevelopmentService`, `DevelopmentProject`, `CarPerformanceCalculator`)
- car/R&D UI (`CarParts.razor`, `RnDProjects.razor`)
- lightweight automated test harness and conventional unit/integration test projects

**Placeholder / In Progress:**
- placeholder/generated driver inputs inside the simulation bridge
- neutral/default setup/tire/reliability hook inputs in the simulation bridge
- layered automated coverage expansion for progression/repository/recovery paths

**Planned (not started):**
- deeper Step 8 simulation breadth on top of the current bridge/resolver foundation
- Season transition / end-of-season flow

**Immediate next target:** strengthen automated coverage and remaining Layer 1–7 validation before adding deeper Step 8 complexity.

Always verify exact implementation state in code before assuming completion.

---

## Fresh-session startup checklist

In a new session:

1. read `AGENTS.md`
2. read `docs/DEVELOPMENT_ROADMAP.md` (current step and statuses)
3. read `docs/PROGRESS_JOURNAL.md` (recent implementation progress)
4. read `docs/FEATURE_DECISIONS_LOG.md` (locked decisions, nothing to re-debate)
5. inspect codebase if implementation state is uncertain
6. continue without rewriting stable systems unnecessarily

If doing architecture or integration work, also read:
- `docs/CURRENT_ARCHITECTURE.md`
- `docs/TECHNICAL_DEBT.md`

If doing new gameplay system design, also read:
- `docs/GAMEPLAY_SYSTEMS_SPEC.md`
- `docs/PROJECT_VISION.md`

---

## Final instruction

Optimize for building a **good motorsport management game**:
- credible
- strategic
- modular
- data-rich
- maintainable
- focused on meaningful management decisions

Do not optimize for maximum complexity.
