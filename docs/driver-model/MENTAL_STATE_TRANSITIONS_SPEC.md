# Mental State Transitions Spec

## Purpose

Define the canonical mental/personality layer as a **state-transition subsystem** that owns temporary psychological state, directional relationship state, and their write-back rules over multiple cadences.

This document exists to make the mental layer implementable without turning it into either:
- a second permanent driver-sheet model
- a loose collection of ad hoc confidence modifiers
- a UI-facing narrative system without strict simulation ownership

It locks:
- the boundary between permanent mental-profile descriptors and temporary mental state
- the canonical runtime inputs consumed by the mental subsystem
- the state-transition packets used for confidence, morale, pressure, recovery, and relationship updates
- the cadence rules for minisector, lap, event, session, and weekend mental updates
- the rule that mental effects modify realization of performance rather than rewriting permanent driver talent
- the derivation of obedience/cooperation-facing runtime outputs from relationship + profile truth

It is the authoritative reference for how the simulation turns events, outcomes, conditions, and interactions into persistent temporary driver state.

---

## Scope

This document locks:
- permanent mental-profile descriptors consumed by the mental system
- temporary mental-state containers and their intended meaning
- directional relationship update ownership and update rules
- the canonical input and output packets of the mental subsystem
- trigger taxonomy for mental-state updates
- cross-weekend carryover rules
- runtime influence semantics for delivery, adaptation, and racecraft under pressure
- the boundary between state-transition ownership and downstream derivation/runtime use

---

## Non-scope

This document does **not** lock:
- final numerical balance values
- public scouting/reporting phrasing
- narrative-only story events unrelated to simulation state
- the full engineer-instruction system or strategy UI
- the full contract/staff management layer outside the relationship signals it emits
- the exact global orchestration implementation for all other subsystems
- all potential future long-term psychology systems such as burnout, media pressure, or private-life events

Those belong to tuning configs, observability/reporting, management systems, and future long-horizon simulation layers.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`

This document is upstream of:
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_OBSERVABILITY_AND_REPORTING_SPEC.md`
- `DRIVER_MODEL_VALIDATION_PLAN.md`

---

## Core architectural rules

### 1. The mental layer owns **state transitions**, not permanent talent

The mental subsystem may change:
- confidence
- morale
- pressure
- short-horizon form if used
- relationship state
- cooperation/obedience realization through relationship-derived runtime outputs

It must **not** directly rewrite permanent talent truth such as base entry capacity, apex control capacity, or exit traction capacity.

### 2. Mental state modifies realization, not core ability

Mental state affects how much of existing capability can be realized under the current context.

Mental influence may affect:
- delivery stability
- adaptation quality
- risk tolerance under pressure
- escalation tendency after mistakes
- willingness to cooperate with instructions
- racecraft execution under stress

Mental influence must not be modeled as permanent first-layer stat mutation.

### 3. Relationships are part of the mental layer, but remain directional

The mental subsystem owns update logic for directional relationship state involving the driver.

It must never collapse:
- driver -> engineer trust
- engineer -> driver confidence
- driver -> teammate respect
- driver -> team support feeling

into one shared symmetric value.

### 4. Signals are not state

Wet and racecraft layers emit **hooks/signals**.

The mental subsystem owns the rules that convert those hooks into persistent temporary state changes.

### 5. Runtime influence should be reusable through the shared derived layer

When the mental layer affects runtime behavior, it should do so by either:
- contributing to the `DriverDynamicState` values consumed by driver derivation
- or producing normalized runtime modifier packets that are folded into shared derived outputs or event resolution

It must not create a parallel standalone “mental pace model”.

---

## Design intent

The mental layer exists to simulate the difference between:
- what a driver **could** do at their best
- what they are currently able and willing to realize under pressure, fatigue of errors, team context, confidence state, and relationship friction

It should therefore behave like a **stateful continuity layer** across:
- laps
- sessions
- weekends
- team interactions
- event outcomes

Key design goals:
- make confidence feel dynamic without becoming noisy every single corner
- make pressure matter under attack/defense/restarts/issues/wet uncertainty
- make morale and relationships matter over longer horizons
- preserve asymmetry between short-horizon state shock and longer-horizon recovery
- allow both collapse and recovery arcs

