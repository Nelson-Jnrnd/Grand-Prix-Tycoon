# Step 8 Simulation Bridge Specification

## Purpose

This document defines the Step 8 simulation bridge after the first bridge/resolver implementation pass.

It locks:

* the concrete authored track-layout source of truth
* how layout geometry and distance-based minisectors feed the bridge
* the required runtime lookup boundary for resolving layouts
* the migration path from the current code-embedded archetype profiles

This remains a feature specification, not a line-by-line implementation document.

---

## Status

**Design status:** Locked for the next dataset/tool pass

**Implementation status:** Bridge/resolver foundation implemented; authored layout dataset and loader still planned

---

## Current Bridge Context

The current runtime already has:

* `RaceWeekendSimulationContext`
* `TrackDemandProfile`
* `MinisectorDefinition`
* `SeriesSimulationProfile`
* `RaceWeekendSimulationBridge`
* `TrackDemandProfileProvider` as the temporary code-embedded source

That current path is acceptable as a bridge-stage implementation, but it is no longer the long-term Step 8 track source of truth.

The next Step 8 dataset pass must move to:

* authored JSON layout documents
* canonical layout identity tied to the historical track catalog
* distance-based minisectors defined over explicit geometry

---

## Design Goals

### Primary goals

* keep the current bridge contract shape usable
* replace archetype-only track profiles with authored layout-backed data
* support both simulation semantics and minimap projection from one canonical layout document
* keep authored minisector meaning as the simulation source of truth
* keep the runtime derivation deterministic, testable, and easy to validate

### Non-goals

This spec does not define:

* the full driver model
* pit strategy
* weather
* safety cars
* full tire thermals
* the player-facing minimap UI

Those remain downstream Step 8 follow-up work.

---

## Bridge Position in the Pipeline

The intended runtime flow is:

```text
Calendar Trigger
    ->
RaceWeekendService
    ->
RaceWeekendSimulationContextFactory
    ->
Track Layout Resolver
    ->
Simulation Bridge
    ->
AdvancedRaceWeekendResolver
    ->
Rules Engine
    ->
Official Result
    ->
Championship / Finance / Progression
```

The layout resolver and authored track loader sit inside the Step 8 simulation path, not inside UI code and not inside the rules engine.

---

## Runtime Contract Changes Required

The authored layout dataset cannot be resolved cleanly from track names alone.

The planned runtime boundary therefore changes as follows:

### `RaceWeekendContext`

`RaceWeekendContext` must carry `TrackId` in addition to the current race and naming fields.

Required direction:

* preserve the existing `RaceName`, `TrackName`, `Country`, and `Locality` fields for display and temporary compatibility
* add `int? TrackId`
* populate it from `CalendarItem.TrackId`

This is a planned contract change, not yet the current code shape.

### Track profile resolution

The current `ITrackDemandProfileProvider` path should evolve into a layout-backed resolver that:

1. resolves the canonical authored layout by `TrackId`
2. applies a default `VariantSlug` for the event when no explicit layout override exists yet
3. falls back to name-based matching only as a temporary compatibility path
4. derives the bridge-facing `TrackDemandProfile` from the authored JSON document

### Migration rule

The existing code-embedded archetype profiles remain an explicit fallback only until authored layouts exist for the active track set.

They are no longer the intended long-term track source of truth.

---

## Authored Track Source of Truth

The Step 8 track dataset is one authored JSON document per canonical layout.

### Storage location

First-pass runtime content location:

```text
GrandPrixTycoon.App/Resources/Raw/data/tracks/layouts/*.json
```

### File naming

Each file should use:

```text
{TrackId}-{VariantSlug}.json
```

Example:

```text
7-gp.json
```

### Canonical layout identity

The authored layout is keyed by:

* `TrackId`
* `VariantSlug`

`VariantSlug` is a stable lowercase kebab-case identifier for the layout variant, for example:

* `gp`
* `short`
* `oval`
* `historic`

### `LayoutId`

`LayoutId` is a stable composite string derived from those keys:

```text
{TrackId}-{VariantSlug}
```

Example:

```text
7-gp
```

`LayoutId` exists for authored-content identity and tooling, but `TrackId + VariantSlug` remains the canonical logical key.

---

## Concrete Authored Document Contract

Each authored layout document must use one concrete contract.

### Top-level fields

Required:

