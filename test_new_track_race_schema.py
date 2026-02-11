"""Test the new track and race schema"""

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

print("=== Testing New Track and Race Schema ===\n")

# Create a temporary database
with tempfile.NamedTemporaryFile(suffix=".db", delete=False) as tmp:
    tmp_db_path = tmp.name

try:
    db = Database(tmp_db_path, log)
    db.init_schema()

    # Test 1: Verify tracks table schema
    print("Test 1: Verify tracks table schema")
    cursor = db.conn.execute("PRAGMA table_info(tracks)")
    columns = cursor.fetchall()

    column_names = [col[1] for col in columns]

    # Check that old columns are removed
    if "name" in column_names or "name_norm" in column_names:
        print(f"  [FAIL] Old columns 'name' or 'name_norm' still exist")
        print(f"  Columns: {column_names}")
        sys.exit(1)
    else:
        print(f"  [PASS] Old columns 'name' and 'name_norm' removed")

    # Check that new columns exist
    if "full_name" in column_names and "full_name_norm" in column_names:
        print(f"  [PASS] New columns 'full_name' and 'full_name_norm' exist")
    else:
        print(f"  [FAIL] New columns not found. Columns: {column_names}")
        sys.exit(1)

    # Test 2: Verify races table has name column
    print("\nTest 2: Verify races table schema")
    cursor = db.conn.execute("PRAGMA table_info(races)")
    columns = cursor.fetchall()

    race_column_names = [col[1] for col in columns]

    if "name" in race_column_names:
        print(f"  [PASS] 'name' column exists in races table")
    else:
        print(f"  [FAIL] 'name' column not found. Columns: {race_column_names}")
        sys.exit(1)

    # Test 3: Upsert track by full_name
    print("\nTest 3: Upsert track by full_name")

    track_id = db.upsert_track(
        full_name="Silverstone Circuit",
        url="https://en.wikipedia.org/wiki/Silverstone_Circuit",
        country="United Kingdom",
        locality="Silverstone, England"
    )

    print(f"  Upserted track 'Silverstone Circuit' -> track_id: {track_id}")

    # Verify track was inserted correctly
    row = db.conn.execute(
        "SELECT full_name, full_name_norm, url, country FROM tracks WHERE id = ?",
        (track_id,)
    ).fetchone()

    if row and row["full_name"] == "Silverstone Circuit":
        print(f"  [PASS] Track stored with correct full_name")
    else:
        print(f"  [FAIL] Track full_name mismatch")
        sys.exit(1)

    # Test 4: Look up track by full_name
    print("\nTest 4: Look up track by full_name")

    found_track_id = db.get_track_id("Silverstone Circuit")

    if found_track_id == track_id:
        print(f"  [PASS] Track found by full_name: {found_track_id}")
    else:
        print(f"  [FAIL] Expected track_id {track_id}, got {found_track_id}")
        sys.exit(1)

    # Test 5: Look up track by URL
    print("\nTest 5: Look up track by URL")

    found_track_id_by_url = db.get_track_id_by_url("https://en.wikipedia.org/wiki/Silverstone_Circuit")

    if found_track_id_by_url == track_id:
        print(f"  [PASS] Track found by URL: {found_track_id_by_url}")
    else:
        print(f"  [FAIL] Expected track_id {track_id}, got {found_track_id_by_url}")
        sys.exit(1)

    # Test 6: Create race with Wikipedia title
    print("\nTest 6: Create race with Wikipedia title")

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

    # Create a race with Wikipedia title
    race_id = db.upsert_race(
        season_id=season_id,
        race_name="British Grand Prix",
        race_order=1,
        track_id=track_id,
        name="2024 British Grand Prix"
    )

    print(f"  Created race -> race_id: {race_id}")

    # Verify race was created correctly
    row = db.conn.execute(
        "SELECT name, race_name, track_id FROM races WHERE id = ?",
        (race_id,)
    ).fetchone()

    if row and row["name"] == "2024 British Grand Prix":
        print(f"  [PASS] Race stored with correct Wikipedia title: '{row['name']}'")
    else:
        print(f"  [FAIL] Race name mismatch. Got: {row['name'] if row else 'None'}")
        sys.exit(1)

    if row and row["race_name"] == "British Grand Prix":
        print(f"  [PASS] Race stored with correct display name: '{row['race_name']}'")
    else:
        print(f"  [FAIL] Race race_name mismatch")
        sys.exit(1)

    if row and row["track_id"] == track_id:
        print(f"  [PASS] Race correctly linked to track")
    else:
        print(f"  [FAIL] Race track_id mismatch")
        sys.exit(1)

    # Test 7: Multiple races at same track
    print("\nTest 7: Multiple races at same track")

    race_id_2 = db.upsert_race(
        season_id=season_id,
        race_name="70th Anniversary Grand Prix",
        race_order=2,
        track_id=track_id,
        name="2024 70th Anniversary Grand Prix"
    )

    print(f"  Created second race -> race_id: {race_id_2}")

    # Verify both races point to same track
    rows = db.conn.execute(
        "SELECT name, race_name, track_id FROM races WHERE season_id = ? ORDER BY race_order",
        (season_id,)
    ).fetchall()

    if len(rows) == 2:
        print(f"  [PASS] Both races created")
    else:
        print(f"  [FAIL] Expected 2 races, found {len(rows)}")
        sys.exit(1)

    if all(row["track_id"] == track_id for row in rows):
        print(f"  [PASS] Both races correctly linked to same track")
    else:
        print(f"  [FAIL] Races have different track_ids")
        sys.exit(1)

    # Test 8: Track normalization works correctly
    print("\nTest 8: Track normalization works correctly")

    # Try to insert the same track with different casing
    track_id_2 = db.upsert_track(
        full_name="silverstone circuit",  # Different casing
        country="UK"
    )

    if track_id_2 == track_id:
        print(f"  [PASS] Normalization works - same track returned: {track_id_2}")
    else:
        print(f"  [FAIL] Normalization failed - got new track_id: {track_id_2}")
        sys.exit(1)

    db.close()

    print("\n=== All New Schema Tests Passed ===")

finally:
    # Clean up temporary database
    try:
        if os.path.exists(tmp_db_path):
            os.unlink(tmp_db_path)
    except PermissionError:
        pass  # Ignore cleanup errors on Windows
