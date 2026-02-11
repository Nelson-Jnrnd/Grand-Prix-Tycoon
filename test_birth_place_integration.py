"""Integration test for birth place country extraction with city navigation"""

import logging
from bs4 import BeautifulSoup
import sys
import os
from unittest.mock import Mock

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_country_from_birth_place

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Birth Place Country Extraction Integration Test ===\n")

# Scenario 1: Driver born in a well-known city with country in text
print("Scenario 1: Lewis Hamilton - Born in Stevenage, England")
print("  Expected: Extract 'United Kingdom' from flag or text")

hamilton_birth_place = """
<td>
  <span class="flagicon">
    <a href="/wiki/United_Kingdom" title="United Kingdom">
      <img src="flag.png" alt="Flag of United Kingdom">
    </a>
  </span>
  <a href="/wiki/Stevenage">Stevenage</a>, <a href="/wiki/England">England</a>
</td>
"""

soup = BeautifulSoup(hamilton_birth_place, "html.parser")
td = soup.find("td")
country = extract_country_from_birth_place(td)
print(f"  Result: {country}")
print(f"  [{'PASS' if country == 'United Kingdom' else 'FAIL'}]\n")

# Scenario 2: Driver born in less common city without country in text
print("Scenario 2: Driver born in Sakhir (needs city page navigation)")
print("  Expected: Navigate to Sakhir page, extract 'Bahrain' from infobox")

sakhir_birth_place = """
<td>
  <a href="/wiki/Sakhir" title="Sakhir">Sakhir</a>
</td>
"""

# Mock WikiClient to simulate city page fetch
mock_wc = Mock()
mock_wc.resolve_titles_to_pageids.return_value = {"Sakhir": 12345}

sakhir_city_page = """
<html>
<body>
<table class="infobox">
  <tr>
    <th>Country</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/Bahrain"><img src="flag.png" alt="Bahrain flag"></a>
      </span>
      <a href="/wiki/Bahrain">Bahrain</a>
    </td>
  </tr>
  <tr>
    <th>Population</th>
    <td>66,000</td>
  </tr>
</table>
</body>
</html>
"""

mock_wc.parse_page_html.return_value = {"parse": {"text": sakhir_city_page}}

soup = BeautifulSoup(sakhir_birth_place, "html.parser")
td = soup.find("td")
country = extract_country_from_birth_place(td, mock_wc, log)
print(f"  Result: {country}")
print(f"  [{'PASS' if country == 'Bahrain' else 'FAIL'}]\n")

# Scenario 3: Multiple links in birth place
print("Scenario 3: Birth place with city and country links")
print("  Expected: Extract country from links")

multi_link_birth_place = """
<td>
  <a href="/wiki/Monte_Carlo">Monte Carlo</a>, <a href="/wiki/Monaco">Monaco</a>
</td>
"""

soup = BeautifulSoup(multi_link_birth_place, "html.parser")
td = soup.find("td")
country = extract_country_from_birth_place(td)
print(f"  Result: {country}")
print(f"  [{'PASS' if country == 'Monaco' else 'FAIL'}]\n")

# Scenario 4: City with state/region before country
print("Scenario 4: US city with state")
print("  Expected: Extract 'United States' from text")

us_birth_place = """
<td>
  <a href="/wiki/Austin,_Texas">Austin</a>, Texas, United States
</td>
"""

soup = BeautifulSoup(us_birth_place, "html.parser")
td = soup.find("td")
country = extract_country_from_birth_place(td)
print(f"  Result: {country}")
print(f"  [{'PASS' if country == 'United States' else 'FAIL'}]\n")

# Scenario 5: City page with "Nation" field instead of "Country"
print("Scenario 5: City page with 'Nation' field in infobox")
print("  Expected: Extract country from 'Nation' field")

city_with_nation_field = """
<td>
  <a href="/wiki/Some_City" title="Some City">Some City</a>
</td>
"""

mock_wc2 = Mock()
mock_wc2.resolve_titles_to_pageids.return_value = {"Some City": 54321}

city_page_with_nation = """
<html>
<body>
<table class="infobox">
  <tr>
    <th>Nation</th>
    <td>
      <a href="/wiki/Germany">Germany</a>
    </td>
  </tr>
</table>
</body>
</html>
"""

mock_wc2.parse_page_html.return_value = {"parse": {"text": city_page_with_nation}}

soup = BeautifulSoup(city_with_nation_field, "html.parser")
td = soup.find("td")
country = extract_country_from_birth_place(td, mock_wc2, log)
print(f"  Result: {country}")
print(f"  [{'PASS' if country == 'Germany' else 'FAIL'}]\n")

print("=== Integration Test Complete ===")
print("\nSummary:")
print("  The extract_country_from_birth_place function now:")
print("  1. First tries to extract from flag icons (fastest)")
print("  2. Then tries to extract from links in the cell")
print("  3. Then tries to parse country names from text")
print("  4. Finally, if WikiClient is provided, navigates to city page")
print("     and extracts country from its infobox")
print("\nThis provides a robust fallback chain for extracting country")
print("information from birth place cells in various Wikipedia formats.")