* `SchemaVersion`
* `LayoutId`
* `TrackId`
* `VariantSlug`
* `TrackName`
* `VariantName`
* `LapLengthMeters`
* `StartFinishDistanceMeters`
* `Geometry`
* `Minisectors`

Optional:

* `Country`
* `Locality`
* `Markers`
* `AuthoringMetadata`

### Concrete model

```csharp
public sealed record AuthoredTrackLayoutDocument(
    int SchemaVersion,
    string LayoutId,
    int TrackId,
    string VariantSlug,
    string TrackName,
    string VariantName,
    string? Country,
    string? Locality,
    double LapLengthMeters,
    double StartFinishDistanceMeters,
    TrackLayoutGeometryDocument Geometry,
    IReadOnlyList<TrackMinisectorDocument> Minisectors,
    IReadOnlyList<TrackMarkerDocument>? Markers,
    TrackAuthoringMetadataDocument? AuthoringMetadata);

public sealed record TrackLayoutGeometryDocument(
    string CoordinateSpace,
    bool IsClosedLoop,
    IReadOnlyList<TrackPointDocument> Points);

public sealed record TrackPointDocument(
    int Sequence,
    double X,
    double Y,
    double DistanceMeters);

public sealed record TrackMinisectorDocument(
    int Sequence,
    string Label,
    double StartDistanceMeters,
    double EndDistanceMeters,
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    double TireStress,
    double ReliabilityStress,
    double EnergyRelevance,
    string? Notes);

public sealed record TrackMarkerDocument(
    int Sequence,
    string Label,
    string MarkerType,
    double DistanceMeters);

public sealed record TrackAuthoringMetadataDocument(
    string? Source,
    string? Notes,
    string? Author,
    DateTimeOffset? UpdatedAtUtc);
```

### Concrete field rules

`SchemaVersion`
* integer
* first locked version is `1`

`CoordinateSpace`
* must be `Normalized2D` in v1

`Normalized2D`
* `X` and `Y` values are normalized preview-space coordinates
* valid range is `0.0` to `1.0` inclusive
* they are for geometry rendering and position projection, not world-scale meters

`LapLengthMeters`
* authoritative lap length for minisector distance coverage

`StartFinishDistanceMeters`
* authoritative lap-distance origin for projection and layout tools
* v1 default is typically `0`, but the field remains explicit

`Markers`
* optional in v1
* non-authoritative helper annotations only

`AuthoringMetadata`
* optional in v1
* never used as simulation source data

---

## Geometry Layer

The geometry layer exists for:

* minimap rendering
* lap-progress projection
* visual validation during authoring

It does not replace authored minisector semantics as the simulation source of truth.

### Geometry rules

* points are ordered by `Sequence`
* the first point must have `DistanceMeters = 0`
* point distances must be strictly increasing
* the last point distance must match `LapLengthMeters` within the allowed validation tolerance
* `IsClosedLoop` must be `true` for race layouts in v1

### Projection rule

Runtime minimap projection later maps entrant lap distance to the geometry polyline using `DistanceMeters`.

Cars are therefore tracked in simulation by lap progress or lap distance, not by stored UI coordinates.

---

## Minisector Layer

The minisector layer is the simulation-facing authored interpretation of the lap.

### Required minisector fields

* `Sequence`
* `Label`
* `StartDistanceMeters`
* `EndDistanceMeters`
* `Phase`
* `SpeedClass`
* `TireStress`
* `ReliabilityStress`
* `EnergyRelevance`

### Enum semantics

`Phase`

* `Entry`
* `Apex`
* `Exit`
* `Straight`

`SpeedClass`

* `Low`
* `Medium`
* `High`

### Numeric bounds

`TireStress`
* `0.0` to `1.0`

`ReliabilityStress`
* `0.0` to `1.0`

`EnergyRelevance`
* `0.0` to `1.0`

### Source-of-truth rule

The simulation bridge consumes authored minisector meaning.

Raw geometry alone must not infer:

* final phase labels
* final speed classes
* final stress values

Human-authored minisector semantics remain authoritative in v1.

---

## Runtime Derivation Rules

The bridge-facing `TrackDemandProfile` is derived from the authored JSON.

### `MinisectorDefinition.Weight`

The weight for each runtime minisector is:

```text
(EndDistanceMeters - StartDistanceMeters) / LapLengthMeters
```

### Derived summaries

`TrackDemandSummary` values are always derived at load or validation time.

They are not persisted as authored source truth.

Derived examples include:

