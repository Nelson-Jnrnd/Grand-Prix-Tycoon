# Wet Weather Behavior — Implementation Spec

## Purpose

Define the canonical wet-weather behavior layer as a deterministic **modifier and context subsystem** on top of the shared driver-derived outputs and the Tire Model V2 interface.

This document exists to make wet-weather implementation strict, reusable, and architecturally consistent with the locked driver-model philosophy.

It locks:
- the canonical wet-context packet used at runtime
- the rule that wet behavior is a context/modifier layer rather than a separate stored driver model
- the phase-specific wet modifiers applied to execution quality, mistake exposure, and tire stress generation
- the interface between weather/track truth, driver-derived outputs, tire-model inputs, and mental-state hooks
- the update cadence and call order for wet behavior in the per-minisector pipeline

It is the authoritative reference for how wet conditions affect the driver model without reintroducing a flat stored “wet skill” headline stat.

---

## Scope

This document locks:
- the canonical wet-context runtime object
- the input and output contracts of the wet-weather layer
- the phase-specific meaning of wet behavior
- the standing-water and visibility hooks used by pace, mistake, tire, racecraft, and mental systems
- the wet-to-tire interface
- the wet-to-confidence / wet-to-pressure hook interface
- the runtime order in which wet behavior must be applied

---

## Non-scope

This document does **not** lock:
- the raw weather simulation itself
- the full track-evolution or drying-line simulation
- final balancing coefficients
- exact tire thermodynamic formulas
- the racecraft event-resolution formulas in wet conditions
- the mental-state transition formulas
- player-facing reporting text

Those belong to the weather system, tire model, racecraft spec, mental-state spec, and observability spec.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`

This document is upstream of:
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Core architectural rule

The wet-weather layer is **not** a separate driver model.

It is a **context and modifier layer** that:
- consumes hidden driver truth, temporary state, current tire truth, and shared derived outputs
- consumes current wet/track context from the environment systems
- returns wet-adjusted runtime outputs and wet-specific hook packets
- does **not** create a new first-layer persistent stat such as `wetSkill`, `rainPace`, or `wetMistakeSkill`

### Implementation consequence

Wet performance must be derived from combinations of:
- existing permanent driver truth
- current confidence / pressure / familiarity state
- current tire support and tire condition
- current surface wetness / standing water / visibility / line condition
- current phase and speed class
- current driving intent

Any implementation that adds a stored per-driver headline `wetSkill` field violates this spec unless explicitly superseded by a later architecture decision.

---

## Design intent

Wet behavior changes the meaning of the lap model by changing:
- how available grip is read and trusted
- how execution quality degrades under uncertainty
- how slip and stress are generated
- how setup mismatch is amplified or exposed
- how visibility and standing water affect confidence and mistake escalation
- how the tire subsystem should interpret driver demand in wet conditions

The wet layer should therefore be treated as a **runtime context transform** between the base driver-derived layer and downstream pace / tire / mistake / event systems.

---

## Ownership

### Canonical owners

Raw environmental truth is owned by:
- the weather / track-state subsystem

Examples:
- rain intensity
- surface wetness
- standing water
- line dryness
- spray / visibility degradation
- track temperature
- local grip volatility if the weather system exposes it

Base driver truth is owned by:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverDerivedOutputs`

Tire truth is owned by:
- `TireSetState`
- tire compound definitions
- tire subsystem runtime outputs

Wet-runtime modifiers and hook packets are owned by:
- the wet-weather behavior layer

### Canonical non-owners

The wet layer does **not** own:
- permanent driver skills
- confidence, morale, or pressure state itself
- tire state persistence
- raw weather truth persistence
- racecraft event results

It may only:
- read upstream truth
- derive wet-context transforms
- emit downstream hook packets

---

## Owned state

The wet-weather layer owns **runtime-only** outputs.

It does **not** own persistent save-data truth.

Owned runtime products:
- `WeatherGripContext`
- `WetWeatherBehaviorInput`
- `WetAdjustedDriverOutputs`
- `WetTireInterfaceOutputs`
- `WetMentalHooks`
- `WetRacecraftContext`
- `WetWeatherBehaviorOutput`

---

## Canonical input contract

## `WetWeatherBehaviorInput`

