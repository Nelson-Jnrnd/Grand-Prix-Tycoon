# Step 8 Track Layout Desktop Tool Specification

## Purpose

This document defines the separate desktop utility used to author, preview, and validate Step 8 track layout data.

The tool exists to produce the exact JSON layout documents consumed by the runtime simulation bridge.

It is not:

* the race simulation
* a player-facing game feature
* an in-app developer-only page inside the main management game

It is a separate desktop authoring utility for building and reviewing the canonical Step 8 track dataset.

---

## Status

**Task status:** Implemented (raster review cleanup + open-scaffold boundary first pass)

**Priority:** Near-term Step 8 support task

---

## Locked Tool Direction

The first serious authoring workflow is now locked as:

* **storage:** JSON layout documents
* **host:** separate desktop utility
* **layout identity:** `TrackId + VariantSlug`
* **export:** the same JSON contract consumed by runtime code

The tool should not invent a second compiled track format in v1.

---

## Why This Tool Exists

The runtime bridge already has a first-pass `TrackDemandProfile` path, but its current source is a small code-embedded archetype set.

That is no longer sufficient because Step 8 now requires:

* canonical layout identity per historical track
* explicit centerline geometry for minimap rendering
* distance-based minisectors for simulation semantics
* validation strong enough to keep content growth safe

Pure manual JSON editing would be too slow and too error-prone.
Pure automatic segmentation would be too brittle to trust in the first serious pass.

The tool therefore exists to support a hybrid workflow:

* tool-assisted geometry handling, distance calculation, validation, and preview
* human-authored minisector meaning

---

## Scope

### In scope

* create a new layout document
* open and edit an existing layout document
* save runtime-consumable JSON layout files
* import or draw centerline geometry
* normalize geometry into `Normalized2D`
* compute and maintain cumulative lap distance in meters
* author ordered distance-based minisectors
* validate the authored file against the locked runtime schema
* preview minimap rendering and sample lap-progress projection
* preview derived bridge-facing demand summaries

### Out of scope

* full race simulation
* sporting rules
* dynamic weather
* pit strategy
* automatic semantic classification as source truth
* player-facing map polish

---

## Tool Architecture Direction

### Host model

The first implementation should be a separate desktop utility in the same repo, built for content authoring rather than runtime gameplay.

Locked expectations:

* desktop-first
* Windows is the primary first-pass target
* reuse shared serialization/validation logic where practical
* keep authoring UI and runtime gameplay UI separate

### Separation rule

The runtime game consumes authored JSON and shared validation/loader logic.

The runtime game must not depend on editor UI concerns.

The desktop tool may reuse:

* shared schema models
* validation rules
* projection helpers
* runtime derivation helpers for `TrackDemandProfile`

It must not become the place where gameplay-specific bridge formulas live.

---

## Input and Output Contract

The tool reads and writes the same authored layout documents defined in the bridge spec.

Geometry import behavior, source hierarchy, and raster track-map extraction are specified separately in:

* `docs/STEP_8_TRACK_GEOMETRY_IMPORT_SPEC.md`

### Input

* existing layout JSON files from:

```text
GrandPrixTycoon.App/Resources/Raw/data/tracks/layouts/*.json
```

* imported polyline-like geometry sources for scaffolding
* geometry scaffold JSON and CSV point-list inputs as defined by the geometry import spec
* raster track-map images processed through the assisted extraction workflow defined by the geometry import spec
* optional track-catalog metadata lookup via the existing historical track catalog

### Output

* saved JSON layout files using the locked runtime schema
* optional disposable preview/cache files if needed by the tool

### Export rule

The exported JSON is authoritative.

Any cached preview artifacts are:

* optional
* disposable
* non-authoritative

---

## Layout File Responsibilities

The tool must support editing the following authored concepts:

### Layout identity

* `TrackId`
* `VariantSlug`
* `LayoutId`
* `TrackName`
* `VariantName`
* optional `Country`
* optional `Locality`

### Geometry

