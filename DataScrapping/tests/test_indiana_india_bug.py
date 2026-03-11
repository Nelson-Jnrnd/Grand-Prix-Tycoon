"""Test showing the Indiana -> India bug and its fix"""

import sys
import os
from bs4 import BeautifulSoup

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_country_from_birth_place, extract_country_from_wiki_link

print("=== Testing Indiana vs India Bug ===\n")

all_passed = True

# Test 1: extract_country_from_wiki_link with Indiana link
print("Test 1: extract_country_from_wiki_link - should NOT match 'India' in 'Indiana'")
print("=" * 60)

# Test case: Link to Indiana (US state)
indiana_link_href = "/wiki/Indiana"
indiana_link_text = "Indiana"
result = extract_country_from_wiki_link(indiana_link_href, indiana_link_text)

if result is None or result == "United States":
    print(f"  [OK] Indiana link -> {result} (correct)")
else:
    print(f"  [X]  Indiana link -> {result} (should be None or 'United States', not 'India')")
    all_passed = False

# Test case: Link to India (country)
india_link_href = "/wiki/India"
india_link_text = "India"
result = extract_country_from_wiki_link(india_link_href, india_link_text)

if result == "India":
    print(f"  [OK] India link -> {result} (correct)")
else:
    print(f"  [X]  India link -> {result} (should be 'India')")
    all_passed = False

# Test 2: extract_country_from_birth_place with Speedway, Indiana
print("\nTest 2: extract_country_from_birth_place - Real-world case")
print("=" * 60)

speedway_html = """
<td>
    <a href="/wiki/Speedway,_Indiana">Speedway</a>, <a href="/wiki/Indiana">Indiana</a>
</td>
"""

soup = BeautifulSoup(speedway_html, "html.parser")
td = soup.find("td")
result = extract_country_from_birth_place(td)

if result is None or result == "United States":
    print(f"  [OK] Speedway, Indiana -> {result} (correct)")
else:
    print(f"  [X]  Speedway, Indiana -> {result} (should be None or 'United States', not 'India')")
    all_passed = False

# Test 3: More edge cases with partial matches
print("\nTest 3: Other partial match edge cases")
print("=" * 60)

test_cases = [
    ("/wiki/Indianapolis", "Indianapolis", None, "Indianapolis should not match 'India'"),
    ("/wiki/Pakistan", "Pakistan", "Pakistan", "Pakistan should match correctly"),
    ("/wiki/Afghanistan", "Afghanistan", "Afghanistan", "Afghanistan should match correctly"),
    ("/wiki/England", "England", "England", "England should match correctly"),
    ("/wiki/New_England", "New England", None, "New England should not match 'England'"),
]

for href, text, expected, description in test_cases:
    result = extract_country_from_wiki_link(href, text)
    if result == expected:
        print(f"  [OK] {text:20s} -> {result} ({description})")
    else:
        print(f"  [X]  {text:20s} -> {result} (expected {expected})")
        print(f"       {description}")
        all_passed = False

# Summary
print("\n" + "=" * 60)
if all_passed:
    print("[SUCCESS] All Indiana/India tests passed!")
else:
    print("[FAILURE] Some tests failed - Indiana is being matched as India")
    print("\nRoot cause: extract_country_from_wiki_link() uses substring matching")
    print("instead of checking the actual Wikipedia link href first.")
    sys.exit(1)
