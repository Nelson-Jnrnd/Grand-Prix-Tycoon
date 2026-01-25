#!/usr/bin/env python3
"""
fia_wiki_drivers.py

Wikipedia (MediaWiki API) → SQLite ETL for racing drivers + racing career summary.

Scope
- Discover pages from seed categories + subcategories.
- Pre-filter pages using pageprops + categories.
- Parse driver pages to extract:
  - basic profile fields (drivers table)
  - racing career summary rows (driver_season_results table; esports ignored)
- Store results in SQLite, supporting incremental resumes via last_revid.

Requirements (Python 3.11+):
  pip install requests beautifulsoup4 python-dateutil

Examples:
  python fia_wiki_drivers.py --db-path fia_drivers.sqlite --max-pages 5000 --max-depth 1 --rate-limit 2.0 --resume
  python fia_wiki_drivers.py --max-pages 50 --dry-run --log-level DEBUG
"""

from __future__ import annotations

import argparse
import contextlib
import datetime as dt
import hashlib
import logging
import re
import sqlite3
import sys
import time
from collections import deque
from dataclasses import dataclass
from typing import Any, Iterable, Optional
from urllib.parse import unquote, urlparse
import contextlib
import logging
import re
from typing import Dict, List, Optional, Tuple

from bs4 import BeautifulSoup
from bs4.element import Tag

import requests
from bs4 import BeautifulSoup, Tag

try:
    from dateutil import parser as dateutil_parser  # type: ignore
except Exception:  # pragma: no cover
    dateutil_parser = None


WIKI_API = "https://en.wikipedia.org/w/api.php"
WIKI_PAGE_BASE = "https://en.wikipedia.org/wiki/"
DISAMBIGUATION_CATEGORY = "Category:All disambiguation pages"

DEFAULT_SEED_CATEGORIES = [
    # Core FIA single-seater ladder / FIA-managed series
    "https://en.wikipedia.org/wiki/Category:Formula_One_seasons",
    "https://en.wikipedia.org/wiki/Category:Formula_Two_seasons",
    "https://en.wikipedia.org/wiki/Category:Formula_Three_seasons",
    # Formula E (FIA World Championship)
    # Endurance (FIA World Endurance Championship)
    # Major non-FIA series (useful overlap)
    # UK single-seater development series
    # F1 Academy
    # Formula 4
]

DEMONYM_TO_COUNTRY = {
    "British": "United Kingdom",
    "English": "United Kingdom",
    "Scottish": "United Kingdom",
    "Welsh": "United Kingdom",
    "Irish": "Ireland",
    "American": "United States",
    "Argentine": "Argentina",
    "Australian": "Australia",
    "Austrian": "Austria",
    "Belgian": "Belgium",
    "Brazilian": "Brazil",
    "Canadian": "Canada",
    "Chinese": "China",
    "Colombian": "Colombia",
    "Czech": "Czech Republic",
    "Danish": "Denmark",
    "Dutch": "Netherlands",
    "Finnish": "Finland",
    "French": "France",
    "German": "Germany",
    "Hungarian": "Hungary",
    "Indian": "India",
    "Indonesian": "Indonesia",
    "Israeli": "Israel",
    "Italian": "Italy",
    "Japanese": "Japan",
    "Mexican": "Mexico",
    "Monégasque": "Monaco",
    "New Zealander": "New Zealand",
    "Norwegian": "Norway",
    "Polish": "Poland",
    "Portuguese": "Portugal",
    "Russian": "Russia",
    "Saudi": "Saudi Arabia",
    "Singaporean": "Singapore",
    "South African": "South Africa",
    "Spanish": "Spain",
    "Swedish": "Sweden",
    "Swiss": "Switzerland",
    "Thai": "Thailand",
    "Turkish": "Turkey",
    "Ukrainian": "Ukraine",
}

LASTNAME_PARTICLES = {
    "da",
    "de",
    "del",
    "della",
    "der",
    "den",
    "di",
    "do",
    "dos",
    "das",
    "du",
    "la",
    "le",
    "lo",
    "van",
    "von",
    "vel",
    "ter",
    "ten",
    "al",
    "el",
    "bin",
    "binti",
    "ibn",
    "st",
    "st.",
    "mac",
    "mc",
    "o'",
}
NAME_SUFFIXES = {"jr", "jr.", "sr", "sr.", "ii", "iii", "iv", "v"}


@dataclass(frozen=True)
class PageRef:
    pageid: int
    title: str
    source_category: str  # Category:... where first discovered


@dataclass
class DriverBasic:
    pageid: int
    title: str
    url: str
    source_category: str
    qid: Optional[str]
    full_name: Optional[str]
    first_name: Optional[str]
    last_name: Optional[str]
    birth_date: Optional[str]
    birth_place: Optional[str]
    nationality: Optional[str]
    active_status: Optional[str]
    car_number: Optional[str]
    photo_url: Optional[str]
    last_revid: int
    last_fetched_at: str


@dataclass(frozen=True)
class CareerRow:
    source_section: str  # always "Racing career summary" in this phase
    season_year: int
    series: str
    series_norm: str
    team_name: Optional[str]
    team_norm: str
    races: Optional[str]
    wins: Optional[str]
    poles: Optional[str]
    fastest_laps: Optional[str]
    podiums: Optional[str]
    points: Optional[str]
    position: Optional[str]
    row_hash: str


class RateLimiter:
    def __init__(self, rps: float) -> None:
        self.rps = max(0.0, rps)
        self._min_interval = 0.0 if self.rps <= 0 else 1.0 / self.rps
        self._last = 0.0

    def wait(self) -> None:
        if self._min_interval <= 0:
            return
        now = time.monotonic()
        elapsed = now - self._last
        if elapsed < self._min_interval:
            time.sleep(self._min_interval - elapsed)
        self._last = time.monotonic()


class WikiClient:
    def __init__(self, session: requests.Session, rate_limiter: RateLimiter, logger: logging.Logger) -> None:
        self.sess = session
        self.rate = rate_limiter
        self.log = logger

    def _request(self, params: dict[str, Any], *, retries: int = 5, timeout: float = 30.0) -> dict[str, Any]:
        last_err: Optional[Exception] = None
        for attempt in range(retries):
            try:
                self.rate.wait()
                r = self.sess.get(WIKI_API, params=params, timeout=timeout)
                if r.status_code in (429, 503, 502, 504):
                    retry_after = r.headers.get("Retry-After")
                    backoff = float(retry_after) if (retry_after and retry_after.isdigit()) else float(2**attempt)
                    self.log.warning(
                        "HTTP %s for action=%s; backing off %.1fs",
                        r.status_code,
                        params.get("action"),
                        backoff,
                    )
                    time.sleep(backoff)
                    continue

                r.raise_for_status()
                data = r.json()
                if "error" in data:
                    raise RuntimeError(f"MediaWiki API error: {data['error']}")
                return data

            except Exception as e:
                last_err = e
                backoff = min(60.0, float(2**attempt))
                self.log.warning(
                    "Request failed (attempt %d/%d): %s; backoff %.1fs",
                    attempt + 1,
                    retries,
                    e,
                    backoff,
                )
                time.sleep(backoff)

        raise RuntimeError(f"Request failed after {retries} attempts: {last_err}")

    def category_members(self, category_title: str, cmtype: str, cmlimit: int = 500) -> Iterable[dict[str, Any]]:
        cont: Optional[str] = None
        while True:
            params: dict[str, Any] = {
                "action": "query",
                "format": "json",
                "list": "categorymembers",
                "cmtitle": category_title,
                "cmtype": cmtype,
                "cmlimit": min(500, cmlimit),
            }
            if cont:
                params["cmcontinue"] = cont

            data = self._request(params)
            for m in data.get("query", {}).get("categorymembers", []) or []:
                yield m

            cont = data.get("continue", {}).get("cmcontinue")
            if not cont:
                break

    def get_latest_revids(self, pageids: list[int]) -> dict[int, int]:
        out: dict[int, int] = {}
        for chunk in chunked(pageids, 50):
            params = {
                "action": "query",
                "format": "json",
                "pageids": "|".join(str(x) for x in chunk),
                "prop": "revisions",
                "rvprop": "ids",
                "rvslots": "main",
                "formatversion": "2",
            }
            data = self._request(params)
            for p in data.get("query", {}).get("pages", []) or []:
                if "missing" in p:
                    continue
                revs = p.get("revisions") or []
                if revs:
                    out[int(p["pageid"])] = int(revs[0]["revid"])
        return out

    def get_pageprops_and_categories(self, pageids: list[int]) -> dict[int, dict[str, Any]]:
        """
        Fetch pageprops + categories for pageids.

        Important: categories often require continuation when querying many pages at once.
        This method follows MediaWiki 'continue' tokens and merges categories per page.
        """
        out: dict[int, dict[str, Any]] = {}

        for chunk in chunked(pageids, 50):
            base_params: dict[str, Any] = {
                "action": "query",
                "format": "json",
                "pageids": "|".join(str(x) for x in chunk),
                "prop": "pageprops|categories",
                "ppprop": "wikibase_item|disambiguation",
                "cllimit": 500,
                "formatversion": "2",
            }

            cont: Optional[dict[str, Any]] = None
            while True:
                params = dict(base_params)
                if cont:
                    params.update(cont)

                data = self._request(params)
                pages = data.get("query", {}).get("pages", []) or []
                for p in pages:
                    if "missing" in p:
                        continue

                    pageid = int(p["pageid"])
                    entry = out.setdefault(
                        pageid,
                        {"title": p.get("title"), "pageprops": p.get("pageprops") or {}, "categories": []},
                    )

                    if p.get("title") and not entry.get("title"):
                        entry["title"] = p.get("title")
                    if p.get("pageprops"):
                        entry["pageprops"] = p.get("pageprops") or entry.get("pageprops") or {}

                    new_cats = [c["title"] for c in (p.get("categories") or []) if c.get("title")]
                    if new_cats:
                        existing = set(entry["categories"])
                        for c in new_cats:
                            if c not in existing:
                                entry["categories"].append(c)
                                existing.add(c)

                cont = data.get("continue")
                if not cont:
                    break

        return out

    def parse_page_html(self, pageid: int) -> dict[str, Any]:
        params = {
            "action": "parse",
            "format": "json",
            "pageid": pageid,
            "prop": "text|categories|images|properties|displaytitle",
            "formatversion": "2",
            "disabletoc": 1,
            "disableeditsection": 1,
            "redirects": 1,
        }
        return self._request(params)
    
    def resolve_titles_to_pageids(self, titles: list[str]) -> dict[str, int]:
        """
        Resolve Wikipedia article titles to pageids (handles redirects).
        Returns mapping from normalized returned title -> pageid.
        """
        out: dict[str, int] = {}
        for chunk in [titles[i : i + 50] for i in range(0, len(titles), 50)]:
            params = {
                "action": "query",
                "format": "json",
                "formatversion": "2",
                "redirects": 1,
                "titles": "|".join(chunk),
            }
            data = self._request(params)
            for p in data.get("query", {}).get("pages", []) or []:
                if "missing" in p:
                    continue
                title = str(p.get("title") or "").strip()
                pageid = p.get("pageid")
                if title and pageid:
                    out[title] = int(pageid)
        return out


