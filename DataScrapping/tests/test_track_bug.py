"""Test to debug track names being extracted as drivers"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_race_results_from_championship_table

# Set up logging
logging.basicConfig(level=logging.DEBUG, format="%(message)s")
log = logging.getLogger(__name__)

# Sample HTML from the user's 2017 Formula 2 Championship table (truncated for testing)
html_sample = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable" style="font-size:85%; text-align:center">
<tbody>
<tr style="background:#f9f9f9" valign="top">
<th rowspan="2" valign="middle">Pos.</th>
<th rowspan="2" valign="middle">Driver</th>
<th colspan="2"><a href="/wiki/Bahrain_International_Circuit" title="Bahrain International Circuit">BHR</a></th>
<th colspan="2"><a href="/wiki/Circuit_de_Catalunya" title="Circuit de Catalunya">CAT</a></th>
<th rowspan="2" valign="middle">Points</th>
</tr>
<tr>
<th>FR</th>
<th>SR</th>
<th>FR</th>
<th>SR</th>
</tr>
<tr>
<th>1</th>
<td align="left"><span class="flagicon"></span> <a href="/wiki/Charles_Leclerc" title="Charles Leclerc">Charles Leclerc</a></td>
<td style="background:#ffdf9f;"><b>3</b></td>
<td style="background:#ffffbf;"><i>1</i></td>
<td style="background:#ffffbf;"><b>1</b></td>
<td style="background:#dfffdf;">4</td>
<th>282</th>
</tr>
<tr>
<th>2</th>
<td align="left"><span class="flagicon"></span> <a href="/wiki/Artem_Markelov" title="Artem Markelov">Artem Markelov</a></td>
<td style="background:#ffffbf;"><i>1</i></td>
<td style="background:#dfffdf;">8</td>
<td style="background:#dfffdf;"><i>8</i></td>
<td style="background:#cfcfff;">9</td>
<th>210</th>
</tr>
</tbody>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_sample, "html.parser")

print("=== Testing extract_race_results_from_championship_table ===\n")

# First, let's examine the table structure
table = soup.find("table", class_="wikitable")
rows = table.find_all("tr")

print(f"Total rows in table: {len(rows)}\n")

for i, row in enumerate(rows):
    ths = row.find_all("th", recursive=False)
    tds = row.find_all("td", recursive=False)
    print(f"Row {i}: {len(ths)} <th> elements, {len(tds)} <td> elements")
    if i < 3:  # Print first few rows in detail
        print(f"  TH texts: {[th.get_text(strip=True)[:30] for th in ths[:5]]}")
        print(f"  TD texts: {[td.get_text(strip=True)[:30] for td in tds[:3]]}")
    print()

print("\n=== Now calling extract_race_results_from_championship_table ===\n")

result = extract_race_results_from_championship_table(soup, log)

print("\n=== Results ===\n")
print(f"Races found: {len(result['races'])}")
for race in result["races"]:
    print(f"  - {race['race_name']} (order: {race['race_order']}, track: {race['track_name']})")

print(f"\nStandings found: {len(result['standings'])}")
for standing in result["standings"]:
    driver = standing["driver_title"]
    position = standing.get("position", "N/A")
    points = standing.get("points", "N/A")
    print(f"  {position}. {driver}: {points} pts")

print(f"\nResults found: {len(result['results'])}")
for r in result["results"][:10]:  # Show first 10
    print(f"  {r['driver_title']}: {r['race_name']} P{r['position']}")