```text
record WetWeatherBehaviorInput {
  DriverProfileTruth profileTruth;
  DriverDynamicState dynamicState;

  DriverDerivedOutputs baseDriverOutputs;

  VehiclePerformanceState vehiclePerformanceState;
  SetupBalanceState setupBalanceState;

  TireSetState tireSetState;
  TireCompoundDefinition tireCompoundDefinition;

  SessionContext sessionContext;
  LapContext lapContext;
  MinisectorContext minisectorContext;

  DriverDrivingIntentContext drivingIntentContext;

  TrackSurfaceWetState trackSurfaceWetState;
  LocalWeatherState localWeatherState;
}
```

### Input intent

#### `profileTruth`
Persistent driver truth used to derive wet adaptation from existing capacities.

Typical influences:
- adaptability
- smoothness / control-side qualities
- composure / pressure resilience
- phase-specific control capacities already represented in the driver model

#### `dynamicState`
Temporary driver truth.

Typical influences:
- confidence
- pressure load
- familiarity
- morale if later allowed to affect willingness to trust the car

#### `baseDriverOutputs`
The canonical base output packet from `DRIVER_DERIVED_OUTPUTS_SPEC.md`.

The wet layer must treat this as its starting point.

#### `vehiclePerformanceState` and `setupBalanceState`
Car-side context used to expose how wet conditions amplify balance and control issues.

#### `tireSetState` and `tireCompoundDefinition`
Current tire truth and compound family.

Wet behavior may use tire truth to determine how strongly wet conditions should alter:
- execution confidence
- slip generation
- thermal response assumptions
- stability exposure

#### `sessionContext`, `lapContext`, `minisectorContext`
Current runtime context.

Wet modifiers are phase-sensitive and may also depend on:
- stint stage
- session type
- push/preserve mode
- traffic or restart flags if already present

#### `drivingIntentContext`
Current attack / preserve / issue-management intent.

Wet behavior should respond to intent, but intent does not become truth.

#### `trackSurfaceWetState`
Track-side wet truth supplied by the environment system.

#### `localWeatherState`
Weather-side atmospheric truth supplied by the environment system.

---

## Weather-side input expectations

The wet layer depends on weather / track systems exposing the following categories, even if exact field names differ upstream.

### `TrackSurfaceWetState`

```text
record TrackSurfaceWetState {
  float surfaceWetnessFraction;
  float standingWaterFraction;
  float dryingLineStrength;
  float offLinePenaltyFactor;
  float gripVolatilityFactor;
  float puddleRiskFactor;
}
```

### Field semantics

#### `surfaceWetnessFraction`
Normalized broad wetness of the active racing surface.

Range:
- `0.0 .. 1.0`

Meaning:
- `0.0` = effectively dry surface
- `1.0` = heavily wet surface

#### `standingWaterFraction`
Normalized presence of standing water in the active local track segment.

Range:
- `0.0 .. 1.0`

Meaning:
- standing water is more severe than generic wetness
- used to drive aquaplaning-style and large-mistake escalation exposure

#### `dryingLineStrength`
Strength of the drying / preferred grip line.

Range:
- `0.0 .. 1.0`

Meaning:
- `0.0` = no meaningful dry line
- `1.0` = strong dry line relative to surrounding surface

#### `offLinePenaltyFactor`
Normalized penalty for leaving the best current line.

Range:
- `0.0 .. 1.0`

Meaning:
- captures how punishing non-optimal placement is in current conditions

#### `gripVolatilityFactor`
Normalized unpredictability of available local grip.

Range:
- `0.0 .. 1.0`

Meaning:
- higher values imply less trustable local grip and larger confidence/execution penalties

#### `puddleRiskFactor`
Localized puddle / pooling hazard severity.

Range:
- `0.0 .. 1.0`

Meaning:
- used as an extra contextual hook for harsh spikes beyond average standing-water severity

### `LocalWeatherState`

```text
record LocalWeatherState {
  float rainIntensityFraction;
  float sprayVisibilityPenalty;
  float crosswindDisturbanceFactor;
  float ambientTemperatureC;
  float trackTemperatureC;
}
```

### Field semantics

#### `rainIntensityFraction`
Normalized local rain intensity.

Range:
- `0.0 .. 1.0`

Used primarily for:
- visibility
- continued wetting pressure
- future mental/context signals
- explaining why drying-line effects may be weak

#### `sprayVisibilityPenalty`
Normalized visibility degradation from spray, mist, droplets, and water haze.

Range:
- `0.0 .. 1.0`

Used for:
- confidence stress
- reaction / trust penalties
- racecraft compression in wet conditions

#### `crosswindDisturbanceFactor`
Normalized instability contribution from weather-side aerodynamic disturbance if modeled.

Range:
- `0.0 .. 1.0`

