"""Test car_number validation and extraction"""

import logging
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import normalize_car_number

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Car Number Validation ===\n")

# Test cases: (input, expected_output)
test_cases = [
    # Valid single numbers
    ("44", "44"),
    ("1", "1"),
    ("99", "99"),
    ("123", "123"),

    # TBA and placeholder values (should return None)
    ("TBA", None),
    ("tba", None),
    ("TBD", None),
    ("N/A", None),
    ("—", None),
    ("-", None),
    ("–", None),
    ("NONE", None),

    # Multiple numbers with years (should extract first number)
    ("4 (2017) 1 (2018 - present)", "4"),
    ("4 (2017) 1 (2018–present)", "4"),
    ("1 (2018 - present)", "1"),
    ("44 (2020-2021) 63 (2022-present)", "44"),
    ("23 (2015) 11 (2016) 77 (2017-present)", "23"),

    # Numbers with extra text
    ("44 Racing", "44"),
    ("Number 1", "1"),
    ("Car #55", "55"),

    # Edge cases
    ("", None),
    ("   ", None),
    ("abc", None),
    ("   44   ", "44"),
    ("0", "0"),

    # Real-world examples
    ("4 (2017)\n1 (2018 - present)", "4"),
    ("44 (2020–2021) 63 (2022–present)", "44"),
]

all_passed = True

for input_val, expected in test_cases:
    result = normalize_car_number(input_val)
    if result == expected:
        status = "[PASS]"
    else:
        status = "[FAIL]"
        all_passed = False

    # Format input for display
    display_input = repr(input_val) if len(input_val) <= 30 else repr(input_val[:30] + "...")
    print(f"{status} {display_input:40} -> {repr(result):10} (expected: {repr(expected)})")

if all_passed:
    print("\n=== All Car Number Tests Passed ===")
else:
    print("\n=== Some Car Number Tests Failed ===")
    sys.exit(1)
