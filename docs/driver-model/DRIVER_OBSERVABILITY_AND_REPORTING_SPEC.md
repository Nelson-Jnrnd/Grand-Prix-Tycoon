# Driver Observability and Reporting Spec

## Purpose

Define the canonical boundary between **hidden simulation truth**, **player belief**, **evidence acquisition**, and **player-facing reporting** for the driver-model implementation stack.

This document exists to prevent a common implementation failure mode: simulation code, UI code, scouting systems, and session-reporting systems all reading hidden truth directly and exposing an unrealistically perfect, low-friction understanding of a driver's real qualities.

It locks:
- what the simulation knows internally as hidden truth
- what the player may know, estimate, infer, or remain uncertain about
- how evidence is generated from scouting, simulator work, testing, practice, qualifying, and race weekends
- how evidence updates player belief without rewriting hidden truth
- how confidence/uncertainty must be represented in reports
- which reporting layers are allowed to describe hidden truth only indirectly
- how observability state is persisted and versioned independently from the underlying driver truth

It is the authoritative reference for deciding:
- whether a piece of information belongs to hidden truth or player belief
- whether a system may expose a value directly or must expose an estimate
- whether a report may state a conclusion or only provide suggestive evidence
- how imperfect knowledge accumulates over time without collapsing into omniscience

---

## Scope

This document locks:
- observability architecture across the driver-model bundle
- the canonical separation between hidden truth, runtime truth, player belief, and report output
- evidence-generation categories and their allowed targets
- belief-update rules and authoritative ownership boundaries
- report-generation inputs and output semantics
- uncertainty handling for player-facing scouting/testing/session reports
- persistence rules for observability state
- anti-drift guardrails preventing direct truth leakage

---

## Non-scope

This document does **not** lock:
- final UI layout or presentation style
- exact text strings for all report messages
- exact balancing of scouting speed, staff effectiveness, or report verbosity
- economy tuning for scouting budgets, simulator allocation, or staffing cost
- exact statistical formula calibration for evidence strength
- broader team-management UI unrelated to driver observability
- animation, dashboard, inbox, or menu presentation implementation

Those belong to UI, economy, tuning, and broader productization work.

---

## Dependencies

This document depends on:
- `DRIVER_SIMULATION_CONTRACT.md`
- `DRIVER_MODEL_STATE_OWNERSHIP_SPEC.md`
- `TIRE_MODEL_V2_IMPLEMENTATION_SPEC.md`
- `DRIVER_DERIVED_OUTPUTS_SPEC.md`
- `WET_WEATHER_BEHAVIOR_IMPLEMENTATION_SPEC.md`
- `RACECRAFT_EVENT_RESOLUTION_SPEC.md`
- `MENTAL_STATE_TRANSITIONS_SPEC.md`
- `DRIVER_SIMULATION_UPDATE_ORDER_SPEC.md`
- `DRIVER_MODEL_TUNING_BOUNDARIES.md`

This document is upstream of:
- `DRIVER_MODEL_VALIDATION_PLAN.md`
- future scouting, simulator, staff-analysis, and UI/reporting specs

---

## Design intent

The project’s driver model is intentionally built on two parallel realities:

1. **Hidden simulation reality**
   - the real driver profile
   - the real temporary mental state
   - the real relationship state
   - the real runtime outputs the lap model consumes

2. **Player-accessible interpreted reality**
   - what the team has seen
   - what the team has measured
   - how trustworthy the evidence is
   - what the team currently believes
   - what the player is told in reports

This distinction is a core design pillar.
The player should not see abstract hidden truth as if they were looking at source code.
The player should instead work with:
- scouting impressions
- engineering feedback
- simulator findings
- practice/race evidence
- partial certainty
- occasionally misleading or low-confidence conclusions

The observability system therefore does **not** own driver truth.
It owns the **belief model** layered on top of truth.

The primary design rule is:

