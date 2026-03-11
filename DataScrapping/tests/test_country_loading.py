"""Test the centralized country loading functionality"""

import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import load_countries

print("=== Testing Country Loading ===\n")

all_passed = True

# Test 1: Load countries from file
print("Test 1: Load countries from file")
all_countries, multiword_countries = load_countries()

if len(all_countries) > 0:
    print(f"  [PASS] Loaded {len(all_countries)} countries")
else:
    print(f"  [FAIL] No countries loaded")
    all_passed = False

if len(multiword_countries) > 0:
    print(f"  [PASS] Identified {len(multiword_countries)} multi-word countries")
else:
    print(f"  [FAIL] No multi-word countries identified")
    all_passed = False

# Test 2: Verify caching works
print("\nTest 2: Verify caching (second call should return same objects)")
all_countries2, multiword_countries2 = load_countries()

if all_countries is all_countries2:
    print(f"  [PASS] Caching works - same list object returned")
else:
    print(f"  [FAIL] Caching broken - different list objects")
    all_passed = False

# Test 3: Verify expected countries are present
print("\nTest 3: Verify expected countries are present")
expected_countries = [
    "United States",
    "United Kingdom",
    "France",
    "Germany",
    "Italy",
    "Brazil",
    "Monaco",
    "Bahrain",
    "England",  # Constituent country
    "New Zealand",
]

missing = []
for country in expected_countries:
    if country not in all_countries:
        missing.append(country)

if not missing:
    print(f"  [PASS] All expected countries found")
else:
    print(f"  [FAIL] Missing countries: {missing}")
    all_passed = False

# Test 4: Verify multi-word countries are correctly identified
print("\nTest 4: Verify multi-word countries are correctly identified")
expected_multiword = ["United States", "United Kingdom", "New Zealand", "South Korea", "Czech Republic"]
multiword_found = [c for c in expected_multiword if c in multiword_countries]

if len(multiword_found) == len(expected_multiword):
    print(f"  [PASS] All expected multi-word countries identified")
else:
    print(f"  [FAIL] Found {len(multiword_found)}/{len(expected_multiword)} multi-word countries")
    all_passed = False

# Test 5: Verify single-word countries are not in multi-word list
print("\nTest 5: Verify single-word countries excluded from multi-word list")
single_word_in_multiword = [c for c in multiword_countries if " " not in c]

if not single_word_in_multiword:
    print(f"  [PASS] No single-word countries in multi-word list")
else:
    print(f"  [FAIL] Found single-word countries in multi-word list: {single_word_in_multiword[:5]}")
    all_passed = False

# Test 6: Show sample of loaded countries
print("\nTest 6: Sample of loaded countries")
print(f"  First 10 countries: {', '.join(all_countries[:10])}")
print(f"  Last 10 countries: {', '.join(all_countries[-10:])}")
print(f"  Multi-word (first 10): {', '.join(multiword_countries[:10])}")

# Test 7: Verify comprehensive coverage
print("\nTest 7: Verify comprehensive coverage")
# Should have at least 150 countries (UN has 193 members + territories)
if len(all_countries) >= 150:
    print(f"  [PASS] Comprehensive list ({len(all_countries)} entries)")
else:
    print(f"  [WARN] List might be incomplete ({len(all_countries)} entries, expected 150+)")

if all_passed:
    print("\n=== All Country Loading Tests Passed ===")
    print(f"\nSummary:")
    print(f"  - Total countries: {len(all_countries)}")
    print(f"  - Multi-word countries: {len(multiword_countries)}")
    print(f"  - Single-word countries: {len(all_countries) - len(multiword_countries)}")
    print(f"  - Caching: Working")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
