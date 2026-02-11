"""Test that tracks can be looked up by races even when canonical titles differ"""

import logging
import sys
import os
import tempfile

# Add parent directory to path
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import Database, normalize_team_key, normalize_display_text

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Track-Race Lookup ===\n")

# Create a temporary database
with tempfile.NamedTemporaryFile(suffix=".db", delete=False) as tmp:
    tmp_db_path = tmp.name

try:
    db = Database(tmp_db_path, log)
    db.init_schema()

    # Test scenario: Track display name is "Silverstone" but canonical title is "Silverstone Circuit"
    # This simulates what happens when we upsert a track using the original name from races

    print("Test 1: Upsert track with display name and look it up")

    # Simulate what happens in the actual code:
    # We upsert using the original track_name (display name)
    track_name_from_race = "Silverstone"

    track_id = db.upsert_track(
        track_name=track_name_from_race,
        url="https://en.wikipedia.org/wiki/Silverstone_Circuit",
        country="United Kingdom",
        locality="Silverstone, England"
    )

    print(f"  Upserted track with name: '{track_name_from_race}' -> track_id: {track_id}")

    # Now try to look it up using the same name (as the race insertion would do)
    found_track_id = db.get_track_id(track_name_from_race)

    if found_track_id == track_id:
        print(f"  [PASS] Successfully looked up track by same name: {found_track_id}")
    else:
        print(f"  [FAIL] Lookup returned {found_track_id}, expected {track_id}")
        sys.exit(1)

    # Test 2: Verify normalization works
    print("\nTest 2: Verify normalization consistency")

    # Create a test series and season
    db.conn.execute(
        "INSERT INTO series(name, name_norm, created_at, updated_at) VALUES (?, ?, ?, ?)",
        ("Test Series", "test series", "2024-01-01", "2024-01-01")
    )
    series_id = db.conn.execute("SELECT last_insert_rowid()").fetchone()[0]

    db.conn.execute(
        """INSERT INTO seasons(series_id, year, wikipedia_pageid, wikipedia_title, source_kind, last_revid, last_fetched_at)
           VALUES (?, ?, ?, ?, ?, ?, ?)""",
        (series_id, 2024, 12345, "Test Season", "championship", 1, "2024-01-01")
    )
    season_id = db.conn.execute("SELECT last_insert_rowid()").fetchone()[0]

    # Create a race linked to the track
    race_id = db.upsert_race(
        season_id=season_id,
        race_name="British Grand Prix",
        race_order=1,
        track_id=found_track_id
    )

    # Verify the race has the correct track_id
    row = db.conn.execute(
        "SELECT r.race_name, r.track_id, t.name FROM races r LEFT JOIN tracks t ON r.track_id = t.id WHERE r.id = ?",
        (race_id,)
    ).fetchone()

    if row and row["track_id"] == track_id:
        print(f"  [PASS] Race '{row['race_name']}' correctly linked to track '{row['name']}' (track_id: {row['track_id']})")
    else:
        print(f"  [FAIL] Race not correctly linked to track")
        if row:
            print(f"       Race track_id: {row['track_id']}, expected: {track_id}")
        sys.exit(1)

    # Test 3: Verify normalized names match
    print("\nTest 3: Verify name normalization")

    # Check what name_norm is stored
    track_row = db.conn.execute(
        "SELECT name, name_norm FROM tracks WHERE id = ?",
        (track_id,)
    ).fetchone()

    expected_norm = normalize_team_key(normalize_display_text(track_name_from_race))

    if track_row["name_norm"] == expected_norm:
        print(f"  [PASS] Stored name_norm '{track_row['name_norm']}' matches expected '{expected_norm}'")
    else:
        print(f"  [FAIL] Stored name_norm '{track_row['name_norm']}' doesn't match expected '{expected_norm}'")
        sys.exit(1)

    db.close()

    print("\n=== All Track-Race Lookup Tests Passed ===")

finally:
    # Clean up temporary database
    try:
        if os.path.exists(tmp_db_path):
            os.unlink(tmp_db_path)
    except PermissionError:
        pass  # Ignore cleanup errors on Windows