> The sim may be precise internally, but the player experience must remain evidence-based, approximate, and confidence-limited.

---

## Canonical principles

### 1. Hidden truth and player belief are different state domains

The driver’s real abilities, mental profile, temporary state, and directional relationships remain in hidden simulation state.

The player never directly owns or reads those values.

The player-facing side instead owns:
- observed evidence
- inferred estimates
- uncertainty bands
- confidence ratings
- stale or fresh evidence timestamps
- source provenance for why a conclusion exists

### 2. Reports are derived from belief, not from truth

A player-facing report must be generated from the observability layer.

It must not read hidden driver truth directly for convenience.

Acceptable flow:
- hidden truth produces behavior
- behavior generates observable evidence
- evidence updates belief
- belief generates report

Forbidden flow:
- hidden truth → direct UI display of real values disguised as a report

### 3. Evidence is source-specific

Not all activities reveal the same things.

Examples:
- simulator work is stronger for setup adaptation, repeatability, and technical fit than for racecraft under live pressure
- practice sessions are stronger for local pace adaptation and tire usage than for overtaking behavior
- race weekends are stronger for pressure handling, starts, traffic, and mistake exposure under stress
- staff scouting may generate broad impressions but with lower precision and possible bias

Evidence acquisition must therefore remain categorized by source.

### 4. Belief quality is multi-dimensional

The system must distinguish at least:
- **estimate value**: what the team currently thinks is true
- **confidence level**: how sure the team is
- **evidence freshness**: how recent and relevant the evidence is
- **evidence breadth**: how many contexts have been observed
- **source provenance**: why the team thinks this

A strong estimate with stale evidence is not the same as a strong estimate with fresh evidence.

### 5. Not every hidden truth needs a first-order visible stat

The game philosophy is still:
- small stored truth
- rich derived behavior
- imperfect observability

Therefore the reporting layer must avoid turning every internal concept into a visible headline rating.

Some hidden truths may only be exposed through:
- textual trends
- comparative language
- confidence-tagged impressions
- engineer notes
- session debrief patterns
- scouting comments

### 6. Observability is cumulative but not omniscient

Repeated evidence should improve belief quality.
But accumulation should not automatically create perfect certainty in every context.

Context matters.
Examples:
- strong dry-session evidence should not instantly create high certainty about wet behavior
- simulator evidence should not fully reveal pressure collapse behavior
- one eventful race should not perfectly reveal stable long-run repeatability

### 7. Belief may be wrong without the system being broken

Imperfect conclusions are allowed and desirable when:
- evidence is sparse
- evidence is noisy
- observed contexts are narrow
- staff quality is weak
- the signal is partially confounded by car/setup/weather context

The observability layer may therefore hold incorrect estimates.
That is not a bug if the evidence path justifies it.

---

## Canonical layer split

### Hidden-truth layer

