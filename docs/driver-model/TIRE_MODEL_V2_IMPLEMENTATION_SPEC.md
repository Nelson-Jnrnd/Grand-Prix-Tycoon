# Tire Model V2 — Implementation Spec

## Purpose

Define the implementation contract for the Tire Model V2 subsystem.

This document exists to make the tire layer directly buildable by locking:
- canonical tire-side state containers
- exact subsystem inputs and outputs
- field names, units, and value ranges
- update cadence and persistence intent
- per-minisector update order
- driver-to-tire interaction points
- tire-to-lap-model support channels

It is the authoritative implementation-facing reference for the tire subsystem.

---

## Scope

This document locks:
- the canonical `AxleTireState` and `TireSetState` containers
- the canonical `TireModelInput` and `TireModelOutput` contracts
- which tire values are persistent vs derived vs event-local
- the minisector-by-minisector tire update pipeline
- the minimum external context required for the tire model to run
- the minimum support outputs the lap model receives back
- how the driver layer interacts with the tire layer

---

## Non-scope

This document does **not** lock:
- final balance coefficients
- exact wear formulas or exact thermal coefficients
- wet compound design beyond the interface hooks required now
- final telemetry/UI presentation
- final pit strategy logic
- final AI tire-management logic
- final tuning values for compound families

Those belong in tuning/config specs or later subsystem specs.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`

This document is upstream of:
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Design intent

The Tire Model V2 layer is a **stateful support subsystem**.

Its job is not to invent pace on its own. Its job is to:
- accept driver, vehicle, and environmental demand
- update tire truth at minisector cadence
- return support and exposure values to the lap-resolution layer

The tire model must remain:
- small in stored state
- explicit in units
- deterministic from input + current state
- phase-aware
- axle-based, not per-corner microscopic

### Architectural guardrail

The tire layer owns tire truth.

The lap model may consume tire support outputs, but it must not independently maintain a parallel tire condition model.

---

## Ownership

Canonical owner of tire truth:
- `TireSetState`

Canonical external readers of tire truth or tire-derived support:
- lap/minisector pace resolution
- mistake exposure resolution
- observability/telemetry systems
- weather modifier layer
- racecraft event checks when relevant

Canonical external writers that may replace tire truth only through explicit lifecycle events:
- pit stop / tire change orchestration
- save/load restoration

The driver model does **not** own tire truth.
It only supplies tire demand inputs.

---

## Canonical implementation conventions

### Numeric conventions

Unless otherwise required:
- fractions use range `0.0 .. 1.0`
- multipliers use `1.0` as neutral
- temperatures use degrees Celsius
- distances use meters for local runtime inputs and kilometers for long-run aggregates where noted
- time uses seconds
- rates must name their denominator explicitly

### Axle abstraction rule

Tires are modeled at **front axle** and **rear axle** granularity.

There is no left/right tire truth in V2.

Any asymmetry effects that matter later must first be introduced as derived modifiers or as a future model extension, not silently smuggled into the axle state.

### Wear direction convention

`wearFraction` means:
- `0.0` = brand new / no wear consumed
- `1.0` = fully exhausted tire life envelope

### Damage/load direction convention

For damage-like or contamination-like fractions:
- `0.0` = none
- `1.0` = maximal modeled severity

---

## External config contracts

The tire model consumes static compound definitions from data/config, not from dynamic tire state.

### `TireCompoundDefinition`

```text
record TireCompoundDefinition {
  string compoundId;
  TireCategory tireCategory;

  float baseGripScalar;
  float durabilityScalar;
  float thermalResponseScalar;
  float coolingResponseScalar;

  float idealSurfaceTempMinC;
  float idealSurfaceTempMaxC;
  float idealCarcassTempMinC;
  float idealCarcassTempMaxC;

  float wearRateBasePerKm;
  float grainingSensitivity;
  float blisteringSensitivity;
  float pickupSensitivity;