class Database:
    def __init__(self, path: str, logger: logging.Logger) -> None:
        self.path = path
        self.log = logger
        self.conn = sqlite3.connect(self.path)
        self.conn.execute("PRAGMA foreign_keys = ON;")
        self.conn.row_factory = sqlite3.Row

    def close(self) -> None:
        self.conn.close()

    def init_schema(self) -> None:
        self.conn.executescript(
            """
            CREATE TABLE IF NOT EXISTS drivers (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              pageid INTEGER NOT NULL UNIQUE,
              title TEXT NOT NULL,
              url TEXT NOT NULL,
              source_category TEXT NOT NULL,
              qid TEXT,
              full_name TEXT,
              first_name TEXT,
              last_name TEXT,
              birth_date TEXT,
              birth_place TEXT,
              nationality TEXT,
              active_status TEXT,
              car_number TEXT,
              photo_url TEXT,
              last_revid INTEGER NOT NULL,
              last_fetched_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS fetch_log (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              pageid INTEGER NOT NULL,
              status TEXT NOT NULL,
              error_message TEXT,
              fetched_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS teams (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              name_norm TEXT NOT NULL UNIQUE,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS driver_season_results (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              driver_id INTEGER NOT NULL,
              driver_pageid INTEGER NOT NULL,
              driver_last_revid INTEGER NOT NULL,
              source_section TEXT NOT NULL,
              season_year INTEGER NOT NULL,
              series TEXT NOT NULL,
              series_norm TEXT NOT NULL,
              team_name TEXT,
              team_norm TEXT NOT NULL,
              team_id INTEGER,
              races TEXT,
              wins TEXT,
              poles TEXT,
              fastest_laps TEXT,
              podiums TEXT,
              points TEXT,
              position TEXT,
              source_row_hash TEXT NOT NULL UNIQUE,
              extracted_at TEXT NOT NULL,
              FOREIGN KEY(driver_id) REFERENCES drivers(id) ON DELETE CASCADE,
              FOREIGN KEY(team_id) REFERENCES teams(id) ON DELETE SET NULL
            );

            CREATE INDEX IF NOT EXISTS idx_drivers_pageid ON drivers(pageid);
            CREATE INDEX IF NOT EXISTS idx_drivers_qid ON drivers(qid);
            CREATE INDEX IF NOT EXISTS idx_drivers_last_name ON drivers(last_name);
            CREATE INDEX IF NOT EXISTS idx_drivers_source_category ON drivers(source_category);

            CREATE INDEX IF NOT EXISTS idx_teams_name_norm ON teams(name_norm);
            CREATE INDEX IF NOT EXISTS idx_driver_season_driver_id ON driver_season_results(driver_id);
            CREATE INDEX IF NOT EXISTS idx_driver_season_season_year ON driver_season_results(season_year);
            CREATE INDEX IF NOT EXISTS idx_driver_season_series_norm ON driver_season_results(series_norm);
            CREATE INDEX IF NOT EXISTS idx_driver_season_team_id ON driver_season_results(team_id);

                        CREATE TABLE IF NOT EXISTS series (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              name_norm TEXT NOT NULL UNIQUE,
              wikipedia_pageid INTEGER,
              wikipedia_title TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS seasons (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              series_id INTEGER NOT NULL,
              year INTEGER NOT NULL,
              wikipedia_pageid INTEGER NOT NULL UNIQUE,
              wikipedia_title TEXT NOT NULL,
              source_category TEXT NOT NULL,
              last_revid INTEGER NOT NULL,
              last_fetched_at TEXT NOT NULL,
              FOREIGN KEY(series_id) REFERENCES series(id) ON DELETE CASCADE,
              UNIQUE(series_id, year)
            );

            CREATE TABLE IF NOT EXISTS entries (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              season_id INTEGER NOT NULL,
              car_number TEXT,
              team_name TEXT,
              team_norm TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(season_id) REFERENCES seasons(id) ON DELETE CASCADE,
              UNIQUE(season_id, car_number, team_norm)
            );

            CREATE TABLE IF NOT EXISTS entry_drivers (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              entry_id INTEGER NOT NULL,
              driver_id INTEGER,
              driver_pageid INTEGER,
              driver_title TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(entry_id) REFERENCES entries(id) ON DELETE CASCADE,
              FOREIGN KEY(driver_id) REFERENCES drivers(id) ON DELETE SET NULL,
              UNIQUE(entry_id, driver_pageid, driver_title)
            );

            CREATE INDEX IF NOT EXISTS idx_series_name_norm ON series(name_norm);
            CREATE INDEX IF NOT EXISTS idx_seasons_series_year ON seasons(series_id, year);
            CREATE INDEX IF NOT EXISTS idx_entries_season ON entries(season_id);
            CREATE INDEX IF NOT EXISTS idx_entry_drivers_entry ON entry_drivers(entry_id);
            CREATE INDEX IF NOT EXISTS idx_entry_drivers_driver_pageid ON entry_drivers(driver_pageid);
            """
        )
        self.conn.commit()

    def get_driver_by_pageid(self, pageid: int) -> Optional[sqlite3.Row]:
        return self.conn.execute("SELECT * FROM drivers WHERE pageid = ?", (pageid,)).fetchone()

    def upsert_driver(self, d: DriverBasic) -> int:
        self.conn.execute(
            """
            INSERT INTO drivers
              (pageid, title, url, source_category, qid, full_name, first_name, last_name,
               birth_date, birth_place, nationality, active_status,
               car_number, photo_url, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(pageid) DO UPDATE SET
              title=excluded.title,
              url=excluded.url,
              source_category=excluded.source_category,
              qid=excluded.qid,
              full_name=excluded.full_name,
              first_name=excluded.first_name,
              last_name=excluded.last_name,
              birth_date=excluded.birth_date,
              birth_place=excluded.birth_place,
              nationality=excluded.nationality,
              active_status=excluded.active_status,
              car_number=excluded.car_number,
              photo_url=excluded.photo_url,
              last_revid=excluded.last_revid,
              last_fetched_at=excluded.last_fetched_at
            """,
            (
                d.pageid,
                d.title,
                d.url,
                d.source_category,
                d.qid,
                d.full_name,
                d.first_name,
                d.last_name,
                d.birth_date,
                d.birth_place,
                d.nationality,
                d.active_status,
                d.car_number,
                d.photo_url,
                d.last_revid,
                d.last_fetched_at,
            ),
        )
        row = self.conn.execute("SELECT id FROM drivers WHERE pageid = ?", (d.pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def log_fetch(self, pageid: int, status: str, error_message: Optional[str] = None) -> None:
        self.conn.execute(
            "INSERT INTO fetch_log(pageid, status, error_message, fetched_at) VALUES (?, ?, ?, ?)",
            (pageid, status, error_message, now_iso()),
        )

    def upsert_team(self, team_name: str) -> int:
        name = normalize_display_text(team_name)
        name_norm = normalize_team_key(name)
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO teams(name, name_norm, created_at, updated_at)
            VALUES (?, ?, ?, ?)
            ON CONFLICT(name_norm) DO UPDATE SET
              updated_at=excluded.updated_at
            """,
            (name, name_norm, now, now),
        )
        row = self.conn.execute("SELECT id FROM teams WHERE name_norm = ?", (name_norm,)).fetchone()
        assert row is not None
        team_id = int(row["id"])
        return team_id

    def delete_driver_career_rows(self, driver_id: int, source_section: str) -> None:
        self.conn.execute(
            "DELETE FROM driver_season_results WHERE driver_id = ? AND source_section = ?",
            (driver_id, source_section),
        )

    def upsert_driver_season_row(
        self,
        *,
        driver_id: int,
        driver_pageid: int,
        driver_last_revid: int,
        row: CareerRow,
        team_id: Optional[int],
    ) -> None:
        self.conn.execute(
            """
            INSERT INTO driver_season_results(
              driver_id, driver_pageid, driver_last_revid, source_section,
              season_year, series, series_norm, team_name, team_norm, team_id,
              races, wins, poles, fastest_laps, podiums, points, position,
              source_row_hash, extracted_at
            )
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(source_row_hash) DO UPDATE SET
              driver_last_revid=excluded.driver_last_revid,
              team_name=excluded.team_name,
              team_norm=excluded.team_norm,
              team_id=excluded.team_id,
              races=excluded.races,
              wins=excluded.wins,
              poles=excluded.poles,
              fastest_laps=excluded.fastest_laps,
              podiums=excluded.podiums,
              points=excluded.points,
              position=excluded.position,
              extracted_at=excluded.extracted_at
            """,
            (
                driver_id,
                driver_pageid,
                driver_last_revid,
                row.source_section,
                row.season_year,
                row.series,
                row.series_norm,
                row.team_name,
                row.team_norm,
                team_id,
                row.races,
                row.wins,
                row.poles,
                row.fastest_laps,
                row.podiums,
                row.points,
                row.position,
                row.row_hash,
                now_iso(),
            ),
        )

    def quality_report(self) -> dict[str, Any]:
        c = self.conn.cursor()
        total = int(c.execute("SELECT COUNT(*) AS n FROM drivers").fetchone()["n"])
        missing_dob = int(
            c.execute("SELECT COUNT(*) AS n FROM drivers WHERE birth_date IS NULL OR birth_date = ''").fetchone()["n"]
        )
        missing_name = int(
            c.execute("SELECT COUNT(*) AS n FROM drivers WHERE full_name IS NULL OR full_name = ''").fetchone()["n"]
        )
        missing_first_last = int(
            c.execute(
                "SELECT COUNT(*) AS n FROM drivers WHERE first_name IS NULL OR last_name IS NULL OR first_name='' OR last_name=''"
            ).fetchone()["n"]
        )
        missing_carno = int(
            c.execute("SELECT COUNT(*) AS n FROM drivers WHERE car_number IS NULL OR car_number = ''").fetchone()["n"]
        )
        teams_total = int(c.execute("SELECT COUNT(*) AS n FROM teams").fetchone()["n"])
        career_rows_total = int(c.execute("SELECT COUNT(*) AS n FROM driver_season_results").fetchone()["n"])
        return {
            "drivers_total": total,
            "drivers_missing_birth_date": missing_dob,
            "drivers_missing_full_name": missing_name,
            "drivers_missing_first_or_last": missing_first_last,
            "drivers_missing_car_number": missing_carno,
            "teams_total": teams_total,
            "career_rows_total": career_rows_total,
        }
    
    def upsert_series(self, *, name: str, wikipedia_pageid: Optional[int] = None, wikipedia_title: Optional[str] = None) -> int:
        disp = normalize_display_text(name)
        norm = normalize_series_key(disp)
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO series(name, name_norm, wikipedia_pageid, wikipedia_title, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?)
            ON CONFLICT(name_norm) DO UPDATE SET
              name=excluded.name,
              wikipedia_pageid=COALESCE(excluded.wikipedia_pageid, series.wikipedia_pageid),
              wikipedia_title=COALESCE(excluded.wikipedia_title, series.wikipedia_title),
              updated_at=excluded.updated_at
            """,
            (disp, norm, wikipedia_pageid, wikipedia_title, now, now),
        )
        row = self.conn.execute("SELECT id FROM series WHERE name_norm = ?", (norm,)).fetchone()
        assert row is not None
        return int(row["id"])

    def upsert_season(
        self,
        *,
        series_id: int,
        year: int,
        wikipedia_pageid: int,
        wikipedia_title: str,
        source_category: str,
        last_revid: int,
    ) -> int:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO seasons(series_id, year, wikipedia_pageid, wikipedia_title, source_category, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(wikipedia_pageid) DO UPDATE SET
              series_id=excluded.series_id,
              year=excluded.year,
              wikipedia_title=excluded.wikipedia_title,
              source_category=excluded.source_category,
              last_revid=excluded.last_revid,
              last_fetched_at=excluded.last_fetched_at
            """,
            (series_id, year, wikipedia_pageid, wikipedia_title, source_category, int(last_revid), now),
        )
        row = self.conn.execute("SELECT id FROM seasons WHERE wikipedia_pageid = ?", (wikipedia_pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def upsert_entry(self, *, season_id: int, car_number: Optional[str], team_name: Optional[str], team_norm: Optional[str]) -> int:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO entries(season_id, car_number, team_name, team_norm, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?)
            ON CONFLICT(season_id, car_number, team_norm) DO UPDATE SET
              team_name=excluded.team_name,
              updated_at=excluded.updated_at
            """,
            (season_id, car_number, team_name, team_norm, now, now),
        )
        row = self.conn.execute(
            "SELECT id FROM entries WHERE season_id=? AND car_number IS ? AND team_norm IS ?",
            (season_id, car_number, team_norm),
        ).fetchone()
        assert row is not None
        return int(row["id"])

    def get_driver_id_by_pageid(self, pageid: int) -> Optional[int]:
        row = self.conn.execute("SELECT id FROM drivers WHERE pageid=?", (pageid,)).fetchone()
        return int(row["id"]) if row else None

    def upsert_entry_driver(
        self,
        *,
        entry_id: int,
        driver_pageid: Optional[int],
        driver_title: Optional[str],
        driver_id: Optional[int],
    ) -> None:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO entry_drivers(entry_id, driver_id, driver_pageid, driver_title, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?)
            ON CONFLICT(entry_id, driver_pageid, driver_title) DO UPDATE SET
              driver_id=COALESCE(excluded.driver_id, entry_drivers.driver_id),
              updated_at=excluded.updated_at
            """,
            (entry_id, driver_id, driver_pageid, driver_title, now, now),
        )


def chunked(items: list[int], n: int) -> Iterable[list[int]]:
    for i in range(0, len(items), n):
        yield items[i : i + n]


def now_iso() -> str:
    return dt.datetime.utcnow().replace(microsecond=0).isoformat() + "Z"


def normalize_category_input(s: str) -> str:
    s = s.strip()
    if not s:
        raise ValueError("Empty category input")

    if s.startswith("http://") or s.startswith("https://"):
        path = urlparse(s).path
        if "/wiki/" in path:
            tail = path.split("/wiki/", 1)[1]
            tail = unquote(tail).replace("_", " ")
            s = tail

    if not s.startswith("Category:"):
        s = "Category:" + s

    s = re.sub(r"\s+", " ", s).strip()
    return s


def normalize_nationality(raw: Optional[str]) -> Optional[str]:
    if not raw:
        return None
    s = re.sub(r"\s+", " ", raw).strip()
    parts = [p.strip() for p in re.split(r"[/,;]| and ", s) if p.strip()]
    out: list[str] = []
    seen: set[str] = set()
    for p in parts:
        v = DEMONYM_TO_COUNTRY.get(p, p)
        if v not in seen:
            seen.add(v)
            out.append(v)
    return ", ".join(out) if out else None


def parse_iso_date(text: str) -> Optional[str]:
    if not text:
        return None
    t = re.sub(r"\s+", " ", text).strip()
    m = re.search(r"\b(\d{4})-(\d{2})-(\d{2})\b", t)
    if m:
        return f"{m.group(1)}-{m.group(2)}-{m.group(3)}"

    for fmt in ("%d %B %Y", "%B %d, %Y", "%d %b %Y", "%b %d, %Y"):
        with contextlib.suppress(ValueError):
            return dt.datetime.strptime(t, fmt).date().isoformat()

    if dateutil_parser is not None:
        with contextlib.suppress(Exception):
            d = dateutil_parser.parse(t, fuzzy=True, dayfirst=False).date()
            if 1800 <= d.year <= dt.date.today().year:
                return d.isoformat()
    return None


def clean_cell_text(cell: Tag) -> str:
    # Remove reference superscripts
    for sup in cell.find_all("sup", class_=re.compile(r"reference")):
        sup.decompose()
    # Unwrap nowrap spans (keep text)
    for span in cell.find_all("span", class_=re.compile(r"nowrap")):
        span.unwrap()
    return re.sub(r"\s+", " ", cell.get_text(" ", strip=True)).strip()


def normalize_display_text(s: str) -> str:
    """
    Remove common footnote markers and normalize whitespace.
    Keeps punctuation in display text (raw human-readable value).
    """
    t = s.replace("\xa0", " ")
    t = re.sub(r"\[[0-9]+\]", "", t)  # [1], [2], ...
    t = t.replace("†", "").replace("‡", "")
    t = re.sub(r"\s+", " ", t).strip()
    return t


def normalize_key(s: str) -> str:
    """
    Normalize to a stable lookup key: lowercase, alnum+space only.
    Intended for grouping / dedup, not for display.
    """
    t = normalize_display_text(s).lower()
    t = re.sub(r"[^a-z0-9 ]+", " ", t)
    t = re.sub(r"\s+", " ", t).strip()
    return t


def normalize_team_key(team: str) -> str:
    return normalize_key(team)


def normalize_series_key(series: str) -> str:
    return normalize_key(series)


def title_to_full_name(title: str) -> str:
    t = title.strip()
    t = re.sub(r"\s*\([^)]*\)\s*$", "", t).strip()
    return re.sub(r"\s+", " ", t).strip()


def split_first_last(full_name: str) -> tuple[Optional[str], Optional[str]]:
    if not full_name:
        return None, None

    name = re.sub(r"\s+", " ", full_name).strip()
    if not name:
        return None, None

    tokens = name.split(" ")
    if len(tokens) == 1:
        return tokens[0], None

    suffix_tokens: list[str] = []
    suffix_norm = {s.rstrip(".") for s in NAME_SUFFIXES}
    while tokens and tokens[-1].lower().rstrip(".") in suffix_norm:
        suffix_tokens.insert(0, tokens.pop(-1))
        if len(tokens) <= 1:
            break

    if len(tokens) == 1:
        return tokens[0], (" ".join(suffix_tokens) if suffix_tokens else None)

    last_parts = [tokens[-1]]
    i = len(tokens) - 2
    while i >= 0:
        low = tokens[i].lower().rstrip(".")
        if low in LASTNAME_PARTICLES:
            last_parts.insert(0, tokens[i])
            i -= 1
        else:
            break

    first_parts = tokens[: i + 1]
    first_name = " ".join(first_parts).strip() if first_parts else None
    last_name = " ".join(last_parts + suffix_tokens).strip()

    if not first_name:
        first_name = tokens[0]
        last_name = " ".join(tokens[1:] + suffix_tokens).strip()

    return first_name, (last_name or None)


def likely_season_series_page(title: str, logger: logging.Logger) -> bool:
    t = title.lower()
    # check that title include a year (considering only 2000 and after)
    if not re.search(r"\b(20)\d{2}\b", t):
        return False
    return True

def likely_driver_page(title: str, categories: list[str], pageprops: dict[str, Any], logger: logging.Logger) -> bool:
    if pageprops.get("disambiguation") is not None:
        logger.debug("Filtered disambiguation via pageprops: %s", title)
        return False
    if any(c == DISAMBIGUATION_CATEGORY for c in categories):
        logger.debug("Filtered disambiguation via categories: %s", title)
        return False

    t = title.lower()
    if "(racing driver)" in t or "(rally driver)" in t or "(formula one)" in t:
        return True

    cat_text = " ".join(c.lower() for c in categories)
    return ("drivers" in cat_text) and any(
        k in cat_text for k in ("racing", "formula", "rally", "endurance", "gt", "motorsport", "world championship")
    )


def discover_pages(
    wc: WikiClient,
    seed_categories: list[str],
    max_depth: int,
    max_pages: int,
    logger: logging.Logger,
) -> list[PageRef]:
    visited_cats: set[str] = set()
    seen_pageids: set[int] = set()
    out: list[PageRef] = []

    q: deque[tuple[str, int]] = deque((cat, 0) for cat in seed_categories)
    logger.info(
        "Discovery start: seed_categories=%d max_depth=%d max_pages=%d",
        len(seed_categories),
        max_depth,
        max_pages,
    )

    while q and len(out) < max_pages:
        cat_title, depth = q.popleft()
        if cat_title in visited_cats:
            continue
        visited_cats.add(cat_title)

        try:
            if depth < max_depth:
                for m in wc.category_members(cat_title, cmtype="subcat", cmlimit=500):
                    subcat = m.get("title")
                    if subcat and subcat not in visited_cats:
                        q.append((subcat, depth + 1))

            for m in wc.category_members(cat_title, cmtype="page", cmlimit=500):
                if len(out) >= max_pages:
                    break
                if m.get("ns") != 0:
                    continue
                if "seasons" not in cat_title.lower():
                    continue

                pageid = int(m["pageid"])
                title = str(m["title"])
                if pageid in seen_pageids:
                    continue
                if not likely_season_series_page(title, logger):
                    continue
                seen_pageids.add(pageid)
                out.append(PageRef(pageid=pageid, title=title, source_category=cat_title))

        except Exception as e:
            logger.warning("Discovery error for %s: %s", cat_title, e)

        if len(visited_cats) % 25 == 0:
            logger.info("Discovery progress: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))

    logger.info("Discovery done: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))
    return out


def infer_active_status(soup: BeautifulSoup) -> Optional[str]:
    lead_p = soup.find("p")
    lead_text = lead_p.get_text(" ", strip=True).lower() if lead_p else ""
    if re.search(r"\bis an?\b.*\b(racing|rally|formula)\s+driver\b", lead_text):
        return "active"
    if re.search(r"\bwas an?\b.*\b(racing|rally|formula)\s+driver\b", lead_text):
        return "retired"
    return None


def extract_car_number_from_infobox(infobox: Tag) -> Optional[str]:
    for row in infobox.find_all("tr"):
        th = row.find("th")
        td = row.find("td")
        if not th or not td:
            continue
        key = clean_cell_text(th).lower()
        if "car number" in key or key in {"number", "race number", "racing number"}:
            val = clean_cell_text(td)
            if val and val not in {"—", "-", "–"}:
                return val[:50]
    return None


def extract_car_number_from_text(soup: BeautifulSoup) -> Optional[str]:
    text = re.sub(r"\s+", " ", soup.get_text(" ", strip=True))
    m = re.search(r"\bcar number\b\s*(?:is|:)?\s*(\d{1,3})\b", text, flags=re.IGNORECASE)
    if m:
        return m.group(1)
    return None


def extract_driver_basics_from_soup(
    *,
    soup: BeautifulSoup,
    title: str,
    pageid: int,
    source_category: str,
    qid: Optional[str],
    latest_revid: int,
) -> DriverBasic:
    url = WIKI_PAGE_BASE + title.replace(" ", "_")

    full_name = title_to_full_name(title)
    first_name, last_name = split_first_last(full_name)

    birth_date: Optional[str] = None
    birth_place: Optional[str] = None
    nationality: Optional[str] = None
    photo_url: Optional[str] = None
    car_number: Optional[str] = None

    infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
    if infobox:
        img = infobox.find("img")
        if img and img.get("src"):
            photo_url = "https:" + img.get("src")

        car_number = extract_car_number_from_infobox(infobox)

        for row in infobox.find_all("tr"):
            th = row.find("th")
            td = row.find("td")
            if not th or not td:
                continue

            key = clean_cell_text(th).lower()
            val_text = clean_cell_text(td)
            if not val_text:
                continue

            if key in {"name", "full name"} and len(val_text) >= 3:
                full_name = val_text
                first_name, last_name = split_first_last(full_name)

            elif key.startswith("nationality"):
                nationality = normalize_nationality(val_text)

            elif key.startswith("born"):
                bday = td.find("span", class_="bday")
                if bday and bday.get_text(strip=True):
                    birth_date = parse_iso_date(bday.get_text(strip=True))
                else:
                    time_tag = td.find("time")
                    if time_tag and time_tag.get("datetime"):
                        birth_date = parse_iso_date(str(time_tag.get("datetime")))
                    if not birth_date:
                        birth_date = parse_iso_date(val_text)

                place_guess = re.sub(r"\(.*?\)", "", val_text).strip()
                if birth_date:
                    place_guess = place_guess.replace(birth_date, "").strip()
                place_guess = re.sub(r"^\s*\d{1,2}\s+[A-Za-z]+\s+\d{4}\s*", "", place_guess).strip()
                place_guess = re.sub(r"^\s*[A-Za-z]+\s+\d{1,2},\s+\d{4}\s*", "", place_guess).strip()
                if place_guess:
                    birth_place = place_guess

    if not nationality:
        lead_p = soup.find("p")
        lead_text = lead_p.get_text(" ", strip=True).lower() if lead_p else ""
        m = re.search(r"\bis an?\s+([a-z\-]+)\s+(racing|rally|formula)\s+driver\b", lead_text)
        if m:
            nationality = normalize_nationality(m.group(1).capitalize())

    if not car_number:
        car_number = extract_car_number_from_text(soup)

    active_status = infer_active_status(soup)

    return DriverBasic(
        pageid=pageid,
        title=title,
        url=url,
        source_category=source_category,
        qid=qid,
        full_name=full_name or None,
        first_name=first_name,
        last_name=last_name,
        birth_date=birth_date,
        birth_place=birth_place,
        nationality=nationality,
        active_status=active_status,
        car_number=car_number,
        photo_url=photo_url,
        last_revid=int(latest_revid),
        last_fetched_at=now_iso(),
    )


def parse_year(text: str) -> Optional[int]:
    t = normalize_display_text(text)
    m = re.search(r"\b(\d{4})\b", t)
    if not m:
        return None
    y = int(m.group(1))
    if 1900 <= y <= 2100:
        return y
    return None


def find_heading_text(tag: Tag) -> str:
    return re.sub(r"\s+", " ", tag.get_text(" ", strip=True)).strip()


def iter_tables_after_heading(heading: Tag) -> Iterable[Tag]:
    """
    Yield tables after a heading until the next heading (h2/h3/h4) is reached.
    """
    for sib in heading.find_all_next():
        if isinstance(sib, Tag) and sib.name in {"h2", "h3", "h4"}:
            break
        if isinstance(sib, Tag) and sib.name == "table":
            yield sib


def normalize_header(text: str) -> str:
    t = normalize_display_text(text).lower()
    t = re.sub(r"[^a-z0-9/ ]+", " ", t)
    t = re.sub(r"\s+", " ", t).strip()
    return t


def build_column_map(header_cells: list[Tag]) -> dict[str, int]:
    """
    Map canonical column keys to indexes using header text.
    Keys returned:
      season, series, team, races, wins, poles, fastest_laps, podiums, points, position
    """
    col_map: dict[str, int] = {}
    for idx, th in enumerate(header_cells):
        h = normalize_header(clean_cell_text(th))

        if h in {"season", "year"}:
            col_map["season"] = idx
        elif h in {"series", "championship", "category"}:
            col_map["series"] = idx
        elif h in {"team", "constructor", "entrant"}:
            col_map["team"] = idx
        elif h == "races":
            col_map["races"] = idx
        elif h == "wins":
            col_map["wins"] = idx
        elif h == "poles":
            col_map["poles"] = idx
        elif h in {"f/laps", "f laps", "fastest laps", "fastest lap", "fast laps"}:
            col_map["fastest_laps"] = idx
        elif h == "podiums":
            col_map["podiums"] = idx
        elif h == "points":
            col_map["points"] = idx
        elif h in {"position", "pos"}:
            col_map["position"] = idx

    return col_map


def safe_cell_text(cells: list[Tag], idx: Optional[int]) -> str:
    if idx is None:
        return ""
    if idx < 0 or idx >= len(cells):
        return ""
    return normalize_display_text(clean_cell_text(cells[idx]))


def compute_row_hash(
    *,
    driver_pageid: int,
    source_section: str,
    season_year: int,
    series_norm: str,
    team_norm: str,
    races: str,
    wins: str,
    poles: str,
    fastest_laps: str,
    podiums: str,
    points: str,
    position: str,
) -> str:
    s = "|".join(
        [
            str(driver_pageid),
            normalize_key(source_section),
            str(season_year),
            series_norm,
            team_norm,
            races,
            wins,
            poles,
            fastest_laps,
            podiums,
            points,
            position,
        ]
    )
    return hashlib.sha1(s.encode("utf-8")).hexdigest()


def _span_int(cell: Tag, attr: str) -> int:
    try:
        v = cell.get(attr)
        if not v:
            return 1
        n = int(str(v).strip())
        return n if n > 0 else 1
    except Exception:
        return 1


def _is_header_like_row(row: Tag, header_texts_norm: List[str]) -> bool:
    if row.find("th", attrs={"scope": "col"}) is not None:
        return True

    cells = row.find_all(["th", "td"], recursive=False)
    if not cells:
        return True

    texts = []
    for c in cells:
        t = c.get_text(" ", strip=True)
        t = re.sub(r"\s+", " ", t).strip().lower()
        texts.append(t)

    return bool(texts) and texts == header_texts_norm


def _expand_row_to_virtual(
    row: Tag,
    expected_cols: int,
    span_state: Dict[int, Tuple[Tag, str, int]],
    clean_text_fn,
) -> Tuple[List[str], List[Optional[Tag]], Dict[int, Tuple[Tag, str, int]]]:
    """
    Expand a <tr> into a fixed-width virtual row.

    Returns:
      - virtual_text: List[str] length expected_cols
      - virtual_cell:  List[Optional[Tag]] length expected_cols (original cell Tag reference)
      - next_span_state: updated span carry-forward state

    span_state maps col_index -> (cell_tag, text, remaining_rows_to_carry)
    """
    next_span_state: Dict[int, Tuple[Tag, str, int]] = {}

    physical_cells = row.find_all(["td", "th"], recursive=False)
    phys_idx = 0

    virtual_text: List[str] = []
    virtual_cell: List[Optional[Tag]] = []
    col = 0

    while col < expected_cols:
        # 1) Carry-forward rowspans from prior rows
        if col in span_state:
            cell_tag, text, remaining = span_state[col]
            virtual_text.append(text)
            virtual_cell.append(cell_tag)

            if remaining > 1:
                next_span_state[col] = (cell_tag, text, remaining - 1)

            col += 1
            continue

        # 2) Consume next physical cell
        if phys_idx < len(physical_cells):
            cell = physical_cells[phys_idx]
            phys_idx += 1

            text = clean_text_fn(cell)
            colspan = _span_int(cell, "colspan")
            rowspan = _span_int(cell, "rowspan")

            for _ in range(colspan):
                if col >= expected_cols:
                    break

                virtual_text.append(text)
                virtual_cell.append(cell)

                if rowspan > 1:
                    next_span_state[col] = (cell, text, rowspan - 1)

                col += 1

            continue

        # 3) Pad remaining columns
        virtual_text.append("")
        virtual_cell.append(None)
        col += 1

    return virtual_text, virtual_cell, next_span_state

from urllib.parse import unquote

def _wiki_page_key_from_href(href: str) -> Optional[str]:
    if not href:
        return None
    href = href.strip()
    if not href.startswith("/wiki/"):
        return None

    href = href.split("#", 1)[0].split("?", 1)[0]
    key = href[len("/wiki/") :].strip()
    if not key:
        return None

    key = unquote(key)

    if ":" in key:
        ns = key.split(":", 1)[0]
        if ns in {"File", "Help", "Special", "Category", "Template", "Wikipedia", "Portal", "Talk"}:
            return None

    return key


def _is_flagicon_link(a: Tag) -> bool:
    """
    Returns True if this <a> appears to be part of a flag icon construct.
    """
    # Common Wikipedia flag/icon wrappers
    if a.find_parent("span", class_=re.compile(r"(?:^|\s)(flagicon|flag|flagicon-image)(?:\s|$)")) is not None:
        return True

    # Sometimes flag icons are in <span class="flagicon"> with an <img>
    if a.find("img") is not None:
        alt = (a.find("img").get("alt") or "").lower()
        if "flag" in alt:
            return True

    # Sometimes the <a> wraps an <img> without alt, still likely flag
    if a.get_text(" ", strip=True) == "" and a.find("img") is not None:
        return True

    return False


def _extract_wiki_targets(cell: Optional[Tag]) -> List[str]:
    """
    Extract unique /wiki/ article targets from a table cell,
    ignoring flagicon/country links used purely as icons.
    Returns a list of page keys like ['Williams_Racing'].
    """
    if cell is None:
        return []

    keys: List[str] = []
    for a in cell.find_all("a", href=True):
        if _is_flagicon_link(a):
            continue
        k = _wiki_page_key_from_href(a.get("href", ""))
        if k:
            keys.append(k)

    # Preserve order while de-duplicating
    seen = set()
    out: List[str] = []
    for k in keys:
        if k not in seen:
            seen.add(k)
            out.append(k)
    return out


def normalize_team_key_from_cell(cell: Optional[Tag], fallback_text: str) -> str:
    """
    Preferred normalization: use canonical Wikipedia link target(s).
    Fallback: use existing normalize_team_key(text) on display text.
    """
    targets = _extract_wiki_targets(cell)
    if targets:
        # For a single linked team (e.g., Williams Racing), this yields stable identity.
        # For multiple links (e.g., AlphaTauri + AF Corse), join deterministically.
        joined = "|".join(targets)
        return normalize_team_key(joined)

    return normalize_team_key(fallback_text or "")

def infer_year_from_title(title: str) -> Optional[int]:
    m = re.search(r"\b(19|20)\d{2}\b", title)
    return int(m.group(0)) if m else None

def infer_series_name_from_title(title: str) -> str:
    # Remove leading year and common separators
    t = re.sub(r"^\s*\b(19|20)\d{2}\b\s*", "", title).strip()
    t = t.replace("–", "-")
    t = re.sub(r"\s+", " ", t).strip()
    return t

def extract_season_series_and_year(soup: BeautifulSoup, title: str) -> tuple[str, int]:
    year = infer_year_from_title(title) or 0

    series_name: Optional[str] = None
    infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
    if infobox:
        for row in infobox.find_all("tr"):
            th = row.find("th")
            td = row.find("td")
            if not th or not td:
                continue
            key = clean_cell_text(th).lower()
            val = normalize_display_text(clean_cell_text(td))
            if not val:
                continue
            if key in {"championship", "series", "category", "season of"}:
                series_name = val
                break
            if key == "year" and year == 0:
                y = parse_year(val)
                if y:
                    year = y

    if year == 0:
        y = infer_year_from_title(title)
        if y:
            year = y
        else:
            raise ValueError(f"Could not infer year from season page title: {title}")

    if not series_name:
        series_name = infer_series_name_from_title(title)

    series_name = normalize_display_text(series_name)
    if not series_name:
        raise ValueError(f"Could not infer series name from season page: {title}")

    return series_name, year

def find_first_entries_table(soup: BeautifulSoup) -> Optional[Tag]:
    # Prefer these headings in this order
    heading_keywords = [
        "teams and drivers",
        "entries",
        "drivers and teams",
        "teams and cars",
    ]
    headings = soup.find_all(["h2", "h3", "h4"])
    for hk in heading_keywords:
        for h in headings:
            if hk in find_heading_text(h).lower():
                for t in iter_tables_after_heading(h):
                    cls = " ".join(t.get("class") or [])
                    if "wikitable" in cls:
                        return t
    # Fallback: pick first wikitable that looks like entries (has Driver + Team columns)
    for t in soup.find_all("table", class_=re.compile(r"wikitable")):
        header = t.find("tr")
        if not header:
            continue
        htxt = normalize_header(header.get_text(" ", strip=True))
        if "driver" in htxt and ("team" in htxt or "constructor" in htxt):
            return t
    return None

def extract_entries_from_season_page(soup: BeautifulSoup, log: logging.Logger) -> list[dict[str, Any]]:
    """
    Returns list of dict:
      {car_number, team_name, team_norm, driver_titles:[...]}
    driver_titles are Wikipedia article titles (not display text) when available.
    Handles rowspans/colspans in the entries table.
    """

    def _preview(s: str, n: int = 140) -> str:
        s = re.sub(r"\s+", " ", (s or "")).strip()
        return s if len(s) <= n else (s[: n - 3] + "...")

    t = find_first_entries_table(soup)
    if not t:
        log.info("Entries: no table selected (find_first_entries_table returned None)")
        return []

    rows = t.find_all("tr")
    if not rows:
        return []

    # Header row: first row containing <th>
    header_row = None
    header_row_idx = None
    for i, r in enumerate(rows):
        if r.find("th"):
            header_row = r
            header_row_idx = i
            break
    if header_row is None or header_row_idx is None:
        log.info("Entries: no header row found")
        return []

    header_cells = header_row.find_all(["th", "td"], recursive=False)

    # Expand header width based on colspan
    expanded_headers: list[str] = []
    for c in header_cells:
        text = normalize_display_text(clean_cell_text(c))
        colspan = _span_int(c, "colspan")
        for _ in range(colspan):
            expanded_headers.append(text)

    expected_cols = len(expanded_headers)
    norm_headers = [normalize_header(h) for h in expanded_headers]

    log.info("Entries: raw_headers=%r", expanded_headers)
    log.info("Entries: norm_headers=%r", norm_headers)
    log.info("Entries: expected_cols=%d header_row_index=%d", expected_cols, header_row_idx)

    def idx_of(*cands: str) -> Optional[int]:
        # exact
        for cand in cands:
            for i, h in enumerate(norm_headers):
                if cand == h:
                    return i
        # substring
        for i, h in enumerate(norm_headers):
            for cand in cands:
                if cand in h:
                    return i
        return None

    idx_team = idx_of("team", "constructor", "entrant")
    idx_no = idx_of("no", "no.", "number", "#", "car", "car no", "car number")
    # Note: some tables use "Drivers" not "Driver"
    idx_drivers = idx_of("drivers", "driver")

    log.info("Entries: idx_team=%s idx_no=%s idx_drivers=%s", idx_team, idx_no, idx_drivers)

    if idx_team is None or idx_no is None or idx_drivers is None:
        log.warning("Entries: missing required column(s); headers=%r", norm_headers)
        return []

    out: list[dict[str, Any]] = []

    # Carry-forward state for rowspans: col_index -> (cell_tag, text, remaining_rows)
    span_state: Dict[int, Tuple[Tag, str, int]] = {}

    data_rows = rows[header_row_idx + 1 :]
    log.info("Entries: data_rows=%d", len(data_rows))

    for ridx, r in enumerate(data_rows, start=1):
        # Expand to virtual row
        virtual_text, virtual_cells, span_state = _expand_row_to_virtual(
            r,
            expected_cols=expected_cols,
            span_state=span_state,
            clean_text_fn=lambda cell: normalize_display_text(clean_cell_text(cell)),
        )

        # Small preview for early rows to validate alignment
        if ridx <= 8:
            log.info(
                "Entries: row_preview[%d] vcols=%d vtexts=%r",
                ridx,
                len(virtual_text),
                [ _preview(x, 80) for x in virtual_text ],
            )

        team_cell = virtual_cells[idx_team]
        no_text = virtual_text[idx_no]
        drivers_cell = virtual_cells[idx_drivers]

        team_name = normalize_display_text(virtual_text[idx_team]) if virtual_text[idx_team] else None
        if team_name in {"—", "-", "–"}:
            team_name = None

        car_number = normalize_display_text(no_text) if no_text else None
        if car_number in {"—", "-", "–"}:
            car_number = None

        team_norm = normalize_team_key_from_cell(team_cell, team_name or "") if team_cell else None

        # Remove flag icons inside the drivers cell before extracting links
        driver_titles: list[str] = []
        if drivers_cell is not None:
            # Work on a shallow clone to avoid mutating soup
            tmp = BeautifulSoup(str(drivers_cell), "html.parser")

            # Remove common flag/icon constructs
            for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                span.decompose()
            for img in tmp.select("img"):
                alt = (img.get("alt") or "").lower()
                if "flag" in alt:
                    img.decompose()

            # Prefer /wiki targets
            for a in tmp.find_all("a", href=True):
                k = _wiki_page_key_from_href(a.get("href", ""))
                if k:
                    driver_titles.append(k.replace("_", " "))

        # De-dup preserving order
        seen = set()
        driver_titles = [x for x in driver_titles if not (x in seen or seen.add(x))]

        # Filter obvious non-driver entries in this column (e.g., “All”, “1–7”)
        driver_titles = [
            d for d in driver_titles
            if not re.fullmatch(r"(all|\d+\s*[–-]\s*\d+(?:\s*,\s*\d+\s*[–-]\s*\d+)*)", d.strip().lower())
        ]

        if ridx <= 30 or ridx % 50 == 0:
            log.info(
                "Entries: row[%d] car=%r team=%r team_norm=%r drivers=%d drivers_preview=%r",
                ridx,
                car_number,
                team_name,
                team_norm,
                len(driver_titles),
                driver_titles[:6],
            )

        
        if not team_name and not driver_titles and not car_number:
            continue
        # Skip empty entries if the number of drivers is not a number
        if car_number and not re.fullmatch(r"\d+", car_number):
           continue 

        out.append(
            {
                "car_number": (car_number[:20] if car_number else None),
                "team_name": team_name,
                "team_norm": (normalize_team_key(team_norm) if team_norm else None),
                "driver_titles": driver_titles,
            }
        )

    log.info("Entries: extracted_entries=%d", len(out))
    return out

def process_season_pages(
    wc: WikiClient,
    db: Database,
    season_pages: list[PageRef],
    latest_revids: dict[int, int],
    *,
    resume: bool,
    dry_run: bool,
    max_pages: int,
    log: logging.Logger,
) -> tuple[int, int, int, int]:
    processed = 0
    skipped = 0
    failures = 0
    entries_written = 0

    total = min(len(season_pages), int(max_pages))
    for idx, pref in enumerate(season_pages[:total], start=1):
        latest_revid = latest_revids.get(pref.pageid)
        if not latest_revid:
            skipped += 1
            continue

        # Resume strategy: skip if seasons row exists and last_revid matches
        existing = db.conn.execute("SELECT last_revid FROM seasons WHERE wikipedia_pageid=?", (pref.pageid,)).fetchone()
        if resume and existing and int(existing["last_revid"]) == int(latest_revid):
            skipped += 1
            continue

        try:
            parsed = wc.parse_page_html(pref.pageid)
            parse_obj = parsed.get("parse", {}) or {}
            html = parse_obj.get("text", "") or ""
            soup = BeautifulSoup(html, "html.parser")

            series_name, year = extract_season_series_and_year(soup, pref.title)
            entries = extract_entries_from_season_page(soup, log)

            # Resolve driver titles to pageids in batch (only for linked titles)
            all_driver_titles: list[str] = []
            for e in entries:
                for t in e.get("driver_titles", []):
                    if t and t[0].isupper():  # minimal guard
                        all_driver_titles.append(t)
            all_driver_titles = list(dict.fromkeys(all_driver_titles))  # de-dup preserve order
            title_to_pageid: dict[str, int] = wc.resolve_titles_to_pageids(all_driver_titles) if all_driver_titles else {}

            if not dry_run:
                series_id = db.upsert_series(name=series_name)
                season_id = db.upsert_season(
                    series_id=series_id,
                    year=int(year),
                    wikipedia_pageid=pref.pageid,
                    wikipedia_title=pref.title,
                    source_category=pref.source_category,
                    last_revid=int(latest_revid),
                )

                # Clear existing entries for this season (simple replace approach)
                db.conn.execute("DELETE FROM entries WHERE season_id=?", (season_id,))

                for e in entries:
                    entry_id = db.upsert_entry(
                        season_id=season_id,
                        car_number=e.get("car_number"),
                        team_name=e.get("team_name"),
                        team_norm=e.get("team_norm"),
                    )

                    for dt_title in e.get("driver_titles", []):
                        pageid = title_to_pageid.get(dt_title)
                        driver_id = db.get_driver_id_by_pageid(pageid) if pageid else None
                        db.upsert_entry_driver(
                            entry_id=entry_id,
                            driver_pageid=pageid,
                            driver_title=dt_title,
                            driver_id=driver_id,
                        )

                    entries_written += 1

                db.log_fetch(pref.pageid, "ok", None)

            processed += 1

        except Exception as e:
            failures += 1
            log.warning("Failed season page %s (pageid=%d): %s", pref.title, pref.pageid, e)
            if not dry_run:
                db.log_fetch(pref.pageid, "error", str(e))

        if idx % 50 == 0:
            log.info(
                "Season progress: %d/%d processed=%d skipped=%d failures=%d entries_written=%d",
                idx, total, processed, skipped, failures, entries_written
            )

    return processed, skipped, failures, entries_written

def extract_racing_career_summary_rows(soup: BeautifulSoup, driver_pageid: int, logger: logging.Logger) -> list[CareerRow]:
    """
    Extract rows from the "Racing career summary" table only.
    Esports tables are ignored by construction.

    Returns a list of CareerRow. Values are stored as strings (phase 1),
    with season_year as int when available.

    Fixes rowspan/colspan by building a virtual row with stable column positions.
    Also normalizes team identity using Wikipedia link targets (href) to avoid
    duplicates like "Williams Racing" vs "Atlassian Williams Racing".
    """
    log = logger  # alias for readability

    # Helper to keep logs compact and safe
    def _preview(s: str, n: int = 120) -> str:
        s = re.sub(r"\s+", " ", s or "").strip()
        return s if len(s) <= n else (s[: n - 3] + "...")

    log.info("Career summary extraction: start driver_pageid=%d", driver_pageid)

    # 1) Find heading
    target_heading: Optional[Tag] = None
    headings = soup.find_all(["h2", "h3", "h4"])
    log.info("Career summary: headings_found=%d driver_pageid=%d", len(headings), driver_pageid)

    for i, h in enumerate(headings, start=1):
        raw_txt = find_heading_text(h)
        txt = raw_txt.lower()
        log.debug(  # TODO remove: verbose heading scan
            "Career summary: heading[%d/%d] tag=%s text=%r",
            i, len(headings), h.name, _preview(raw_txt, 200)
        )
        if "racing career summary" in txt:
            target_heading = h
            log.info(
                "Career summary: matched_heading tag=%s text=%r driver_pageid=%d",
                h.name, _preview(raw_txt, 200), driver_pageid
            )
            break

    if not target_heading:
        log.info("Career summary: no matching heading found driver_pageid=%d", driver_pageid)
        return []

    # 2) Find first wikitable after heading
    career_table: Optional[Tag] = None
    tables_seen = 0
    for t in iter_tables_after_heading(target_heading):
        tables_seen += 1
        cls_list = t.get("class") or []
        cls = " ".join(cls_list)
        caption = ""
        with contextlib.suppress(Exception):
            cap = t.find("caption")
            if cap:
                caption = normalize_display_text(cap.get_text(" ", strip=True))
        log.debug(  # TODO remove: verbose table candidate scan
            "Career summary: table_candidate[%d] classes=%r caption=%r",
            tables_seen, cls_list, _preview(caption, 200)
        )
        if "wikitable" in cls or "sortable" in cls:
            career_table = t
            log.info(
                "Career summary: selected_table classes=%r caption=%r driver_pageid=%d",
                cls_list, _preview(caption, 200), driver_pageid
            )
            break

    if not career_table:
        log.info(
            "Career summary: no wikitable found after heading driver_pageid=%d tables_scanned=%d",
            driver_pageid, tables_seen
        )
        return []

    # 3) Collect rows
    rows = career_table.find_all("tr")
    log.info("Career summary: table_rows=%d driver_pageid=%d", len(rows), driver_pageid)
    if not rows:
        return []

    # 4) Identify header row
    header_row: Optional[Tag] = None
    header_row_idx: Optional[int] = None
    for idx, r in enumerate(rows):
        if r.find("th"):
            header_row = r
            header_row_idx = idx
            break

    if header_row is None or header_row_idx is None:
        log.info("Career summary: no header row (no <th>) driver_pageid=%d", driver_pageid)
        return []

    header_cells = header_row.find_all(["th", "td"], recursive=False)

    # Expand header texts for colspan so we get the correct expected column count.
    expanded_header_texts: List[str] = []
    for c in header_cells:
        text = normalize_display_text(clean_cell_text(c))
        colspan = _span_int(c, "colspan")
        for _ in range(colspan):
            expanded_header_texts.append(text)

    expected_cols = len(expanded_header_texts)
    header_texts_norm = [re.sub(r"\s+", " ", (t or "")).strip().lower() for t in expanded_header_texts]

    log.info(
        "Career summary: header_row_index=%s header_cells=%d expected_cols=%d headers=%r driver_pageid=%d",
        header_row_idx, len(header_cells), expected_cols, expanded_header_texts, driver_pageid
    )

    col_map = build_column_map(header_cells)
    log.info("Career summary: col_map=%s driver_pageid=%d", dict(sorted(col_map.items())), driver_pageid)

    required = {"season", "series"}
    if not required.issubset(col_map.keys()):
        log.warning(
            "Career summary: missing required columns driver_pageid=%d required=%s have=%s headers=%r",
            driver_pageid, sorted(required), sorted(col_map.keys()), expanded_header_texts
        )
        return []

    out: list[CareerRow] = []

    last_season: Optional[int] = None
    last_series: str = ""
    last_team: str = ""

    # 5) Iterate rows (AFTER header row), expanding rowspan/colspan to a stable virtual row
    data_rows_seen = 0
    data_rows_skipped = 0

    log.info(rows)  # TODO remove: dumps full bs4 row list (very noisy)

    # span_state now carries cell tag + text to preserve link targets across rowspans
    span_state: Dict[int, Tuple[Tag, str, int]] = {}

    for ridx0 in range(header_row_idx + 1, len(rows)):
        r = rows[ridx0]
        ridx = ridx0 + 1  # keep your 1-based ridx for logs

        raw_cells = r.find_all(["td", "th"], recursive=False)
        if not raw_cells:
            log.info("Career summary: skip empty row ridx=%d driver_pageid=%d", ridx, driver_pageid)
            continue

        if _is_header_like_row(r, header_texts_norm):
            log.debug(  # TODO remove: verbose header-like row skip
                "Career summary: skip header-like row ridx=%d driver_pageid=%d",
                ridx, driver_pageid
            )
            continue

        data_rows_seen += 1

        virtual_row, virtual_cells, span_state = _expand_row_to_virtual(
            r,
            expected_cols=expected_cols,
            span_state=span_state,
            clean_text_fn=lambda cell: normalize_display_text(clean_cell_text(cell)),
        )

        def vget_text(key: str) -> str:
            idx = col_map.get(key)
            if idx is None or idx < 0 or idx >= len(virtual_row):
                return ""
            return virtual_row[idx] or ""

        def vget_cell(key: str) -> Optional[Tag]:
            idx = col_map.get(key)
            if idx is None or idx < 0 or idx >= len(virtual_cells):
                return None
            return virtual_cells[idx]

        season_text = vget_text("season")
        series_text = vget_text("series")
        team_text = vget_text("team")

        # Show raw row preview (virtual) to diagnose column alignment issues
        row_preview = [_preview(x, 80) for x in virtual_row[:min(12, len(virtual_row))]]
        log.info(
            "Career summary: row ridx=%d virtual_cols=%d season_raw=%r series_raw=%r team_raw=%r row_cells_preview=%r",
            ridx, len(virtual_row), season_text, series_text, team_text, row_preview
        )

        season_year = parse_year(season_text) if season_text else None
        used_prev_season = False
        if season_year is None:
            season_year = last_season
            used_prev_season = True

        if season_year is None:
            data_rows_skipped += 1
            log.info(
                "Career summary: skip row ridx=%d reason=no_season season_text=%r last_season=%r driver_pageid=%d",
                ridx, season_text, last_season, driver_pageid
            )
            continue

        used_prev_series = False
        if series_text:
            last_series = series_text
        else:
            series_text = last_series
            used_prev_series = True

        used_prev_team = False
        if team_text:
            last_team = team_text
        else:
            team_text = last_team
            used_prev_team = True

        series_text = normalize_display_text(series_text)
        if not series_text:
            data_rows_skipped += 1
            log.info(
                "Career summary: skip row ridx=%d reason=empty_series season_year=%d driver_pageid=%d",
                ridx, season_year, driver_pageid
            )
            last_season = season_year
            continue

        series_norm = normalize_series_key(series_text)

        team_name: Optional[str] = normalize_display_text(team_text) if team_text else None

        # IMPORTANT: stable team identity from Wikipedia link target(s)
        team_cell = vget_cell("team")
        team_norm = normalize_team_key_from_cell(team_cell, team_name or "")

        races = vget_text("races")
        wins = vget_text("wins")
        poles = vget_text("poles")
        fastest_laps = vget_text("fastest_laps")
        podiums = vget_text("podiums")
        points = vget_text("points")
        position = vget_text("position")

        log.info(
            "Career summary: normalized ridx=%d season_year=%d(series_prev=%s) series=%r series_norm=%r "
            "team=%r team_norm=%r (team_prev=%s) races=%r wins=%r poles=%r fl=%r podiums=%r points=%r position=%r "
            "used_prev_season=%s used_prev_series=%s used_prev_team=%s",
            ridx,
            season_year,
            used_prev_series,
            series_text,
            series_norm,
            team_name,
            team_norm,
            used_prev_team,
            races,
            wins,
            poles,
            fastest_laps,
            podiums,
            points,
            position,
            used_prev_season,
            used_prev_series,
            used_prev_team,
        )

        source_section = "Racing career summary"
        row_hash = compute_row_hash(
            driver_pageid=driver_pageid,
            source_section=source_section,
            season_year=season_year,
            series_norm=series_norm,
            team_norm=team_norm,
            races=races,
            wins=wins,
            poles=poles,
            fastest_laps=fastest_laps,
            podiums=podiums,
            points=points,
            position=position,
        )

        out.append(
            CareerRow(
                source_section=source_section,
                season_year=season_year,
                series=series_text,
                series_norm=series_norm,
                team_name=team_name,
                team_norm=team_norm,
                races=races or None,
                wins=wins or None,
                poles=poles or None,
                fastest_laps=fastest_laps or None,
                podiums=podiums or None,
                points=points or None,
                position=position or None,
                row_hash=row_hash,
            )
        )

        last_season = season_year

    log.info(
        "Career summary extraction: done driver_pageid=%d rows_out=%d data_rows_seen=%d data_rows_skipped=%d",
        driver_pageid, len(out), data_rows_seen, data_rows_skipped
    )

    # Optional: show a short sample at INFO to confirm correctness without flooding logs
    if out:
        sample = out[: min(5, len(out))]
        log.info(
            "Career summary sample driver_pageid=%d: %s",
            driver_pageid,
            "; ".join(
                f"{r.season_year} | {r.series} | {r.team_name or ''} | pos={r.position or ''} pts={r.points or ''}"
                for r in sample
            ),
        )

    return out

def build_arg_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description=(
            "Collect racing driver data from Wikipedia categories (MediaWiki API) and store it in SQLite.\n\n"
            "Extracts driver basics and 'Racing career summary' rows (esports ignored)."
        ),
        formatter_class=argparse.RawTextHelpFormatter,
    )
    p.add_argument("--db-path", default="fia_drivers.sqlite", help="SQLite database path (default: fia_drivers.sqlite)")
    p.add_argument(
        "--seed-categories",
        action="append",
        default=[],
        help=(
            "Seed Wikipedia categories (repeatable). Accepts:\n"
            "  - Category:Formula E drivers\n"
            "  - Formula E drivers\n"
            "  - https://en.wikipedia.org/wiki/Category:Formula_E_drivers\n"
        ),
    )
    p.add_argument("--max-depth", type=int, default=5, help="Max subcategory traversal depth (default: 5)")
    p.add_argument("--max-pages", type=int, default=50000, help="Max pages to discover/process (default: 50000)")
    p.add_argument("--rate-limit", type=float, default=2.0, help="Requests per second (default: 2.0)")
    p.add_argument("--resume", action="store_true", help="Skip pages already processed at the same latest revid")
    p.add_argument("--dry-run", action="store_true", help="Run extraction but do not commit database changes")
    p.add_argument("--log-level", default="INFO", help="Logging level: DEBUG, INFO, WARNING, ERROR (default: INFO)")
    return p


def configure_logging(level: str) -> logging.Logger:
    logging.basicConfig(
        level=getattr(logging, level.upper(), logging.INFO),
        format="%(asctime)s %(levelname)s %(message)s",
    )
    return logging.getLogger("fia_wiki_drivers")


def normalize_seed_categories(args: argparse.Namespace, log: logging.Logger) -> list[str]:
    raw = args.seed_categories if args.seed_categories else DEFAULT_SEED_CATEGORIES
    seed_categories: list[str] = []
    for s in raw:
        try:
            seed_categories.append(normalize_category_input(s))
        except Exception:
            log.debug("Invalid seed category ignored: %r", s)
    return seed_categories

def filter_likely_season_pages(
    candidates: list[PageRef],
    meta: dict[int, dict[str, Any]],
    log: logging.Logger,
) -> list[PageRef]:
    likely: list[PageRef] = []
    for c in candidates:
        m = meta.get(c.pageid)
        if not m:
            continue
        if likely_season_series_page(c.title, log):
            likely.append(c)
    return likely

def filter_likely_driver_pages(
    candidates: list[PageRef],
    meta: dict[int, dict[str, Any]],
    log: logging.Logger,
) -> list[PageRef]:
    likely: list[PageRef] = []
    for c in candidates:
        m = meta.get(c.pageid)
        if not m:
            continue
        if likely_driver_page(c.title, m.get("categories", []), m.get("pageprops", {}), log):
            likely.append(c)
    return likely

def process_driver_pages(
    wc: WikiClient,
    db: Database,
    likely: list[PageRef],
    meta: dict[int, dict[str, Any]],
    latest_revids: dict[int, int],
    *,
    resume: bool,
    dry_run: bool,
    max_pages: int,
    log: logging.Logger,
) -> tuple[int, int, int, int]:
    processed = 0
    skipped = 0
    failures = 0
    career_rows_written = 0

    total = min(len(likely), int(max_pages))
    for idx, pref in enumerate(likely[:total], start=1):
        latest_revid = latest_revids.get(pref.pageid)
        if not latest_revid:
            skipped += 1
            continue

        existing = db.get_driver_by_pageid(pref.pageid)
        if resume and existing is not None and int(existing["last_revid"]) == int(latest_revid):
            skipped += 1
            if idx % 200 == 0:
                log.info(
                    "Progress: %d/%d processed=%d skipped=%d failures=%d career_rows=%d",
                    idx,
                    total,
                    processed,
                    skipped,
                    failures,
                    career_rows_written,
                )
            continue

        qid = None
        with contextlib.suppress(Exception):
            qid = (meta.get(pref.pageid, {}).get("pageprops", {}) or {}).get("wikibase_item")

        try:
            parsed = wc.parse_page_html(pref.pageid)
            parse_obj = parsed.get("parse", {}) or {}
            html = parse_obj.get("text", "") or ""
            soup = BeautifulSoup(html, "html.parser")

            basics = extract_driver_basics_from_soup(
                soup=soup,
                title=pref.title,
                pageid=pref.pageid,
                source_category=pref.source_category,
                qid=qid,
                latest_revid=int(latest_revid),
            )

            career_rows = extract_racing_career_summary_rows(soup, driver_pageid=pref.pageid, logger=log)

            if not dry_run:
                driver_id = db.upsert_driver(basics)

                # Replace career rows for this driver/section when page changes.
                # This keeps the table consistent without requiring complex diffing.
                db.delete_driver_career_rows(driver_id, source_section="Racing career summary")

                for row in career_rows:
                    team_id = db.upsert_team(row.team_norm) if row.team_norm else None
                    db.upsert_driver_season_row(
                        driver_id=driver_id,
                        driver_pageid=pref.pageid,
                        driver_last_revid=int(latest_revid),
                        row=row,
                        team_id=team_id,
                    )
                    career_rows_written += 1

                db.log_fetch(pref.pageid, "ok", None)

            processed += 1

        except Exception as e:
            failures += 1
            log.warning("Failed page %s (pageid=%d): %s", pref.title, pref.pageid, e)
            if not dry_run:
                db.log_fetch(pref.pageid, "error", str(e))

        if idx % 50 == 0:
            log.info(
                "Progress: %d/%d processed=%d skipped=%d failures=%d career_rows=%d",
                idx,
                total,
                processed,
                skipped,
                failures,
                career_rows_written,
            )

    return processed, skipped, failures, career_rows_written


def main(argv: list[str]) -> int:
    args = build_arg_parser().parse_args(argv)
    log = configure_logging(args.log_level)

    seed_categories = normalize_seed_categories(args, log)
    if not seed_categories:
        log.error("No valid seed categories. Provide --seed-categories or use defaults.")
        return 2

    sess = requests.Session()
    sess.headers.update({"User-Agent": "fia_wiki_drivers/2.0 (MediaWiki API; requests)", "Accept": "application/json"})
    wc = WikiClient(sess, RateLimiter(args.rate_limit), log)

    db = Database(args.db_path, log)
    try:
        db.init_schema()

        candidates = discover_pages(wc, seed_categories, args.max_depth, args.max_pages, log)
        if not candidates:
            log.error("No candidate pages discovered. Adjust seeds/depth.")
            return 2

        latest_revids = wc.get_latest_revids([p.pageid for p in candidates])

        if args.dry_run:
            db.conn.execute("SAVEPOINT dryrun;")
        else:
            db.conn.execute("BEGIN;")

        try:
            processed, skipped, failures, entries_written = process_season_pages(
                wc,
                db,
                candidates,
                latest_revids,
                resume=args.resume,
                dry_run=args.dry_run,
                max_pages=args.max_pages,
                log=log,
            )

            if args.dry_run:
                db.conn.execute("ROLLBACK TO SAVEPOINT dryrun;")
                db.conn.execute("RELEASE SAVEPOINT dryrun;")
                log.info("Dry-run complete: no database changes committed.")
            else:
                db.conn.commit()

        except Exception:
            if args.dry_run:
                db.conn.execute("ROLLBACK TO SAVEPOINT dryrun;")
                db.conn.execute("RELEASE SAVEPOINT dryrun;")
            else:
                db.conn.rollback()
            raise
        return 0

    finally:
        db.close()


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
