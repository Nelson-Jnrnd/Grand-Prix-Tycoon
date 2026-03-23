# Driver Simulation Contract

## Purpose

Define the canonical implementation contract for the driver simulation stack.

This document exists to give every later implementation-oriented specification a shared foundation for:
- vocabulary
- simulation boundaries
- runtime granularity
- subsystem responsibilities
- derived-value philosophy
- update semantics

It is the root reference for the driver-related simulation documents.

---

## Scope

This document locks:
- the canonical meaning of the core simulation terms
- the minisector timing model used by the lap simulation
- the shared enums for phase and speed class
- the baseline subsystem decomposition
- the difference between capacity, delivery, and mistakes
- the truth-model philosophy: small stored state, rich derived behavior
- the canonical runtime categories used by all later specs

---

## Non-scope

This document does **not** lock:
- balance coefficients
- final formulas for tire heat, wet penalties, or racecraft checks
- exact save-game schema
- UI presentation details
- scouting formulas
- final data-driven tuning values

Those belong in later subsystem specs.

---

## Dependencies

This contract is intentionally upstream of the other driver-model implementation specs.

It should be treated as a prerequisite for:
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

It also assumes the design conclusions already locked in:
- Step 01 — role of the driver in the lap model
- Step 02 — compact hidden-truth model and observability
- Step 03 — core pace attributes and minisector mapping
- Step 04 — pace vs delivery vs mistakes separation
- Step 05 — setup and balance interaction philosophy
- Step 06+ — tire / wet / racecraft / mental extension layers

---

## Core design principle

The canonical driver-model rule is:

> **Store little, derive much.**

The simulation should prefer:
- a compact set of persistent truths
- a broader set of contextual derived outputs
- clear ownership boundaries
- explicit update cadence

The model must remain:
- **small in stored data**
- **rich in derived behavior**

This rule applies across all layers:
- driver talent
- setup fit
- tire interaction
- wet performance
- racecraft
- mental state
- observability

### Implementation consequence

A subsystem must not introduce a new stored field if the same behavior can be produced reliably from:
- existing permanent skills
- current temporary state
- current session context
- current tire/weather/setup context
- event-local context

New persistent fields require an explicit justification that they represent true long-lived state rather than a reusable derived outcome.

---

## Canonical simulation entities

The driver simulation operates on the following canonical entity levels.

### 1. DriverProfile
Persistent hidden truth about the driver.

Contains stable driver-side state such as:
- core driving skills
- human/personality skills
- long-lived profile descriptors
- long-lived preference/sensitivity descriptors

### 2. DriverDynamicState
Temporary hidden truth that evolves over time.

Contains things such as:
- confidence
- morale
- pressure state
- form
- familiarity states
- fatigue or other temporary performance modifiers if later introduced

### 3. SessionContext
Current session-wide or run-wide environment.

Contains things such as:
- session type
- track context
- weather context
- track evolution
- traffic density context
- strategic mode / push target

### 4. VehicleContext
Current car and setup context relevant to the driver.

Contains things such as:
- car performance state
- setup balance state by phase
- issue or derate state
- reliability-imposed restrictions

### 5. TireContext
Current tire state exposed by the tire subsystem.

Contains current tire truth and tire-facing support values used by the lap model.

### 6. LapContext
Current lap-local context.

Contains things such as:
- lap count
- fuel / stint context
- restart state
- dirty-air context
- strategy mode

### 7. MinisectorContext
Current local simulation context for one minisector.

Contains the local phase, speed class, relevant environmental and car state, and the derived driver outputs needed to resolve performance and mistakes.

### 8. DriverDerivedOutputs
Contextual outputs produced from hidden truth + current context.

These are the internal products later subsystems consume.

### 9. TeamBeliefModel
Player/team-facing estimated knowledge, separate from hidden truth.

This is not the same object as the true simulation state.

---

## Canonical vocabulary

The following terms must be used consistently across all later specs.

### Capacity
The driver’s underlying potential to perform well in a given context before delivery loss and mistake loss are applied.

Interpretation:
- what the driver could do with clean execution
- derived from stable skills plus current context
- not identical to final realized pace

### Delivery
How much of capacity is actually realized on this lap / minisector / event attempt.

Interpretation:
- execution quality
- repeatability
- rhythm stability
- realization of intent under current pressure and context

