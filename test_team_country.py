"""Test team country extraction from flag icons and fallback to base"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_entries_from_season_page, extract_team_base_from_infobox, extract_country_from_flag_icon

# Set up logging
logging.basicConfig(level=logging.DEBUG, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Team Country Extraction ===\n")

# Test 1: Extract country from flag icon in season page
print("Test 1: Country extraction from flag icons in season page")
html_with_flags = """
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
<td>
  <span class="flagicon">
    <a href="/wiki/Italy" title="Italy">Italy</a>
  </span>
  <a href="/wiki/Prema_Powerteam" title="Prema Powerteam">Prema</a>
</td>
<td>10</td>
<td><a href="/wiki/Pierre_Gasly" title="Pierre Gasly">Pierre Gasly</a></td>
</tr>
<tr>
<td>
  <span class="flagicon">
    <a href="/wiki/France" title="France">France</a>
  </span>
  <a href="/wiki/ART_Grand_Prix" title="ART Grand Prix">ART</a>
</td>
<td>1</td>
<td><a href="/wiki/Jack_Aitken" title="Jack Aitken">Jack Aitken</a></td>
</tr>
<tr>
<td><a href="/wiki/Trident_Racing" title="Trident Racing">Trident</a></td>
<td>22</td>
<td><a href="/wiki/Charles_Leclerc" title="Charles Leclerc">Charles Leclerc</a></td>
</tr>
</tbody>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_with_flags, "html.parser")
entries = extract_entries_from_season_page(soup, log)

print(f"Extracted {len(entries)} entries\n")

all_passed = True

# Verify Prema has Italy
entry = next((e for e in entries if e["team_name"] == "Prema"), None)
if entry:
    team_country = entry.get("team_country")
    expected = "Italy"
    if team_country == expected:
        print(f"[PASS] Prema -> {team_country}")
    else:
        print(f"[FAIL] Prema -> {team_country} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] Prema entry not found")
    all_passed = False

# Verify ART has France
entry = next((e for e in entries if e["team_name"] == "ART"), None)
if entry:
    team_country = entry.get("team_country")
    expected = "France"
    if team_country == expected:
        print(f"[PASS] ART -> {team_country}")
    else:
        print(f"[FAIL] ART -> {team_country} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] ART entry not found")
    all_passed = False

# Verify Trident has no country (no flag)
entry = next((e for e in entries if e["team_name"] == "Trident"), None)
if entry:
    team_country = entry.get("team_country")
    expected = None
    if team_country == expected:
        print(f"[PASS] Trident -> {team_country} (no flag)")
    else:
        print(f"[FAIL] Trident -> {team_country} (expected: {expected})")
        all_passed = False
else:
    print("[FAIL] Trident entry not found")
    all_passed = False

# Test 2: Extract country from base field (fallback)
print("\nTest 2: Country extraction from base field (infobox)")

infobox_with_base = """
<table class="infobox">
  <tr>
    <th>Base</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/United_Kingdom" title="United Kingdom">
          <img src="flag.png" alt="Flag of United Kingdom" />
        </a>
      </span>
      <a href="/wiki/Grove,_Oxfordshire">Grove</a>,
      <a href="/wiki/Oxfordshire">Oxfordshire</a>,
      <a href="/wiki/United_Kingdom">United Kingdom</a>
    </td>
  </tr>
</table>
"""

soup = BeautifulSoup(infobox_with_base, "html.parser")
td = soup.find("td")
country = extract_country_from_flag_icon(td)

if country == "United Kingdom":
    print(f"[PASS] Base with flag -> {country}")
else:
    print(f"[FAIL] Base with flag -> {country} (expected: United Kingdom)")
    all_passed = False

if all_passed:
    print("\n=== All Team Country Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