Owned elsewhere, not here:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverRelationshipState`
- runtime shared derived outputs
- wet-adjusted runtime outputs
- tire truth and tire runtime outputs
- racecraft event results
- mental transition results

### Observability layer

Owned here:
- what evidence exists
- what belief the player/team currently holds
- how certain that belief is
- what reports can be generated from that belief
- what has been revealed enough to be shown in structured or textual form

### Player-facing output layer

Derived here from observability state:
- scouting report cards
- engineering notes
- session debrief summaries
- trend warnings
- confidence-tagged estimates
- relationship/mental-state readouts when sufficiently supported

---

## Owned state

The observability subsystem owns the following canonical state containers.

### 1. `DriverObservabilityState`

Root container for all player-knowledge state related to one driver from the perspective of one player-controlled organization.

**Ownership rules**
- owned by the observability subsystem
- persisted across saves
- never authoritative for hidden simulation truth
- may be reset, decayed, or partially invalidated by contextual change rules without touching hidden truth

**Required fields**
- `driverId: DriverId`
- `observerOrganizationId: OrganizationId`
- `knowledgeVersion: int`
- `lastGlobalBeliefUpdateTimestamp: SimulationTimestamp`
- `lastReportGenerationTimestamp: SimulationTimestamp?`
- `beliefState: DriverBeliefState`
- `evidenceLog: DriverEvidenceLedger`
- `reportState: DriverReportingState`
- `visibilityFlags: DriverVisibilityFlags`

### 2. `DriverBeliefState`

Canonical container for all current player/team beliefs about the driver.

**Purpose**
Represents the best current inferred picture of the driver from the observer’s perspective.

**Required domains**
- profile-level estimates
- derived behavior estimates
- contextual confidence by domain
- relationship/mental impressions where unlocked
- contextual familiarity impressions where relevant

**Required fields**
- `profileBeliefs: DriverProfileBeliefBlock`
- `behaviorBeliefs: DriverBehaviorBeliefBlock`
- `mentalBeliefs: DriverMentalBeliefBlock`
- `relationshipBeliefs: DriverRelationshipBeliefBlock`
- `contextBeliefs: DriverContextBeliefBlock`
- `overallKnowledgeRating: float [0.0..1.0]`

### 3. `DriverEvidenceLedger`

Canonical persistent log of evidence that may feed belief updates.

**Purpose**
Stores source-tagged evidence items and aggregated counters required for future reprocessing, auditing, and provenance.

**Required fields**
- `items: list<DriverEvidenceItem>`
- `aggregateCounters: DriverEvidenceAggregateCounters`
- `lastDecayPassTimestamp: SimulationTimestamp`
- `lastAggregationPassTimestamp: SimulationTimestamp`

### 4. `DriverReportingState`

Persistent reporting-oriented state for history, suppression, and stale/novel report logic.

**Required fields**
- `lastDeliveredReportHashes: list<ReportHash>`
- `lastKnownNarrativeSummaries: map<ReportTopic, string>`
- `activeWarnings: list<DriverReportWarningFlag>`
- `unreadInsightFlags: list<DriverInsightFlag>`

### 5. `DriverVisibilityFlags`

Boolean or enum gates indicating whether certain report surfaces are currently allowed.

**Examples**
- `canShowTechnicalFitSection`
- `canShowPressureSection`
- `canShowWetConfidenceSection`
- `canShowRelationshipSection`
- `canShowTrendComparisonSection`
- `canShowNumericEstimateWidgets`

These gates are driven by evidence sufficiency, not by hidden truth convenience.

---

## Canonical belief structures

The exact internal shape may evolve, but the following semantic blocks are mandatory.

### `BeliefEstimate`

Canonical estimate packet for a single observable concept.

**Required fields**
- `estimatedValue: float [0.0..1.0]`
- `confidence: float [0.0..1.0]`
- `freshness: float [0.0..1.0]`
- `breadth: float [0.0..1.0]`
- `evidenceWeight: float [0.0..1.0+]`
- `lastMeaningfulUpdateTimestamp: SimulationTimestamp?`
- `primarySources: list<EvidenceSourceType>`
- `lockedForDisplay: bool`

**Semantic rules**
- `estimatedValue` is not guaranteed to match hidden truth
- `confidence` means certainty in the estimate, not performance quality
- `freshness` reflects recency and contextual relevance
- `breadth` reflects how many distinct contexts support the estimate
- `lockedForDisplay` may remain false until display thresholds are met

### `DriverProfileBeliefBlock`

Used for beliefs about profile-adjacent qualities the game chooses to expose through indirect or structured means.

**Examples**
- raw pace foundations
- repeatability / consistency impressions
- technical feedback quality impressions
- adaptation tendencies
- composure baseline impressions

Not every hidden internal primitive must have a 1:1 visible estimate here.
The game may expose only curated domains.

### `DriverBehaviorBeliefBlock`

Used for beliefs about how the driver behaves in simulation-relevant contexts.

**Examples**
- corner entry execution tendency
- tire preservation tendency
- setup adaptation quality
- traffic handling impression
- start quality impression
- risk-taking / caution pattern

### `DriverMentalBeliefBlock`

Used for beliefs about temporary and pressure-sensitive traits as observed over time.

**Examples**
- current confidence trend
- morale trend
- pressure handling impression
- recovery/resilience impression
- tilt/fragility concern level

These are especially constrained by evidence quality and should often remain lower-confidence than stable profile beliefs.

### `DriverRelationshipBeliefBlock`

Used for directional beliefs about cooperation and fit between the driver and key actors.

**Examples**
- engineer cooperation impression
- team integration impression
- teammate tension impression
- obedience/compliance impression

### `DriverContextBeliefBlock`

Used for beliefs that are explicitly context-dependent.

**Examples**
- wet-running confidence estimate
- specific track-family familiarity impressions
- current car/team fit impression
- evolving setup familiarity impression

---

## Canonical evidence structures

### `EvidenceSourceType`

Required enum categories:
- `Scouting`
- `HistoricDataReview`
- `SimulatorProgram`
- `PrivateTest`
- `FreePractice`
- `Qualifying`
- `RaceStint`
- `StartOrRestart`
- `TrafficBattle`
- `WetSession`
- `EngineerFeedback`
- `StrategyDebrief`
- `RelationshipInteraction`
- `ContractOrTeamChange`
- `MediaOrExternalIntel`

Projects may extend this enum, but these categories define the canonical baseline.

### `DriverEvidenceItem`

Canonical evidence record.

**Required fields**
- `evidenceId: EvidenceId`
- `driverId: DriverId`
- `observerOrganizationId: OrganizationId`
- `sourceType: EvidenceSourceType`
- `timestamp: SimulationTimestamp`
- `sessionId: SessionId?`
- `weekendId: WeekendId?`
- `trackId: TrackId?`
- `weatherClass: WeatherClass?`
- `sampleContext: EvidenceSampleContext`
- `observedDomains: list<ObservableDomain>`
- `signalStrength: float [0.0..1.0+]`
- `signalDirection: float [-1.0..1.0]`
- `noiseLevel: float [0.0..1.0]`
- `reliability: float [0.0..1.0]`
- `novelty: float [0.0..1.0]`
- `sourceQualityModifier: float [0.0..1.0+]`
- `notesTagSet: list<string>`
- `provenanceSummary: string`

### `EvidenceSampleContext`

Used to avoid invalid generalization from narrow conditions.

**Required fields**
- `carCompetitivenessBand: float [0.0..1.0]`
- `setupQualityBand: float [0.0..1.0]`
- `tireConditionBand: float [0.0..1.0]`
- `pressureBand: float [0.0..1.0]`
- `trafficBand: float [0.0..1.0]`
- `wetnessBand: float [0.0..1.0]`
- `sampleLengthBand: float [0.0..1.0]`
- `comparabilityBand: float [0.0..1.0]`

### `ObservableDomain`

Canonical domain enum for evidence targeting.

Required baseline domains:
- `PaceFoundation`
- `EntryExecution`
- `ApexExecution`
- `ExitExecution`
- `Repeatability`
- `TirePreservation`
- `ConditionAdaptation`
- `BalanceTolerance`
- `WetAdjustment`
- `StartPerformance`
- `TrafficManagement`
- `DefenseBehavior`
- `OvertakeBehavior`
- `MistakeExposure`
- `PressureHandling`
- `ConfidenceTrend`
- `MoraleTrend`
- `RecoveryResponse`
- `EngineerCooperation`
- `TeamIntegration`
- `TeammateFriction`

Projects may compress, merge, or present these differently in UI, but belief/evidence logic must target explicit domains internally.

---

## Canonical report structures

### `DriverReportRequestContext`

Input packet for report generation.

**Required fields**
- `driverId: DriverId`
- `observerOrganizationId: OrganizationId`
- `reportType: DriverReportType`
- `requestedAt: SimulationTimestamp`
- `sessionContext: SessionId?`
- `weekendContext: WeekendId?`
- `verbosityLevel: ReportVerbosityLevel`
- `allowNumericWidgets: bool`
- `allowComparativeLanguage: bool`
- `minConfidenceForStrongClaims: float [0.0..1.0]`

### `DriverReportType`

Required baseline values:
- `ScoutingSummary`
- `SimulatorDebrief`
- `PracticeDebrief`
- `QualifyingDebrief`
- `RaceDebrief`
- `LongitudinalDriverReview`
- `ContractEvaluation`
- `EngineerRelationshipReview`
- `RiskAndReliabilityReview`

### `DriverReportOutput`

Canonical output packet for player-facing reporting.

**Required fields**
- `driverId: DriverId`
- `reportType: DriverReportType`
- `generatedAt: SimulationTimestamp`
- `knowledgeQuality: float [0.0..1.0]`
- `confidenceRating: float [0.0..1.0]`
- `sections: list<DriverReportSection>`
- `warnings: list<DriverReportWarningFlag>`
- `insightFlags: list<DriverInsightFlag>`
- `sourceCoverageSummary: DriverSourceCoverageSummary`
- `hiddenTruthLeakCheckPassed: bool`

### `DriverReportSection`

**Required fields**
- `topic: ReportTopic`
- `displayMode: ReportDisplayMode`
- `claimStrength: float [0.0..1.0]`
- `evidenceStrength: float [0.0..1.0]`
- `textBody: string`
- `optionalEstimate: NumericEstimateWidget?`
- `optionalComparison: ComparativeLanguageToken?`
- `sourceBadges: list<EvidenceSourceType>`

### `NumericEstimateWidget`

Optional structured widget used only when evidence sufficiency is high enough.

**Required fields**
- `displayValue: float [0.0..1.0]`
- `uncertaintyBandLow: float [0.0..1.0]`
- `uncertaintyBandHigh: float [0.0..1.0]`
- `displayConfidence: float [0.0..1.0]`

Numeric widgets are optional and must never imply more precision than the current belief justifies.

---

## Scope / non-scope by information class

### A. Information the sim may know internally but the player must never read directly

Examples:
- the exact hidden value of permanent driver primitives
- exact current mental-state truth
- exact relationship truth
- exact runtime local derived outputs used in the current minisector
- exact hidden mistake-exposure accumulator values
- exact hidden wet-adjustment modifiers before they surface behaviorally

The player may only receive belief-layer outputs derived from evidence about those truths.

### B. Information the player may see only as estimate + uncertainty

Examples:
- likely pace ceiling
- probable consistency level
- likely tire sensitivity profile
- likely pressure handling quality
- likely technical feedback usefulness
- current confidence trend impression

These should usually be belief-driven and confidence-limited.

### C. Information the player may see as narrative-only or warning-only

Examples:
- fragile under pressure
- not yet enough data in the wet
- appears difficult to settle with this engineer
- simulator data suggests strong adaptation but evidence remains narrow

These are especially appropriate when evidence is suggestive but not numerically strong.

### D. Information that may remain hidden until enough evidence exists

Examples:
- wet-specific sections
- relationship-specific sections
- pressure-collapse warnings
- numeric estimate widgets
- comparative career trend sections

Visibility is evidence-gated.

---

## Update cadence

Observability runs on multiple cadences.

### 1. Event-trigger cadence

Triggered when a meaningful evidence-producing event occurs.

Examples:
- practice run completed
- qualifying session completed
- race stint completed
- start/restart event resolved
- notable traffic battle resolved
- wet running sample added
- simulator program completed
- engineer interaction outcome recorded

At this cadence the subsystem may:
- create `DriverEvidenceItem`
- update aggregate counters
- enqueue belief recomputation for affected domains

### 2. Session-boundary cadence

Triggered at the end of a practice/qualifying/race session or dedicated simulator/test block.

At this cadence the subsystem may:
- summarize evidence across the session
- recompute affected belief blocks
- unlock report sections
- emit debrief-ready insight flags

### 3. Weekend-boundary cadence

Triggered after the event weekend closes.

At this cadence the subsystem may:
- decay stale evidence weighting
- widen or narrow uncertainty using broader context coverage
- generate longitudinal comparisons
- commit organization-level scouting knowledge summaries

### 4. Report-request cadence

Triggered whenever the game asks for a report.

At this cadence the subsystem may:
- synthesize report output from current belief state
- suppress duplicate insights already delivered
- apply formatting rules and confidence thresholds

### 5. Long-gap maintenance cadence

Triggered across time progression when a long period passes without fresh evidence.

At this cadence the subsystem may:
- reduce freshness
- reopen uncertainty in context-sensitive domains
- preserve stable conclusions more strongly than fragile conclusions

---

## Update order

The canonical observability flow is:

1. hidden simulation systems resolve behavior and outcomes
2. eligible outcomes emit evidence-candidate signals
3. observability layer validates source/context/relevance
4. canonical `DriverEvidenceItem` records are created
5. aggregate evidence counters are updated
6. affected belief domains are recomputed or marked dirty
7. visibility gates are reevaluated
8. insight flags/warnings are refreshed
9. report output is generated only on explicit request or official debrief boundaries

Important:
- belief updates occur **after** behavior exists
- observability never modifies hidden truth as part of reporting
- report generation never rewrites belief state except allowed delivery bookkeeping such as unread flags or duplicate suppression

---

## Belief update rules

### 1. Evidence updates belief; belief never writes back into hidden truth

The observability layer has no authority to modify:
- `DriverProfileTruth`
- `DriverDynamicState`
- `DriverRelationshipState`
- shared runtime outputs

It may only modify observability-owned state.

### 2. Belief updates must be domain-scoped

A wet-running sample should primarily affect:
- `WetAdjustment`
- related context beliefs
- possibly pressure beliefs if the event was pressure-relevant

It should not broadly rewrite unrelated beliefs.

### 3. Belief confidence is constrained by context coverage

Confidence may only rise strongly when evidence covers relevant contexts.

Examples:
- repeated dry race samples improve confidence for dry performance domains
- they do not alone justify high confidence in wet handling
- simulator evidence may improve technical domains more than traffic/racecraft domains

### 4. Freshness decay must reopen uncertainty where appropriate

When evidence becomes stale:
- `freshness` decreases
- confidence may decay partially, especially for volatile domains
- stable historic beliefs may decay more slowly than dynamic/mental beliefs

### 5. Confounded evidence must remain weaker

Evidence observed under strong confounders should not update beliefs as aggressively.

Examples of confounders:
- poor car competitiveness
- extreme setup mismatch
- tire collapse
- unusual weather volatility
- tiny sample size
- chaotic race events

### 6. Contradictory evidence is allowed

The system must support the coexistence of conflicting evidence.

Required behavior:
- new evidence may shift estimated value
- new evidence may reduce confidence rather than strengthen it
- reports may state uncertainty or inconsistency explicitly

### 7. Belief should support category-level unlocking before numeric precision

A domain may become visible narratively before it becomes numerically displayable.

Example:
- “Promising under braking, but evidence remains limited.”

This is often preferred over early pseudo-precision.

---

## Evidence generation rules by source

### Scouting

Typical strengths:
- broad impressions
- long-horizon baseline opinions
- rough comparisons

Typical weaknesses:
- low precision
- possible bias
- weak context control

### Simulator program

Typical strengths:
- technical adaptation
- repeatability in controlled conditions
- setup feedback usefulness
- baseline car/team fit signals

Typical weaknesses:
- weaker live-pressure evidence
- weak overtaking/traffic/start evidence

### Practice / private testing

Typical strengths:
- phase execution samples
- tire usage patterns
- adaptation to setup and track state
- controlled comparative runs when available

Typical weaknesses:
- weaker high-pressure racecraft evidence
- may suffer from narrow conditions

### Qualifying

Typical strengths:
- single-lap delivery under pressure
- limit-approach behavior
- confidence under concentrated performance demand

Typical weaknesses:
- limited traffic/racecraft sample
- narrow tire-management picture compared with race stints

### Race stints

Typical strengths:
- pressure handling
- traffic management
- tire preservation under live conditions
- adaptation over stint progression
- relationship/cooperation evidence through execution behavior

Typical weaknesses:
- stronger confounding by strategy and race incidents

### Starts / restarts / local battles

Typical strengths:
- event-specific racecraft impressions
- pressure response under rapid escalation

Typical weaknesses:
- narrow sample size
- high volatility

### Wet sessions

Typical strengths:
- context-specific wet evidence
- adaptation under degraded grip / visibility

Typical weaknesses:
- often sparse, noisy, and context-sensitive

### Relationship interactions

Typical strengths:
- directional cooperation signals
- obedience/compliance impressions
- friction/fit indications

Typical weaknesses:
- indirect relation to pure pace capability
- may be influenced by recent results and morale noise

---

## Reporting rules

### 1. Reports must be confidence-limited

A report may only make strong claims when evidence strength and confidence cross the relevant threshold.

Otherwise the report must use weaker language.

Examples of allowed progression:
- low confidence: “Too early to say.”
- medium confidence: “Signs suggest…”
- high confidence: “Consistently demonstrates…”

### 2. Reports must be provenance-aware

Whenever possible, reports should preserve source transparency.

Examples:
- “Practice data suggests…”
- “Based mostly on simulator and FP evidence…”
- “Race data remains limited in wet conditions…”

### 3. Numeric display is optional, not mandatory

Structured numeric estimates are allowed only when:
- the UI mode allows them
- the visibility gate allows them
- the confidence threshold allows them
- the uncertainty band remains meaningful

### 4. Reports may include warnings and unknowns

A good report may legitimately emphasize what is **not yet known**.

Examples:
- insufficient wet evidence
- inconsistent recent trend
- weak confidence in current pressure read
- recent data potentially distorted by setup instability

### 5. Reports must not expose hidden packet names verbatim

Internal packet names such as:
- `entryExecutionQuality`
- `stabilityExposureFactor`
- `conditionAdaptationQuality`

must not automatically surface as raw UI labels unless the product explicitly chooses a translated representation.

### 6. Reports may prefer comparisons over raw numbers

Comparative language may often be more appropriate than direct scalar display.

Examples:
- above team expectation
- one of the stronger long-run adapters in the field
- currently less settled than earlier in the season

---

## Interaction with other subsystems

### Driver truth / state ownership layer

Observability reads hidden truth only indirectly through simulation outcomes and explicitly allowed evidence pipelines.

It does not own or mutate driver truth.

### Tire model

Observability may receive evidence about tire behavior manifestations.
It must not read or expose exact axle tire truth directly as a driver-quality report.

### Wet weather layer

Observability may generate wet-specific beliefs from wet session evidence.
It must not expose the wet layer as a hidden permanent stat.

### Racecraft layer

Observability may consume racecraft event outcomes as evidence.
It must not turn racecraft into permanent stored headline stats in the truth layer.

### Mental layer

Observability may infer confidence/morale/pressure trends from outcomes, behavior, and explicit debrief hooks.
It must not read temporary mental truth directly for player display unless a separate product rule explicitly authorizes a translated, evidence-gated approximation.

### Staff / scouting / engineering systems

Future staff systems may modify:
- evidence quality
- evidence noise
- evidence speed
- unlocked report detail

They must still operate through the observability interfaces and not bypass the belief model.

---

## Persistence / save-data implications

The following must be persisted:
- `DriverObservabilityState`
- belief estimates and their confidence/freshness/breadth metadata
- enough evidence provenance to justify future reports and reprocessing
- report delivery bookkeeping required to avoid repeated spam or lost insights

The following should usually **not** be persisted verbatim if they can be regenerated cheaply:
- ephemeral report rendering fragments
- temporary UI formatting artifacts
- non-authoritative caches that mirror belief state

Save migration rules:
- hidden driver truth migrations and observability migrations must remain separable
- changing report wording should not invalidate belief save data
- changing confidence thresholds should not require rewriting hidden truth save structure

---

## Tuning hooks

The following are appropriate tuning/config targets:
- evidence source strength weights
- evidence noise weights
- freshness decay rates
- visibility thresholds for sections/widgets
- confidence thresholds for strong claims
- contradiction penalty curves
- context-coverage weighting
- stale-evidence reopening rates
- source-quality modifiers from staff/scouting systems

The following are **not** tuning hooks because they are architectural:
- hidden truth vs player belief separation
- evidence-based reporting pipeline
- observability ownership boundaries
- the rule that reports are generated from belief rather than direct truth reads
- the rule that wet/racecraft/mental remain imperfectly observable

---

## Open questions

These do not block the architecture, but they remain product/tuning questions for later passes:
- which curated belief domains should receive explicit numeric widgets versus text-only treatment
- how much external/historic data should new hires or scouted drivers begin with
- whether some organizations/series should start with better prior knowledge than others
- how verbose reports should be by default at different management difficulty levels
- whether contradictory evidence should surface as explicit “mixed signals” messaging or remain implicit in lower confidence
- how much staff quality should affect bias versus only noise/reliability
- whether agent/scout personalities can color report tone without changing the underlying belief data

---

## Validation cases

The following validation cases are mandatory.

### 1. No direct truth leak

Given a driver with known hidden truth,
when a player-facing report is generated,
then the report must be produced entirely from observability state and must not read hidden truth directly for convenience.

### 2. Sparse evidence yields uncertainty

Given only one narrow practice sample,
when a report is generated,
then the relevant belief confidence remains low and the report uses tentative language.

### 3. Repeated relevant evidence improves confidence

Given repeated high-quality evidence in the same relevant domain,
when belief updates run,
then confidence and display eligibility increase appropriately.

### 4. Dry evidence does not fully reveal wet behavior

Given large dry-session evidence but no wet sample,
when a wet report section is requested,
then the wet section remains hidden, weakly inferred, or explicitly uncertain.

### 5. Simulator evidence does not fully reveal racecraft under pressure

Given only simulator evidence,
when a racecraft/pressure review is requested,
then those sections remain low-confidence or partially locked.

### 6. Contradictory evidence can reduce confidence

Given two strong but conflicting evidence groups,
when belief recomputation occurs,
then the belief estimate may narrow less or even lose confidence instead of falsely appearing more certain.

### 7. Stale evidence reopens uncertainty

Given strong but very old evidence and no fresh updates,
when long-gap maintenance runs,
then freshness declines and volatile domains lose some confidence.

### 8. Report suppression bookkeeping works

Given a report with no materially new insight,
when another report of the same type is requested shortly after,
then duplicate spam is avoided without losing the underlying belief state.

### 9. Relationship observations remain directional

Given strong evidence that a driver works well with Engineer A but poorly with Engineer B,
when reports are generated,
then belief and reporting preserve directional specificity.

### 10. Internal packet names do not leak unfiltered

Given internal derived-output packet names,
when player-facing text is generated,
then those names are translated, abstracted, or omitted according to reporting rules.

---

## Summary rule set

The observability/reporting layer is a **belief system**, not a mirror of hidden truth.

Its contract is:
- observe behavior
- store evidence
- infer belief
- express uncertainty
- generate reports from belief
- never collapse the simulation into perfect player knowledge

That rule is essential to preserving the project’s design philosophy:
**real depth in the simulation, imperfect and evidence-based understanding for the player.**
