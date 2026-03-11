"""Test team base extraction from Wikipedia infoboxes"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import extract_team_base_from_infobox

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Team Base Extraction ===\n")

# Test 1: Infobox with "Base" field and flag
html_with_flag = """
<table class="infobox">
  <tr>
    <th>Base</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/United_Kingdom" title="United Kingdom">
          <img src="flag.png" />
        </a>
      </span>
      <a href="/wiki/Grove,_Oxfordshire">Grove</a>,
      <a href="/wiki/Oxfordshire">Oxfordshire</a>,
      <a href="/wiki/United_Kingdom">United Kingdom</a>
    </td>
  </tr>
</table>
"""
soup = BeautifulSoup(html_with_flag, "html.parser")
infobox = soup.find("table")
result = extract_team_base_from_infobox(infobox)
print(f"Test 1 - Base with flag and links: {result}")
assert result == "United Kingdom", f"Expected 'United Kingdom', got {result}"
print("  [PASS]\n")

# Test 2: Infobox with "Headquarters" field (no flag)
html_hq = """
<table class="infobox">
  <tr>
    <th>Headquarters</th>
    <td>
      <a href="/wiki/Maranello">Maranello</a>,
      <a href="/wiki/Italy">Italy</a>
    </td>
  </tr>
</table>
"""
soup = BeautifulSoup(html_hq, "html.parser")
infobox = soup.find("table")
result = extract_team_base_from_infobox(infobox)
print(f"Test 2 - Headquarters with country link: {result}")
assert result == "Italy", f"Expected 'Italy', got {result}"
print("  [PASS]\n")

# Test 3: Infobox with text only (no links)
html_text = """
<table class="infobox">
  <tr>
    <th>Based in</th>
    <td>Monaco</td>
  </tr>
</table>
"""
soup = BeautifulSoup(html_text, "html.parser")
infobox = soup.find("table")
result = extract_team_base_from_infobox(infobox)
print(f"Test 3 - Text-only base: {result}")
assert result == "Monaco", f"Expected 'Monaco', got {result}"
print("  [PASS]\n")

# Test 4: Infobox with no base field
html_no_base = """
<table class="infobox">
  <tr>
    <th>Team Principal</th>
    <td>John Doe</td>
  </tr>
  <tr>
    <th>Founded</th>
    <td>2020</td>
  </tr>
</table>
"""
soup = BeautifulSoup(html_no_base, "html.parser")
infobox = soup.find("table")
result = extract_team_base_from_infobox(infobox)
print(f"Test 4 - No base field: {result}")
assert result is None, f"Expected None, got {result}"
print("  [PASS]\n")

# Test 5: Infobox with "Location" field
html_location = """
<table class="infobox">
  <tr>
    <th>Location</th>
    <td>
      <a href="/wiki/Woking">Woking</a>,
      <a href="/wiki/United_Kingdom">United Kingdom</a>
    </td>
  </tr>
</table>
"""
soup = BeautifulSoup(html_location, "html.parser")
infobox = soup.find("table")
result = extract_team_base_from_infobox(infobox)
print(f"Test 5 - Location field: {result}")
assert result == "United Kingdom", f"Expected 'United Kingdom', got {result}"
print("  [PASS]\n")

print("=== All Team Base Extraction Tests Passed ===")