---

## Ownership

### Canonical owners

The mental subsystem owns:
- transition rules for `DriverDynamicState`
- transition rules for `DriverRelationshipState`
- accumulation and decay rules for confidence/morale/pressure shocks
- recovery and resilience handling
- relationship write-back rules after meaningful interactions
- runtime derivation of cooperation/obedience-facing outputs from relationship truth

### Upstream truth owners remain

Permanent mental/personality descriptors are owned by:
- `DriverProfileTruth`

Base shared runtime outputs are owned by:
- the driver derivation pass

Wet-context hook packets are owned by:
- the wet-weather layer

Racecraft hook packets are owned by:
- the racecraft event-resolution layer

Broader result/context truth is owned by:
- session/race/weekend systems
- reliability/issue systems
- management/instruction systems where applicable

### Canonical non-owners

The mental subsystem does **not** own:
- permanent driver capacities
- raw tire truth
- raw weather truth
- battle geometry truth
- official result tables
- player-facing beliefs

---

## Owned state

The mental subsystem owns transitions of the following hidden-truth state containers defined in the ownership spec:
- `DriverDynamicState`
- `DriverRelationshipState`

It additionally owns the runtime-only helper products defined in this document:
- `MentalStateTransitionInput`
- `MentalTransitionSignalSet`
- `MentalRuntimeInfluenceOutputs`
- `CooperationAndObedienceOutputs`
- `RelationshipDeltaSignal`
- `MentalStateTransitionOutput`

---

## Permanent mental-profile descriptors

These descriptors are **consumed** by the mental subsystem but remain owned by `DriverProfileTruth`.

They should be modeled as hidden truth rather than direct public ratings.

### Recommended canonical descriptor families

#### `ComposureProfile`
Represents how stable the driver remains while executing under acute stress.

May include hidden fields such as:
- `baselineComposure`
- `highPressureExecutionDiscipline`
- `errorContainmentBias`

#### `ConfidenceProfile`
Represents how easily confidence rises, falls, and stabilizes.

May include hidden fields such as:
- `confidenceElasticity`
- `confidenceFragility`
- `confidenceStabilizationBias`

#### `RecoveryProfile`
Represents how well the driver recovers after shocks, errors, or bad sessions.

May include hidden fields such as:
- `shockRecoveryRate`
- `negativeSpiralResistance`
- `confidenceRebuildBias`

#### `PressureProfile`
Represents how much external stakes convert into useful focus vs destabilizing load.

May include hidden fields such as:
- `pressureSensitivity`
- `clutchFocusBias`
- `pressureOverflowRisk`

#### `CooperationProfile`
Represents baseline openness to team process and instructions.

May include hidden fields such as:
- `baselineCooperation`
- `instructionAcceptanceBias`
- `egoResistanceBias`

#### `SocialProfile`
Represents how social friction/support tends to propagate into performance state.

May include hidden fields such as:
- `supportDependence`
- `resentmentRetention`
- `respectVolatility`

### Architectural note

These are **descriptor families**, not mandatory final field names.

The key locked rule is that long-lived mental/personality truth belongs in `DriverProfileTruth`, while the mental subsystem owns the evolving temporary states and transitions.

---

## Temporary mental-state model

The mental subsystem owns transitions of the following temporary state containers.

### `ConfidenceState`

Confidence tracks how strongly the driver currently trusts their own execution picture.

Canonical interpretation:
- higher confidence improves realization consistency and adaptation trust
- low confidence increases hesitation, conservative underdelivery, and mistake escalation after disruptions
- confidence may be locally shaken faster than it recovers

Canonical fields already permitted by ownership spec include:
- `confidenceLevel`
- `confidenceTrend`
- `confidenceRecoveryBias`
- `recentConfidenceShock`

### `MoraleState`

Morale tracks broader motivational and organizational well-being.

Canonical interpretation:
- morale moves more slowly than confidence
- morale should care more about support, fairness, role security, team atmosphere, and broader results
- morale may influence persistence, willingness, and overall psychological baseline rather than immediate corner execution as strongly as confidence does

