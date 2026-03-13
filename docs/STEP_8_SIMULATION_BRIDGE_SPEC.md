# Step 8 Simulation Bridge Specification

## Purpose

This document defines the **simulation bridge** for Step 8.

The bridge is the layer that converts the existing management-facing team state into simulation-facing pace inputs without turning the current car model into race-simulation spaghetti.

It answers:

* what Step 8 should consume from the current codebase
* what new intermediate simulation objects should exist
* how car attributes should map into track minisector performance
* where driver, setup, tire, and reliability hooks should connect later
* what is in scope for the first advanced simulation pass versus later extensions

This is a **feature specification**, not a code-complete architecture document.

---

## Status

**Design status:** Defined / partially implemented

**Implementation status:** Implemented first pass; hardened contract pass completed on 2026-03-13

---

## Why This Bridge Exists

The project already has:

* `CarSnapshot` as the team car state
* `CarPerformanceCalculator` as the part-to-attribute derivation layer
* `RaceWeekendService` as the weekend orchestration layer
* `IRaceWeekendResolver` as the replaceable sporting outcome entry point

What does **not** exist yet is the layer between:

* management-facing car attributes
* track-specific simulated performance

Without that bridge, the current car model is correct in structure but disconnected from actual on-track behavior.

The Step 8 bridge exists to solve that gap while preserving these rules:

* keep the placeholder resolver replaceable
* keep rules/scoring outside the resolver
* keep the car model readable to the player
* avoid storing fake headline stats like top speed or overall pace as source-of-truth attributes

---

## Design Goals

### Primary goals

* convert current team car state into track-dependent simulated pace
* preserve the locked minisector direction
* let different cars feel different on different tracks
* create a clean place for later driver/setup/tire/reliability inputs
* keep formulas understandable enough to tune and test

### Non-goals for the bridge

The bridge does **not** try to fully define:

* overtaking and side-by-side racecraft
* pit stop strategy depth
* weather systems
* detailed tire thermals
* full failure-chain simulation
* multi-session weekend format logic beyond what the current rules layer already owns

Those can layer on top later.

---

## Position in the Pipeline

The intended Step 8 pipeline becomes:

```text
Calendar Trigger
    ->
RaceWeekendService
    ->
Simulation Context Builder
    ->
Simulation Bridge
    ->
Advanced Race Weekend Resolver
    ->
Rules Engine
    ->
Official Result
    ->
Championship / Finance / Progression
```

The bridge sits **inside** the advanced resolver workflow, not inside the rules engine and not inside UI code.

---

## Current Inputs the Bridge Must Reuse

### Existing team/car inputs

Per entrant, the bridge should consume:

* `CarSnapshot.Attributes`
* `CarSnapshot.ReliabilityRating`
* installed parts only indirectly through `CarSnapshot`
* current team identity from the active season entry

### Existing weekend inputs

From the current weekend pipeline, the bridge should consume:

* `RaceWeekendContext.Round`
* `RaceWeekendContext.RaceId`
* `RaceWeekendContext.RaceName`
* `RaceWeekendContext.TrackName`
* `RaceWeekendContext.Country`
* `RaceWeekendContext.Locality`
* `RaceWeekendContext.RaceDate`
* `RaceWeekendContext.Entries`

### Future extension hooks the bridge must allow

The bridge must be designed to later accept:

* driver performance inputs
* setup effectiveness inputs
* tire state inputs
* weather-state inputs
* reliability-risk modifiers

These are hooks, not required Step 8 first-pass fully-fledged subsystems.

---

## Core Bridge Concept

The bridge uses a **two-layer model**:

### Layer 1: Stored team capability

This already exists:

* management-facing car attributes
* later driver ratings
* later setup/tire/reliability state

### Layer 2: Derived event performance

This is new:

* track demand profile
* minisector demand weights
* derived entrant pace profile for the current event
* derived lap-time contributors used by the advanced resolver

The bridge should never persist its derived event-performance outputs as long-term source-of-truth state.

---

## New Bridge Objects

The first implementation pass should introduce the following conceptual objects.

Names may vary in code, but responsibilities should stay close to this split.

### 1. `TrackDemandProfile`

Represents how a race rewards or punishes different technical strengths.

Contains:

