"""Test team Wikipedia link extraction from entries table"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_entries_from_season_page

# Set up logging
logging.basicConfig(level=logging.WARNING, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Team Wikipedia Link Extraction ===\n")

# Sample HTML with team links that differ from display names
# Include flag icons to ensure they are filtered out
html_sample = """
<html>
<body>
<h3 id="Teams_and_drivers">Teams and drivers</h3>
<table class="wikitable">
<tbody>
<tr>
<th>Team</th>
<th>No.</th>
<th>Drivers</th>
</tr>
<tr>
<td><a href="/wiki/Trident_Racing" title="Trident Racing">Trident</a></td>
<td>22</td>
<td><a href="/wiki/Charles_Leclerc" title="Charles Leclerc">Charles Leclerc</a></td>
</tr>
<tr>
<td>
  <span class="flagicon">
    <a href="/wiki/Italy" title="Italy"><img src="flag.png" alt="Flag of Italy" /></a>
  </span>
  <a href="/wiki/ART_Grand_Prix" title="ART Grand Prix">ART</a>
</td>
<td>1</td>
<td><a href="/wiki/Jack_Aitken" title="Jack Aitken">Jack Aitken</a></td>
</tr>
<tr>
<td>
  <span class="flagicon">
    <a href="/wiki/France" title="France"><img src="flag.png" alt="Flag of France" /></a>
  </span>
  <a href="/wiki/Prema_Powerteam" title="Prema Powerteam">Prema</a>
</td>
<td>10</td>
<td><a href="/wiki/Pierre_Gasly" title="Pierre Gasly">Pierre Gasly</a></td>
</tr>
</tbody>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_sample, "html.parser")
entries = extract_entries_from_season_page(soup, log)

print(f"Extracted {len(entries)} entries:\n")

all_passed = True

# Test 1: Verify Trident -> Trident Racing
entry = next((e for e in entries if e["team_name"] == "Trident"), None)
if entry:
    team_wiki_title = entry.get("team_wiki_title")
    expected = "Trident Racing"
    if team_wiki_title == expected:
        print(f"[PASS] Trident -> {team_wiki_title}")
    else:
        print(f"[FAIL] Trident -> {team_wiki_title} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] Trident entry not found")
    all_passed = False

# Test 2: Verify ART -> ART Grand Prix
entry = next((e for e in entries if e["team_name"] == "ART"), None)
if entry:
    team_wiki_title = entry.get("team_wiki_title")
    expected = "ART Grand Prix"
    if team_wiki_title == expected:
        print(f"[PASS] ART -> {team_wiki_title}")
    else:
        print(f"[FAIL] ART -> {team_wiki_title} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] ART entry not found")
    all_passed = False

# Test 3: Verify Prema -> Prema Powerteam
entry = next((e for e in entries if e["team_name"] == "Prema"), None)
if entry:
    team_wiki_title = entry.get("team_wiki_title")
    expected = "Prema Powerteam"
    if team_wiki_title == expected:
        print(f"[PASS] Prema -> {team_wiki_title}")
    else:
        print(f"[FAIL] Prema -> {team_wiki_title} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] Prema entry not found")
    all_passed = False

# Test 4: Verify driver links are still extracted correctly
entry = next((e for e in entries if e["team_name"] == "Trident"), None)
if entry:
    driver_titles = entry.get("driver_titles", [])
    if "Charles Leclerc" in driver_titles:
        print(f"[PASS] Driver link extraction still works")
    else:
        print(f"[FAIL] Driver titles: {driver_titles} (expected to include 'Charles Leclerc')")
        all_passed = False

if all_passed:
    print("\n=== All Team Wikipedia Link Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