Delivery mostly determines **loss from potential**, not a separate pool of pace.

### Clean pace potential
The locally realizable pace ceiling before delivery losses and mistake penalties.

This is a derived internal value, not a player-facing stat.

### Delivery loss
The non-catastrophic performance loss between clean potential and realized execution.

Typical drivers of delivery loss:
- consistency
- confidence
- familiarity
- pressure
- setup mismatch exposure
- context difficulty

### Small mistake
A frequent, low-severity execution error that causes limited local loss.

Examples:
- slight lockup
- minor hesitation
- small line miss
- mild wheelspin
- steering correction

Small mistakes are not full incidents.
They are common local execution degraders.

### Large mistake
A rarer, higher-severity execution failure or escalation event.

Examples:
- major lockup / overshoot
- running wide
- snap / spin
- damaging contact
- severe loss of momentum

Large mistakes may create follow-on state changes, event hooks, or damage consequences.

### Mistake tendency
The context-sensitive probability pressure toward a mistake occurring.

Mistake tendency is not a permanent stored stat.
It is derived from:
- hidden truth
- delivery conditions
- pressure state
- tire/weather/setup context
- event-local context

### Execution quality
The context-specific quality of driver behavior for a local phase.

Examples:
- entry execution quality
- apex execution quality
- exit execution quality

### Extraction
How effectively the driver converts available car+tire+setup potential into usable local performance.

### Adaptation
The driver’s derived ability to reduce penalties from imperfect or changing conditions.

Examples:
- setup mismatch adaptation
- tire degradation adaptation
- wet-condition adaptation
- issue-management adaptation

Adaptation is usually derived rather than stored as a headline stat.

### Context
Any non-permanent simulation input relevant to current derivation.

Typical context categories:
- track
- weather
- tire
- setup
- traffic
- session type
- pressure / championship situation

### Hidden truth
The exact internal simulation state.

### Player knowledge / belief
The imperfect, evidence-driven estimate of hidden truth available to the player/team.

These must always remain separate.

---

## Canonical enums

These enums are the baseline runtime classification scheme for lap simulation.

### Phase enum
```text
MinisectorPhase =
  CORNER_ENTRY
  MID_CORNER
  CORNER_EXIT
  STRAIGHT
```

#### Meaning
- `CORNER_ENTRY`: braking, release, turn-in commitment, initial yaw/load transfer phase
- `MID_CORNER`: apex / sustained lateral support / minimum-speed control phase
- `CORNER_EXIT`: throttle application, traction, yaw stabilization, acceleration phase
- `STRAIGHT`: acceleration continuation or full-stability straightline phase

### Speed class enum
```text
MinisectorSpeedClass =
  LOW_SPEED
  MEDIUM_SPEED
  HIGH_SPEED
```

#### Meaning
Speed class refers to the characteristic operating-speed regime of the minisector being resolved, not merely the current instant speed readout.

Interpretation:
- `LOW_SPEED`: tight, traction- and rotation-sensitive segments
- `MEDIUM_SPEED`: mixed load/commitment segments with meaningful combined mechanical and aerodynamic demands
- `HIGH_SPEED`: commitment-, stability-, and load-sensitive segments where speed magnifies risk and small execution errors

### Session phase enum
```text
SessionDrivingMode =
  PRACTICE
  QUALIFYING
  RACE
  TEST
```

This enum is optional for the lap model itself but should be the canonical naming convention when session type affects derivation.

### Surface condition enum
```text
SurfaceStateClass =
  DRY
  DAMP
  WET
  STANDING_WATER
```

This is the canonical coarse surface naming layer for cross-system logic. Fine-grained wetness remains numeric.

### Event trigger enum
```text
DriverEventTriggerType =
  NONE
  START_SEQUENCE
  RESTART_SEQUENCE
  OVERTAKE_ATTEMPT
  DEFENSE_RESPONSE
  TRAFFIC_INTERACTION
  ISSUE_MANAGEMENT
  INCIDENT_RESOLUTION
```

This defines the canonical first-pass event families consumed by racecraft and incident layers.

---

## Minisector timing model

The lap simulation is resolved through **ordered minisectors**.

A minisector is the smallest standard local unit at which driver-context performance is resolved.