  float wetSurfaceToleranceScalar;
  float standingWaterToleranceScalar;
}
```

### `TireCategory`

```text
enum TireCategory {
  Slick,
  Intermediate,
  Wet
}
```

`TireCompoundDefinition` is static config.
It is not persisted inside each dynamic tire set beyond `compoundId` / `tireCategory` references.

---

## Persistent tire state containers

## `AxleTireState`

Canonical dynamic truth for one axle of a mounted tire set.

```text
record AxleTireState {
  float wearFraction;

  float surfaceTemperatureC;
  float carcassTemperatureC;

  float grainingFraction;
  float blisteringFraction;
  float pickupFraction;
  float flatspotFraction;

  float conditionLossFraction;
}
```

### Field definitions

#### `wearFraction`
Primary life-consumption state.

Meaning:
- accumulated structural/use wear of the axle tire pair
- used by durability and support derivations
- monotonic non-decreasing during normal running

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

#### `surfaceTemperatureC`
Fast-moving temperature state for the contact/surface layer.

Meaning:
- reacts quickly to slip, scrub, ambient cooling, and wetness
- should move faster than carcass temperature

Suggested sanity range:
- `0 .. 250`

Persistence:
- persisted

#### `carcassTemperatureC`
Slower-moving internal bulk temperature state.

Meaning:
- captures sustained heat load
- stabilizes longer-run performance and condition evolution

Suggested sanity range:
- `0 .. 200`

Persistence:
- persisted

#### `grainingFraction`
Severity of grain-like surface degradation.

Meaning:
- surface damage caused by usage outside suitable conditions / slip profile
- reduces support until tire returns to a better operating state or remains degraded according to tuning rules

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

#### `blisteringFraction`
Severity of blister-like thermal degradation.

Meaning:
- temperature/load-driven condition loss
- should be driven mainly by overheating patterns

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

#### `pickupFraction`
Accumulated contamination / pickup on the tire surface.

Meaning:
- temporary contamination reducing effective support
- should generally recover faster than structural wear or damage

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

#### `flatspotFraction`
Axle-level representation of flatspot severity.

Meaning:
- optional V2 simplified lockup artifact
- primarily relevant to braking support and vibration-style penalties if later used

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

#### `conditionLossFraction`
Aggregated persistent condition loss channel.

Meaning:
- normalized axle-level condition deterioration not fully captured by pure `wearFraction`
- allows the lap model to consume a single extra condition penalty channel without knowing whether the source was graining, blistering, pickup history, or flatspot accumulation

Range:
- `0.0 .. 1.0`

Persistence:
- persisted

### Notes

`conditionLossFraction` does **not** replace the more specific condition channels.
It is a convenience aggregate owned by the tire subsystem so downstream systems do not need to reconstruct condition severity differently.

---

## `TireSetState`

Canonical dynamic truth for one mounted or storable tire set.

```text
record TireSetState {
  string tireSetId;
  string compoundId;
  TireCategory tireCategory;

  int heatCycleCount;
  int lapsOnSet;
  float distanceKmOnSet;

  bool isMounted;
  bool isNewSet;

  AxleTireState frontAxle;
  AxleTireState rearAxle;
}
```

### Field definitions

#### `tireSetId`
Stable identity for the tire set instance.

#### `compoundId`
Reference to `TireCompoundDefinition`.

#### `tireCategory`
Convenience category copied from compound data for runtime branching.

#### `heatCycleCount`
Number of completed heat-cycle transitions recorded for the set.

Meaning:
- long-run lifecycle data
- should only change at explicit lifecycle boundaries, not every minisector

Persistence:
- persisted

#### `lapsOnSet`
Completed lap count on this tire set.

Persistence:
- persisted

#### `distanceKmOnSet`
Total driven distance for this set.

Persistence:
- persisted

#### `isMounted`
Whether this set is currently mounted on the car.

Persistence:
- persisted if garage inventory exists

#### `isNewSet`
Convenience lifecycle flag.

Meaning:
- `true` until the set has been used meaningfully
- should flip to `false` the first time the car completes an implementation-defined minimum running threshold

Persistence:
- persisted

---

## Derived tire-support containers

The tire subsystem owns some derived outputs that are not part of persisted truth.

## `AxleTireDerivedState`

```text
record AxleTireDerivedState {
  float thermalGripFactor;
  float wearGripFactor;
  float conditionGripFactor;