* a list of minisectors
* total lap demand weights
* aggregate emphasis summaries for UI/debug/tuning

### 2. `MinisectorDefinition`

Represents one chunk of a lap.

Fields:

* phase: `Entry`, `Apex`, `Exit`, `Straight`
* speed class: `Low`, `Medium`, `High`
* length weight
* overtaking relevance later
* tire stress relevance later
* reliability stress relevance later

### 3. `EntrantSimulationProfile`

Represents a single driver-car entry prepared for one event.

Fields:

* entrant identity
* base car attribute values
* derived minisector effectiveness values
* consistency / variance inputs
* reliability exposure inputs

### 4. `MinisectorPerformanceProfile`

Represents how strong one entrant is in each minisector type after the bridge combines car plus future modifiers.

Contains:

* effective entry pace by speed class
* effective apex pace by speed class
* effective exit pace by speed class
* effective straight pace by speed class

### 5. `SimulationBridgeResult`

Represents the full event-ready pace layer returned to the resolver.

Contains:

* track demand profile
* entrant simulation profiles
* high-level debug summaries for tuning and validation

---

## Track Representation

The locked minisector model remains:

* phase: `Corner Entry`, `Mid Corner/Apex`, `Corner Exit`, `Straight`
* speed class: `Low`, `Medium`, `High`

Not every combination needs to appear on every track.

Example:

* Monaco-style street track may heavily weight low-speed entry/apex/exit
* Monza-style track may heavily weight straights plus a smaller number of high-speed entries and exits
* Silverstone-style track may weight medium/high-speed apex and high-speed stability more strongly

### Geometry requirement

The project now also needs explicit layout geometry for UI and position projection.

The track dataset should therefore be split into:

* **layout geometry** — ordered centerline points and layout identity for minimap rendering and lap-position projection
* **simulation segmentation** — ordered minisectors defined over distance ranges on that geometry

The bridge should consume the simulation segmentation layer directly, while UI-facing map features should consume the geometry layer and project lap progress onto it.

### First-pass track-data rule

Step 8 should use a **curated authored track dataset** rather than trying to infer all track character from historical databases automatically.

This keeps the system explicit, tunable, and aligned with believable management realism.

### Source-of-truth rule

Raw geometry alone should not become the simulation source of truth.
Human-authored minisector semantics remain necessary because:

* equal-distance slicing does not produce good management-game simulation semantics
* automatic phase and speed classification is likely to be brittle in the first serious pass
* later balancing and explanation depend on interpretable authored semantics

### Recommended authored objects

The next dataset pass should introduce conceptual objects like:

### 1. `TrackLayoutGeometry`

Contains:

* canonical layout id
* ordered centerline points
* cumulative distance along the lap
* total layout length
* optional named markers later

### 2. `TrackMinisectorDefinition`

Contains:

* sequence
* label
* start distance
* end distance
* phase
* speed class
* tire stress
* reliability stress
* energy relevance
* overtaking relevance later

### 3. Derived `TrackDemandProfile`

Contains:

* normalized minisector weights
* aggregate demand summaries
* the bridge-facing representation used during event simulation

The bridge should derive `TrackDemandProfile` from the authored geometry-backed minisector dataset rather than keeping the current archetype-only provider as the long-term source of truth.

### First-pass authoring workflow

The first serious dataset pass should use a hybrid process:

1. tool-assisted geometry import or drawing of the canonical centerline
2. tool-assisted normalization and cumulative-distance generation
3. manual minisector boundary selection over the layout distance
4. manual assignment of phase/speed/stress semantics
5. tool-assisted validation, summary generation, and preview

This should be optimized for trustworthy authoring rather than premature full automation.

---

## Car Attribute to Minisector Mapping

The bridge should derive minisector effectiveness from the locked car attributes using weighted formulas.

### Corner Entry

Primary car inputs:

* `EntryStability`
* `TurnInResponse`

Secondary car inputs:

* speed-matched cornering attribute
* `HighSpeedStability` for high-speed entry only

### Mid Corner / Apex

Primary car inputs:

* speed-matched cornering attribute

Secondary car inputs:

* `HighSpeedStability` for high-speed apex behavior
* small setup hook later

### Corner Exit

Primary car inputs:

* `Traction`
* speed-matched cornering attribute

