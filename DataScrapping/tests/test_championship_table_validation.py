"""Test that find_championship_table validates table structure"""

import logging
from bs4 import BeautifulSoup
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import find_championship_table

# Set up logging
logging.basicConfig(level=logging.WARNING, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Championship Table Validation ===\n")

all_passed = True

# Test 1: Valid championship table with Pos. and Driver columns
print("Test 1: Valid table with Pos. and Driver columns")
html_valid = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Pos.</th>
<th>Driver</th>
<th>Points</th>
</tr>
<tr>
<td>1</td>
<td>Lewis Hamilton</td>
<td>100</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_valid, "html.parser")
table = find_championship_table(soup)

if table:
    print("  [PASS] Valid table found")
else:
    print("  [FAIL] Valid table should be found")
    all_passed = False

# Test 2: Invalid table without Pos column
print("\nTest 2: Invalid table without Position column")
html_no_pos = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Rank</th>
<th>Driver</th>
<th>Points</th>
</tr>
<tr>
<td>1</td>
<td>Lewis Hamilton</td>
<td>100</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_no_pos, "html.parser")
table = find_championship_table(soup)

if not table:
    print("  [PASS] Invalid table correctly rejected (no position column)")
else:
    print("  [FAIL] Table without position column should be rejected")
    all_passed = False

# Test 3: Invalid table without Driver column
print("\nTest 3: Invalid table without Driver column")
html_no_driver = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Pos.</th>
<th>Name</th>
<th>Points</th>
</tr>
<tr>
<td>1</td>
<td>Lewis Hamilton</td>
<td>100</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_no_driver, "html.parser")
table = find_championship_table(soup)

if not table:
    print("  [PASS] Invalid table correctly rejected (no driver column)")
else:
    print("  [FAIL] Table without driver column should be rejected")
    all_passed = False

# Test 4: Multiple tables, only one valid
print("\nTest 4: Multiple tables, find the valid one")
html_multiple = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Team</th>
<th>Points</th>
</tr>
<tr>
<td>Team A</td>
<td>100</td>
</tr>
</table>
<table class="wikitable">
<tr>
<th>Pos</th>
<th>Driver</th>
<th>Points</th>
</tr>
<tr>
<td>1</td>
<td>Lewis Hamilton</td>
<td>100</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_multiple, "html.parser")
table = find_championship_table(soup)

if table:
    # Verify it's the correct table (second one with Pos and Driver)
    headers = table.find("tr").find_all(["th", "td"])
    header_texts = [h.get_text(strip=True).lower() for h in headers]
    if "pos" in header_texts and "driver" in header_texts:
        print("  [PASS] Found the correct valid table among multiple tables")
    else:
        print("  [FAIL] Found a table but not the correct one")
        all_passed = False
else:
    print("  [FAIL] Should find the valid table")
    all_passed = False

# Test 5: Valid table with "Position" instead of "Pos."
print("\nTest 5: Valid table with 'Position' header")
html_position = """
<html>
<body>
<h3 id="Drivers'_championship">Drivers' championship</h3>
<table class="wikitable">
<tr>
<th>Position</th>
<th>Driver</th>
<th>Points</th>
</tr>
<tr>
<td>1</td>
<td>Lewis Hamilton</td>
<td>100</td>
</tr>
</table>
</body>
</html>
"""

soup = BeautifulSoup(html_position, "html.parser")
table = find_championship_table(soup)

if table:
    print("  [PASS] Table with 'Position' header found")
else:
    print("  [FAIL] Table with 'Position' should be accepted")
    all_passed = False

if all_passed:
    print("\n=== All Championship Table Validation Tests Passed ===")
else:
    print("\n=== Some Tests Failed ===")
    sys.exit(1)
