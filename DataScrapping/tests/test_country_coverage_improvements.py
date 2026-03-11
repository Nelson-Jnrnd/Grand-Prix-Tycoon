"""Test showing improved country coverage after refactoring"""

import sys
import os
from bs4 import BeautifulSoup

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_country_from_birth_place, parse_location_field

print("=== Testing Improved Country Coverage ===\n")

all_passed = True

# Test countries that were NOT in the old hardcoded lists
# but ARE in the new comprehensive countries.txt file
new_countries = [
    ("Azerbaijan", "Baku, Azerbaijan"),
    ("Kazakhstan", "Almaty, Kazakhstan"),
    ("Vietnam", "Hanoi, Vietnam"),
    ("Cuba", "Havana, Cuba"),
    ("Serbia", "Belgrade, Serbia"),
    ("Albania", "Tirana, Albania"),
    ("Cyprus", "Nicosia, Cyprus"),
    ("Malta", "Valletta, Malta"),
    ("Iceland", "Reykjavik, Iceland"),
    ("Eswatini", "Mbabane, Eswatini"),
    ("Namibia", "Windhoek, Namibia"),
    ("Fiji", "Suva, Fiji"),
    ("Papua New Guinea", "Port Moresby, Papua New Guinea"),
    ("Sri Lanka", "Colombo, Sri Lanka"),
    ("Myanmar", "Yangon, Myanmar"),
]

print("Test 1: Countries now recognized that weren't before")
print("=" * 60)

failures = []
for expected_country, location_text in new_countries:
    _, extracted_country = parse_location_field(location_text)

    if extracted_country == expected_country:
        print(f"  [OK] {location_text:40s} -> {extracted_country}")
    else:
        print(f"  [X]  {location_text:40s} -> {extracted_country} (expected {expected_country})")
        failures.append((location_text, expected_country, extracted_country))
        all_passed = False

if failures:
    print(f"\n  [FAIL] {len(failures)} countries not recognized:")
    for loc, expected, got in failures:
        print(f"    - {loc}: expected '{expected}', got '{got}'")
else:
    print(f"\n  [PASS] All {len(new_countries)} expanded countries recognized!")

# Test 2: Verify multi-word countries still work correctly
print("\nTest 2: Multi-word countries (priority matching)")
print("=" * 60)

multiword_tests = [
    ("United Kingdom", "London, United Kingdom"),
    ("United States", "New York, United States"),
    ("New Zealand", "Auckland, New Zealand"),
    ("South Africa", "Cape Town, South Africa"),
    ("South Korea", "Seoul, South Korea"),
    ("Czech Republic", "Prague, Czech Republic"),
    ("United Arab Emirates", "Dubai, United Arab Emirates"),
    ("Dominican Republic", "Santo Domingo, Dominican Republic"),
    ("Costa Rica", "San Jose, Costa Rica"),
]

multiword_failures = []
for expected_country, location_text in multiword_tests:
    _, extracted_country = parse_location_field(location_text)

    if extracted_country == expected_country:
        print(f"  [OK] {location_text:45s} -> {extracted_country}")
    else:
        print(f"  [X]  {location_text:45s} -> {extracted_country} (expected {expected_country})")
        multiword_failures.append((location_text, expected_country, extracted_country))
        all_passed = False

if multiword_failures:
    print(f"\n  [FAIL] {len(multiword_failures)} multi-word countries failed")
else:
    print(f"\n  [PASS] All {len(multiword_tests)} multi-word countries work correctly!")

# Test 3: Test with birth place cells (HTML format)
print("\nTest 3: Birth place cells with expanded coverage")
print("=" * 60)

birth_place_tests = [
    ("Georgia", "<td>Tbilisi, Georgia</td>"),
    ("Armenia", "<td>Yerevan, Armenia</td>"),
    ("Belarus", "<td>Minsk, Belarus</td>"),
    ("Montenegro", "<td>Podgorica, Montenegro</td>"),
    ("Luxembourg", "<td>Luxembourg City, Luxembourg</td>"),
]

birth_failures = []
for expected_country, html in birth_place_tests:
    soup = BeautifulSoup(html, "html.parser")
    td = soup.find("td")
    extracted_country = extract_country_from_birth_place(td)

    if extracted_country == expected_country:
        print(f"  [OK] {html:50s} -> {extracted_country}")
    else:
        print(f"  [X]  {html:50s} -> {extracted_country} (expected {expected_country})")
        birth_failures.append((html, expected_country, extracted_country))
        all_passed = False

if birth_failures:
    print(f"\n  [FAIL] {len(birth_failures)} birth place extractions failed")
else:
    print(f"\n  [PASS] All {len(birth_place_tests)} birth place extractions work!")

# Test 4: Constituent countries (UK components)
print("\nTest 4: UK constituent countries")
print("=" * 60)

uk_tests = [
    ("England", "Manchester, England"),
    ("Scotland", "Edinburgh, Scotland"),
    ("Wales", "Cardiff, Wales"),
]

uk_failures = []
for expected, location_text in uk_tests:
    _, extracted_country = parse_location_field(location_text)

    if extracted_country == expected:
        print(f"  [OK] {location_text:30s} -> {extracted_country}")
    else:
        print(f"  [X]  {location_text:30s} -> {extracted_country} (expected {expected})")
        uk_failures.append((location_text, expected, extracted_country))
        all_passed = False

if uk_failures:
    print(f"\n  [FAIL] {len(uk_failures)} constituent countries failed")
else:
    print(f"\n  [PASS] All {len(uk_tests)} constituent countries recognized!")

# Summary
print("\n" + "=" * 60)
if all_passed:
    total_tested = len(new_countries) + len(multiword_tests) + len(birth_place_tests) + len(uk_tests)
    print(f"[SUCCESS] All {total_tested} country recognition tests passed!")
    print("\n=== Country Coverage Improvements Validated ===")
    print(f"  - Previously unrecognized: {len(new_countries)} countries now work")
    print(f"  - Multi-word matching: {len(multiword_tests)} countries tested")
    print(f"  - Birth place extraction: {len(birth_place_tests)} countries tested")
    print(f"  - Constituent countries: {len(uk_tests)} countries tested")
else:
    print("[FAILURE] Some tests failed - see details above")
    sys.exit(1)