Secondary car inputs:

* `PowerOutput`
* `EnergyDeployment` where relevant

### Straight

Primary car inputs:

* `PowerOutput`
* `DragEfficiency`

Secondary car inputs:

* `EnergyDeployment` where relevant
* reliability derating later

---

## Speed-Class Mapping Rules

The bridge should use these locked speed-class associations:

### Low-speed minisectors

Strongest relevant attributes:

* `LowSpeedCornering`
* `Traction`
* `TurnInResponse`
* `EntryStability`

### Medium-speed minisectors

Strongest relevant attributes:

* `MediumSpeedCornering`
* `TurnInResponse`
* `EntryStability`
* `Traction`

### High-speed minisectors

Strongest relevant attributes:

* `HighSpeedCornering`
* `HighSpeedStability`
* `EntryStability`
* `DragEfficiency`

---

## First-Pass Formula Direction

The first implementation pass should use **weighted linear formulas with small bounded variance**, not a more opaque nonlinear model.

That keeps the system:

* debuggable
* tuneable
* easy to compare against expected car identity

### Formula pattern

Each minisector score should be built like:

```text
effective minisector score
= weighted car contribution
+ driver modifier later
+ setup modifier later
+ tire-state modifier later
+ bounded randomness
```

### First-pass car-only weighting guidance

These are target design weights, not exact code constants yet.

#### Entry, low speed

* Entry Stability: 0.40
* Turn-In Response: 0.30
* Low-Speed Cornering: 0.20
* Traction: 0.10

#### Entry, medium speed

* Entry Stability: 0.35
* Turn-In Response: 0.30
* Medium-Speed Cornering: 0.25
* High-Speed Stability: 0.10

#### Entry, high speed

* Entry Stability: 0.35
* High-Speed Stability: 0.30
* Turn-In Response: 0.15
* High-Speed Cornering: 0.20

#### Apex, low speed

* Low-Speed Cornering: 0.70
* Turn-In Response: 0.15
* Entry Stability: 0.15

#### Apex, medium speed

* Medium-Speed Cornering: 0.70
* Turn-In Response: 0.10
* Entry Stability: 0.10
* High-Speed Stability: 0.10

#### Apex, high speed

* High-Speed Cornering: 0.55
* High-Speed Stability: 0.30
* Entry Stability: 0.15

#### Exit, low speed

* Traction: 0.45
* Low-Speed Cornering: 0.20
* Power Output: 0.20
* Turn-In Response: 0.05
* Energy Deployment: 0.10 where relevant, otherwise reallocate to `PowerOutput`

#### Exit, medium speed

* Traction: 0.35
* Medium-Speed Cornering: 0.25
* Power Output: 0.25
* Drag Efficiency: 0.15

#### Exit, high speed

* High-Speed Cornering: 0.25
* High-Speed Stability: 0.20
* Power Output: 0.30
* Drag Efficiency: 0.25

#### Straight

* Power Output: 0.50
* Drag Efficiency: 0.35
* Energy Deployment: 0.15 where relevant, otherwise reallocate to `PowerOutput`

---

## Role of Setup Window, Tire Management, and Reliability

These attributes should **not** be treated as pure raw pace stats in the bridge.

They should act as conditional extraction modifiers.

### Setup Window

First-pass role:

* modifies how much of the raw car pace the entrant can access on a given weekend
* reduces susceptibility to poor baseline setup roll

Design effect:

* wide setup window cars are easier to extract pace from consistently
* narrow-window cars can still be very fast, but less dependable

### Tire Management

First-pass role:

* mild stint-degradation resistance modifier
* mild consistency preservation modifier over race distance

Step 8 implementation note:

* this can start as a race-phase pace retention modifier rather than a full tire model

### Reliability

First-pass role:

* controls exposure to pace derating and mechanical failure checks

Important rule:

* reliability should affect both finishing chance and some pace retention
* reliability should not immediately become a hyper-detailed engineering failure simulator

---

## Driver Hook Direction

The bridge must leave a clean place for driver performance even if the full driver model lands in a later pass.

### First-pass driver categories

The bridge should be ready to consume future driver traits roughly aligned to:

* braking / commitment
* cornering precision
* traction / throttle application
* straight-line extraction / deployment use
* consistency
* tire preservation
* wet-weather skill later
* racecraft later

