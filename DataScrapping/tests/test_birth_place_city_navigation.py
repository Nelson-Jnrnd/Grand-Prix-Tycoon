"""Test that birth place extraction navigates to city page when country not found in cell"""

import logging
from bs4 import BeautifulSoup
import sys
import os
from unittest.mock import Mock

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_country_from_birth_place

# Set up logging
logging.basicConfig(level=logging.DEBUG, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Birth Place City Navigation ===\n")

all_passed = True

# Test 1: Birth place with country in text (no navigation needed)
print("Test 1: Birth place with country in text")

birth_place_html = """
<td>
  <a href="/wiki/Paris">Paris</a>, France
</td>
"""

soup = BeautifulSoup(birth_place_html, "html.parser")
td = soup.find("td")

country = extract_country_from_birth_place(td)

if country == "France":
    print(f"  [PASS] Extracted country from text: {country}")
else:
    print(f"  [FAIL] Expected 'France', got '{country}'")
    all_passed = False

# Test 2: Birth place with only city link (needs navigation)
print("\nTest 2: Birth place with only city link (mocked navigation)")

birth_place_html_city_only = """
<td>
  <a href="/wiki/Sakhir" title="Sakhir">Sakhir</a>
</td>
"""

soup = BeautifulSoup(birth_place_html_city_only, "html.parser")
td = soup.find("td")

# Mock WikiClient
mock_wc = Mock()

# Mock resolve_titles_to_pageids to return a pageid for Sakhir
mock_wc.resolve_titles_to_pageids.return_value = {"Sakhir": 12345}

# Mock parse_page_html to return HTML with infobox containing country
city_page_html = """
<html>
<body>
<table class="infobox">
  <tr>
    <th>Country</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/Bahrain" title="Bahrain">
          <img src="flag.png" alt="Flag of Bahrain">
        </a>
      </span>
      <a href="/wiki/Bahrain">Bahrain</a>
    </td>
  </tr>
</table>
</body>
</html>
"""

mock_wc.parse_page_html.return_value = {
    "parse": {
        "text": city_page_html
    }
}

country = extract_country_from_birth_place(td, mock_wc, log)

if country == "Bahrain":
    print(f"  [PASS] Extracted country from city page: {country}")
else:
    print(f"  [FAIL] Expected 'Bahrain', got '{country}'")
    all_passed = False

# Verify that the WikiClient methods were called
if mock_wc.resolve_titles_to_pageids.called:
    print(f"  [PASS] WikiClient.resolve_titles_to_pageids was called")
else:
    print(f"  [FAIL] WikiClient.resolve_titles_to_pageids was not called")
    all_passed = False

if mock_wc.parse_page_html.called:
    print(f"  [PASS] WikiClient.parse_page_html was called")
else:
    print(f"  [FAIL] WikiClient.parse_page_html was not called")
    all_passed = False

# Test 3: Birth place without WikiClient (should return None)
print("\nTest 3: Birth place with only city link but no WikiClient")

soup = BeautifulSoup(birth_place_html_city_only, "html.parser")
td = soup.find("td")

country = extract_country_from_birth_place(td)

if country is None:
    print(f"  [PASS] Returned None when WikiClient not provided")
else:
    print(f"  [FAIL] Expected None, got '{country}'")
    all_passed = False

# Test 4: Birth place with flag icon (should extract from flag)
print("\nTest 4: Birth place with flag icon")

birth_place_html_with_flag = """
<td>
  <span class="flagicon">
    <a href="/wiki/United_Kingdom" title="United Kingdom">
      <img src="flag.png" alt="Flag of United Kingdom">
    </a>
  </span>
  <a href="/wiki/London">London</a>
</td>
"""

soup = BeautifulSoup(birth_place_html_with_flag, "html.parser")
td = soup.find("td")

country = extract_country_from_birth_place(td)

if country == "United Kingdom":
    print(f"  [PASS] Extracted country from flag icon: {country}")
else:
    print(f"  [FAIL] Expected 'United Kingdom', got '{country}'")
    all_passed = False

# Test 5: City page without infobox (should return None)
print("\nTest 5: City page without infobox")

soup = BeautifulSoup(birth_place_html_city_only, "html.parser")
td = soup.find("td")

mock_wc2 = Mock()
mock_wc2.resolve_titles_to_pageids.return_value = {"Sakhir": 12345}
mock_wc2.parse_page_html.return_value = {
    "parse": {
        "text": "<html><body><p>Some text</p></body></html>"
    }
}

country = extract_country_from_birth_place(td, mock_wc2, log)

if country is None:
    print(f"  [PASS] Returned None when city page has no infobox")
else:
    print(f"  [FAIL] Expected None, got '{country}'")
    all_passed = False

if all_passed:
    print("\n=== All Birth Place City Navigation Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