### Contract rules

1. Every lap is an ordered list of minisectors.
2. Every minisector owns exactly one `MinisectorPhase`.
3. Every minisector owns exactly one `MinisectorSpeedClass`.
4. A minisector may also expose local metadata such as curvature, load profile, grip sensitivity, or overtaking relevance.
5. The driver model does not change the track topology; it resolves behavior within it.

### Canonical minisector definition

```text
MinisectorDefinition
- id
- trackId
- sequenceIndex
- phase : MinisectorPhase
- speedClass : MinisectorSpeedClass
- nominalLengthMeters
- nominalDurationReference
- overtakingRelevance
- balanceSensitivityProfile
- gripSensitivityProfile
```

### Runtime timing resolution

Each minisector resolution should conceptually produce:
- local realized execution quality
- local time delta contribution
- local mistake outputs
- local tire stress outputs
- local event-resolution hooks where applicable

### Canonical time composition rule

At the local level:

```text
Realized Minisector Time
= Baseline Track/Car/Setup/Tire Opportunity
  modified by Driver Extraction
  plus Delivery Loss
  plus Small Mistake Loss
  plus Large Mistake Loss
  plus Event / Traffic / Issue Consequences
```

This is a conceptual contract, not a locked formula.

### Key principle

Driver logic should mainly:
- shape extraction of available opportunity
- add losses when delivery degrades
- generate risk that can escalate into mistakes or event outcomes

It should **not** replace the car, tire, or weather models with one flat driver number.

---

## Baseline subsystem decomposition

The full lap simulation relevant to the driver is split into the following baseline subsystems.

### 1. Car subsystem
Owns base vehicle capability and hardware-limited behavior.

Examples:
- power
- aero efficiency
- chassis/platform characteristics
- braking hardware capability
- base reliability state

### 2. Setup subsystem
Owns the current setup realization and handling balance consequences.

Examples:
- entry balance state
- mid-corner balance state
- exit balance state
- brake bias context
- platform/setup-induced fit or mismatch

### 3. Driver subsystem
Owns driver-side hidden truth and driver-derived outputs.

Examples:
- permanent skills
- temporary states
- contextual driver outputs
- execution-quality derivation
- mistake-tendency derivation

### 4. Tire subsystem
Owns tire truth and tire-derived support outputs.

Examples:
- thermal state
- wear / degradation / graining
- effective support by axle and phase
- tire-facing risk modifiers

### 5. Weather / track-surface subsystem
Owns global and local grip-environment context.

Examples:
- wetness
- standing water
- visibility stress
- track temperature
- dry line evolution
- rubber state

### 6. Racecraft / event subsystem
Owns triggered interactive event resolution.

Examples:
- overtake attempts
- defending
- starts and restarts
- traffic interactions
- issue-management event checks

### 7. Mental / relationship subsystem
Owns temporary psychological state and social relationship updates.

Examples:
- confidence
- morale
- pressure state
- recovery
- engineer/team/teammate relationships

### 8. Observability subsystem
Owns player-facing knowledge and evidence processing.

Examples:
- belief updates
- report generation
- uncertainty/confidence ranges
- scouting/test evidence accumulation

### 9. Orchestration layer
Owns runtime call order and cross-subsystem sequencing.

This layer must not invent independent gameplay truth. It coordinates the other systems.

---

## Baseline contribution guideline

Under broadly normal dry competitive conditions, before major distortions such as severe tire state, major weather effects, or hardware failure states:

- **Car:** 50%
- **Driver:** 30%
- **Setup:** 20%

This is a **guiding composition principle**, not a hard-coded formula.

### Contract meaning

This guideline exists to preserve architecture intent:
- the car remains the largest single source of pace potential
- the driver remains meaningful and highly differentiating
- setup matters materially but should not overshadow the car or driver by default

The implementation must preserve this spirit even if formulas are not expressed directly in these percentages.

---

## Driver capability architecture

The driver model is composed from three canonical layers.

### Layer A — Persistent skills and descriptors
Long-lived truths.

Examples:
- core pace skills
- consistency
- human/personality skills
- preference/sensitivity descriptors

### Layer B — Temporary dynamic state
Session-, weekend-, or streak-sensitive truths.

Examples:
- confidence
- morale
- pressure state
- familiarity states
- recovery / form state

