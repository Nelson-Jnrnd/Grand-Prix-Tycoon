"""Test improved nationality extraction from various sources"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import (
    extract_country_from_flag_icon,
    extract_country_from_birth_place,
    extract_country_from_wiki_link,
    normalize_nationality,
)

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Nationality Extraction Functions ===\n")

# Test 1: extract_country_from_wiki_link
print("Test 1: extract_country_from_wiki_link")
test_cases = [
    ("/wiki/France", "France", "France"),
    ("/wiki/United_States", "United States", "United States"),
    ("/wiki/Monaco", "Monaco", "Monaco"),
    ("/wiki/São_Paulo", "São Paulo", None),  # City, not country
    ("/wiki/London", "London", None),  # City, not country
]

for href, text, expected in test_cases:
    result = extract_country_from_wiki_link(href, text)
    status = "[PASS]" if result == expected else "[FAIL]"
    print(f"  {status} {text} -> {result} (expected: {expected})")

# Test 2: extract_country_from_flag_icon
print("\nTest 2: extract_country_from_flag_icon")

# HTML with flag icon (link with text)
html_with_flag_link = """
<td>
  <span class="flagicon">
    <a href="/wiki/France" title="France">France</a>
  </span>
</td>
"""
soup = BeautifulSoup(html_with_flag_link, "html.parser")
td = soup.find("td")
result = extract_country_from_flag_icon(td)
status = "[PASS]" if result == "France" else "[FAIL]"
print(f"  {status} Flag icon with link: {result} (expected: France)")

# HTML with flag icon (img with alt text)
html_with_flag_img = """
<td>
  <span class="flagicon">
    <img src="flag.png" alt="Flag of Germany" />
  </span>
</td>
"""
soup = BeautifulSoup(html_with_flag_img, "html.parser")
td = soup.find("td")
result = extract_country_from_flag_icon(td)
status = "[PASS]" if result == "Germany" else "[FAIL]"
print(f"  {status} Flag icon with img alt: {result} (expected: Germany)")

# Test 3: extract_country_from_birth_place
print("\nTest 3: extract_country_from_birth_place")

test_birth_places = [
    # Birth place with flag icon and links
    ("""
    <td>
      <span class="flagicon">
        <a href="/wiki/Monaco" title="Monaco"><img src="flag.png" /></a>
      </span>
      <a href="/wiki/Monte_Carlo">Monte Carlo</a>,
      <a href="/wiki/Monaco">Monaco</a>
    </td>
    """, "Monaco"),

    # Birth place with country link (no flag)
    ("""
    <td>
      <a href="/wiki/Paris">Paris</a>,
      <a href="/wiki/France">France</a>
    </td>
    """, "France"),

    # Birth place with text only
    ("""
    <td>New York City, United States</td>
    """, "United States"),
]

for html, expected in test_birth_places:
    soup = BeautifulSoup(html, "html.parser")
    td = soup.find("td")
    result = extract_country_from_birth_place(td)
    status = "[PASS]" if result == expected else "[FAIL]"
    print(f"  {status} Birth place -> {result} (expected: {expected})")

# Test 4: normalize_nationality with expanded demonyms
print("\nTest 4: normalize_nationality with expanded demonyms")

demonym_tests = [
    ("British", "United Kingdom"),
    ("French", "France"),
    ("German", "Germany"),
    ("Monégasque", "Monaco"),
    ("Brazilian", "Brazil"),
    ("Australian", "Australia"),
    ("Singaporean", "Singapore"),
    ("South Korean", "South Korea"),
    ("Filipino", "Philippines"),
    ("British / Italian", "United Kingdom, Italy"),  # Dual nationality
]

for demonym, expected in demonym_tests:
    result = normalize_nationality(demonym)
    status = "[PASS]" if result == expected else "[FAIL]"
    print(f"  {status} {demonym} -> {result} (expected: {expected})")

print("\n=== All Nationality Extraction Tests Complete ===")
