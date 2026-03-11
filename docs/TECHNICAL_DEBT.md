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

## 4.1 Exact implementation state of Step 5 is not yet confirmed in the documentation

**Status:** Confirmed
**Severity:** Medium

### Issue

The finance direction is locked in design, but the exact codebase implementation level still needs confirmation.

### Why this matters

Later systems such as staff and development need stable finance hooks. Uncertainty around implementation status slows confident planning.

### Desired direction

Confirm and document:

* finance aggregates/entities
* transaction model
* recurring processing flow
* dashboard/finance page status
* failure-state handling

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

## 5.1 Exact implementation state of Step 6 is not yet confirmed in the documentation

**Status:** Confirmed
**Severity:** Medium

### Issue

The staff system direction is fully designed, but the exact codebase status still needs confirmation.

### Why this matters

Step 7 development systems depend heavily on staff contributions and role structure.

### Desired direction

Confirm and document:

* staff entities/models
* staff role slots
* hiring/replacement flow
* salary integration with finance
* current Team Management UI status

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

## 6.1 Step 7 is designed but not yet fully implemented

**Status:** Confirmed
**Severity:** High

### Issue

The full direction for car performance and development is locked, but implementation is staged and may not yet exist in code.

### Why this matters

Future simulation depends on this system being structurally correct.

### Desired direction

Implement Step 7 in the agreed staged order:

* 7A: Car Model Foundation
* 7B: Development Projects
* 7C: Car / Development UI and Management Flow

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

## 8.1 Some continuity documents still remain to be created or completed

**Status:** Confirmed
**Severity:** Low

### Issue

A useful documentation set now exists, but some companion documents are still missing or incomplete.

### Suggested remaining documents

* Claude Handoff
* Data Model Reference
* Series Rules & Economy Profiles
* possibly testing/validation notes if useful

### Why this matters

The more complex the project becomes, the more continuity quality matters across chats and coding-agent sessions.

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

## 9.1 Orchestration-heavy systems are likely under-tested until confirmed otherwise

**Status:** Suspected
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

1. Confirm actual implementation status of Step 5 and Step 6 in code
2. Keep placeholder weekend logic architecturally isolated
3. Implement Step 7A cleanly rather than rushing all of Step 7 at once
4. Define the effective minisector formula layer after the car model foundation is in place
5. Keep specs/docs synchronized with code after each major pass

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

The project’s current main technical debt and limits come from three sources:

1. intentional placeholders used to get a playable season-management loop early
2. staged implementation of deep management systems that are designed but not yet fully confirmed in code
3. the risk that growing interconnected systems could blur domain boundaries if not implemented carefully

The most important near-term architectural priorities are:

* keep temporary systems replaceable
* stabilize finance/staff foundations
* implement car development in staged passes
* build the bridge from the car model to the future minisector-based race simulation
* keep documentation aligned with the real codebase as the project evolves