Canonical fields already permitted by ownership spec include:
- `moraleLevel`
- `moraleTrend`
- `teamSatisfaction`
- `roleSecurityFeeling`

### `PressureState`

Pressure tracks acute and medium-horizon mental load caused by stakes, instability, repeated threats, wet uncertainty, issue management, and direct combat.

Canonical interpretation:
- some pressure may sharpen focus depending on profile truth
- too much pressure should reduce clean realization and increase escalation risk
- pressure may spike quickly and decay at a bounded rate

Canonical fields already permitted by ownership spec include:
- `pressureLoad`
- `pressureSpike`
- `pressureMode`
- `recentErrorBurden`

### `FormState`

Form tracks short-horizon momentum or drift across a session/weekend span.

Canonical interpretation:
- form should be slower than confidence shock, faster than morale
- form may summarize whether the driver is currently “in rhythm” vs “off rhythm”
- form is optional, but if used it belongs here

Canonical fields already permitted by ownership spec include:
- `formLevel`
- `formTrend`

---

## Relationship state model

The mental subsystem owns transitions of directional relationship records already defined in the ownership spec.

### Canonical channels in scope

At minimum, transition rules must exist for:
- driver -> race engineer
- driver -> teammate
- driver -> team / organization

Optional if modeled:
- driver -> performance engineer
- driver -> team principal

### `DirectionalRelationshipRecord` update dimensions

The mental subsystem may update:
- `trust`
- `respect`
- `communicationQuality`
- `obedienceAlignment`
- `resentment`
- `supportFeeling`
- `stability`

### Relationship update philosophy

Relationship values should move:
- slowly on average
- asymmetrically depending on the channel
- primarily on **meaningful interactions** rather than every trivial sample

Examples:
- a good engineer call that saves a wet stint can increase trust/support feeling
- repeated ignored driver feedback can lower trust/communication quality
- a team order perceived as unfair can raise resentment and reduce obedience alignment
- teammate collisions or favoritism can damage respect/trust

---

## Canonical trigger taxonomy

## `MentalTransitionTriggerType`

```text
enum MentalTransitionTriggerType {
  MinisectorSample,
  LapSummary,
  RacecraftEventOutcome,
  WetStressSample,
  ReliabilityIssueSample,
  InstructionInteraction,
  SessionResult,
  WeekendResult,
  RelationshipInteraction
}
```

### Trigger meanings

#### `MinisectorSample`
Used for bounded accumulation of immediate confidence/pressure stress from ongoing execution reality.

#### `LapSummary`
Used to commit lap-level rollups and prevent overly noisy per-corner state thrashing.

#### `RacecraftEventOutcome`
Used when attack/defense/start/restart/traffic/issue-management events emit meaningful psychological consequences.

#### `WetStressSample`
Used when wet uncertainty/visibility/standing water create notable mental load or adaptation relief.

#### `ReliabilityIssueSample`
Used when car issues, warnings, derates, or instability materially change driver mental load.

#### `InstructionInteraction`
Used when the driver receives or reacts to team/engineer instructions.

#### `SessionResult`
Used for end-of-session confidence/morale/form adjustments.

#### `WeekendResult`
Used for broader carryover, reset, and continuity handling.

#### `RelationshipInteraction`
Used for interactions that directly affect directional relationship state beyond pure race result context.

---

## Canonical input contract

## `MentalStateTransitionInput`

```text
record MentalStateTransitionInput {
  MentalTransitionTriggerType triggerType;

  DriverProfileTruth profileTruth;
  DriverDynamicState dynamicState;
  DriverFamiliarityState familiarityState;
  DriverRelationshipState relationshipState;

  DriverDerivedOutputs baseDriverOutputs;

  WetMentalHooks wetMentalHooks;
  RacecraftMentalHooks racecraftMentalHooks;

  SessionContext sessionContext;
  LapContext lapContext;
  MinisectorContext minisectorContext;

  MentalPerformanceSummary performanceSummary;
  RelationshipInteractionContext relationshipInteractionContext;
  InstructionContext instructionContext;
  CompetitivePressureContext competitivePressureContext;
}
```