  float brakingSupportFactor;
  float lateralSupportFactor;
  float tractionSupportFactor;

  float lockupExposureFactor;
  float wheelspinExposureFactor;

  TireThermalState thermalState;
  TireConditionState conditionState;
}
```

### Output semantics

All support factors are multipliers where:
- `1.0` = neutral
- below `1.0` = support loss
- above `1.0` = favorable support if the model allows mild upside

All exposure factors use:
- `1.0` = neutral
- above `1.0` = higher exposure/risk
- below `1.0` = reduced exposure/risk

### `TireThermalState`

```text
enum TireThermalState {
  Cold,
  ApproachingWindow,
  InWindow,
  Hot,
  Overheated
}
```

### `TireConditionState`

```text
enum TireConditionState {
  Fresh,
  Used,
  Degraded,
  HeavilyDegraded,
  Critical
}
```

These enums are derived classification outputs.
They are not the canonical source of truth.

---

## Runtime input contract

## `DriverTireInteractionInput`

Canonical driver-facing demand packet consumed by the tire model.

```text
record DriverTireInteractionInput {
  float entrySlipDemand;
  float apexScrubDemand;
  float exitTractionSlipDemand;

  float conditionAdaptationQuality;
  float tirePreservationIntent;
}
```

### Field definitions

#### `entrySlipDemand`
Normalized braking/rotation-related tire demand generated by the driver for entry phases.

Meaning:
- front-biased demand channel
- represents how aggressively the driver loads the tire on corner entry
- higher values imply more heat/stress and potentially more support loss if conditions are poor

Range:
- recommended `0.0 .. 1.0` input range
- values above `1.0` may be permitted internally if the wider driver model supports aggressive overshoot states

#### `apexScrubDemand`
Normalized lateral scrub/slip demand generated by the driver around apex/mid-corner phases.

Meaning:
- lateral-energy input
- should contribute mainly to surface temp rise, condition degradation, and lateral support usage

#### `exitTractionSlipDemand`
Normalized traction-slip demand generated by the driver on exit phases.

Meaning:
- rear-biased demand channel
- should contribute to rear heating, wear, and wheelspin exposure

#### `conditionAdaptationQuality`
How effectively the driver adjusts usage to the current tire and surface condition.

Meaning:
- reduces wasteful stress when high
- increases mismatch penalties when low
- canonical hook for “adapts to current condition” from the roadmap

Range:
- `0.0 .. 1.0`

#### `tirePreservationIntent`
Explicit conservation intent requested by strategy/driver behavior.

Meaning:
- used to shift the stress/pace trade-off toward lower tire energy input
- must not directly overwrite driver capability

Range:
- `0.0 .. 1.0`
- `0.0` = no preservation bias
- `1.0` = strongest supported preservation bias

---

## `TireModelInput`

Canonical full runtime input packet for one minisector update.

```text
record TireModelInput {
  TireSetState currentState;
  TireCompoundDefinition compound;

  Phase phase;
  SpeedClass speedClass;
  float minisectorLengthM;
  float deltaTimeS;

  int lapNumber;

  float ambientTempC;
  float trackTempC;
  float trackRubberFraction;
  float surfaceWetnessFraction;
  float standingWaterFraction;

  float carMassKg;
  float fuelMassKg;
  float frontAxleLoadN;
  float rearAxleLoadN;