### First-pass bridge rule

Driver effects should be **modifiers on minisector extraction**, not replacements for the car model.

The car remains the base technical platform.

---

## Reliability and Failure Bridge

The bridge should support three reliability layers:

### 1. Baseline survivability

Low complexity:

* a simple event-level failure probability derived from reliability

### 2. Pace derating risk

Medium importance for Step 8:

* lower reliability can trigger small pace penalties before full retirement

### 3. Future part-specific failure chains

Deferred:

* this belongs after the first advanced simulation pass works cleanly

---

## Step 8 First-Pass Scope

The first implementation of the bridge should support:

* track demand profiles
* per-entrant car-derived minisector performance
* bounded random variance
* setup-window extraction modifier
* simple reliability failure and derating hooks
* result differentiation that reflects track/car fit

This first pass does **not** need:

* pit strategy gameplay
* dynamic safety cars
* weather evolution
* full tire compound simulation
* detailed qualifying session elimination formats inside the bridge layer

---

## Integration Rules with Current Codebase

### 1. Keep `IRaceWeekendResolver` as the replacement seam

Do not push simulation formulas into:

* `RaceWeekendService`
* `ResultScorer`
* UI pages

The advanced resolver should replace the placeholder resolver behind the same seam where practical.

### 2. Keep `CarPerformanceCalculator` focused on persistent car state

Do not move track-specific simulation math into `CarPerformanceCalculator`.

Its responsibility remains:

* derive persistent team car attributes from installed parts

Track/event-specific pace belongs in the bridge layer.

### 3. Keep rules and scoring outside the bridge

The bridge should produce:

* pace inputs
* lap performance inputs
* finishing-risk inputs

The bridge should not produce official points logic.

### 4. Keep persistence minimal

Do not persist derived minisector pace as saved long-term state unless needed for post-weekend analysis later.

Persist results, not the whole transient simulation state, unless debugging support proves necessary.

---

## Tuning and Validation Expectations

The bridge needs explicit validation because the project now has first-pass automated coverage, but dataset breadth and cross-series behavior are still relatively lightly protected.

### Tuning goals

When tuning the bridge, the following should be visibly true:

* strong low-speed cars gain more at Monaco-like tracks
* efficient power/drag packages gain more at Monza-like tracks
* balanced cars perform more consistently across the calendar
* narrow-window but high-peak cars show more variance
* low-reliability cars suffer more race attrition and derating

### Minimum future tests

When implementation starts, add tests covering:

* attribute-to-minisector mapping correctness
* track demand aggregation correctness
* spec-series vs non-spec-series configuration behavior
* setup-window extraction effects
* reliability derating/failure thresholds

---

## Recommended Implementation Sequence

### Step 8A - Bridge foundations

* add track demand profile data/config
* add bridge models and formula service
* produce entrant minisector performance profiles from `RaceWeekendContext`

### Step 8B - Advanced resolver first pass

* replace `PlaceholderRaceWeekendResolver` internals with the bridge-driven simulation
* generate qualifying and race order from derived pace + bounded variance
* keep result output contract compatible with current pipeline

### Step 8C - Reliability and extraction pass

* add setup-window extraction
* add basic reliability derating and retirements
* add race-distance pace retention hooks

### Step 8D - Driver model integration

* plug the future driver model into the existing bridge inputs
* tune combined driver/car/track differentiation

---

## Open Follow-Ups After This Spec

This specification intentionally leaves some next-pass work open:

* exact track demand datasets per circuit
* exact driver attribute model
* how qualifying differs numerically from race pace
* how overtaking and dirty-air effects should work
* how much transient simulation state should be exposed in the UI

These are downstream design tasks, not blockers for implementing the bridge foundation.

---

## Summary

The Step 8 simulation bridge is the missing layer between:

* the existing management-facing car model
* the future advanced race weekend resolver

Its job is to:

* translate `CarSnapshot` attributes into track-specific minisector effectiveness
* provide a clean home for later driver/setup/tire/reliability modifiers
* keep the simulation modular, testable, and replaceable

The bridge should be implemented as a dedicated event-performance derivation layer, not by expanding the placeholder resolver or overloading the existing car calculator.