### Input intent

#### `profileTruth`
Supplies permanent mental/personality descriptors.

#### `dynamicState`
Supplies current confidence, morale, pressure, and form truth.

#### `familiarityState`
Supplies acclimatization context because confidence shocks should be interpreted differently depending on how established the driver's references are.

#### `relationshipState`
Supplies directional social context needed for cooperation/obedience derivation and relationship transitions.

#### `baseDriverOutputs`
Supplies runtime realization context when a transition depends on how the driver was currently executing.

#### `wetMentalHooks`
Supplies wet-generated mental load or relief signals.

#### `racecraftMentalHooks`
Supplies event-generated confidence/pressure/morale signals.

#### `performanceSummary`
Supplies summarized evidence of execution outcome.

Examples:
- clean lap vs messy lap
- repeated small errors
- large mistake occurrence
- stint trend
- result vs expectation

#### `relationshipInteractionContext`
Supplies meaningful interaction evidence for trust/respect/support updates.

#### `instructionContext`
Supplies instruction type, clarity, acceptance, and perceived fairness context.

#### `competitivePressureContext`
Supplies championship stakes, teammate comparison load, qualifying cutoff stress, restart intensity, issue severity, or other external pressure context.

---

## Supporting input packets

## `MentalPerformanceSummary`

```text
record MentalPerformanceSummary {
  float executionCleanlinessSignal;
  float executionErrorLoad;
  float majorMistakeShockSignal;
  float adaptationSuccessSignal;
  float rhythmStabilitySignal;
  float resultVsExpectationSignal;
  float issueManagementBurdenSignal;
}
```

### Field meaning

- `executionCleanlinessSignal`: normalized evidence that recent execution felt controlled and stable.
- `executionErrorLoad`: normalized accumulation of ongoing small execution problems.
- `majorMistakeShockSignal`: acute shock from a major error or near-loss event.
- `adaptationSuccessSignal`: evidence that the driver is successfully reading conditions and adjusting.
- `rhythmStabilitySignal`: evidence that the driver is settling into a repeatable rhythm.
- `resultVsExpectationSignal`: positive if the result outperformed expectation, negative if it underperformed.
- `issueManagementBurdenSignal`: stress from managing an issue rather than driving normally.

## `RelationshipInteractionContext`

```text
record RelationshipInteractionContext {
  RelationshipTargetKey targetKey;
  bool interactionOccurred;
  float perceivedSupportSignal;
  float perceivedFairnessSignal;
  float communicationSuccessSignal;
  float blameOrConflictSignal;
  float reliabilityOfCounterpartySignal;
}
```

## `InstructionContext`

```text
record InstructionContext {
  bool instructionIssued;
  InstructionSourceType sourceType;
  InstructionCategory instructionCategory;
  float instructionClaritySignal;
  float perceivedFairnessSignal;
  float perceivedStrategicSenseSignal;
  float complianceOutcomeSignal;
}
```

## `CompetitivePressureContext`

```text
record CompetitivePressureContext {
  float championshipStakesSignal;
  float teammateComparisonPressureSignal;
  float positionThreatSignal;
  float startOrRestartIntensitySignal;
  float wetUncertaintyCarrySignal;
  float issueSeveritySignal;
}
```

---

## Signal aggregation layer

The mental subsystem should consume normalized signals rather than direct state writes from upstream systems.

## `MentalTransitionSignalSet`

```text
record MentalTransitionSignalSet {
  float confidencePositiveSignal;
  float confidenceNegativeSignal;
  float moralePositiveSignal;
  float moraleNegativeSignal;
  float pressureIncreaseSignal;
  float pressureReliefSignal;
  float recoveryOpportunitySignal;
  float cooperationStrainSignal;
  float cooperationSupportSignal;
}
```

### Signal philosophy

The mental subsystem should first normalize all incoming evidence into this small common packet, then apply transition rules.

This keeps:
- wet hooks
- racecraft hooks
- result summaries
- interaction summaries
- instruction reactions

from each inventing separate direct mutation logic.

