# Step 8 Track Geometry Import Specification

## Purpose

This document defines how raw or semi-raw track geometry should be sourced and imported into the Step 8 track layout workflow.

It sits **before** the authored layout JSON contract.

The authored layout JSON remains the source of truth for runtime use.
This spec only defines how the tool can obtain a usable centerline scaffold quickly and consistently.

---

## Status

**Status:** Implemented (raster import + review cleanup first pass)  
**Priority:** Near-term follow-up to the layout tool

---

## Problem This Feature Solves

The layout tool can already author and edit geometry once a usable centerline exists.
The missing practical step is obtaining that centerline without hand-placing every point from scratch.

This feature therefore defines:

* where geometry can come from
* which source types are preferred
* how raster track-map images can be used
* the intermediate import formats the tool should accept
* how imported geometry becomes a layout-editing scaffold rather than final source truth

---

## Core Design Rule

Imported geometry is **scaffolding**, not final authoritative content.

The authoritative saved artifact remains the authored layout JSON under:

```text
GrandPrixTycoon.App/Resources/Raw/data/tracks/layouts/{TrackId}-{VariantSlug}.json
```

Import is allowed to be imperfect as long as:

* it gets the tool to a good editable centerline faster
* it preserves source provenance
* the user can review and correct the result before save

---

## Geometry Source Hierarchy

The tool should support multiple source paths, with a clear preferred order.

### Tier 1 — Preferred direct geometry sources

These are the best first-pass inputs:

* curated internal point lists
* simple JSON point lists
* CSV point lists
* clean vector centerlines or vector track maps that can be flattened to a point path
* previously authored layout files reused as the basis for a new variant

Why preferred:

* higher signal
* less ambiguity
* easier deterministic import
* lower manual cleanup cost

### Tier 2 — Assisted visual sources

These are acceptable and important, but require extraction:

* raster track-map images
* screenshots of track maps
* simplified black-and-white layout diagrams
* historical layout images from encyclopedia-style sources

Why acceptable:

* many historical layouts are easiest to obtain visually
* track maps are common even when explicit polyline data is not

Important limitation:

* these sources are for **assisted centerline extraction**, not blind one-click truth

### Tier 3 — Explicitly out of scope for the first pass

Do not treat these as required v1 inputs:

* satellite imagery
* onboard GPS traces
* CAD / GIS lane-boundary datasets
* automatic web scraping built into the tool
* automatic semantic minisector inference from the source image

These may become future enrichment paths, but they are not required for the first serious Step 8 authoring pass.

---

## Recommended Real-World Acquisition Sources

When authors need to obtain source geometry, the practical first-pass source categories are:

* official series or circuit track maps
* encyclopedia-style layout diagrams
* community-created vector maps where provenance is clear enough to record
* internal manual traces prepared from a known visual source
* previously authored canonical layout files for related variants

Selection rule:

* prefer the clearest source that matches the intended **layout variant**
* if multiple sources disagree, choose one canonical visual source and record that choice in metadata

Documentation rule:

* every imported geometry should preserve a short provenance note in authoring metadata
* the tool should not pretend imported geometry is “historical truth” without source context

---

## Supported Import Modes

The feature should support three first-pass import modes.

### Mode A — Point-list JSON import

This is the primary structured import path.

Use it when:

* geometry already exists as a point list
* a prior tool exported a polyline
* a raster extraction step already produced a centerline point list

### Mode B — Point-list CSV import

This is a lightweight fallback for quick manual or spreadsheet-generated input.

Use it when:

* the author has a simple ordered point list
* no richer metadata is needed at import time

### Mode C — Raster track-map extraction

This is the assisted fallback when only an image is available.

Use it when:

* no direct point list or vector path exists
* a usable track-map image exists and shows the full loop clearly

This mode should output the same editable point-list scaffold used by the other import modes.

---

## Structured JSON Import Contract

The import feature should accept a simple geometry-scaffold JSON document.

This is **not** the final layout JSON.
It is an import-only helper format.

### File purpose

The import JSON exists to carry:

* ordered geometry points
* source coordinate-space information
* optional lap-length and start/finish hints
* source provenance metadata

### Required fields

