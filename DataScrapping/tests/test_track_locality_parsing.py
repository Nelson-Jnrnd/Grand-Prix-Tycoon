"""Test track locality extraction from infobox with flag icons"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import clean_cell_text, parse_location_field

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Track Locality Parsing with Flag Icons ===\n")

# Test 1: Simulate what happens in extract_track_details_from_wiki
print("Test 1: Location field with flag icon")

# HTML simulating a typical Wikipedia infobox Location field
html_with_flag = """
<td>
  <span class="flagicon">
    <a href="/wiki/India" title="India">
      <img src="flag.png" alt="Flag of India" />
    </a>
  </span>
  <a href="/wiki/Irungattukottai">Irungattukottai</a>,
  <a href="/wiki/Chennai">Chennai</a>,
  <a href="/wiki/India">India</a>
</td>
"""

soup = BeautifulSoup(html_with_flag, "html.parser")
td = soup.find("td")

# Before fix: this would include flag text
print("  Original cell text (with flag):")
original_text = clean_cell_text(td)
print(f"    '{original_text}'")

# After fix: remove flags first
tmp = BeautifulSoup(str(td), "html.parser")
for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
    span.decompose()
for img in tmp.select("img"):
    alt = (img.get("alt") or "").lower()
    if "flag" in alt:
        img.decompose()

cleaned_text = clean_cell_text(tmp)
print(f"  Cleaned cell text (without flag):")
print(f"    '{cleaned_text}'")

# Parse the cleaned location text
parsed_locality, parsed_country = parse_location_field(cleaned_text)

print(f"\n  Parsed results:")
print(f"    locality: '{parsed_locality}'")
print(f"    country: '{parsed_country}'")

# Verify results
expected_locality = "Irungattukottai, Chennai"
expected_country = "India"

all_passed = True

if parsed_locality == expected_locality:
    print(f"  [PASS] Locality parsed correctly")
else:
    print(f"  [FAIL] Expected locality '{expected_locality}', got '{parsed_locality}'")
    all_passed = False

if parsed_country == expected_country:
    print(f"  [PASS] Country parsed correctly")
else:
    print(f"  [FAIL] Expected country '{expected_country}', got '{parsed_country}'")
    all_passed = False

# Test 2: Another common format
print("\n\nTest 2: Location with multiple flag variations")

html_complex = """
<td>
  <span class="flagicon">
    <img src="uk_flag.png" alt="Flag of United Kingdom" />
  </span>
  <a href="/wiki/Silverstone">Silverstone</a>,
  <a href="/wiki/England">England</a>,
  <a href="/wiki/United_Kingdom">United Kingdom</a>
</td>
"""

soup = BeautifulSoup(html_complex, "html.parser")
td = soup.find("td")

# Remove flags
tmp = BeautifulSoup(str(td), "html.parser")
for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
    span.decompose()
for img in tmp.select("img"):
    alt = (img.get("alt") or "").lower()
    if "flag" in alt:
        img.decompose()

cleaned_text = clean_cell_text(tmp)
print(f"  Cleaned text: '{cleaned_text}'")

parsed_locality, parsed_country = parse_location_field(cleaned_text)
print(f"  Parsed locality: '{parsed_locality}'")
print(f"  Parsed country: '{parsed_country}'")

expected_locality = "Silverstone, England"
expected_country = "United Kingdom"

if parsed_locality == expected_locality and parsed_country == expected_country:
    print(f"  [PASS] Location parsed correctly")
else:
    print(f"  [FAIL] Expected '{expected_locality}', '{expected_country}'")
    all_passed = False

if all_passed:
    print("\n=== All Track Locality Parsing Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