---

## Canonical output contract

## `MentalStateTransitionOutput`

```text
record MentalStateTransitionOutput {
  DriverDynamicState updatedDynamicState;
  DriverRelationshipState updatedRelationshipState;

  MentalRuntimeInfluenceOutputs runtimeInfluenceOutputs;
  CooperationAndObedienceOutputs cooperationAndObedienceOutputs;

  MentalTransitionAuditRecord auditRecord;
}
```

### Output philosophy

The mental subsystem returns:
- updated hidden temporary state
- runtime influence outputs that downstream systems may consume in the current orchestration pass where relevant
- relationship-derived cooperation outputs
- an audit/debug packet for validation and telemetry

It does **not** return public UI text or player-facing interpretation.

---

## Runtime influence outputs

## `MentalRuntimeInfluenceOutputs`

```text
record MentalRuntimeInfluenceOutputs {
  float deliveryRealizationFactor;
  float adaptationTrustFactor;
  float mistakeEscalationModifier;
  float riskCompressionFactor;
  float pressureExecutionModifier;
  float recoveryMomentumFactor;
}
```

### Field meaning

#### `deliveryRealizationFactor`
Normalized multiplier on how cleanly current capability is realized.

Usage intent:
- lower when confidence is shaken or pressure is overflowing
- can remain neutral or slightly positive when pressure is optimal for focus

#### `adaptationTrustFactor`
Normalized modifier for how confidently the driver commits to adapting to current conditions.

Relevant especially for:
- wet adaptation
- car-balance adaptation
- restart or issue-management re-anchoring

#### `mistakeEscalationModifier`
Normalized modifier on whether small disruptions stay small or compound into larger losses.

#### `riskCompressionFactor`
Normalized modifier on whether the driver narrows their attack window under mental load.

Relevant for:
- attack willingness
- defense assertiveness
- restart aggression

#### `pressureExecutionModifier`
Normalized representation of how current pressure state is affecting execution under stress.

#### `recoveryMomentumFactor`
Normalized representation of how ready the driver is to stabilize after prior negative events.

### Architectural rule

These outputs are helper products for runtime use.

They must be folded into shared driver outputs or racecraft evaluation, not treated as a separate standalone pace subsystem.

---

## Cooperation and obedience outputs

## `CooperationAndObedienceOutputs`

```text
record CooperationAndObedienceOutputs {
  float instructionAcceptanceFactor;
  float communicationEfficiencyFactor;
  float teamSupportReceptionFactor;
  float teammateCooperationFactor;
  float obedienceUnderStressFactor;
}
```

### Derivation philosophy

These are derived from:
- cooperation-related profile truth
- current morale/confidence/pressure state where relevant
- directional relationship records

They are runtime realizations, not stored headline stats.

### Use cases

- strategy instruction compliance
- likelihood of clean cooperation with engineer process
- sensitivity to team-order friction
- teammate working relationship interpretation
- whether stress causes instruction rejection or disciplined compliance

---

## Relationship delta signals

The mental subsystem should apply relationship changes through a normalized delta packet rather than bespoke per-channel writes.

## `RelationshipDeltaSignal`

```text
record RelationshipDeltaSignal {
  RelationshipTargetKey targetKey;
  float trustDeltaSignal;
  float respectDeltaSignal;
  float communicationQualityDeltaSignal;
  float obedienceAlignmentDeltaSignal;
  float resentmentDeltaSignal;
  float supportFeelingDeltaSignal;
  float stabilityDeltaSignal;
}
```

### Why normalized deltas

This keeps relationship mutation:
- auditable
- channel-specific
- bounded
- easy to tune without changing the ownership model

---

## Update cadence

The mental subsystem operates on multiple cadences.

### `PER_MINISECTOR_SAMPLE`
Allowed actions:
- accumulate immediate stress/support evidence
- apply bounded transient pressure/confidence micro-signals
- generate runtime influence outputs for the current active context if orchestration requires them

Not allowed:
- large morale swings
- large relationship swings
- noisy full-state thrashing on every corner