* `SchemaVersion`
* `SourceType`
* `CoordinateSpace`
* `IsClosedLoop`
* `Points`

### Optional fields

* `LapLengthMeters`
* `StartFinishHint`
* `SourceName`
* `SourceAttribution`
* `Notes`

### Point-list JSON shape

```json
{
  "SchemaVersion": 1,
  "SourceType": "PointList",
  "CoordinateSpace": "Normalized2D",
  "IsClosedLoop": true,
  "LapLengthMeters": 5793.0,
  "StartFinishHint": {
    "X": 0.512,
    "Y": 0.083
  },
  "SourceName": "Circuit reference map",
  "SourceAttribution": "Internal trace from reference image",
  "Notes": "First-pass scaffold before manual cleanup.",
  "Points": [
    { "Sequence": 1, "X": 0.512, "Y": 0.083 },
    { "Sequence": 2, "X": 0.620, "Y": 0.090 },
    { "Sequence": 3, "X": 0.744, "Y": 0.164 }
  ]
}
```

### Field semantics

#### `SourceType`

Allowed initial values:

* `PointList`
* `RasterExtracted`
* `VectorFlattened`

#### `CoordinateSpace`

Allowed initial values:

* `Normalized2D`
* `ImagePixels`

`Normalized2D` means:

* points already lie in `[0,1] x [0,1]`

`ImagePixels` means:

* points are still expressed in the pixel space of the source image
* the layout tool must normalize them before they can become authored runtime geometry

#### `StartFinishHint`

This is optional and non-authoritative.

It exists only to help the tool initialize:

* `StartFinishDistanceMeters`
* or a nearby selected point/segment

If omitted, the user sets start/finish manually after import.

---

## CSV Import Contract

CSV import should remain intentionally simple.

### Supported row shape

Accepted rows:

* `x,y`
* `sequence,x,y`

Header row:

* optional

Parsing rules:

* ignore blank lines
* trim whitespace
* parse using invariant culture
* preserve row order as point order if no explicit sequence column is present

CSV import should be treated as:

* `SourceType = PointList`
* `CoordinateSpace = ImagePixels` or `Normalized2D` depending on the user’s import choice

The tool may ask the user which coordinate interpretation to use if it cannot infer it safely.

---

## Raster Track-Map Extraction Workflow

Raster extraction should be implemented as an assisted workflow, not a magic black box.

### Input expectations

The best raster inputs are:

* high-contrast
* full-lap visible
* minimal text over the track line
* minimal background clutter
* one clear intended layout only

Poor inputs include:

* photos
* perspective screenshots
* heavily decorated posters
* maps with several variants mixed together and no clear target path

### First-pass extraction pipeline

The tool should support this staged workflow:

#### 1. Load image

The user opens a raster source file.

Supported first-pass types:

* PNG
* JPG / JPEG
* BMP

#### 2. Prepare image

The tool should offer lightweight preprocessing controls:

* crop
* rotate
* invert colors
* brightness / threshold adjustment

Purpose:

* isolate the visible track line or track band

#### 3. Choose extraction mode

The user selects one of:

* `SingleStroke`
* `TrackBand`

`SingleStroke` means:

* the source already contains a single centerline-like path

`TrackBand` means:

* the source shows a track width band or outline and the tool must derive a centerline from it

#### 4. Generate candidate centerline

For `SingleStroke`:

* trace the dominant connected path
* simplify into an ordered point list

For `TrackBand`:

* generate a binary mask
* skeletonize or medial-axis the track band
* keep the dominant closed loop
* simplify into an ordered point list

#### 5. User review and cleanup

Implemented today, before import acceptance, the tool lets the author:

* choose clockwise vs counterclockwise ordering
* set or confirm the start/finish hint
* remove a selected geometry range from the imported point list
* delete selected cleanup points
* trim an open scaffold tail back to the nearest endpoint
* explicitly close an open scaffold loop

Still deferred from this stage:

* branch-aware cleanup that understands graph branches rather than the ordered imported point list only
* richer point-by-point repair ergonomics inside the raster review window
* treating the raster review window as a full geometry editor

#### 6. Convert into import scaffold

The accepted extraction output becomes a `RasterExtracted` point-list scaffold.

#### 7. Normalize and continue in the main layout editor

