"""Test that races table properly references tracks table via track_id foreign key"""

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

print("=== Testing Race-Track Relationship ===\n")

# Create a temporary database
with tempfile.NamedTemporaryFile(suffix=".db", delete=False) as tmp:
    tmp_db_path = tmp.name

try:
    db = Database(tmp_db_path, log)
    db.init_schema()  # Initialize the database schema

    # Test 1: Verify races table schema has track_id column
    print("Test 1: Verify races table schema")
    cursor = db.conn.execute("PRAGMA table_info(races)")
    columns = cursor.fetchall()

    column_names = [col[1] for col in columns]
    column_types = {col[1]: col[2] for col in columns}

    if "track_id" in column_names:
        print(f"  [PASS] track_id column exists")
    else:
        print(f"  [FAIL] track_id column not found. Columns: {column_names}")
        sys.exit(1)

    if "track_name" in column_names:
        print(f"  [FAIL] track_name column should not exist (replaced by track_id)")
        sys.exit(1)
    else:
        print(f"  [PASS] track_name column does not exist (correctly removed)")

    if column_types.get("track_id") == "INTEGER":
        print(f"  [PASS] track_id is INTEGER type")
    else:
        print(f"  [FAIL] track_id type is {column_types.get('track_id')}, expected INTEGER")
        sys.exit(1)

    # Test 1b: Verify tracks table has full_name column
    print("\nTest 1b: Verify tracks table schema")
    cursor = db.conn.execute("PRAGMA table_info(tracks)")
    columns = cursor.fetchall()

    track_column_names = [col[1] for col in columns]

    if "full_name" in track_column_names:
        print(f"  [PASS] full_name column exists in tracks table")
    else:
        print(f"  [FAIL] full_name column not found. Columns: {track_column_names}")
        sys.exit(1)

    # Test 2: Verify foreign key constraint
    print("\nTest 2: Verify foreign key constraint")
    cursor = db.conn.execute("PRAGMA foreign_key_list(races)")
    foreign_keys = cursor.fetchall()

    track_fk = None
    for fk in foreign_keys:
        if fk[3] == "track_id":
            track_fk = fk
            break

    if track_fk:
        print(f"  [PASS] Foreign key constraint exists for track_id")
        # fk format: (id, seq, table, from, to, on_update, on_delete, match)
        if track_fk[2] == "tracks":
            print(f"  [PASS] Foreign key references tracks table")
        else:
            print(f"  [FAIL] Foreign key references {track_fk[2]}, expected tracks")
            sys.exit(1)
    else:
        print(f"  [FAIL] No foreign key constraint found for track_id")
        sys.exit(1)

    # Test 3: Test functional relationship
    print("\nTest 3: Test functional relationship")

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

    # Create a test track with full_name
    track_id = db.upsert_track(
        track_name="Silverstone",
        full_name="Silverstone Circuit",
        country="United Kingdom",
        locality="Silverstone, England"
    )

    # Create a test race with track_id
    race_id = db.upsert_race(
        season_id=season_id,
        race_name="Test Race",
        race_order=1,
        track_id=track_id
    )

    # Verify the race was created with correct track_id and check full_name
    row = db.conn.execute(
        "SELECT r.race_name, r.track_id, t.name, t.full_name FROM races r LEFT JOIN tracks t ON r.track_id = t.id WHERE r.id = ?",
        (race_id,)
    ).fetchone()

    if row:
        if row["track_id"] == track_id:
            print(f"  [PASS] Race created with correct track_id ({track_id})")
        else:
            print(f"  [FAIL] Race track_id is {row['track_id']}, expected {track_id}")
            sys.exit(1)

        if row["full_name"] == "Silverstone Circuit":
            print(f"  [PASS] Track full_name '{row['full_name']}' stored correctly")
        else:
            print(f"  [FAIL] Track full_name is '{row['full_name']}', expected 'Silverstone Circuit'")
            sys.exit(1)
    else:
        print(f"  [FAIL] Race not found after insertion")
        sys.exit(1)

    # Test 4: Verify get_track_id helper method
    print("\nTest 4: Test get_track_id helper method")
    retrieved_track_id = db.get_track_id("Silverstone")

    if retrieved_track_id == track_id:
        print(f"  [PASS] get_track_id returned correct ID ({track_id})")
    else:
        print(f"  [FAIL] get_track_id returned {retrieved_track_id}, expected {track_id}")
        sys.exit(1)

    # Test with non-existent track
    nonexistent_id = db.get_track_id("Nonexistent Circuit")
    if nonexistent_id is None:
        print(f"  [PASS] get_track_id returns None for non-existent track")
    else:
        print(f"  [FAIL] get_track_id returned {nonexistent_id} for non-existent track, expected None")
        sys.exit(1)

    db.close()

    print("\n=== All Race-Track Relationship Tests Passed ===")

finally:
    # Clean up temporary database
    try:
        if os.path.exists(tmp_db_path):
            os.unlink(tmp_db_path)
    except PermissionError:
        pass  # Ignore cleanup errors on Windows
