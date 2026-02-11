"""Test that empty header cells don't shift race column indices"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_race_results_from_championship_table

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Empty Column Fix ===\n")

# Test: Championship table with empty header cell between races
print("Test: Empty header cell doesn't shift subsequent race indices")

html = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Pos.</th>
<th>Driver</th>
<th>Race 1</th>
<th></th>
<th>Race 2</th>
<th>Race 3</th>
<th>Pts</th>
</tr>
<tr>
<td>1</td>
<td><a href="/wiki/Lewis_Hamilton">Lewis Hamilton</a></td>
<td>1</td>
<td>2</td>
<td>1</td>
<td>75</td>
</tr>
<tr>
<td>2</td>
<td><a href="/wiki/Max_Verstappen">Max Verstappen</a></td>
<td>2</td>
<td>1</td>
<td>2</td>
<td>68</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html, "html.parser")
data = extract_race_results_from_championship_table(soup, log)

races = data["races"]
results = data["results"]
standings = data["standings"]

print(f"\nExtracted {len(races)} races:")
for race in races:
    print(f"  - {race['race_name']} (order: {race['race_order']})")

print(f"\nExtracted {len(results)} results")

# Verify we have 3 races (empty column should be skipped)
if len(races) == 3:
    print("  [PASS] Correct number of races extracted (3)")
else:
    print(f"  [FAIL] Expected 3 races, got {len(races)}")
    sys.exit(1)

# Verify race names
expected_races = ["Race 1", "Race 2", "Race 3"]
actual_races = [r["race_name"] for r in races]
if actual_races == expected_races:
    print(f"  [PASS] Race names correct: {actual_races}")
else:
    print(f"  [FAIL] Expected {expected_races}, got {actual_races}")
    sys.exit(1)

# Verify we have results for all 3 races per driver (6 total results)
if len(results) == 6:
    print("  [PASS] Correct number of results extracted (6)")
else:
    print(f"  [FAIL] Expected 6 results, got {len(results)}")
    sys.exit(1)

# Verify Hamilton's results
hamilton_results = [r for r in results if r["driver_title"] == "Lewis Hamilton"]
hamilton_positions = {r["race_name"]: r["position"] for r in hamilton_results}

expected_hamilton = {"Race 1": "1", "Race 2": "2", "Race 3": "1"}
if hamilton_positions == expected_hamilton:
    print(f"  [PASS] Hamilton's results correct: {hamilton_positions}")
else:
    print(f"  [FAIL] Expected {expected_hamilton}, got {hamilton_positions}")
    sys.exit(1)

# Verify Verstappen's results
verstappen_results = [r for r in results if r["driver_title"] == "Max Verstappen"]
verstappen_positions = {r["race_name"]: r["position"] for r in verstappen_results}

expected_verstappen = {"Race 1": "2", "Race 2": "1", "Race 3": "2"}
if verstappen_positions == expected_verstappen:
    print(f"  [PASS] Verstappen's results correct: {verstappen_positions}")
else:
    print(f"  [FAIL] Expected {expected_verstappen}, got {verstappen_positions}")
    sys.exit(1)

# Verify standings
if len(standings) == 2:
    print("  [PASS] Correct number of standings entries (2)")
else:
    print(f"  [FAIL] Expected 2 standings, got {len(standings)}")
    sys.exit(1)

print("\n=== All Empty Column Tests Passed ===")
