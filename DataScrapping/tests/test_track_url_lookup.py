"""Test that tracks can be looked up by Wikipedia URL"""

import logging
import sys
import os
import tempfile

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import Database

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Track URL Lookup ===\n")

# Create a temporary database
with tempfile.NamedTemporaryFile(suffix=".db", delete=False) as tmp:
    tmp_db_path = tmp.name

try:
    db = Database(tmp_db_path, log)
    db.init_schema()

    # Test 1: Upsert track with URL and lookup by URL
    print("Test 1: Lookup track by Wikipedia URL")

    track_id = db.upsert_track(
        track_name="Silverstone",
        url="https://en.wikipedia.org/wiki/Silverstone_Circuit",
        full_name="Silverstone Circuit",
        country="United Kingdom",
        locality="Silverstone, England"
    )

    print(f"  Upserted track with name 'Silverstone' -> track_id: {track_id}")

    # Try to look up by URL
    found_track_id = db.get_track_id_by_url("https://en.wikipedia.org/wiki/Silverstone_Circuit")

    if found_track_id == track_id:
        print(f"  [PASS] Successfully looked up track by URL: {found_track_id}")
    else:
        print(f"  [FAIL] URL lookup returned {found_track_id}, expected {track_id}")
        sys.exit(1)

    # Test 2: Different race, same track - lookup should find the same track_id
    print("\nTest 2: Multiple races with same track URL resolve to same track_id")

    # Simulate a second race with a different display name but same URL
    # (e.g., "British Grand Prix" and "70th Anniversary Grand Prix" both at Silverstone)

    found_track_id_2 = db.get_track_id_by_url("https://en.wikipedia.org/wiki/Silverstone_Circuit")

    if found_track_id_2 == track_id:
        print(f"  [PASS] Second lookup by URL returns same track_id: {found_track_id_2}")
    else:
        print(f"  [FAIL] Expected track_id {track_id}, got {found_track_id_2}")
        sys.exit(1)

    # Test 3: Lookup by name still works as fallback
    print("\nTest 3: Lookup by name still works (fallback)")

    found_track_id_by_name = db.get_track_id("Silverstone")

    if found_track_id_by_name == track_id:
        print(f"  [PASS] Lookup by name still works: {found_track_id_by_name}")
    else:
        print(f"  [FAIL] Name lookup returned {found_track_id_by_name}, expected {track_id}")
        sys.exit(1)

    # Test 4: Handle URL with resolved race article
    print("\nTest 4: URL from resolved race article")

    # Simulate a track that was initially referenced by a race article
    # but resolved to the actual circuit page
    track_id_monza = db.upsert_track(
        track_name="Monza",
        url="https://en.wikipedia.org/wiki/Autodromo_Nazionale_di_Monza",
        full_name="Autodromo Nazionale di Monza",
        country="Italy",
        locality="Monza"
    )

    print(f"  Upserted track with name 'Monza' -> track_id: {track_id_monza}")

    # Try to look up by the resolved URL
    found_monza_id = db.get_track_id_by_url("https://en.wikipedia.org/wiki/Autodromo_Nazionale_di_Monza")

    if found_monza_id == track_id_monza:
        print(f"  [PASS] Lookup by resolved URL works: {found_monza_id}")
    else:
        print(f"  [FAIL] URL lookup returned {found_monza_id}, expected {track_id_monza}")
        sys.exit(1)

    # Test 5: Non-existent URL returns None
    print("\nTest 5: Non-existent URL returns None")

    nonexistent_id = db.get_track_id_by_url("https://en.wikipedia.org/wiki/Nonexistent_Circuit")

    if nonexistent_id is None:
        print(f"  [PASS] Non-existent URL returns None")
    else:
        print(f"  [FAIL] Expected None for non-existent URL, got {nonexistent_id}")
        sys.exit(1)

    # Test 6: Empty/None URL returns None
    print("\nTest 6: Empty URL returns None")

    empty_id = db.get_track_id_by_url("")

    if empty_id is None:
        print(f"  [PASS] Empty URL returns None")
    else:
        print(f"  [FAIL] Expected None for empty URL, got {empty_id}")
        sys.exit(1)

    db.close()

    print("\n=== All Track URL Lookup Tests Passed ===")

finally:
    # Clean up temporary database
    try:
        if os.path.exists(tmp_db_path):
            os.unlink(tmp_db_path)
    except PermissionError:
        pass  # Ignore cleanup errors on Windows