### Layer C — Derived contextual outputs
Runtime products consumed by the lap model and event systems.

Examples:
- entry execution quality
- apex execution quality
- exit execution quality
- phase-specific mistake tendencies
- tire stress generation outputs
- setup mismatch tolerance outputs
- wet adaptation outputs

The canonical design rule is that later layers should consume Layer C outputs instead of re-deriving their own isolated private driver numbers whenever possible.

---

## Truth-model separation

The model uses a strict multi-layer truth approach.

### Layer 1 — Hidden truth
The exact internal state used by simulation.

### Layer 2 — Derived simulation outputs
The context-dependent internal products used during runtime.

### Layer 3 — Team/player belief
The current estimated understanding of the driver.

### Layer 4 — Observed evidence
The recorded basis on which the belief model updates.

### Contract rule

No player-facing system should read hidden truth directly unless a future debug/developer mode explicitly bypasses the normal observability layer.

---

## Canonical input/output categories

Every later subsystem spec should classify its fields using the following categories.

### Owned state
Persistent or temporary truth that the subsystem is responsible for storing and updating.

### Input context
External truth received from other subsystems or orchestration for current resolution.

### Derived intermediate
A non-persistent computed value used during resolution.

### Runtime output
A value returned for immediate consumption by another subsystem in the same update chain.

### Belief / report output
A player/team-facing representation generated from hidden truth plus evidence logic.

### Persistence status tags
Every meaningful field introduced later should be classified as one of:
- `PERSISTENT_STATIC`
- `PERSISTENT_DYNAMIC`
- `SESSION_DYNAMIC`
- `LAP_DYNAMIC`
- `MINISECTOR_DYNAMIC`
- `DERIVED_ONLY`
- `PLAYER_BELIEF_ONLY`

These are classification tags, not necessarily code enums.

---

## Canonical update cadence

All later specs must state their cadence using the same language.

### Supported cadences
- `PER_MINISECTOR`
- `PER_SECTOR`
- `PER_LAP`
- `PER_STINT`
- `PER_SESSION`
- `PER_WEEKEND`
- `ON_EVENT_TRIGGER`
- `ON_STATE_TRANSITION`

### Default expectations
- local execution, slip/stress, and immediate tire interaction: `PER_MINISECTOR`
- aggregate lap delivery trends and lap-level writebacks: `PER_LAP`
- strategic or session learning/familiarity adjustments: `PER_SESSION`
- morale/relationship carryover and broader continuity: `PER_WEEKEND`
- starts, overtakes, traffic, incidents, and issue management: `ON_EVENT_TRIGGER`

---

## Canonical runtime flow

This section defines the abstract runtime flow that later subsystem docs must plug into.

### Per-minisector abstract sequence

1. Load local static track definition and current runtime context.
2. Read current hidden truth from driver dynamic state, vehicle context, tire context, and weather context.
3. Derive driver contextual outputs for the current minisector.
4. Apply weather/surface modifiers to the driver and tire-facing context.
5. Update tire-local response for this minisector.
6. Resolve realized local execution and time consequence.
7. Resolve local small-mistake and large-mistake exposure.
8. Resolve triggered event logic if the minisector is event-relevant.
9. Write back any permitted dynamic consequences.

This document defines the abstract shape only. The exact ownership of each writeback is defined later.

### Writeback rule

A minisector update may write back only to states classified as appropriate for minisector or short-horizon updates.

It must not directly rewrite long-lived truths such as core talent.

---

## Event and update rules

### Rule 1 — Event systems consume derived outputs
Racecraft and incident systems should consume shared driver-derived outputs whenever practical.

They should not introduce detached permanent headline stats such as:
- overtaking skill
- defending skill
- wet skill
- traffic skill

unless a later architecture review explicitly overturns that principle.

### Rule 2 — Mistakes are contextual outcomes
Small and large mistakes are not standalone first-layer talent fields.

They emerge from the interaction between:
- capacity
- delivery conditions
- composure and discipline traits
- setup/tire/weather context
- pressure and event context

### Rule 3 — Tire interaction is behavior-driven
The driver influences tire evolution through:
- slip
- scrub
- load application quality
- adaptation to current conditions

The driver must not bypass the tire model with direct wear multipliers at the top level.