### `PER_LAP`
Allowed actions:
- commit lap-level confidence and pressure updates
- resolve rhythm/adaptation evidence
- apply bounded form changes if modeled
- decay some transient shock/pressure spikes

### `PER_EVENT`
Allowed actions:
- apply racecraft event shocks or relief
- apply issue-management stress changes
- apply instruction-compliance relationship deltas
- apply major-error write-backs

### `PER_SESSION`
Allowed actions:
- session result vs expectation adjustments
- morale movement
- broader confidence movement
- engineer/team relationship changes from meaningful session interaction
- teammate comparison effects

### `PER_WEEKEND`
Allowed actions:
- carryover and decay rules
- larger morale settling
- role security interpretation if modeled
- relationship stabilization / resentment carryover / support carryover

---

## Canonical transition rules

## Confidence update rules

Confidence should respond primarily to:
- execution cleanliness
- adaptation success
- major mistakes
- repeated small mistakes
- current familiarity quality
- recent pressure interaction

### Locked behavior rules

1. Confidence may fall quickly after a major mistake.
2. Confidence should recover more slowly than it collapses unless strong recovery profile truth exists.
3. Repeated clean execution should matter even without headline results.
4. Low familiarity should make confidence more fragile early in a context.
5. Successful adaptation in difficult conditions should restore confidence.
6. Confidence changes should usually be bounded and committed at lap/event/session cadences rather than fully rewritten every minisector.

## Morale update rules

Morale should respond primarily to:
- result vs expectation over broader windows
- team support / fairness perception
- role security and organizational confidence if modeled
- repeated frustration or undervaluation
- successful weekends / recovery arcs

### Locked behavior rules

1. Morale should move more slowly than confidence.
2. Single corners should not meaningfully move morale.
3. Session and weekend outcomes are the main drivers of morale movement.
4. Team support and fairness should matter materially.
5. Morale should influence psychological baseline and willingness, not instantly override corner-specific execution by itself.

## Pressure update rules

Pressure should respond primarily to:
- championship or result stakes
- direct battle intensity
- wet uncertainty / visibility burden
- issue-management burden
- recent error burden
- position threat and restart intensity

### Locked behavior rules

1. Pressure may spike quickly.
2. Pressure must decay through bounded rules rather than instantly disappearing.
3. Moderate pressure may help focus for some profiles.
4. Overflow pressure should reduce realization and increase escalation risk.
5. Pressure spikes caused by wet uncertainty or racecraft events should route through signal packets, not direct external writes.

## Resilience and recovery handling

Recovery handling is the system that prevents the model from becoming a one-way spiral.

### Locked behavior rules

1. Negative shocks must not become permanent by default.
2. Recovery uses both profile truth and current context.
3. Clean laps, regained rhythm, supportive interactions, and adaptation success should all contribute to recovery opportunity.
4. Recent shock should decay over time if no new destabilizing events occur.
5. Recovery should be weaker when pressure remains continuously high.

## Relationship update rules

### Engineer relationship
Should respond primarily to:
- clarity/usefulness of instructions
- whether feedback was validated
- whether strategy calls made sense from the driver's perspective
- whether the driver felt supported after errors/issues

### Team / organization relationship
Should respond primarily to:
- fairness perception
- role security
- strategic trust
- support vs blame environment

### Teammate relationship
Should respond primarily to:
- on-track fairness
- cooperation/conflict incidents
- comparative treatment by the team
- repeated respect/support or disrespect/favoritism patterns

### Locked behavior rules

1. Relationship shifts should happen on meaningful interactions, not every trivial sample.
2. Resentment may accumulate differently from trust loss and may decay more slowly.
3. Obedience alignment is not identical to trust.
4. Support feeling should influence morale and cooperation.
5. Relationship channels must stay directional.

---

## Runtime influence semantics

The mental subsystem must define how current temporary state affects runtime realization.

### Delivery
Affected primarily by:
- confidence
- pressure state
- recovery momentum after recent shocks

Expected effects:
- lower confidence can cause hesitation or undercommitment
- overflow pressure can reduce clean repeatability
- stabilized confidence can improve consistency even without changing core talent