* ordered points
* normalized `X` and `Y`
* cumulative `DistanceMeters`
* closed-loop flag
* `LapLengthMeters`
* `StartFinishDistanceMeters`

### Minisectors

* ordered sequence
* label
* start distance
* end distance
* `Phase`
* `SpeedClass`
* `TireStress`
* `ReliabilityStress`
* `EnergyRelevance`
* optional notes

### Optional annotations

* markers
* authoring metadata

---

## Primary Workflow

### 1. Create or open layout

The user can:

* create a new layout from `TrackId + VariantSlug`
* open an existing layout JSON
* duplicate an existing layout into a new variant

When creating a new layout:

* `TrackId` must be chosen from the historical track catalog
* `VariantSlug` must be entered as stable lowercase kebab-case
* `LayoutId` is auto-derived as `{TrackId}-{VariantSlug}`

### 2. Import or draw centerline

The tool should support at least one first-pass path for geometry scaffolding:

* import a simplified polyline or path-like file
* manually place/edit points in the geometry canvas

Imported or drawn geometry is not yet valid runtime content until normalized and distance-tagged.

### 3. Normalize geometry

The tool computes:

* `Normalized2D` point positions
* ordered point sequences
* cumulative `DistanceMeters`
* `LapLengthMeters`
* closed-loop continuity

The tool should let the user set or confirm:

* start/finish location
* variant metadata

### 4. Author minisectors

The user defines ordered minisectors over lap distance.

The tool must support:

* adding a minisector by distance range
* editing start and end boundaries
* splitting one minisector into two
* merging adjacent minisectors
* reordering only through boundary changes, not arbitrary shuffling

### 5. Assign semantics

For each minisector, the user must set:

* `Phase`
* `SpeedClass`
* `TireStress`
* `ReliabilityStress`
* `EnergyRelevance`
* `Label`

This remains a human-authored judgment task in v1.

### 6. Review validation and previews

Before save approval, the tool shows:

* schema validation results
* content warnings
* minimap preview
* highlighted minisector overlays
* derived bridge-facing demand summaries
* sample lap-progress projection markers

### 7. Save approved layout

On save, the tool writes the exact runtime JSON contract to the canonical content folder.

---

## Locked Tool UX

The first useful version of the tool should center on three views.

### 1. Geometry canvas

Shows:

* the full centerline
* point positions
* selected point or selected minisector overlay
* start/finish position
* optional markers

Supports:

* point editing
* import preview
* zoom/pan
* selected-range highlighting

### 2. Minisector timeline/editor

Shows the lap as a distance axis from `0` to `LapLengthMeters`.

Supports:

* selecting minisectors
* moving boundaries
* editing labels and semantics
* split/merge actions
* quick visibility of coverage and sequence

This timeline is the primary authoring surface for minisector ranges.

### 3. Validation and derived-summary preview

Shows:

* hard validation failures
* warnings
* derived low/medium/high-speed shares
* straight-line share
* derived tire and reliability stress
* sample projection positions at `0%`, `25%`, `50%`, `75%`, and `100%`

This view exists to help the author confirm the layout is both valid and believable.

---

## Functional Requirements

### Geometry editing/import

The tool must support:

* creating a geometry path manually
* editing point positions
* importing a simplified path source for scaffolding
* re-running normalization after edits

### Distance maintenance

The tool must:

* recalculate `DistanceMeters` whenever geometry changes
* recalculate `LapLengthMeters` whenever geometry changes
* keep point sequences contiguous

### Minisector editing

The tool must support:

* add
* edit
* split
* merge
* delete
* select from canvas or timeline

### Preview projection

The tool must project sample lap distances onto the centerline at:

* `0%`
* `25%`
* `50%`
* `75%`
* `100%`

The purpose is to validate geometry usability for future minimap work.

### Save/open behavior

The tool must:

* open an existing JSON document without rewriting field meaning
* preserve deterministic ordering on save
* write human-readable JSON suitable for git review

---

## Validation Rules

The tool must enforce the same hard validation rules as the runtime schema.

### Hard failures