* low-speed share
* medium-speed share
* high-speed share
* straight-line share
* aggregate tire stress
* aggregate reliability stress

### Authoritative derivation rule

Geometry supports projection and validation.
Authored minisectors define simulation semantics.
Derived demand summaries support the runtime bridge and validation output.

This order must not be inverted.

---

## Example Authored JSON Shape

```json
{
  "schemaVersion": 1,
  "layoutId": "7-gp",
  "trackId": 7,
  "variantSlug": "gp",
  "trackName": "Monza",
  "variantName": "Grand Prix",
  "country": "Italy",
  "locality": "Monza",
  "lapLengthMeters": 5793.0,
  "startFinishDistanceMeters": 0.0,
  "geometry": {
    "coordinateSpace": "Normalized2D",
    "isClosedLoop": true,
    "points": [
      { "sequence": 1, "x": 0.91, "y": 0.48, "distanceMeters": 0.0 },
      { "sequence": 2, "x": 0.88, "y": 0.55, "distanceMeters": 142.0 }
    ]
  },
  "minisectors": [
    {
      "sequence": 1,
      "label": "Start Straight",
      "startDistanceMeters": 0.0,
      "endDistanceMeters": 412.0,
      "phase": "Straight",
      "speedClass": "High",
      "tireStress": 0.10,
      "reliabilityStress": 0.22,
      "energyRelevance": 0.35,
      "notes": "Heavy tow and deployment relevance."
    }
  ],
  "markers": [
    {
      "sequence": 1,
      "label": "T1",
      "markerType": "Corner",
      "distanceMeters": 412.0
    }
  ]
}
```

---

## Validation Rules

### Hard validation failures

The authored file must fail validation when:

* `TrackId` is missing
* `TrackId` does not resolve in the historical track catalog
* `VariantSlug` is missing, empty, or not stable lowercase kebab-case
* `LayoutId` does not equal `{TrackId}-{VariantSlug}`
* there are fewer than 2 geometry points
* the first point does not start at `0`
* point distances are not strictly increasing
* the final point distance differs from `LapLengthMeters` by more than `1.0` meter
* a minisector starts at or after its end
* minisectors overlap
* minisectors are not contiguous
* minisectors do not cover the intended lap range from `0` to `LapLengthMeters`
* minisector distances fall outside `[0, LapLengthMeters]`
* stress or relevance fields fall outside `0.0` to `1.0`
* an unknown enum value is present
* `CoordinateSpace` is not `Normalized2D`
* geometry coordinates fall outside `0.0` to `1.0`

### Warnings, not hard failures

The loader/tool should warn when:

* a minisector is shorter than `25` meters or `0.5%` of the lap, whichever is larger
* an unlabeled minisector exceeds `18%` of lap length
* four or more consecutive minisectors use identical `Phase` and `SpeedClass`
* the authored layout contains no straight minisectors
* more than `80%` of lap distance falls into one speed class

Warnings are review prompts only. They do not invalidate the file.

---

## Acceptance Scenarios

Implementation and validation should cover the following:

* load one authored layout JSON and derive the same bridge-facing `TrackDemandProfile` every time
* project sample lap distances to geometry positions at `0%`, `25%`, `50%`, `75%`, and `100%`
* reject layouts with minisector gaps, overlaps, or out-of-range distances
* reject layouts whose `TrackId` does not exist in the historical track catalog
* confirm multiple layout variants can exist for one `TrackId` through different `VariantSlug` values
* confirm the current archetype fallback remains available only when no authored layout exists

---

## Migration Sequence

### Phase 1

* add authored JSON model and loader
* extend `RaceWeekendContext` with `TrackId`
* add layout lookup by `TrackId + VariantSlug`
* derive `TrackDemandProfile` from authored layouts

### Phase 2

* add first approved authored layouts
* use authored layouts for those events
* leave the old archetype provider as fallback only

### Phase 3

* expand coverage until the code-embedded archetype provider is no longer needed for supported series

---

## Summary

Step 8 now has one locked track source-of-truth model:

* one authored JSON document per canonical layout
* canonical identity keyed by `TrackId + VariantSlug`
* normalized centerline geometry for minimap projection
* ordered distance-based minisectors for simulation meaning
* runtime-derived `TrackDemandProfile` summaries, never promoted to authored truth

The current code-embedded archetype profiles remain only as a temporary bridge-stage fallback until authored layouts cover the active track set.