### Adaptation
Affected primarily by:
- confidence
- familiarity
- adaptation success/recovery momentum
- wet uncertainty burden

Expected effects:
- shaken confidence reduces willingness to trust changing references
- successful adaptation can build local trust in the conditions

### Racecraft under pressure
Affected primarily by:
- pressure state
- confidence state
- risk compression behavior
- cooperation/obedience outputs when strategy or team orders matter

Expected effects:
- attack/defense windows may narrow under overload pressure
- confidence collapse may increase failed commitment or overly passive decisions
- optimal pressure may sharpen certain profiles

### Cooperation and obedience
Affected primarily by:
- cooperation-related profile truth
- morale and support feeling
- driver -> engineer trust / communication quality
- perceived fairness of instructions
- resentment / obedience alignment

Expected effects:
- clean, trusted communication improves execution of instructions
- unfair or badly timed instructions reduce acceptance
- stress may either increase disciplined compliance or trigger rejection depending on profile + relationship truth

---

## Update order inside the mental subsystem

Canonical internal order for a mental transition pass:

1. Read current `DriverDynamicState`, `DriverRelationshipState`, and relevant profile truth.
2. Normalize all upstream evidence into `MentalTransitionSignalSet`.
3. Apply bounded pressure increases/relief.
4. Apply confidence shock/recovery logic.
5. Apply form/rhythm updates if modeled.
6. Apply morale updates only if the current cadence permits it.
7. Derive and apply any `RelationshipDeltaSignal` records if the trigger is interaction-capable.
8. Apply decay/recovery rules.
9. Produce `MentalRuntimeInfluenceOutputs` and `CooperationAndObedienceOutputs` from the updated state.
10. Return updated state + audit record.

---

## Cross-session and cross-weekend carryover rules

### Confidence carryover
- confidence should partially carry across sessions/weekends
- acute shock should decay faster than baseline confidence changes
- strong recovery traits should accelerate reset toward stable baseline

### Morale carryover
- morale should carry strongly across weekends
- morale should not fully reset after one neutral session

### Pressure carryover
- acute pressure spike should decay faster than morale
- some pressure baseline may carry when championship stakes or role-security concerns persist

### Relationship carryover
- relationship state should carry strongly across weekends and season flow
- resentment and trust damage should not instantly disappear
- positive support history should also persist

### Form carryover
- form may carry lightly across sessions within a weekend
- whether it carries across weekends is optional and should be configurable

---

## Interaction with other subsystems

### Driver derivation pass

The driver derivation pass consumes `DriverDynamicState` and therefore already reflects current mental truth.

If orchestration requires a same-pass runtime helper packet, `MentalRuntimeInfluenceOutputs` may be folded into the derivation pass or consumed immediately afterward.

### Wet-weather layer

The wet layer emits `WetMentalHooks`.

The mental subsystem converts those hooks into:
- pressure changes
- confidence strain
- adaptation relief opportunity

The wet layer does not directly mutate mental state.

### Racecraft layer

The racecraft layer emits `RacecraftMentalHooks`.

The mental subsystem converts those hooks into:
- confidence deltas
- pressure deltas
- morale deltas where session/event scope justifies it

Racecraft does not directly own confidence/morale/pressure persistence.

### Management / instruction systems

Instruction systems emit `InstructionContext` and possibly relationship-interaction evidence.

The mental subsystem owns:
- compliance interpretation
- relationship delta write-backs
- cooperation/obedience runtime outputs

### Observability/reporting

The mental subsystem owns hidden truth only.

Player-facing reports about confidence, morale, or relationship climate belong to the observability/reporting layer.

---

## Persistence / save-data implications

Persist across save/load:
- `DriverDynamicState`
- `DriverRelationshipState`
- any bounded shock/trend fields needed for continuity

Do **not** persist as authoritative truth:
- `MentalTransitionSignalSet`
- `MentalRuntimeInfluenceOutputs`
- `CooperationAndObedienceOutputs`
- one-pass audit/debug packets

Optional debug persistence for development only:
- transition audit logs
- event-local relationship delta traces

---

## Tuning hooks

