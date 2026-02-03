"""Test script to verify database schema has correct column types"""

import sqlite3
import sys
import os
import tempfile

# Add parent directory to path to import scrapping_drivers
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "DataScrapping"))
from scrapping_drivers import Database, parse_int_or_none, parse_float_or_none
import logging

# Set up logging
logging.basicConfig(level=logging.INFO, format="%(message)s")
log = logging.getLogger(__name__)

print("=== Testing Database Schema Types ===\n")

# Create a temporary database
with tempfile.NamedTemporaryFile(suffix=".db", delete=False) as tmp:
    tmp_db_path = tmp.name

try:
    db = Database(tmp_db_path, log)

    # Check what tables exist
    cursor = db.conn.execute("SELECT name FROM sqlite_master WHERE type='table'")
    tables = cursor.fetchall()
    print(f"Tables in database: {[t[0] for t in tables]}\n")

    # Query the schema for driver_season_results table
    cursor = db.conn.execute("PRAGMA table_info(driver_season_results)")
    columns = cursor.fetchall()
    print(f"Raw columns result: {columns}\n")

    print("driver_season_results table columns:")
    column_types = {}
    for col in columns:
        col_id, name, col_type, not_null, default_val, is_pk = col
        column_types[name] = col_type

    print(f"  Found {len(column_types)} columns")
    for name, col_type in column_types.items():
        print(f"  {name}: {col_type}")

    print("\nVerifying numeric column types:")
    expected_types = {
        "races": "INTEGER",
        "wins": "INTEGER",
        "poles": "INTEGER",
        "fastest_laps": "INTEGER",
        "podiums": "INTEGER",
        "points": "REAL",
        "position": "TEXT",
    }

    all_correct = True
    for col_name, expected_type in expected_types.items():
        actual_type = column_types.get(col_name, "NOT FOUND")
        if actual_type == expected_type:
            print(f"  [PASS] {col_name}: {actual_type}")
        else:
            print(f"  [FAIL] {col_name}: expected {expected_type}, got {actual_type}")
            all_correct = False

    # Test entry_drivers table
    cursor = db.conn.execute("PRAGMA table_info(entry_drivers)")
    columns = cursor.fetchall()

    print("\nentry_drivers table columns:")
    column_types = {}
    for col in columns:
        col_id, name, col_type, not_null, default_val, is_pk = col
        column_types[name] = col_type
        if name in ["position", "points"]:
            print(f"  {name}: {col_type}")

    print("\nVerifying entry_drivers numeric column types:")
    expected_types = {
        "position": "TEXT",
        "points": "REAL",
    }

    for col_name, expected_type in expected_types.items():
        actual_type = column_types.get(col_name, "NOT FOUND")
        if actual_type == expected_type:
            print(f"  [PASS] {col_name}: {actual_type}")
        else:
            print(f"  [FAIL] {col_name}: expected {expected_type}, got {actual_type}")
            all_correct = False

    # Test parsing functions
    print("\n=== Testing Parsing Functions ===\n")

    test_cases = [
        ("parse_int_or_none", parse_int_or_none, [
            ("42", 42),
            ("1,234", 1234),
            ("", None),
            ("—", None),
            ("-", None),
            ("N/A", None),
            ("invalid", None),
        ]),
        ("parse_float_or_none", parse_float_or_none, [
            ("42.5", 42.5),
            ("1,234.56", 1234.56),
            ("98.5", 98.5),
            ("", None),
            ("—", None),
            ("-", None),
            ("N/A", None),
            ("invalid", None),
        ]),
    ]

    for func_name, func, cases in test_cases:
        print(f"Testing {func_name}:")
        for input_val, expected in cases:
            result = func(input_val)
            if result == expected:
                print(f"  [PASS] {repr(input_val)} -> {repr(result)}")
            else:
                print(f"  [FAIL] {repr(input_val)} -> {repr(result)} (expected {repr(expected)})")
                all_correct = False

    db.close()

    if all_correct:
        print("\nAll schema type checks passed!")
    else:
        print("\nSome schema type checks failed!")
        sys.exit(1)

finally:
    # Clean up temporary database
    try:
        if os.path.exists(tmp_db_path):
            os.unlink(tmp_db_path)
    except PermissionError:
        pass  # Ignore cleanup errors on Windows