Optional hook:
- may amplify instability sensitivity in fast entries / exits

#### `ambientTemperatureC` and `trackTemperatureC`
Environmental temperatures consumed as context, not owned by the wet layer.

---

## Canonical wet-context packet

## `WeatherGripContext`

`WeatherGripContext` is the canonical runtime summary the wet layer produces and passes downstream.

```text
record WeatherGripContext {
  float wetApplicabilityFactor;

  float gripLossEntry;
  float gripLossApex;
  float gripLossExit;

  float standingWaterExposureEntry;
  float standingWaterExposureApex;
  float standingWaterExposureExit;

  float visibilityConstraintFactor;
  float gripVolatilityFactor;
  float offLinePunishmentFactor;

  float lineAdvantageFactor;
  float surfaceTrustPenaltyFactor;
}
```

### Field semantics

#### `wetApplicabilityFactor`
Master wet-context activation factor.

Range:
- `0.0 .. 1.0`

Meaning:
- `0.0` = wet layer should behave as no-op
- `1.0` = full wet-context behavior active

This field should be derived from surface wetness, standing water, and visibility, not just rain intensity.

#### `gripLossEntry`
Wet grip-loss severity for corner-entry behavior.

Higher values mean:
- longer braking uncertainty
- more locking / overshoot exposure
- stronger reliance on driver adaptation and tire support

#### `gripLossApex`
Wet grip-loss severity for mid-corner / rotation / sustained lateral load.

Higher values mean:
- reduced trust at peak lateral phase
- stronger balance exposure
- higher scrub / understeer / snap exposure depending on setup and tire state

#### `gripLossExit`
Wet grip-loss severity for exit / power application.

Higher values mean:
- reduced traction trust
- higher wheelspin / rear instability exposure
- stronger dependence on adaptation and throttle control quality

#### `standingWaterExposureEntry`, `standingWaterExposureApex`, `standingWaterExposureExit`
Phase-specific standing-water severity signals.

These are more severe than generic `gripLoss*` signals and are primarily used for:
- large-mistake escalation
- abrupt stability exposure
- aquaplaning-style penalties
- harsh tire stress spikes

#### `visibilityConstraintFactor`
Normalized visibility reduction relevant to current local context.

Used for:
- confidence-pressure hooks
- racecraft compression
- conservative execution penalties

#### `gripVolatilityFactor`
Normalized trust penalty caused by changing grip availability.

Used for:
- delivery stability penalties
- mental uncertainty load
- conservative adaptation logic

#### `offLinePunishmentFactor`
Normalized severity of leaving the current best line.

Used downstream by:
- racecraft
- mistake resolution
- optional line-selection systems

#### `lineAdvantageFactor`
Strength of reward for remaining on the current best line.

Used by:
- pace
- tire stress interpretation
- racecraft opportunity compression

#### `surfaceTrustPenaltyFactor`
Normalized penalty to how confidently the driver can trust the surface.

This is the canonical bridge between wet context and delivery loss.

---

## Wet-phase adaptation philosophy

Wet conditions do **not** affect each phase identically.

### Entry
Wet entry is about:
- braking trust
- initial turn-in trust
- lockup / overshoot exposure
- commitment uncertainty

### Apex
Wet apex is about:
- sustained lateral trust
- rotation confidence
- balance sensitivity
- whether the driver can feel and stay under the grip edge

### Exit
Wet exit is about:
- traction trust
- wheelspin / slide prevention
- progressive power application
- recovery control after minor slip

This spec therefore requires wet behavior to be applied with phase-specific fields and not a single generic wet multiplier.

---

## Canonical output contract

## `WetWeatherBehaviorOutput`

```text
record WetWeatherBehaviorOutput {
  WeatherGripContext weatherGripContext;
  WetAdjustedDriverOutputs adjustedDriverOutputs;
  WetTireInterfaceOutputs tireInterface;
  WetMentalHooks mentalHooks;
  WetRacecraftContext racecraftContext;
}
```

### Persistence intent

`WetWeatherBehaviorOutput` is:
- runtime-only
- recomputed each minisector
- not authoritative save-data truth

---

## Wet-adjusted driver outputs

## `WetAdjustedDriverOutputs`

```text
record WetAdjustedDriverOutputs {
  PhaseExecutionOutputs phaseExecution;
  MistakeExposureOutputs mistakeExposure;
  TireInteractionOutputs tireInteraction;
  BalanceInteractionOutputs balanceInteraction;
  RacecraftBaseOutputs racecraftBase;
}
```