### Rule 4 — Setup interaction is fit-driven
The driver/setup interaction must remain grounded in:
- preference
- sensitivity
- adaptation
- feedback quality

not a flat setup-skill bonus.

### Rule 5 — Mental state modifies realization, not core talent
Confidence, morale, and pressure should affect:
- delivery
- adaptation
- mistake escalation
- event execution quality

They should not rewrite permanent core attributes.

### Rule 6 — Observability is evidence-driven
Player knowledge updates should be driven by evidence collected through:
- scouting
- simulator work
- testing
- practice/qualifying/race sessions
- engineer observations

not by direct access to hidden truth.

### Rule 7 — Orchestration does not own physics or psychology
The orchestration layer sequences systems. It should not duplicate the logic that belongs inside the tire, driver, weather, mental, or event systems.

---

## Interaction with other subsystems

This contract imposes the following integration expectations.

### With tire model
The driver model must output tire-facing behavior signals, not raw tire truth.

### With weather model
Weather modifies current context and can alter how driver outputs should be interpreted, but weather does not replace the base driver architecture.

### With racecraft
Racecraft resolves triggered interaction events using shared driver outputs plus event context.

### With mental layer
Mental state feeds back into delivery, risk control, and adaptation, then updates over longer cadences and event consequences.

### With observability
Observability reads hidden truth indirectly through evidence pipelines and report-generation rules.

---

## Persistence / save-data implications

The save model should preserve only long-lived or continuity-relevant state.

Typical persistence candidates:
- persistent skills and descriptors
- temporary dynamic states with cross-lap/session/weekend carryover
- relationship states
- familiarity states
- tire set state when a save occurs mid-session or mid-weekend
- team belief / evidence state if the management layer needs continuity

Typical non-persistent values:
- per-minisector derived outputs
- per-minisector mistake tendency values
- local intermediate modifiers
- instantaneous local extraction values

The exact serialization schema is deferred, but all later specs should make persistence class explicit.

---

## Tuning hooks

This document does not define coefficients, but it does define where tuning should later be allowed.

### Acceptable tuning surfaces
- weighting tables
- scalar modifiers
- curve shapes
- thresholds
- phase/speed sensitivity tables
- context penalty intensity
- event trigger thresholds

### Non-acceptable tuning abuse
Tuning must not be used to hide architectural confusion such as:
- duplicating the same concept in multiple layers
- flattening subsystem boundaries
- introducing redundant stored stats to patch derivation gaps

---

## Open questions

The following points are intentionally left for later specs.

1. Exact canonical naming for all derived driver outputs.
2. Whether familiarity is split into separate containers or a generic family structure in code.
3. Whether straight-phase execution should have an explicit driver-derived output or remain downstream of exit plus context.
4. Whether fatigue is needed in the first implementation pass.
5. Whether incident severity should be resolved inside racecraft or a separate incident subsystem.
6. Whether some event-local helpers deserve explicit structs instead of piggybacking on shared context objects.

---

## Validation cases

This contract should be considered valid only if later specs can be written without re-defining its core terms.

### Required validation checks

1. **Vocabulary consistency**
   - Later specs use `capacity`, `delivery`, `small mistake`, and `large mistake` in the meanings locked here.

2. **Enum consistency**
   - Later specs reference the same phase and speed-class enums rather than inventing new local naming.

3. **Stored-vs-derived discipline**
   - No later subsystem reintroduces flat headline stored stats that violate the derived-output architecture without explicit justification.

4. **Truth-layer separation**
   - Hidden truth and player-facing belief remain distinct in later docs.

5. **Cadence consistency**
   - Later docs classify updates using the cadence vocabulary defined here.

6. **Subsystem boundary consistency**
   - Car, setup, driver, tire, weather, racecraft, mental, and observability ownership lines remain coherent.

7. **Minisector-first compatibility**
   - Every local performance subsystem can plug into the minisector runtime model without replacing it.

---

## Summary

The driver simulation contract is now locked as:

- a minisector-based driver execution model
- with canonical phase and speed-class enums
- with strict separation between capacity, delivery, and mistakes
- with explicit subsystem boundaries
- with hidden truth separated from player belief
- with compact stored state and broad derived behavior
- with shared runtime cadence and interaction rules for all later implementation-oriented specs