* `TrackId` required and must exist in the historical track catalog
* `VariantSlug` required and lowercase kebab-case
* `LayoutId` must equal `{TrackId}-{VariantSlug}`
* at least two geometry points
* first point distance is `0`
* geometry distances strictly increase
* geometry coordinates remain within `0.0` to `1.0`
* final point distance matches `LapLengthMeters` within `1.0` meter
* minisectors are ordered, contiguous, non-overlapping, and cover `0` to `LapLengthMeters`
* minisector ranges remain within `[0, LapLengthMeters]`
* bounded stress and relevance values
* only known enum values

### Warnings

The tool should surface warnings for:

* suspiciously tiny minisectors
* overly long unlabeled ranges
* implausible semantic distribution
* repeated identical consecutive minisectors

Warnings are review prompts, not blockers.

---

## Suggested File and Save Behavior

### Canonical save path

```text
GrandPrixTycoon.App/Resources/Raw/data/tracks/layouts/{TrackId}-{VariantSlug}.json
```

### Save rules

* pretty-printed JSON
* deterministic property ordering
* deterministic ordering for points, minisectors, and markers
* newline-terminated file

### Non-authoritative outputs

If the tool needs preview-specific state, keep it outside the canonical runtime path.

Those files must never become source-of-truth content.

---

## Acceptance Scenarios

The tool is acceptable for first-pass use when it can:

* create one new layout JSON from a `TrackId`
* import or draw usable centerline geometry
* normalize that geometry into valid runtime coordinates and distances
* author a full set of distance-based minisectors
* preview minimap geometry and sample projected positions
* show derived bridge-facing demand summaries
* reject invalid files and save valid ones deterministically

---

## Recommended Delivery Milestones

### Milestone 1

* open/save canonical JSON files
* track selection and variant creation
* geometry canvas with manual point editing
* minisector grid/timeline editor
* hard validation panel

### Milestone 2

* import helpers for polyline-like geometry
* highlighted minisector overlays on geometry canvas
* sample lap-progress projection preview
* derived summary preview

### Milestone 3

* marker editing
* duplicate-variant workflow
* stronger review ergonomics for many layouts

---

## Risks

### Risk 1: Overbuilding editor complexity too early

The first version should be a trustworthy content tool, not a CAD tool.

### Risk 2: Mixing tool-only concerns into runtime code

Shared validation and schema logic are good.
Shared editor UI logic is not.

### Risk 3: Letting geometry become the simulation truth

The tool must reinforce that authored minisector semantics remain authoritative.

### Risk 4: Opaque output

If the saved JSON is noisy or unstable, content review will become painful.

---

## Summary

The Step 8 authoring workflow is now locked to a separate desktop utility that:

* creates and edits one JSON layout document per canonical layout
* keys layouts by `TrackId + VariantSlug`
* maintains normalized geometry plus cumulative lap distance
* authors ordered distance-based minisectors
* previews minimap projection and derived demand summaries
* validates the exact runtime schema before save

The tool exists to make the geometry-backed Step 8 track dataset practical without turning authoring into raw JSON handwork or premature automation.

## Implementation Update (2026-03-14)

The tool now has both structured point-list import and a first raster-assisted import pass:

* shared application-layer geometry scaffold contracts now exist alongside the authored layout schema
* the WPF tool imports scaffold JSON and CSV point lists through shared serializer/validator/service code
* the WPF tool now also supports raster-map review/import for `.png`, `.jpg`, `.jpeg`, and `.bmp`
* raster review now includes crop, rotate, invert, threshold, brightness, extraction-mode selection, loop-direction selection, warning visibility, and start/finish click selection
* raster review now also includes narrow cleanup actions over the imported point list: remove selected range, delete selected points, trim open tails, and explicit close-loop
* imported lap-length hints and start/finish hints now flow into the live editor state
* accepted raster imports preserve provenance and append preprocessing/extraction notes into authored metadata
* editor state now preserves open-vs-closed geometry explicitly, while canonical authored-layout save stays blocked for open scaffolds

Still deferred from this spec:

* richer marker authoring
* stronger batch review ergonomics across many layouts