  float brakeDemandFraction;
  float lateralDemandFraction;
  float tractionDemandFraction;

  float setupBalanceMismatchEntry;
  float setupBalanceMismatchApex;
  float setupBalanceMismatchExit;

  DriverTireInteractionInput driver;
}
```

### Important input rules

#### `currentState`
Must be the source-of-truth `TireSetState` from the previous simulation step.

#### `compound`
Must be static config resolved from `compoundId` before running the tire update.

#### `phase` and `speedClass`
Must use the canonical enums from the driver simulation contract.

#### `minisectorLengthM` and `deltaTimeS`
Both are required.

The tire model is allowed to use either distance-based or time-based formulas where appropriate, but the input contract provides both to avoid hidden assumptions.

#### `trackRubberFraction`
Normalized track evolution/grip context.

Range:
- `0.0 .. 1.0`

#### `surfaceWetnessFraction`
Normalized wet-surface context.

Range:
- `0.0 .. 1.0`

#### `standingWaterFraction`
Normalized standing-water severity.

Range:
- `0.0 .. 1.0`

This exists now to lock the interface before the wet-weather implementation spec.

#### `frontAxleLoadN`, `rearAxleLoadN`
Axle-level effective load inputs.

These may be approximated in early implementations, but the field names and ownership must be locked now.

#### `brakeDemandFraction`, `lateralDemandFraction`, `tractionDemandFraction`
Vehicle-side demand channels.

These are not redundant with driver demand.

Interpretation:
- driver demand = how the human uses the tire
- vehicle demand = what the car/track context is asking from the tire

#### `setupBalanceMismatchEntry/Apex/Exit`
Setup mismatch channels consumed by the tire model only insofar as they alter tire stress inefficiency.

The tire model does not own setup truth.

---

## Runtime output contract

## `TireModelOutput`

Canonical output packet returned after one minisector update.

```text
record TireModelOutput {
  TireSetState updatedState;

  AxleTireDerivedState frontAxle;
  AxleTireDerivedState rearAxle;

  float entrySupportFactor;
  float apexSupportFactor;
  float exitSupportFactor;

  float stabilityExposureFactor;

  TireTelemetrySnapshot telemetry;
}
```

### Field definitions

#### `updatedState`
The new source-of-truth tire state after the minisector update.

This replaces the previous tire state in the runtime simulation store.

#### `frontAxle`, `rearAxle`
Derived axle-support packets for downstream consumers.

#### `entrySupportFactor`
Aggregate support channel primarily consumed by entry-phase pace and braking/rotation logic.

#### `apexSupportFactor`
Aggregate support channel primarily consumed by apex/mid-corner pace logic.

#### `exitSupportFactor`
Aggregate support channel primarily consumed by exit/traction logic.

#### `stabilityExposureFactor`
Aggregate instability/exposure channel for mistake-resolution layers.

Meaning:
- neutral `1.0`
- above `1.0` means the tire state makes mistakes or instability more likely / more exposed

#### `telemetry`
Optional structured debug/reporting snapshot.

This is runtime output, not canonical persistent truth.

---

## `TireTelemetrySnapshot`

```text
record TireTelemetrySnapshot {
  float frontSurfaceTempC;
  float frontCarcassTempC;
  float rearSurfaceTempC;
  float rearCarcassTempC;

  TireThermalState frontThermalState;
  TireThermalState rearThermalState;

