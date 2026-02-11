"""Test that Capacity field is not incorrectly matched as Location field"""

# Test the condition logic
test_keys = [
    ("location", True),
    ("locality", True),
    ("location area", True),
    ("capacity", False),
    ("city", False),
    ("town", False),
]

print("=== Testing Location Field Matching ===\n")

all_passed = True

for key, expected_match in test_keys:
    # Old buggy condition
    old_matches = any(x in key for x in ["location", "city", "town", "locality"])

    # New fixed condition
    new_matches = key in ["location", "locality"] or key.startswith("location ")

    status_old = "[BUG]" if old_matches and not expected_match else "[OK]"
    status_new = "[PASS]" if new_matches == expected_match else "[FAIL]"

    print(f"Key: '{key}'")
    print(f"  Expected match: {expected_match}")
    print(f"  Old condition: {old_matches} {status_old}")
    print(f"  New condition: {new_matches} {status_new}")

    if new_matches != expected_match:
        all_passed = False

    print()

if all_passed:
    print("=== All Tests Passed ===")
else:
    print("=== Some Tests Failed ===")
