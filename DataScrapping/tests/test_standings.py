"""Test script to verify standings extraction from championship table"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path to import scrapping_drivers
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_race_results_from_championship_table

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

# Sample HTML with championship table including position and points
html_sample = """
<html>
<body>
<h2>Drivers' Championship</h2>
<table class="wikitable">
  <tr>
    <th>Pos.</th>
    <th>Driver</th>
    <th colspan="3">Young Racing Championship R1</th>
    <th colspan="3">Young Racing Championship R2</th>
    <th>Pts</th>
  </tr>
  <tr>
    <td>1</td>
    <td><a href="/wiki/Evan_Giltaire">Evan Giltaire</a></td>
    <td><b><i>1</i></b></td>
    <td>2</td>
    <td>3</td>
    <td>1</td>
    <td>DNS</td>
    <td><b><i>1</i></b></td>
    <td>145</td>
  </tr>
  <tr>
    <td>2</td>
    <td><a href="/wiki/Freddie_Slater">Freddie Slater</a></td>
    <td>2</td>
    <td><b>1</b></td>
    <td><i>2</i></td>
    <td><b>2</b></td>
    <td>3</td>
    <td>Ret</td>
    <td>132</td>
  </tr>
  <tr>
    <td>3</td>
    <td><a href="/wiki/John_Doe">John Doe</a></td>
    <td>3</td>
    <td>3</td>
    <td>4</td>
    <td>3</td>
    <td>2</td>
    <td>2</td>
    <td>98.5</td>
  </tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_sample, "html.parser")
result = extract_race_results_from_championship_table(soup, log)

print("\n=== Extracted Data ===\n")

print(f"Races found: {len(result['races'])}")
for race in result["races"]:
    print(f"  - {race['race_name']} (order: {race['race_order']})")

print(f"\nResults found: {len(result['results'])}")
driver_results = {}
for r in result["results"]:
    driver = r["driver_title"]
    if driver not in driver_results:
        driver_results[driver] = []
    flags = []
    if r["is_pole_position"]:
        flags.append("POLE")
    if r["is_fastest_lap"]:
        flags.append("FASTEST")
    if r["status"]:
        flags.append(f"{r['status']}")
    flag_str = f" ({', '.join(flags)})" if flags else ""
    driver_results[driver].append(f"{r['race_name']}: P{r['position']}{flag_str}")

for driver, races in driver_results.items():
    print(f"\n{driver}:")
    for race_result in races:
        print(f"  {race_result}")

print(f"\nStandings found: {len(result['standings'])}")
for standing in result["standings"]:
    driver = standing["driver_title"]
    position = standing.get("position", "N/A")
    points = standing.get("points", "N/A")
    print(f"  {position}. {driver}: {points} pts")

# Verify expected results
assert len(result["races"]) == 6, f"Expected 6 races, got {len(result['races'])}"
assert len(result["standings"]) == 3, f"Expected 3 standings, got {len(result['standings'])}"

# Check specific standings
evan_standing = next((s for s in result["standings"] if s["driver_title"] == "Evan Giltaire"), None)
assert evan_standing is not None, "Evan Giltaire not found in standings"
assert evan_standing["position"] == "1", f"Expected position 1, got {evan_standing['position']}"
assert evan_standing["points"] == 145.0, f"Expected 145.0 points, got {evan_standing['points']}"

freddie_standing = next((s for s in result["standings"] if s["driver_title"] == "Freddie Slater"), None)
assert freddie_standing is not None, "Freddie Slater not found in standings"
assert freddie_standing["position"] == "2", f"Expected position 2, got {freddie_standing['position']}"
assert freddie_standing["points"] == 132.0, f"Expected 132.0 points, got {freddie_standing['points']}"

john_standing = next((s for s in result["standings"] if s["driver_title"] == "John Doe"), None)
assert john_standing is not None, "John Doe not found in standings"
assert john_standing["position"] == "3", f"Expected position 3, got {john_standing['position']}"
assert john_standing["points"] == 98.5, f"Expected 98.5 points, got {john_standing['points']}"

print("\nAll tests passed!")
