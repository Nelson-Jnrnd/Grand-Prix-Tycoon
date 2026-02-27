"""
Add performance indexes to the FIA drivers database.
Run this script once to improve query performance for the Drivers page.
"""

import sqlite3
import os

def add_indexes(db_path: str):
    """Add missing indexes for better query performance."""

    indexes_to_create = [
        # entry_drivers indexes
        ("idx_entry_drivers_driver_id", "entry_drivers", "driver_id"),

        # seasons indexes
        ("idx_seasons_year", "seasons", "year"),
        ("idx_seasons_series_id", "seasons", "series_id"),

        # entries indexes
        ("idx_entries_team_id", "entries", "team_id"),

        # results indexes
        ("idx_results_driver_pageid", "results", "driver_pageid"),
        ("idx_results_driver_id", "results", "driver_id"),

        # drivers indexes
        ("idx_drivers_nationality", "drivers", "nationality"),
    ]

    conn = sqlite3.connect(db_path)
    cursor = conn.cursor()

    # Get existing indexes
    cursor.execute("SELECT name FROM sqlite_master WHERE type='index'")
    existing_indexes = {row[0] for row in cursor.fetchall()}

    created_count = 0
    skipped_count = 0

    for index_name, table_name, column_name in indexes_to_create:
        if index_name in existing_indexes:
            print(f"  SKIP: {index_name} already exists")
            skipped_count += 1
        else:
            try:
                sql = f"CREATE INDEX {index_name} ON {table_name}({column_name})"
                print(f"  CREATE: {sql}")
                cursor.execute(sql)
                created_count += 1
            except sqlite3.Error as e:
                print(f"  ERROR creating {index_name}: {e}")

    # Also add composite indexes for common query patterns
    composite_indexes = [
        ("idx_entry_drivers_driver_entry", "entry_drivers", "driver_id, entry_id"),
        ("idx_results_race_driver", "results", "race_id, driver_id"),
    ]

    for index_name, table_name, columns in composite_indexes:
        if index_name in existing_indexes:
            print(f"  SKIP: {index_name} already exists")
            skipped_count += 1
        else:
            try:
                sql = f"CREATE INDEX {index_name} ON {table_name}({columns})"
                print(f"  CREATE: {sql}")
                cursor.execute(sql)
                created_count += 1
            except sqlite3.Error as e:
                print(f"  ERROR creating {index_name}: {e}")

    conn.commit()

    # Run ANALYZE to update statistics
    print("\n  Running ANALYZE to update query planner statistics...")
    cursor.execute("ANALYZE")

    conn.close()

    print(f"\nDone! Created {created_count} indexes, skipped {skipped_count} existing indexes.")


if __name__ == "__main__":
    # Path relative to this script
    script_dir = os.path.dirname(os.path.abspath(__file__))
    db_path = os.path.join(
        script_dir,
        "..",
        "GrandPrixTycoon",
        "GrandPrixTycoon.App",
        "Resources",
        "Raw",
        "data",
        "fia_drivers.sqlite"
    )

    if not os.path.exists(db_path):
        print(f"Database not found at: {db_path}")
        exit(1)

    print(f"Adding indexes to: {db_path}\n")
    add_indexes(db_path)
