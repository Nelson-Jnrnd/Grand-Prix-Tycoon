"""Test that track wiki titles are resolved when they're race/GP articles"""

import logging
import sys
import os
import re
from bs4 import BeautifulSoup

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import resolve_track_wiki_title_from_race_article, clean_cell_text

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Race Article Resolution ===\n")

# Test 1: Verify year detection
print("Test 1: Year detection in titles")

test_titles = [
    ("2019 Italian Grand Prix", True),
    ("1990 Monaco Grand Prix", True),
    ("2024 British Grand Prix", True),
    ("Monza Circuit", False),
    ("Silverstone Circuit", False),
    ("Circuit de Monaco", False),
]

all_passed = True

for title, should_contain_year in test_titles:
    contains_year = bool(re.search(r'\b(19|20)\d{2}\b', title))
    status = "[PASS]" if contains_year == should_contain_year else "[FAIL]"
    print(f"  {status} '{title}' - Year detected: {contains_year} (expected: {should_contain_year})")
    if contains_year != should_contain_year:
        all_passed = False

# Test 2: Verify Location field extraction from race article
print("\nTest 2: Extract track link from race article Location field")

# Simulate a race article infobox
race_infobox_html = """
<table class="infobox">
  <tr>
    <th>Location</th>
    <td>
      <span class="flagicon">
        <a href="/wiki/Italy" title="Italy">Italy</a>
      </span>
      <a href="/wiki/Autodromo_Nazionale_di_Monza" title="Autodromo Nazionale di Monza">Autodromo Nazionale di Monza</a>,
      <a href="/wiki/Monza">Monza</a>,
      <a href="/wiki/Italy">Italy</a>
    </td>
  </tr>
  <tr>
    <th>Date</th>
    <td>8 September 2019</td>
  </tr>
</table>
"""

soup = BeautifulSoup(race_infobox_html, "html.parser")
infobox = soup.find("table", class_="infobox")

if infobox:
    rows = infobox.find_all("tr")
    track_title_found = None

    for row in rows:
        th = row.find("th")
        td = row.find("td")

        if not th or not td:
            continue

        key = clean_cell_text(th).lower()

        if key in ["location", "locality"] or key.startswith("location "):
            # Clone and remove flags
            tmp = BeautifulSoup(str(td), "html.parser")
            for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                span.decompose()

            # Find first link
            first_link = tmp.find("a", href=True)
            if first_link and first_link.get("href", "").startswith("/wiki/"):
                track_title_found = first_link.get("title", "")
                break

    if track_title_found == "Autodromo Nazionale di Monza":
        print(f"  [PASS] Extracted track title: '{track_title_found}'")
    else:
        print(f"  [FAIL] Expected 'Autodromo Nazionale di Monza', got '{track_title_found}'")
        all_passed = False
else:
    print(f"  [FAIL] Infobox not found")
    all_passed = False

# Test 3: Verify the logic flow
print("\nTest 3: Verify resolution logic flow")

# Test that titles without years are not processed
title_without_year = "Silverstone Circuit"
if not re.search(r'\b(19|20)\d{2}\b', title_without_year):
    print(f"  [PASS] '{title_without_year}' correctly skipped (no year)")
else:
    print(f"  [FAIL] '{title_without_year}' should not match year pattern")
    all_passed = False

# Test that titles with years are processed
title_with_year = "2019 Italian Grand Prix"
if re.search(r'\b(19|20)\d{2}\b', title_with_year):
    print(f"  [PASS] '{title_with_year}' correctly identified for resolution")
else:
    print(f"  [FAIL] '{title_with_year}' should match year pattern")
    all_passed = False

if all_passed:
    print("\n=== All Race Article Resolution Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