Examples of tuneable categories that should remain data/config driven where possible:
- confidence shock vs recovery asymmetry
- morale movement rates
- pressure spike and decay rates
- profile-specific optimal-pressure curves
- adaptation-success reward curves
- relationship channel sensitivity weights
- resentment decay vs trust repair rates
- instruction fairness impact weights
- cross-weekend carryover and reset factors

Architecture should remain fixed even if these values are tuned later.

---

## Open questions

1. Should `FormState` be kept in the MVP mental layer or deferred to a later refinement pass?
2. Should relationship updates for driver -> team be modeled through one abstract actor initially, or split immediately into team principal / race engineer / performance group channels?
3. Should `MentalRuntimeInfluenceOutputs` be materialized as a first-class packet in code, or folded directly into the driver derivation pass for MVP simplicity?
4. Should some instruction-compliance behavior live only in management systems for MVP, while this spec still defines the long-term ownership boundary?
5. Should teammate relationship be allowed to affect pure racecraft aggression directly in MVP, or only indirectly through pressure/morale/cooperation?

---

## Validation cases

### 1. Confidence collapse after major mistake

Given:
- moderate prior confidence
- major mistake shock
- weak recovery profile

Expect:
- `confidenceLevel` drops noticeably
- `recentConfidenceShock` increases
- `deliveryRealizationFactor` and `adaptationTrustFactor` worsen
- permanent driver talent does not change

### 2. Confidence rebuild through clean adaptation

Given:
- low recent confidence
- several clean laps
- positive `adaptationSuccessSignal`
- decent recovery profile

Expect:
- confidence improves gradually, not instantly
- `recoveryMomentumFactor` improves
- pressure does not remain artificially stuck high

### 3. Pressure overload in wet restart

Given:
- high `startOrRestartIntensitySignal`
- strong wet uncertainty hooks
- prior error burden already elevated

Expect:
- `pressureSpike` rises sharply
- `riskCompressionFactor` narrows
- `mistakeEscalationModifier` worsens
- morale does not swing wildly from this single sample alone

### 4. Morale change only on meaningful cadence

Given:
- one messy corner but otherwise neutral session

Expect:
- confidence/pressure may move
- morale remains effectively unchanged

### 5. Engineer trust improves after good support

Given:
- relationship interaction with strong support and communication success
- useful instruction outcome

Expect:
- driver -> engineer `trust`, `communicationQuality`, and `supportFeeling` improve
- `instructionAcceptanceFactor` improves
- changes are directional, not automatically mirrored

### 6. Unfair team order damages obedience alignment

Given:
- instruction issued with low perceived fairness
- compliance friction

Expect:
- `obedienceAlignment` worsens
- resentment may increase
- this does not require trust to fall by the exact same amount

### 7. Cross-weekend continuity

Given:
- poor weekend followed by neutral free practice next weekend

Expect:
- morale and relationship effects persist meaningfully
- acute pressure spike decays more than morale damage
- confidence partially resets but does not fully forget prior trajectory

### 8. No permanent stat mutation

Given:
- severe mental collapse case

Expect:
- permanent talent truth remains unchanged
- only temporary mental/relationship state changes
- runtime output changes come from those temporary states

### 9. Signals are not direct state writes

Given:
- wet and racecraft layers emit hook packets

Expect:
- those layers do not directly mutate confidence/morale/pressure/relationship truth
- the mental subsystem converts them through canonical transition rules

### 10. Relationship channel separation

Given:
- team support improves but teammate conflict worsens

Expect:
- driver -> team relationship may improve
- driver -> teammate relationship may worsen
- the system does not collapse both into one generic “team mood” variable

---

## Implementation summary

The mental layer should be implemented as a **multi-cadence state-transition system** that:
- reads stable mental/personality descriptors from `DriverProfileTruth`
- owns temporary mental and directional relationship state transitions
- consumes normalized hooks from wet/racecraft/management/result systems
- writes back updated hidden truth
- emits reusable runtime influence outputs for delivery, adaptation, pressure handling, and cooperation

Its core job is continuity: turning events and context into a believable evolving driver state without contaminating permanent talent or introducing parallel headline stats.