After import, the normal layout workflow resumes:

* normalize geometry
* confirm lap length
* confirm start/finish
* author minisectors

### Important raster boundary

Raster extraction is allowed to generate a **candidate** centerline only.

It must not:

* invent minisector semantics
* become the simulation source of truth by itself
* silently overwrite the author’s reviewed geometry

---

## Validation Rules for Imported Geometry

Before imported geometry is accepted into the editable layout state, the tool should validate it.

### Hard failures

* fewer than two points
* no dominant path could be extracted
* extracted path is not a usable loop and the user did not explicitly accept an open scaffold
* imported point data contains invalid numbers
* import JSON schema does not match the expected scaffold contract

### Warnings

* very high point count before simplification
* suspiciously jagged geometry
* obvious branch/spur artifacts
* start/finish hint missing
* extracted loop self-crosses
* imported source appears visually noisy or incomplete

Warnings do not block import if the user explicitly accepts the scaffold.

---

## Provenance and Metadata Rules

Imported geometry should preserve source context.

The tool should capture, at minimum:

* source type
* source name or short description
* optional attribution note
* whether the geometry was raster-extracted, vector-flattened, or directly provided

This metadata may later be copied into:

* `AuthoringMetadata.Source`
* `AuthoringMetadata.Notes`

The goal is traceability, not legal-grade rights management.

---

## Relationship to the Final Layout JSON

The import scaffold does **not** replace the final layout document.

The final authored layout JSON still owns:

* `TrackId`
* `VariantSlug`
* canonical layout identity
* normalized geometry with cumulative meter distance
* start/finish distance
* minisector semantics
* optional markers

Import provides only the starting geometry and optional hints.

---

## First-Pass Acceptance Criteria

This feature is acceptable for first-pass use when the tool can:

* import a point-list JSON scaffold
* import a point-list CSV scaffold
* import a raster track-map image and produce a reviewable candidate centerline
* let the user correct the candidate before accepting it
* carry source provenance into authoring metadata
* hand the result off into the existing layout-editing workflow

---

## Risks

### Risk 1 — Treating raster extraction as authoritative truth

Image extraction is helpful, but inherently approximate.
The workflow must stay review-first.

### Risk 2 — Supporting too many source formats too early

The first pass should cover the most useful inputs, not every possible file type.

### Risk 3 — Hidden provenance loss

If geometry is imported with no source note, later review becomes weaker.

### Risk 4 — Overbuilding computer vision work

This feature should improve authoring throughput, not become a separate image-processing project.

---

## Summary

The Step 8 geometry import feature should use a tiered source strategy:

* prefer direct point/vector geometry when available
* support raster track-map extraction as an assisted fallback
* keep import output as editable scaffold data
* preserve provenance
* feed the existing authored layout JSON workflow rather than replacing it

The practical answer to “where do we get geometry from?” is:

* first from clean point or vector sources when available
* otherwise from a track-map image that the tool helps convert into a reviewable centerline

The practical answer to “what JSON format should it use?” is:

* a small dedicated geometry-import scaffold JSON for import
* followed by the existing canonical authored layout JSON for final save

## Implementation Update (2026-03-14)

The first full source-coverage pass of this workflow is now implemented:

* scaffold JSON import is live through a shared `TrackGeometryImportDocument` contract
* CSV import now supports both `x,y` and `sequence,x,y` rows with optional headers
* raster image loading now supports `.png`, `.jpg`, `.jpeg`, and `.bmp`
* raster preprocessing now includes crop, rotate, invert, threshold, and brightness controls
* raster extraction now produces reviewable candidate centerlines for both `SingleStroke` and `TrackBand` workflows
* import validation rejects malformed scaffold data, rejects unusable raster outputs, and surfaces non-blocking warnings for review-first acceptance
* source provenance, lap-length hints, and start/finish hints now carry into the tool review flow and authored-layout handoff

Still deferred from this spec:

* branch-aware cleanup and loop-repair ergonomics beyond the current narrow point-list review tools
* broader point-editing ergonomics beyond the review-first cleanup actions now implemented

Implementation clarification:

* open scaffolds can now remain open through raster review and import into the editor for further cleanup
* canonical authored layout JSON save remains blocked until the geometry is closed
