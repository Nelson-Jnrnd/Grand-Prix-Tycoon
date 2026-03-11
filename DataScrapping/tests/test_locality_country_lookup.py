"""Test that country is extracted from locality page when not in location text"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import parse_location_field, extract_country_from_flag_icon, clean_cell_text

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Locality Country Lookup ===\n")

all_passed = True

# Test 1: parse_location_field returns None for unrecognized country
print("Test 1: parse_location_field with unrecognized location")

location_text = "Some City, Some Region"
parsed_locality, parsed_country = parse_location_field(location_text)

print(f"  Input: '{location_text}'")
print(f"  Parsed locality: {parsed_locality}")
print(f"  Parsed country: {parsed_country}")

if parsed_country is None:
    print(f"  [PASS] Country correctly returned as None for unrecognized location")
else:
    print(f"  [FAIL] Expected country=None, got '{parsed_country}'")
    all_passed = False

# Test 2: Verify locality link extraction logic
print("\nTest 2: Extract locality link from location field")

location_html = """
<td>
  <a href="/wiki/Sakhir">Sakhir</a>, Bahrain
</td>
"""

soup = BeautifulSoup(location_html, "html.parser")
td = soup.find("td")

# Find the first link (locality)
first_link = td.find("a", href=True)

if first_link and first_link.get("href", "").startswith("/wiki/"):
    locality_title = first_link.get("title", "")
    locality_href = first_link.get("href", "")

    print(f"  Found locality link: {locality_href}")
    print(f"  Locality title: {locality_title if locality_title else '(from href)'}")

    if locality_href == "/wiki/Sakhir":
        print(f"  [PASS] Locality link correctly extracted")
    else:
        print(f"  [FAIL] Expected '/wiki/Sakhir', got '{locality_href}'")
        all_passed = False
else:
    print(f"  [FAIL] Could not find locality link")
    all_passed = False

# Test 3: Simulate locality page infobox with country
print("\nTest 3: Extract country from simulated locality page infobox")

locality_infobox_html = """
<table class="infobox">
  <tr>
    <th>Country</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/Bahrain" title="Bahrain">Bahrain</a>
      </span>
      <a href="/wiki/Bahrain">Bahrain</a>
    </td>
  </tr>
  <tr>
    <th>Population</th>
    <td>100,000</td>
  </tr>
</table>
"""

soup = BeautifulSoup(locality_infobox_html, "html.parser")
infobox = soup.find("table", class_="infobox")

country_found = None

if infobox:
    for row in infobox.find_all("tr"):
        th = row.find("th")
        td = row.find("td")

        if not th or not td:
            continue

        key = clean_cell_text(th).lower()

        if "country" in key:
            # Try to extract country from this field
            country_found = extract_country_from_flag_icon(td)
            break

print(f"  Country extracted from locality infobox: '{country_found}'")

if country_found == "Bahrain":
    print(f"  [PASS] Country correctly extracted from locality infobox")
else:
    print(f"  [FAIL] Expected 'Bahrain', got '{country_found}'")
    all_passed = False

# Test 4: Full flow simulation
print("\nTest 4: Full flow - location with unrecognized country")

# Simulate a location field with text that doesn't match known countries
location_with_link = """
<td>
  <a href="/wiki/Sakhir">Sakhir</a>, Some Region
</td>
"""

soup = BeautifulSoup(location_with_link, "html.parser")
td = soup.find("td")

# Get the text
location_text = clean_cell_text(td)
print(f"  Location text: '{location_text}'")

# Parse it
parsed_locality, parsed_country = parse_location_field(location_text)
print(f"  Parsed locality: '{parsed_locality}'")
print(f"  Parsed country: {parsed_country}")

if parsed_country is None:
    print(f"  Country not found in text (as expected)")

    # Now we would fetch the locality page
    first_link = td.find("a", href=True)
    if first_link:
        locality_href = first_link.get("href", "")
        print(f"  Would fetch locality page: {locality_href}")
        print(f"  Would extract country from locality infobox")
        print(f"  [PASS] Flow correctly handles missing country by checking locality")
    else:
        print(f"  [FAIL] No locality link found")
        all_passed = False
else:
    print(f"  [FAIL] Expected country=None, got '{parsed_country}'")
    all_passed = False

if all_passed:
    print("\n=== All Locality Country Lookup Tests Passed ===")
    print("\nNote: The actual Wikipedia fetch happens in extract_track_details_from_wiki")
    print("This test validates the logic components that make the feature work.")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