  TireConditionState frontConditionState;
  TireConditionState rearConditionState;
}
```

This snapshot exists so the sim, debug tools, and reporting layer can share a stable runtime output without peeking directly into multiple internal derivation functions.

---

## Persistence rules

### Persisted across save/load

Persist:
- full `TireSetState`
- all `AxleTireState` fields
- set lifecycle fields (`heatCycleCount`, `lapsOnSet`, `distanceKmOnSet`, mounting status if relevant)

### Not persisted by default

Do not persist by default:
- `AxleTireDerivedState`
- `TireModelOutput`
- thermal/condition enum classifications
- support factors
- telemetry snapshots
- event-local intermediate stress packets

### Explicit lifecycle events that may replace tire state

Allowed explicit state replacement events:
- fitting a different tire set
- creating a fresh tire set instance
- loading a save game
- session reset rules if the wider game explicitly performs them

Normal runtime must mutate tire truth through the tire model update path, not through ad hoc downstream writes.

---

## Per-minisector update cadence

The tire model updates **once per simulated minisector**.

### Cadence categories

#### Per-minisector
Update every call:
- surface temperature
- carcass temperature
- wear fraction
- condition channels (`grainingFraction`, `blisteringFraction`, `pickupFraction`, `flatspotFraction`, `conditionLossFraction`)
- derived support/exposure outputs

#### Per-lap
Update at lap completion boundary:
- `lapsOnSet += 1`

#### Continuous aggregate
Update every call using distance contribution:
- `distanceKmOnSet += minisectorLengthM / 1000.0`

#### Lifecycle-only
Update only on explicit lifecycle boundaries:
- `heatCycleCount`
- `isMounted`
- `isNewSet`

---

## Driver-to-tire interface mapping

The tire model consumes exactly four primary driver-facing hooks from the driver layer.

### 1. Entry slip
Mapped from:
- `driver.entrySlipDemand`

Primary tire effect:
- front heat and stress
- braking support usage
- flatspot exposure channel

Dominant phases:
- `CornerEntry`

### 2. Apex scrub
Mapped from:
- `driver.apexScrubDemand`

Primary tire effect:
- lateral surface heating
- condition stress during sustained cornering
- lateral support usage

Dominant phases:
- `MidCornerApex`

### 3. Exit traction slip
Mapped from:
- `driver.exitTractionSlipDemand`

Primary tire effect:
- rear heat and wear
- traction support usage
- wheelspin exposure channel

Dominant phases:
- `CornerExit`

### 4. Adaptation to current condition
Mapped from:
- `driver.conditionAdaptationQuality`

Primary tire effect:
- reduces inefficient stress generation when high
- amplifies misuse penalties when low
- serves as the canonical bridge between driver adaptability and tire preservation

This must not directly behave like raw pace.
It is an efficiency modifier on tire usage.

---

## Phase interpretation rules

The tire model must remain phase-aware.

### `CornerEntry`
Primary emphasis:
- braking energy
- front axle load concentration
- entry slip / lock tendency

Default stress bias:
- front > rear

### `MidCornerApex`
Primary emphasis:
- sustained lateral scrub
- balance-sensitive combined support
- surface heating and graining exposure

Default stress bias:
- both axles, with tuning depending on car/load model

### `CornerExit`
Primary emphasis:
- traction application
- rear axle load and slip
- exit wheelspin/overheat exposure

Default stress bias:
- rear > front

### `Straight`
Primary emphasis:
- cooling / stabilization
- limited wear accumulation relative to corner phases
- carryover consequences from prior overheating or condition loss

Default stress bias:
- low active stress unless the wider sim later introduces special cases

---

## Speed-class interpretation rules

The tire model must consume `SpeedClass` to scale energy patterns, not to create a separate parallel track taxonomy.

### Low-speed
Typical emphasis:
- stronger traction and rotation stress
- more potential for scrub and wheelspin-driven condition loss

### Medium-speed
Typical emphasis:
- mixed load profile
- balanced thermal and wear contribution

### High-speed
Typical emphasis:
- stronger sustained load and thermal buildup
- lateral support quality becomes more sensitive to temperature and condition state

Exact coefficients remain tuning/config, but the speed-class hook is part of the architecture.

---

## Canonical per-minisector update order

The following update order is required.

### 1. Read current tire truth
Input source:
- `TireModelInput.currentState`

No downstream system may mutate tire truth before this call in the same minisector pass.

### 2. Assemble effective stress demand
Combine:
- vehicle demand channels
- driver demand channels
- phase and speed-class context
- setup mismatch inefficiency
- adaptation quality
- preservation intent
- environmental modifiers already available at this layer

Output of this step is an internal event-local stress packet.

### 3. Apply phase-biased axle distribution
Map the effective stress packet into front/rear axle emphasis according to:
- phase
- speed class
- axle load inputs
- traction/braking/lateral demand mix

### 4. Update thermal state
Update first:
- `surfaceTemperatureC`
- `carcassTemperatureC`

Reason:
- later wear and condition evolution depends on current thermal state

### 5. Update wear and condition channels
Update next:
- `wearFraction`
- `grainingFraction`
- `blisteringFraction`
- `pickupFraction`
- `flatspotFraction`
- `conditionLossFraction`

This step uses:
- newly updated temperatures
- effective stress packet
- compound sensitivities
- wetness/standing-water hooks if present

### 6. Derive axle support/exposure outputs
Compute:
- `thermalGripFactor`
- `wearGripFactor`
- `conditionGripFactor`
- `brakingSupportFactor`
- `lateralSupportFactor`
- `tractionSupportFactor`
- `lockupExposureFactor`
- `wheelspinExposureFactor`
- thermal/condition enum classifications

### 7. Derive aggregate phase support channels
From front/rear axle support packets, compute:
- `entrySupportFactor`
- `apexSupportFactor`
- `exitSupportFactor`
- `stabilityExposureFactor`

These are the minimum canonical outputs consumed by lap and mistake resolution.

### 8. Commit updated tire truth
Write back:
- `TireModelOutput.updatedState`

### 9. Emit telemetry snapshot
Build runtime-only telemetry output for debug/reporting/observability layers.

---

## Canonical internal derivation rules

The following architectural rules are locked even though coefficients are not.

### Thermal before condition
Condition and wear evolution must use the newly updated thermal state from the same minisector step.

### Surface responds faster than carcass
`surfaceTemperatureC` must react more quickly than `carcassTemperatureC` to local stress and cooling.

### Adaptation affects waste, not identity
`conditionAdaptationQuality` should primarily change how efficiently driver demand becomes tire stress.
It should not directly rewrite the tire’s compound behavior or the driver’s base capacity.

### Preservation is a trade-off, not a free gain
`tirePreservationIntent` may reduce stress generation, but it must never create free support independent of pace/usage trade-offs.

### Condition loss is cumulative but mixed in recovery behavior
- wear is mostly irreversible
- blistering is mostly persistent
- pickup should be more recoverable
- graining recovery behavior is tuning-dependent but must be explicit, not accidental

### Aggregate support must come from axle truth
The aggregate entry/apex/exit support outputs must be derived from the front/rear axle support channels, not computed independently with a separate formula tree.

---

## Lifecycle rules

### Mounting a fresh set
When a fresh set is created and mounted:
- initialize `wearFraction = 0.0`
- initialize condition channels to `0.0`
- initialize temperatures using session/pit-lane baseline rules
- set `isMounted = true`
- set `isNewSet = true`

### First meaningful running threshold
When the set surpasses the minimum implementation-defined use threshold:
- set `isNewSet = false`

The exact threshold is tuning/config.
The state transition is architectural.

### Tire change
When replacing the mounted set:
- old set retains its state in inventory/garage if the wider game supports that
- new mounted set becomes the active `TireSetState`
- no state is copied from the old set except through explicit gameplay/system rules

### Heat cycle update
`heatCycleCount` should update only at explicit lifecycle boundaries defined by the wider session flow.
It must not silently increment every lap.

---

## Interaction with other subsystems

## Lap/minisector pace resolution
Consumes:
- `entrySupportFactor`
- `apexSupportFactor`
- `exitSupportFactor`

May also read axle support details if the wider pace model explicitly requires them.

## Mistake-resolution layer
Consumes:
- `stabilityExposureFactor`
- `frontAxle.lockupExposureFactor`
- `rearAxle.wheelspinExposureFactor`
- other axle channels if explicitly wired later

## Wet/weather layer
May modify or reinterpret:
- effective stress generation
- cooling behavior
- standing-water penalties
- thermal support windows

But it still does **not** own tire truth.

## Observability/reporting layer
Reads:
- telemetry snapshot
- selected derived states
- selected belief-facing projections

It does not mutate tire truth.

---

## Save-data implications

At minimum, save-data support for mounted or garage tire inventory must preserve:
- `tireSetId`
- `compoundId`
- `tireCategory`
- lifecycle fields
- both `AxleTireState` objects

Derived support outputs must be recomputed after load rather than stored as authoritative state.

---

## Tuning hooks

The following must remain configurable/tunable rather than hardcoded into architecture:
- compound temperature windows
- wear-rate coefficients
- cooling/heating rates
- phase and speed-class stress multipliers
- adaptation efficiency multipliers
- preservation trade-off scalars
- wetness/standing-water modifiers
- support-factor curves from state to output
- recovery rates for pickup/graining if present

The following are architectural and should remain code-level structure:
- state container field set
- ownership boundaries
- minisector update cadence
- update order
- driver interface hook names
- tire output contract names
- axle-based V2 abstraction

---

## Open questions

These are valid future tuning/design questions, but they must not block implementation of the architectural contract.

1. Should flatspot behavior remain in V2 launch scope or be feature-flagged off initially?
2. How much upside above `1.0` should support factors allow when perfectly in window?
3. Does graining recovery exist, and if yes, under what session conditions?
4. Should `conditionLossFraction` be a weighted aggregate or a capped envelope of the other condition channels?
5. Should high-speed thermal buildup rely more on time-in-phase or load-based stress in the first implementation?
6. Are used tire inventory and remounting in MVP scope, or only mounted active state?

---

## Validation cases

The implementation must pass at least the following architecture-level validation checks.

### 1. Deterministic replay
Given identical:
- tire state
- compound
- minisector inputs
- driver demand inputs

The tire model must produce identical outputs and updated state.

### 2. No parallel tire truth
The lap model must not maintain independent wear/temperature truth.

### 3. Front-entry bias check
On a heavy `CornerEntry` minisector with high `entrySlipDemand` and high `brakeDemandFraction`, front axle stress must rise more than rear axle stress.

### 4. Rear-exit bias check
On a heavy `CornerExit` minisector with high `exitTractionSlipDemand` and high `tractionDemandFraction`, rear axle stress must rise more than front axle stress.

### 5. Straight cooling check
On `Straight` minisectors with low stress demand, temperatures must tend toward cooling/stabilization rather than continued aggressive condition degradation.

### 6. Adaptation efficiency check
For equal raw demand, higher `conditionAdaptationQuality` must produce lower wasteful tire stress than lower adaptation quality.

### 7. Preservation trade-off check
Higher `tirePreservationIntent` must reduce tire stress generation, but the overall simulation must preserve a pace/support trade-off rather than grant free efficiency.

### 8. Aggregate support consistency check
`entrySupportFactor`, `apexSupportFactor`, and `exitSupportFactor` must be derivable from axle support packets rather than coming from unrelated independent calculations.

### 9. Save/load continuity check
Saving and reloading a session must reproduce tire truth consistently with no derived support values required in save data.

### 10. Wet hook readiness check
The interface must support nonzero `surfaceWetnessFraction` and `standingWaterFraction` inputs without requiring schema changes later.

---

## Implementation exit criterion

A programmer can implement the Tire Model V2 subsystem without inventing:
- new core state containers
- new core interface names
- hidden update-order assumptions
- a second tire truth model outside the subsystem

If those are still required, the implementation is not yet aligned with this spec.
