"""Test track extraction from championship table headers"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_race_results_from_championship_table

# Set up logging
logging.basicConfig(level=logging.WARNING, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Track Extraction from Championship Tables ===\n")

# Sample HTML with championship table including track links and flags
html_sample = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable" style="font-size:85%; text-align:center">
<tbody>
<tr>
<th rowspan="2">Pos.</th>
<th rowspan="2">Driver</th>
<th colspan="2">
  <span class="flagicon">
    <a href="/wiki/United_Kingdom" title="United Kingdom">United Kingdom</a>
  </span>
  <a href="/wiki/Silverstone_Circuit" title="Silverstone Circuit">Silverstone</a>
</th>
<th colspan="2">
  <span class="flagicon">
    <a href="/wiki/Italy" title="Italy">Italy</a>
  </span>
  <a href="/wiki/Monza_Circuit" title="Monza Circuit">Monza</a>
</th>
<th rowspan="2">Points</th>
</tr>
<tr>
<th>R1</th>
<th>R2</th>
<th>R1</th>
<th>R2</th>
</tr>
<tr>
<th>1</th>
<td align="left"><a href="/wiki/Lewis_Hamilton" title="Lewis Hamilton">Lewis Hamilton</a></td>
<td>1</td>
<td>2</td>
<td>1</td>
<td>1</td>
<th>100</th>
</tr>
<tr>
<th>2</th>
<td align="left"><a href="/wiki/Max_Verstappen" title="Max Verstappen">Max Verstappen</a></td>
<td>2</td>
<td>1</td>
<td>2</td>
<td>2</td>
<th>80</th>
</tr>
</tbody>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_sample, "html.parser")
result = extract_race_results_from_championship_table(soup, log)

print(f"Races extracted: {len(result['races'])}\n")

all_passed = True

# Test 1: Verify Silverstone track data
race1 = next((r for r in result["races"] if "Silverstone" in r.get("race_name", "")), None)
if race1:
    track_name = race1.get("track_name")
    track_wiki_title = race1.get("track_wiki_title")
    track_country = race1.get("track_country")

    print(f"Silverstone R1:")
    print(f"  track_name: {track_name}")
    print(f"  track_wiki_title: {track_wiki_title}")
    print(f"  track_country: {track_country}")

    if track_name == "Silverstone":
        print(f"  [PASS] Track name extracted correctly")
    else:
        print(f"  [FAIL] Expected track_name 'Silverstone', got '{track_name}'")
        all_passed = False

    if track_wiki_title == "Silverstone Circuit":
        print(f"  [PASS] Track Wiki title extracted correctly")
    else:
        print(f"  [FAIL] Expected track_wiki_title 'Silverstone Circuit', got '{track_wiki_title}'")
        all_passed = False

    if track_country == "United Kingdom":
        print(f"  [PASS] Track country extracted correctly")
    else:
        print(f"  [FAIL] Expected track_country 'United Kingdom', got '{track_country}'")
        all_passed = False
else:
    print("[FAIL] Silverstone race not found")
    all_passed = False

print()

# Test 2: Verify Monza track data
race2 = next((r for r in result["races"] if "Monza" in r.get("race_name", "")), None)
if race2:
    track_name = race2.get("track_name")
    track_wiki_title = race2.get("track_wiki_title")
    track_country = race2.get("track_country")

    print(f"Monza R1:")
    print(f"  track_name: {track_name}")
    print(f"  track_wiki_title: {track_wiki_title}")
    print(f"  track_country: {track_country}")

    if track_name == "Monza":
        print(f"  [PASS] Track name extracted correctly")
    else:
        print(f"  [FAIL] Expected track_name 'Monza', got '{track_name}'")
        all_passed = False

    if track_wiki_title == "Monza Circuit":
        print(f"  [PASS] Track Wiki title extracted correctly")
    else:
        print(f"  [FAIL] Expected track_wiki_title 'Monza Circuit', got '{track_wiki_title}'")
        all_passed = False

    if track_country == "Italy":
        print(f"  [PASS] Track country extracted correctly")
    else:
        print(f"  [FAIL] Expected track_country 'Italy', got '{track_country}'")
        all_passed = False
else:
    print("[FAIL] Monza race not found")
    all_passed = False

print()

# Test 3: Verify all races from same track have same track data
silverstone_races = [r for r in result["races"] if "Silverstone" in r.get("race_name", "")]
if len(silverstone_races) == 2:
    print(f"[PASS] Found {len(silverstone_races)} Silverstone races")
    # Verify they all have the same track data
    track_data_consistent = all(
        r.get("track_name") == "Silverstone" and
        r.get("track_wiki_title") == "Silverstone Circuit" and
        r.get("track_country") == "United Kingdom"
        for r in silverstone_races
    )
    if track_data_consistent:
        print(f"[PASS] All Silverstone races have consistent track data")
    else:
        print(f"[FAIL] Silverstone races have inconsistent track data")
        all_passed = False
else:
    print(f"[FAIL] Expected 2 Silverstone races, found {len(silverstone_races)}")
    all_passed = False

if all_passed:
    print("\n=== All Track Extraction Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