### Rule

This packet represents the downstream version of the shared driver-derived outputs **after wet-context adjustment**.

The wet layer must not mutate hidden driver truth.
It may only transform the runtime outputs for the current pipeline pass.

### Recommended implementation rule

Treat `baseDriverOutputs` as immutable input and produce a new adjusted packet.

That keeps:
- dry/base telemetry
- wet-adjusted telemetry
- debugging comparisons

cleanly separable.

---

## Wet-to-driver modification rules

Wet modification is applied in five canonical groups.

### 1. Phase execution quality modification
The wet layer modifies:
- `entryExecutionQuality`
- `apexExecutionQuality`
- `exitExecutionQuality`

Primary drivers:
- phase-specific grip loss
- standing-water exposure
- surface trust penalty
- visibility constraint
- current confidence and adaptation-derived capacity

### 2. Mistake exposure modification
The wet layer modifies:
- small-mistake tendency by phase
- large-mistake escalation by phase

Primary drivers:
- grip volatility
- phase-specific standing-water exposure
- confidence / pressure interaction
- off-line punishment severity

### 3. Tire interaction modification
The wet layer modifies:
- slip-generation tendencies
- adaptation-to-condition realization
- stress conversion assumptions

Primary drivers:
- whether reduced grip causes conservative smoothness or uncontrolled slip
- whether the driver can adapt to the current condition
- whether current tire condition makes the wet context harsher

### 4. Balance interaction exposure modification
The wet layer modifies:
- how setup mismatch is exposed or punished in the current phase

Primary drivers:
- surface trust loss
- phase type
- speed class
- crosswind / volatility if modeled

### 5. Racecraft-base modification
The wet layer may modify:
- confidence to commit
- line-flexibility assumptions
- braking / placement stability signals relevant to later event resolution

The racecraft layer remains the owner of event resolution.
Wet only modifies the runtime context.

---

## Canonical wet-to-tire interface

## `WetTireInterfaceOutputs`

```text
record WetTireInterfaceOutputs {
  float entrySlipWetMultiplier;
  float apexScrubWetMultiplier;
  float exitTractionSlipWetMultiplier;

  float carcassHeatGenerationWetMultiplier;
  float surfaceHeatGenerationWetMultiplier;
  float coolingAssistWetFactor;

  float standingWaterStressSpikeFactor;
  float aquaplaneRiskFactor;

  float lineSensitivityFactor;
}
```

### Field semantics

#### `entrySlipWetMultiplier`
Wet-context multiplier applied to entry-slip demand before or during tire-model input assembly.

Range:
- recommended normalized operational range `0.5 .. 2.0`

Interpretation:
- can reduce slip if the driver becomes conservative
- can increase harmful slip if adaptation is poor and the driver over-asks in wet entry

#### `apexScrubWetMultiplier`
Wet-context multiplier for apex scrub demand.

Use:
- reflects whether wet apex control becomes smoother and safer or more scrub-heavy and unstable

#### `exitTractionSlipWetMultiplier`
Wet-context multiplier for exit traction-slip demand.

Use:
- critical for traction-limited exits and wet wheelspin exposure

#### `carcassHeatGenerationWetMultiplier`
Modifier for carcass-side heat generation assumptions under wet conditions.

#### `surfaceHeatGenerationWetMultiplier`
Modifier for surface-side heat generation assumptions.

#### `coolingAssistWetFactor`
Normalized cooling assistance from wet conditions.

Range:
- `0.0 .. 1.0`

Higher values mean:
- stronger cooling pressure from water and lower thermal retention

#### `standingWaterStressSpikeFactor`
Severity of harsh sudden stress spikes from standing water / puddle interaction.

Used by the tire subsystem for:
- abrupt state penalties
- sudden support instability
- optional condition spikes

#### `aquaplaneRiskFactor`
Normalized aquaplaning-style risk signal.

Used by:
- tire stability interpretation
- mistake escalation / event hazard logic
- optional very-high-severity instability events

#### `lineSensitivityFactor`
How strongly tire support and stress depend on remaining on the best current line.

Used by:
- off-line penalties
- racecraft interactions
- line-choice systems if later introduced

### Ownership rule

These fields are **not** persisted into tire state.

They are runtime inputs / modifiers consumed by tire-model processing during the current minisector only.

---

## Wet-to-mental interface

## `WetMentalHooks`

```text
record WetMentalHooks {
  float wetConfidenceLoad;
  float visibilityPressureLoad;
  float uncertaintyPressureLoad;
  float successfulAdaptationReliefSignal;
}
```

