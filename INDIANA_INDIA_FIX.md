# Indiana/India Partial Match Bug Fix

## Problem

Team country and base were being incorrectly set to "India" when the actual base was in "Indiana" (a US state) or other locations containing "India" as a substring.

### Example

For a team based in [Speedway, Indiana](https://en.wikipedia.org/wiki/Speedway,_Indiana), the extraction was:
- **Expected**: `None` or `United States`
- **Actual (before fix)**: `India` ❌

### Root Cause

The country extraction functions were using **substring matching** instead of checking the actual Wikipedia link href first. This caused:
- "Indiana" → matched as "India"
- "Indianapolis" → matched as "India"
- "New England" → matched as "England"

## Solution

Modified the country extraction logic to use a **priority-based approach** with **exact matching**:

### Changes Made

#### 1. Updated `extract_country_from_wiki_link` (line 1179)

**Before**:
```python
for country in all_countries:
    if country.lower() in text.lower():  # Substring match!
        return country
```

**After**:
```python
# PRIORITY 1: Check if the href links to a country page
if link_href and "/wiki/" in link_href:
    page_title = link_href.split("/wiki/")[-1]
    page_title = page_title.split("#")[0]  # Remove anchor
    page_title = unquote(page_title).replace("_", " ")

    # Check if page title exactly matches a country
    for country in all_countries:
        if page_title.lower() == country.lower():  # Exact match!
            return country

# PRIORITY 2: Check if the link text exactly matches a country
for country in all_countries:
    if text.lower() == country.lower():  # Exact match!
        return country
```

**Benefits**:
- Checks the Wikipedia link href first (e.g., `/wiki/Indiana` vs `/wiki/India`)
- Uses exact matching instead of substring matching
- Avoids false positives like "Indiana" → "India"

#### 2. Updated `extract_country_from_birth_place` text parsing (line 1371)

**Before**:
```python
for country_name in multiword_countries:
    if cell_text.endswith(country_name) or f", {country_name}" in cell_text:
        return country_name  # ", India" in ", Indiana" = substring match!
```

**After**:
```python
for country_name in multiword_countries:
    # Use word boundaries to avoid partial matches (e.g., "India" in "Indiana")
    pattern = r'\b' + re.escape(country_name) + r'\b'
    if re.search(pattern, cell_text, re.IGNORECASE):
        return country_name  # Only matches whole words!
```

**Benefits**:
- Uses regex word boundaries (`\b`) to ensure whole-word matching
- Prevents ", India" from matching within ", Indiana"
- Properly escapes country names for regex safety

## Test Cases

### Test File: `test_indiana_india_bug.py`

All test cases now pass:

#### Test 1: `extract_country_from_wiki_link` basic cases
- `"/wiki/Indiana"` + `"Indiana"` → `None` ✓ (not "India")
- `"/wiki/India"` + `"India"` → `"India"` ✓

#### Test 2: Real-world case
- `<a href="/wiki/Speedway,_Indiana">Speedway</a>, <a href="/wiki/Indiana">Indiana</a>` → `None` ✓ (not "India")

#### Test 3: Other partial match edge cases
- `"Indianapolis"` → `None` ✓ (not "India")
- `"Pakistan"` → `"Pakistan"` ✓
- `"Afghanistan"` → `"Afghanistan"` ✓
- `"England"` → `"England"` ✓
- `"New England"` → `None` ✓ (not "England")

### Regression Tests

All existing tests continue to pass:
- ✓ `test_country_loading.py` (235 countries, 46 multi-word)
- ✓ `test_country_coverage_improvements.py` (32 test cases)
- ✓ `test_birth_place_integration.py` (5 scenarios)
- ✓ `test_empty_column_fix.py` (6 assertions)

## Impact

### Functions Modified
1. **`extract_country_from_wiki_link`** ([scrapping_drivers.py:1179](DataScrapping/scrapping_drivers.py#L1179))
   - Now checks href first with exact matching
   - Prevents substring false positives

2. **`extract_country_from_birth_place`** ([scrapping_drivers.py:1371](DataScrapping/scrapping_drivers.py#L1371))
   - Text parsing now uses word boundaries
   - Prevents partial matches in comma-separated location strings

### Backward Compatibility

- ✓ All existing tests pass
- ✓ No breaking changes to function signatures
- ✓ Behavior is more accurate (fewer false positives)

## Examples Fixed

| Location Text | Before | After |
|--------------|--------|-------|
| Speedway, Indiana | India ❌ | None ✓ |
| Indianapolis | India ❌ | None ✓ |
| New England | England ❌ | None ✓ |
| India | India ✓ | India ✓ |
| England | England ✓ | England ✓ |

## Related Issues

This fix addresses a specific case of the general partial matching problem. Other related fixes:
- Multi-word country priority (e.g., "United Kingdom" before "United")
- Word boundary matching in text parsing
- Link href checking before text matching

## Technical Notes

### Why href checking is priority 1

Wikipedia links are authoritative:
- `<a href="/wiki/Indiana">` → Links to Indiana page (US state)
- `<a href="/wiki/India">` → Links to India page (country)

The href is more reliable than link text, which might be abbreviated or formatted differently.

### Why exact matching for links

Link texts in Wikipedia infoboxes are typically:
- Country names: `"India"`, `"United States"`
- City names: `"Speedway"`, `"Indianapolis"`
- State/region names: `"Indiana"`, `"England"`

Substring matching would create too many false positives. Exact matching ensures we only match when the link explicitly refers to a country.

### Why word boundaries for text parsing

When parsing text like `"Speedway, Indiana, United States"`:
- We need to match `"United States"` as a whole phrase
- But not match `"India"` within `"Indiana"`
- Word boundaries (`\b`) ensure matches only occur at word edges

## Files Changed

- **DataScrapping/scrapping_drivers.py**
  - Lines 1179-1218: `extract_country_from_wiki_link` (href checking + exact matching)
  - Lines 1371-1381: `extract_country_from_birth_place` (word boundary matching)

- **test_indiana_india_bug.py** (new)
  - Comprehensive test suite for the bug and fix
