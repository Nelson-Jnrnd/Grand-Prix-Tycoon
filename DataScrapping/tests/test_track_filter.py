"""Test to verify track names are filtered out from driver extraction"""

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

# Edge case: table with a malformed row that has a track link in the driver column
html_sample = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable" style="font-size:85%; text-align:center">
<tbody>
<tr>
<th rowspan="2">Pos.</th>
<th rowspan="2">Driver</th>
<th colspan="2">Race</th>
<th rowspan="2">Points</th>
</tr>
<tr>
<th>R1</th>
<th>R2</th>
</tr>
<tr>
<th>1</th>
<td align="left"><a href="/wiki/Charles_Leclerc" title="Charles Leclerc">Charles Leclerc</a></td>
<td>1</td>
<td>2</td>
<th>50</th>
</tr>
<tr>
<th>2</th>
<td align="left"><a href="/wiki/Silverstone_Circuit" title="Silverstone Circuit">Silverstone Circuit</a></td>
<td>2</td>
<td>1</td>
<th>45</th>
</tr>
<tr>
<th>3</th>
<td align="left"><a href="/wiki/Artem_Markelov" title="Artem Markelov">Artem Markelov</a></td>
<td>3</td>
<td>3</td>
<th>40</th>
</tr>
</tbody>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_sample, "html.parser")

print("=== Testing track name filtering ===\n")

result = extract_race_results_from_championship_table(soup, log)

print(f"Drivers extracted: {len(result['standings'])}")
for standing in result["standings"]:
    print(f"  - {standing['driver_title']}")

# Verify that Silverstone Circuit is NOT extracted
driver_titles = [s["driver_title"] for s in result["standings"]]

assert "Charles Leclerc" in driver_titles, "Charles Leclerc should be extracted"
assert "Artem Markelov" in driver_titles, "Artem Markelov should be extracted"

# The track name should NOT be in the list
if "Silverstone Circuit" in driver_titles:
    print("\n[FAIL] Silverstone Circuit was incorrectly extracted as a driver!")
    sys.exit(1)
else:
    print("\n[PASS] Track name was correctly filtered out!")

print(f"\nAll tests passed! Extracted drivers: {driver_titles}")