### Field semantics

#### `wetConfidenceLoad`
Normalized immediate confidence strain caused by the current wet context.

Used by:
- mental-state update rules
- delivery stability interpretation if the mental layer applies same-pass adjustments

#### `visibilityPressureLoad`
Pressure contribution from reduced visibility / spray.

Used especially for:
- starts / traffic / restart contexts
- event layers that require commitment under uncertainty

#### `uncertaintyPressureLoad`
Pressure contribution from grip volatility and poor surface trust.

This is distinct from pure danger severity:
- it captures mental load from not trusting the available grip picture

#### `successfulAdaptationReliefSignal`
Positive hook used when the driver is coping well with the current wet context.

Purpose:
- allows later mental rules to model “settling into conditions” rather than only collapse

### Ownership rule

The wet layer does **not** mutate confidence or pressure state directly.

The mental subsystem owns actual state updates.
The wet layer only emits hooks/signals.

---

## Wet-to-racecraft interface

## `WetRacecraftContext`

```text
record WetRacecraftContext {
  float brakingWindowCompressionFactor;
  float lineDeviationPenaltyFactor;
  float visibilityCommitmentPenalty;
  float overtakeWindowCompressionFactor;
  float restartInstabilityFactor;
}
```

### Field semantics

#### `brakingWindowCompressionFactor`
How much wet conditions reduce the usable commitment window for aggressive entry actions.

#### `lineDeviationPenaltyFactor`
How punishing non-optimal placement is in active racecraft.

#### `visibilityCommitmentPenalty`
How much spray/visibility reduces willingness and ability to commit.

#### `overtakeWindowCompressionFactor`
How much viable overtaking opportunity narrows because of line sensitivity, braking trust loss, and visibility issues.

#### `restartInstabilityFactor`
Special wet severity signal used by later start/restart logic.

### Ownership rule

The wet layer prepares context.
The racecraft subsystem still resolves:
- whether an attempt occurs
- whether it succeeds
- the exact time and risk consequences

---

## Update cadence

### Per minisector
The wet-weather behavior layer must run once per minisector whenever:
- `wetApplicabilityFactor > 0.0`
- or spray / visibility materially affects the current context even if surface wetness is low

### Session-level refresh
Track-side raw values may refresh at whatever cadence the weather system uses, but the wet layer must consume them as current context at each minisector pass.

### Event-trigger extra usage
Racecraft and restart systems may also consult the latest `WeatherGripContext` and `WetRacecraftContext` during event resolution checks.

They must use the most recent wet-layer output rather than recomputing ad hoc logic elsewhere.

---

## Update order

Canonical per-minisector call order for wet behavior:

1. read raw weather and track-surface truth
2. derive `WeatherGripContext`
3. read `DriverDerivedOutputs` base packet
4. compute wet adaptation transform from driver truth + dynamic state + tire state + wet context
5. produce `WetAdjustedDriverOutputs`
6. produce `WetTireInterfaceOutputs`
7. produce `WetMentalHooks`
8. produce `WetRacecraftContext`
9. hand adjusted outputs and hook packets to downstream pace / tire / mistake / event layers

### Important orchestration rule

The wet layer must run **before** final tire-model input assembly if tire slip/stress multipliers are meant to affect the current minisector.

---

## Derived values

The following values are canonical wet-layer derived values even if an implementation caches them only transiently.

### `wetAdaptationQuality`
A transient internal quality factor describing how well the driver is currently reading and adapting to the wet context.

Derived from:
- existing driver truth
- dynamic confidence / pressure state
- familiarity
- tire-state readability
- current wet severity

This is **not** a persistent stat.

### `surfaceTrustQuality`
A transient internal factor describing how confidently the driver can trust current grip cues.

Used for:
- phase execution penalties
- delivery loss exposure
- mistake escalation

### `wetCommitmentPenalty`
A transient internal severity factor describing how much the driver must hold back commitment.

Used for:
- racecraft context
- entry execution quality
- pressure hooks

### `wetRecoveryQuality`
A transient internal factor describing how well the driver can recover and stabilize after minor wet slip events.

Used for:
- large-mistake escalation moderation
- exit stability
- mental relief signals

---

## Interaction with other subsystems

### Driver derivation layer
Provides the base runtime outputs.
The wet layer modifies them contextually.

### Tire model
Consumes `WetTireInterfaceOutputs` during minisector update.

