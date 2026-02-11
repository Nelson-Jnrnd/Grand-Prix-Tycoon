"""Test location field parsing into locality and country"""

import logging
import sys
import os

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import parse_location_field

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Location Field Parsing ===\n")

# Test cases: (input, expected_locality, expected_country)
test_cases = [
    # Simple cases
    ("Chennai, India", "Chennai", "India"),
    ("Monaco", None, "Monaco"),
    ("Paris, France", "Paris", "France"),

    # Multi-part locations
    ("Irungattukottai, Chennai, India", "Irungattukottai, Chennai", "India"),
    ("Silverstone, England, United Kingdom", "Silverstone, England", "United Kingdom"),
    ("São Paulo, Brazil", "São Paulo", "Brazil"),

    # More complex cases
    ("Montmeló, Barcelona, Spain", "Montmeló, Barcelona", "Spain"),
    ("Spielberg, Styria, Austria", "Spielberg, Styria", "Austria"),

    # Edge cases
    ("—", None, None),
    ("-", None, None),
    ("", None, None),
    ("   ", None, None),

    # Non-country last part
    ("Some City, Some Region", "Some City, Some Region", None),
]

all_passed = True

for input_val, expected_locality, expected_country in test_cases:
    locality, country = parse_location_field(input_val)

    if locality == expected_locality and country == expected_country:
        status = "[PASS]"
    else:
        status = "[FAIL]"
        all_passed = False

    # Format for display
    display_input = repr(input_val) if len(input_val) <= 40 else repr(input_val[:40] + "...")
    print(f"{status} {display_input:45} -> locality={repr(locality)}, country={repr(country)}")
    if locality != expected_locality or country != expected_country:
        print(f"       Expected: locality={repr(expected_locality)}, country={repr(expected_country)}")

if all_passed:
    print("\n=== All Location Parsing Tests Passed ===")
else:
    print("\n=== Some Location Parsing Tests Failed ===")
    sys.exit(1)