### Pace / delivery layer
Consumes `adjustedDriverOutputs.phaseExecution` and `weatherGripContext.surfaceTrustPenaltyFactor`.

### Mistake resolution
Consumes `adjustedDriverOutputs.mistakeExposure` and phase-specific standing-water fields.

### Racecraft
Consumes `adjustedDriverOutputs.racecraftBase` and `WetRacecraftContext`.

### Mental-state system
Consumes `WetMentalHooks`.

### Observability / telemetry
May expose wet-context evidence, but must not reveal hidden truth directly unless the reporting system explicitly allows it.

---

## Persistence / save-data implications

Persisted elsewhere:
- raw weather / track wetness truth if the environment system saves it
- driver dynamic truth
- tire truth

Not persisted by the wet layer:
- `WeatherGripContext`
- `WetAdjustedDriverOutputs`
- `WetTireInterfaceOutputs`
- `WetMentalHooks`
- `WetRacecraftContext`

If telemetry snapshots are stored, they are:
- optional caches
- non-authoritative
- safe to discard without changing simulation continuity

---

## Tuning hooks

Tuning should remain externalized where possible.

Expected configurable groups:
- mapping from raw wetness to `wetApplicabilityFactor`
- phase-specific grip-loss curves
- standing-water escalation curves
- visibility penalty curves
- confidence-load and pressure-load transfer curves
- wet-to-slip and wet-to-heat multiplier curves
- line-advantage and off-line penalty curves

Hard architecture that should **not** be tuned away:
- no persistent `wetSkill`
- phase-specific wet behavior
- distinct standing-water and visibility hooks
- wet-to-tire and wet-to-mental interfaces as separate concerns

---

## Open questions

1. Should `crosswindDisturbanceFactor` remain in the wet layer or move to a broader weather-disturbance context used in dry windy conditions too?
2. Should `successfulAdaptationReliefSignal` be evaluated every minisector or only on lap-level summaries to avoid noisy mental-state updates?
3. Does the current environment model support segment-local puddle truth strongly enough to justify `puddleRiskFactor` as a separate field?
4. Should `WetRacecraftContext` eventually include explicit dirty-air + spray interaction or leave that to the racecraft layer?

---

## Validation cases

### 1. No-op dry validation
Given:
- near-zero surface wetness
- near-zero visibility penalty

Then:
- `wetApplicabilityFactor` approaches zero
- wet layer behaves as near-no-op
- downstream outputs remain effectively equal to base outputs

### 2. Generic wet entry penalty validation
Given:
- high `surfaceWetnessFraction`
- moderate standing water
- entry phase

Then:
- `gripLossEntry` increases
- `entryExecutionQuality` decreases relative to base
- entry-side mistake exposure increases

### 3. Standing-water escalation validation
Given:
- moderate overall wetness
- very high `standingWaterFraction` or `puddleRiskFactor`

Then:
- phase-specific `standingWaterExposure*` increases sharply
- `aquaplaneRiskFactor` increases
- large-mistake escalation increases faster than generic wetness alone

### 4. Visibility-only stress validation
Given:
- low surface wetness
- high `sprayVisibilityPenalty`

Then:
- `visibilityConstraintFactor` and `visibilityPressureLoad` increase
- racecraft commitment is compressed
- the wet layer still meaningfully affects runtime behavior even if the road is not maximally wet

### 5. Adaptation differentiation validation
Given:
- two drivers with similar base dry outputs
- one with stronger adaptability / composure / confidence state

Then:
- the better-adapting driver retains more wet execution quality
- the model differentiates without using a stored `wetSkill` field

### 6. Tire interface validation
Given:
- traction-limited wet exit
- poor adaptation quality

Then:
- `exitTractionSlipWetMultiplier` increases
- tire-model input receives stronger wet slip severity for the same base intent

### 7. Mental hook validation
Given:
- volatile wet conditions plus poor visibility

Then:
- `wetConfidenceLoad` and `uncertaintyPressureLoad` increase
- the wet layer does not directly mutate confidence state

### 8. Architectural guardrail validation
Assert that:
- no permanent driver-sheet field named or equivalent to `wetSkill`, `rainPace`, `wetMistakeSkill`, or `wetRacecraftSkill` is required by this spec

---

## Summary rule

Wet behavior is implemented as:
- **environment truth in**
- **context transform in the middle**
- **adjusted driver/tire/event hooks out**

It is not implemented as:
- a separate persistent wet-driver sheet
- a flat wet-skill multiplier
- a parallel racecraft or mental system
