#!/usr/bin/env python3
"""
fia_wiki_drivers.py

Wikipedia (MediaWiki API) → SQLite ETL for racing seasons, entries, and results.

Scope
- Discover season pages from seed categories + subcategories.
- Parse season pages to extract:
  - series and season information
  - team entries and drivers
  - race results from championship tables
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
    source_kind: str  # Category:... where first discovered


@dataclass
class DriverBasic:
    pageid: int
    title: str
    url: str
    source_kind: str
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
        Resolve titles to pageids with redirects+normalization.
        Returns a mapping from EACH ORIGINAL INPUT TITLE to pageid when resolvable.
        """
        out: dict[str, int] = {}

        def _norm_title(x: str) -> str:
            x = (x or "").strip().replace("_", " ")
            x = re.sub(r"\s+", " ", x).strip()
            return x

        for chunk in [titles[i : i + 50] for i in range(0, len(titles), 50)]:
            chunk = [_norm_title(t) for t in chunk if t and _norm_title(t)]
            if not chunk:
                continue

            params = {
                "action": "query",
                "format": "json",
                "formatversion": "2",
                "redirects": 1,
                "titles": "|".join(chunk),
                "prop": "info",
                "inprop": "url",
            }
            data = self._request(params)

            q = data.get("query", {}) or {}

            # Build forward maps: original -> normalized -> redirect_target
            normalized_map: dict[str, str] = {}
            for n in (q.get("normalized") or []):
                frm = (n.get("from") or "").strip()
                to = (n.get("to") or "").strip()
                if frm and to:
                    normalized_map[frm] = to

            redirects_map: dict[str, str] = {}
            for r in (q.get("redirects") or []):
                frm = (r.get("from") or "").strip()
                to = (r.get("to") or "").strip()
                if frm and to:
                    redirects_map[frm] = to

            # Map canonical title -> pageid
            canon_to_pageid: dict[str, int] = {}
            for p in (q.get("pages") or []):
                if "missing" in p:
                    continue
                title = (p.get("title") or "").strip()
                pid = p.get("pageid")
                if title and pid:
                    canon_to_pageid[title] = int(pid)

            # Helper: chase normalization then redirects to final canonical title
            def _final_title(x: str) -> str:
                cur = x
                # Apply normalization once
                cur = normalized_map.get(cur, cur)
                # Follow redirects (may chain)
                seen = set()
                while cur in redirects_map and cur not in seen:
                    seen.add(cur)
                    cur = redirects_map[cur]
                return cur

            for orig in chunk:
                # Try exact, normalized, redirect-chased, and also fallback to direct match
                candidates = [
                    orig,
                    normalized_map.get(orig, orig),
                    _final_title(orig),
                ]
                # Also include the canonical title itself if it exists
                pid = None
                for c in candidates:
                    if c in canon_to_pageid:
                        pid = canon_to_pageid[c]
                        break

                if pid is not None:
                    out[orig] = pid
                    # Also store mappings for normalized/redirect targets to reduce future misses
                    for c in candidates:
                        out.setdefault(c, pid)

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
              source_kind TEXT NOT NULL,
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

            CREATE INDEX IF NOT EXISTS idx_drivers_pageid ON drivers(pageid);
            CREATE INDEX IF NOT EXISTS idx_drivers_qid ON drivers(qid);
            CREATE INDEX IF NOT EXISTS idx_drivers_last_name ON drivers(last_name);
            CREATE INDEX IF NOT EXISTS idx_drivers_source_kind ON drivers(source_kind);

            CREATE INDEX IF NOT EXISTS idx_teams_name_norm ON teams(name_norm);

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
              source_kind TEXT NOT NULL,
              last_revid INTEGER NOT NULL,
              last_fetched_at TEXT NOT NULL,
              FOREIGN KEY(series_id) REFERENCES series(id) ON DELETE CASCADE,
              UNIQUE(series_id, year)
            );
            
            CREATE TABLE IF NOT EXISTS entries (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              season_id INTEGER NOT NULL,
              car_number TEXT,
              team_id INTEGER,
              team_name TEXT,
              team_norm TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(season_id) REFERENCES seasons(id) ON DELETE CASCADE,
              FOREIGN KEY(team_id) REFERENCES teams(id) ON DELETE SET NULL,
              UNIQUE(season_id, car_number, team_id)
            );

            CREATE TABLE IF NOT EXISTS entry_drivers (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              entry_id INTEGER NOT NULL,
              driver_id INTEGER,
              driver_pageid INTEGER,
              driver_title TEXT,
              position TEXT,
              points REAL,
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

            CREATE TABLE IF NOT EXISTS races (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              season_id INTEGER NOT NULL,
              race_name TEXT NOT NULL,
              race_order INTEGER NOT NULL,
              track_name TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(season_id) REFERENCES seasons(id) ON DELETE CASCADE,
              UNIQUE(season_id, race_order)
            );

            CREATE TABLE IF NOT EXISTS results (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              race_id INTEGER NOT NULL,
              driver_id INTEGER,
              driver_pageid INTEGER,
              driver_title TEXT,
              entry_driver_id INTEGER,
              position TEXT NOT NULL,
              is_pole_position BOOLEAN DEFAULT 0,
              is_fastest_lap BOOLEAN DEFAULT 0,
              status TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(race_id) REFERENCES races(id) ON DELETE CASCADE,
              FOREIGN KEY(driver_id) REFERENCES drivers(id) ON DELETE SET NULL,
              FOREIGN KEY(entry_driver_id) REFERENCES entry_drivers(id) ON DELETE SET NULL,
              UNIQUE(race_id, driver_pageid, driver_title)
            );

            CREATE INDEX IF NOT EXISTS idx_races_season ON races(season_id);
            CREATE INDEX IF NOT EXISTS idx_results_race ON results(race_id);
            CREATE INDEX IF NOT EXISTS idx_results_driver ON results(driver_id);
            CREATE INDEX IF NOT EXISTS idx_results_entry_driver ON results(entry_driver_id);
            """
        )
        self.conn.commit()

    def get_driver_by_pageid(self, pageid: int) -> Optional[sqlite3.Row]:
        return self.conn.execute("SELECT * FROM drivers WHERE pageid = ?", (pageid,)).fetchone()

    def upsert_driver(self, d: DriverBasic) -> int:
        self.conn.execute(
            """
            INSERT INTO drivers
              (pageid, title, url, source_kind, qid, full_name, first_name, last_name,
               birth_date, birth_place, nationality, active_status,
               car_number, photo_url, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(pageid) DO UPDATE SET
              title=excluded.title,
              url=excluded.url,
              source_kind=excluded.source_kind,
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
                d.source_kind,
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
        return {
            "drivers_total": total,
            "drivers_missing_birth_date": missing_dob,
            "drivers_missing_full_name": missing_name,
            "drivers_missing_first_or_last": missing_first_last,
            "drivers_missing_car_number": missing_carno,
            "teams_total": teams_total,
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
        source_kind: str,
        last_revid: int,
    ) -> int:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO seasons(series_id, year, wikipedia_pageid, wikipedia_title, source_kind, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(wikipedia_pageid) DO UPDATE SET
              series_id=excluded.series_id,
              year=excluded.year,
              wikipedia_title=excluded.wikipedia_title,
              source_kind=excluded.source_kind,
              last_revid=excluded.last_revid,
              last_fetched_at=excluded.last_fetched_at
            """,
            (series_id, year, wikipedia_pageid, wikipedia_title, source_kind, int(last_revid), now),
        )
        row = self.conn.execute("SELECT id FROM seasons WHERE wikipedia_pageid = ?", (wikipedia_pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def upsert_entry(
        self,
        *,
        season_id: int,
        car_number: Optional[str],
        team_id: Optional[int],
        team_name: Optional[str],
        team_norm: Optional[str],
    ) -> int:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO entries(season_id, car_number, team_id, team_name, team_norm, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(season_id, car_number, team_id) DO UPDATE SET
              team_name=excluded.team_name,
              team_norm=excluded.team_norm,
              updated_at=excluded.updated_at
            """,
            (season_id, car_number, team_id, team_name, team_norm, now, now),
        )
        row = self.conn.execute(
            "SELECT id FROM entries WHERE season_id=? AND car_number IS ? AND team_id IS ?",
            (season_id, car_number, team_id),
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
        position: Optional[str] = None,
        points: Optional[float] = None,
    ) -> None:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO entry_drivers(entry_id, driver_id, driver_pageid, driver_title, position, points, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(entry_id, driver_pageid, driver_title) DO UPDATE SET
              driver_id=COALESCE(excluded.driver_id, entry_drivers.driver_id),
              position=COALESCE(excluded.position, entry_drivers.position),
              points=COALESCE(excluded.points, entry_drivers.points),
              updated_at=excluded.updated_at
            """,
            (entry_id, driver_id, driver_pageid, driver_title, position, points, now, now),
        )

    def upsert_race(
        self,
        *,
        season_id: int,
        race_name: str,
        race_order: int,
        track_name: Optional[str] = None,
    ) -> int:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO races(season_id, race_name, race_order, track_name, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?)
            ON CONFLICT(season_id, race_order) DO UPDATE SET
              race_name=excluded.race_name,
              track_name=excluded.track_name,
              updated_at=excluded.updated_at
            """,
            (season_id, race_name, race_order, track_name, now, now),
        )
        row = self.conn.execute(
            "SELECT id FROM races WHERE season_id=? AND race_order=?",
            (season_id, race_order),
        ).fetchone()
        assert row is not None
        return int(row["id"])

    def upsert_result(
        self,
        *,
        race_id: int,
        driver_id: Optional[int],
        driver_pageid: Optional[int],
        driver_title: Optional[str],
        entry_driver_id: Optional[int],
        position: str,
        is_pole_position: bool = False,
        is_fastest_lap: bool = False,
        status: Optional[str] = None,
    ) -> None:
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO results(
              race_id, driver_id, driver_pageid, driver_title, entry_driver_id,
              position, is_pole_position, is_fastest_lap, status, created_at, updated_at
            )
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(race_id, driver_pageid, driver_title) DO UPDATE SET
              driver_id=COALESCE(excluded.driver_id, results.driver_id),
              entry_driver_id=COALESCE(excluded.entry_driver_id, results.entry_driver_id),
              position=excluded.position,
              is_pole_position=excluded.is_pole_position,
              is_fastest_lap=excluded.is_fastest_lap,
              status=excluded.status,
              updated_at=excluded.updated_at
            """,
            (
                race_id, driver_id, driver_pageid, driver_title, entry_driver_id,
                position, is_pole_position, is_fastest_lap, status, now, now
            ),
        )

    def get_entry_driver_id(
        self,
        *,
        season_id: int,
        driver_pageid: Optional[int],
        driver_title: Optional[str],
    ) -> Optional[int]:
        """
        Find entry_driver_id for a given season + driver.
        Joins entry_drivers -> entries to filter by season_id.
        """
        row = self.conn.execute(
            """
            SELECT ed.id
            FROM entry_drivers ed
            JOIN entries e ON ed.entry_id = e.id
            WHERE e.season_id = ?
              AND ed.driver_pageid IS ?
              AND ed.driver_title IS ?
            LIMIT 1
            """,
            (season_id, driver_pageid, driver_title),
        ).fetchone()
        return int(row["id"]) if row else None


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
                out.append(PageRef(pageid=pageid, title=title, source_kind=cat_title))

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
    source_kind: str,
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
        source_kind=source_kind,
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


def parse_int_or_none(text: str) -> Optional[int]:
    """Parse integer from text, return None if empty or invalid."""
    if not text or text.strip() in ["", "—", "-", "–", "N/A"]:
        return None
    try:
        # Remove commas and parse
        return int(text.replace(",", "").strip())
    except (ValueError, AttributeError):
        return None


def parse_float_or_none(text: str) -> Optional[float]:
    """Parse float from text, return None if empty or invalid."""
    if not text or text.strip() in ["", "—", "-", "–", "N/A"]:
        return None
    try:
        # Remove commas and parse
        return float(text.replace(",", "").strip())
    except (ValueError, AttributeError):
        return None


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


def find_championship_table(soup: BeautifulSoup) -> Optional[Tag]:
    """
    Find the drivers' championship table in the season page.
    Looks for headings like "Drivers' Championship" or "Drivers' standings".
    """
    heading_keywords = [
        "drivers' championship",
        "drivers championship",
        "drivers' standings",
        "drivers standings",
        "driver standings",
        "driver championship",
    ]
    headings = soup.find_all(["h2", "h3", "h4"])
    for hk in heading_keywords:
        for h in headings:
            if hk in find_heading_text(h).lower():
                for t in iter_tables_after_heading(h):
                    cls = " ".join(t.get("class") or [])
                    if "wikitable" in cls:
                        return t
    return None


def extract_race_results_from_championship_table(
    soup: BeautifulSoup, log: logging.Logger
) -> dict[str, Any]:
    """
    Extract race results from the drivers' championship table.

    Returns:
        dict with:
          - races: list of {race_name, race_order, track_name}
          - results: list of {driver_title, race_name, position, is_pole, is_fastest_lap, status}
          - standings: list of {driver_title, position, points}
    """

    def _is_bold(cell: Tag) -> bool:
        """Check if cell text is bold (pole position indicator)"""
        return cell.find("b") is not None

    def _is_italic(cell: Tag) -> bool:
        """Check if cell text is italic (fastest lap indicator)"""
        return cell.find("i") is not None

    def _clean_position_text(text: str) -> tuple[str, Optional[str]]:
        """
        Clean position text and extract status.
        Returns (position, status) where status is set for DNF, DNS, Ret, etc.
        """
        text = re.sub(r"\s+", " ", text).strip()

        # Status abbreviations
        status_map = {
            "ret": "Retired",
            "dnq": "Did not qualify",
            "dnpq": "Did not pre-qualify",
            "dsq": "Disqualified",
            "dns": "Did not start",
            "wd": "Withdrew",
            "c": "Race cancelled",
            "dnp": "Did not practice",
            "dna": "Did not arrive",
            "ex": "Excluded",
            "nc": "Not classified",
        }

        text_lower = text.lower()
        for abbr, status in status_map.items():
            if text_lower == abbr:
                return (text, status)

        # If it's a number, it's a position
        if re.fullmatch(r"\d+[†‡]*", text):
            return (re.sub(r"[†‡]", "", text), None)

        return (text, None)
    
    def _get_track_name_from_cell(cell: Tag) -> Optional[str]:
        # Try to extract track name from links
        links = cell.find_all("a", href=True)
        for link in links:
            href = link.get("href", "")
            if "/wiki/" in href and "flag" not in href.lower():
                track_name = _wiki_page_key_from_href(href)
                if track_name:
                    track_name = track_name.replace("_", " ")
                    return track_name
        log.info("Championship: no track name found in cell %r", clean_cell_text(cell))
        return None

    t = find_championship_table(soup)
    if not t:
        log.info("Championship: no table found")
        return {"races": [], "results": [], "standings": []}

    rows = t.find_all("tr")
    if not rows:
        return {"races": [], "results": [], "standings": []}

    # Find header rows (there might be two header rows for race names and race numbers)
    header_rows = []
    header_row_indices = []
    for i, r in enumerate(rows):
        ths = r.find_all("th", recursive=False)
        if ths:
            header_rows.append(r)
            header_row_indices.append(i)
            # Usually the first 2 rows are headers
            if len(header_rows) >= 2:
                break

    if not header_rows:
        log.info("Championship: no header rows found")
        return {"races": [], "results": [], "standings": []}

    # Parse race information from headers
    # The first header row typically contains race names/tracks
    # The second header row contains R1, R2, R3, etc.
    races: list[dict[str, Any]] = []
    race_col_indices: list[int] = []  # Column indices where races start
    pos_col_idx: Optional[int] = None  # Column index for position
    pts_col_idx: Optional[int] = None  # Column index for points

    # Get all header cells from the first header row
    first_header_cells = header_rows[0].find_all(["th", "td"], recursive=False)

    col_idx = 0
    for cell in first_header_cells:
        colspan = _span_int(cell, "colspan")
        text = normalize_display_text(clean_cell_text(cell))
        text_lower = text.lower()

        # Track "Pos" and "Pts" columns
        if text_lower in ["pos.", "pos", "position"]:
            pos_col_idx = col_idx
            col_idx += colspan
            continue
        elif text_lower in ["pts", "points"]:
            pts_col_idx = col_idx
            col_idx += colspan
            continue
        elif text_lower == "driver":
            col_idx += colspan
            continue

        # If this cell has colspan > 1, it likely represents a race with multiple rounds
        if colspan >= 2:
            # Extract race name and track if available
            race_name = text
            track_name = None

            # Try to extract track name from links
            track_name = _get_track_name_from_cell(cell)

            # For each race round (R1, R2, R3, etc.)
            for round_num in range(1, colspan + 1):
                race_col_indices.append(col_idx + round_num - 1)
                races.append({
                    "race_name": f"{race_name} R{round_num}" if colspan > 1 else race_name,
                    "race_order": len(races) + 1,
                    "track_name": track_name,
                })
        else: # Single column stands for a 1 race weekend
            race_col_indices.append(col_idx)

            # Try to extract track name from links
            track_name = _get_track_name_from_cell(cell)

            races.append({
                "race_name": text,
                "race_order": len(races) + 1,
                "track_name": track_name,
            })

        col_idx += colspan

    log.info("Championship: found %d races", len(races))

    # Parse driver results from data rows
    results: list[dict[str, Any]] = []
    standings: list[dict[str, Any]] = []

    # Find where data rows start (after all header rows)
    data_start_idx = max(header_row_indices) + 1 if header_row_indices else 0

    for ridx, row in enumerate(rows[data_start_idx:], start=1):
        cells = row.find_all(["th", "td"], recursive=False)
        if not cells:
            continue

        # Find driver name/link (usually in the second column after Pos)
        driver_title = None
        driver_cell = None

        if len(cells) >= 2:
            driver_cell = cells[1]

            # Work on a shallow clone to avoid mutating soup
            tmp = BeautifulSoup(str(driver_cell), "html.parser")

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
                    driver_title = k.replace("_", " ")
                    break

        if not driver_title:
            continue

        # Extract championship position and points
        driver_position = None
        driver_points = None

        if pos_col_idx is not None and pos_col_idx < len(cells):
            pos_text = clean_cell_text(cells[pos_col_idx]).strip()
            if pos_text and pos_text not in ["", "—", "-", "–"]:
                driver_position = pos_text

        if pts_col_idx is not None and pts_col_idx < len(cells):
            pts_text = clean_cell_text(cells[pts_col_idx]).strip()
            if pts_text and pts_text not in ["", "—", "-", "–"]:
                # Try to parse as float
                try:
                    driver_points = float(pts_text.replace(",", ""))
                except (ValueError, AttributeError):
                    pass

        # Add to standings if we have position or points
        if driver_position or driver_points:
            standings.append({
                "driver_title": driver_title,
                "position": driver_position,
                "points": driver_points,
            })

        # Extract results for each race
        for race_idx, race_col_idx in enumerate(race_col_indices):
            # race_col_idx already accounts for all columns including Pos and Driver
            if race_col_idx >= len(cells):
                continue

            cell = cells[race_col_idx]
            cell_text = clean_cell_text(cell)

            if not cell_text or cell_text in ["", "—", "-", "–"]:
                continue

            is_pole = _is_bold(cell)
            is_fastest_lap = _is_italic(cell)
            position, status = _clean_position_text(cell_text)

            if race_idx < len(races):
                results.append({
                    "driver_title": driver_title,
                    "race_name": races[race_idx]["race_name"],
                    "race_order": races[race_idx]["race_order"],
                    "position": position,
                    "is_pole_position": is_pole,
                    "is_fastest_lap": is_fastest_lap,
                    "status": status,
                })

    log.info("Championship: extracted %d results for %d drivers", len(results), len(set(r["driver_title"] for r in results)))
    log.info("Championship: extracted standings for %d drivers", len(standings))

    return {"races": races, "results": results, "standings": standings}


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
    log.info("=" * 80)
    log.info("STARTING SEASON PROCESSING: %d season pages to process", total)
    log.info("=" * 80)

    for idx, pref in enumerate(season_pages[:total], start=1):
        log.info("")
        log.info("-" * 80)
        log.info("[%d/%d] Processing: %s (pageid=%d)", idx, total, pref.title, pref.pageid)
        log.info("-" * 80)

        latest_revid = latest_revids.get(pref.pageid)
        if not latest_revid:
            log.debug("  Skipping: no revision ID found")
            skipped += 1
            continue

        # Resume strategy: skip if seasons row exists and last_revid matches
        existing = db.conn.execute(
            "SELECT last_revid FROM seasons WHERE wikipedia_pageid=?",
            (pref.pageid,),
        ).fetchone()
        if resume and existing and int(existing["last_revid"]) == int(latest_revid):
            log.info("  [SKIPPED] Already up-to-date (revid=%d)", latest_revid)
            skipped += 1
            continue

        try:
            # --- Fetch season page ---
            log.info("  [1/5] Fetching page HTML...")
            parsed = wc.parse_page_html(pref.pageid)
            parse_obj = parsed.get("parse", {}) or {}
            html = parse_obj.get("text", "") or ""
            soup = BeautifulSoup(html, "html.parser")

            log.info("  [2/5] Extracting season info and entries...")
            series_name, year = extract_season_series_and_year(soup, pref.title)
            entries = extract_entries_from_season_page(soup, log)
            log.info("       -> Series: %s, Year: %d, Entries: %d", series_name, year, len(entries))

            # --- Extract race results from championship table ---
            log.info("  [3/5] Extracting championship data...")
            championship_data = extract_race_results_from_championship_table(soup, log)
            races = championship_data.get("races", [])
            race_results = championship_data.get("results", [])
            standings = championship_data.get("standings", [])
            log.info("       -> Races: %d, Results: %d, Standings: %d", len(races), len(race_results), len(standings))

            # Create mapping from driver_title to position/points
            driver_standings_map: dict[str, dict[str, Any]] = {}
            for standing in standings:
                driver_title = standing.get("driver_title", "")
                if driver_title:
                    driver_standings_map[driver_title] = {
                        "position": standing.get("position"),
                        "points": standing.get("points"),
                    }

            # --- Collect all driver titles from entries AND race results (dedup) ---
            log.info("  [4/5] Enriching driver data...")
            all_driver_titles: list[str] = []
            for e in entries:
                for t in e.get("driver_titles", []) or []:
                    t = (t or "").strip()
                    if not t:
                        continue
                    # guard against obvious non-titles (ranges/all)
                    low = t.lower()
                    if low == "all" or re.fullmatch(r"\d+\s*[–-]\s*\d+(?:\s*,\s*\d+\s*[–-]\s*\d+)*", low):
                        continue
                    if t not in all_driver_titles:
                        all_driver_titles.append(t)

            # Add driver titles from race results
            for r in race_results:
                t = r.get("driver_title", "").strip()
                if t and t not in all_driver_titles:
                    all_driver_titles.append(t)

            log.info("       -> Found %d unique drivers to enrich", len(all_driver_titles))

            # Resolve titles -> pageids once (for entry_drivers and to fetch latest revids)
            title_to_pageid: dict[str, int] = wc.resolve_titles_to_pageids(all_driver_titles) if all_driver_titles else {}

            # Prepare driver enrichment: only those that resolve to pageids
            driver_pageids: list[int] = list({pid for pid in title_to_pageid.values()})
            driver_latest_revids: dict[int, int] = wc.get_latest_revids(driver_pageids) if driver_pageids else {}
            driver_meta: dict[int, dict[str, Any]] = (
                wc.get_pageprops_and_categories(driver_pageids) if driver_pageids else {}
            )

            # Enrich + upsert drivers fully (reuse your existing method)
            # We do this before writing entry_drivers so we can always store driver_id.
            title_to_driver_id: dict[str, int] = {}
            drivers_enriched = 0
            drivers_skipped = 0

            for title, pageid in title_to_pageid.items():
                d_latest = driver_latest_revids.get(pageid)
                if not d_latest:
                    continue

                existing_driver = db.get_driver_by_pageid(pageid)
                if resume and existing_driver is not None and int(existing_driver["last_revid"]) == int(d_latest):
                    title_to_driver_id[title] = int(existing_driver["id"])
                    drivers_skipped += 1
                    continue

                qid = None
                with contextlib.suppress(Exception):
                    qid = (driver_meta.get(pageid, {}).get("pageprops", {}) or {}).get("wikibase_item")

                try:
                    log.debug("       Enriching driver: %s (pageid=%d)", title, pageid)
                    d_parsed = wc.parse_page_html(pageid)
                    d_obj = d_parsed.get("parse", {}) or {}
                    d_html = d_obj.get("text", "") or ""
                    d_soup = BeautifulSoup(d_html, "html.parser")

                    basics = extract_driver_basics_from_soup(
                        soup=d_soup,
                        title=title,
                        pageid=pageid,
                        source_kind=pref.source_kind,  # season discovery provenance
                        qid=qid,
                        latest_revid=int(d_latest),
                    )

                    if not dry_run:
                        driver_id = db.upsert_driver(basics)
                        title_to_driver_id[title] = driver_id
                        db.log_fetch(pageid, "ok", None)
                        drivers_enriched += 1

                except Exception as e:
                    log.warning("       Driver enrich failed: %s (pageid=%d) - %s", title, pageid, e)
                    if not dry_run:
                        db.log_fetch(pageid, "error", str(e))

            log.info("       -> Enriched: %d, Skipped (up-to-date): %d", drivers_enriched, drivers_skipped)

            if not dry_run:
                log.info("  [5/5] Writing to database...")
                # --- Upsert series + season ---
                series_id = db.upsert_series(name=series_name)
                season_id = db.upsert_season(
                    series_id=series_id,
                    year=int(year),
                    wikipedia_pageid=pref.pageid,
                    wikipedia_title=pref.title,
                    source_kind=pref.source_kind,
                    last_revid=int(latest_revid),
                )
                log.debug("       Saved series and season")

                # Clear existing entries + entry_drivers for this season (replace approach)
                db.conn.execute(
                    "DELETE FROM entry_drivers WHERE entry_id IN (SELECT id FROM entries WHERE season_id=?)",
                    (season_id,),
                )
                db.conn.execute("DELETE FROM entries WHERE season_id=?", (season_id,))
                log.debug("       Cleared existing entries")

                for e in entries:
                    team_name = e.get("team_name")
                    team_id = db.upsert_team(team_name) if team_name else None

                    entry_id = db.upsert_entry(
                        season_id=season_id,
                        car_number=e.get("car_number"),
                        team_id=team_id,
                        team_name=team_name,
                        team_norm=e.get("team_norm"),
                    )
                    entries_written += 1

                    for dt_title in e.get("driver_titles", []) or []:
                        dt_title = (dt_title or "").strip()
                        if not dt_title:
                            continue

                        driver_pageid = title_to_pageid.get(dt_title)
                        driver_id = title_to_driver_id.get(dt_title)

                        # Get position and points from standings if available
                        standing_info = driver_standings_map.get(dt_title, {})
                        position = standing_info.get("position")
                        points = standing_info.get("points")

                        db.upsert_entry_driver(
                            entry_id=entry_id,
                            driver_pageid=driver_pageid,
                            driver_title=dt_title,
                            driver_id=driver_id,
                            position=position,
                            points=points,
                        )

                # --- Upsert races and results ---
                # Clear existing races + results for this season
                db.conn.execute(
                    "DELETE FROM results WHERE race_id IN (SELECT id FROM races WHERE season_id=?)",
                    (season_id,),
                )
                db.conn.execute("DELETE FROM races WHERE season_id=?", (season_id,))

                # Insert races
                race_id_map: dict[int, int] = {}  # race_order -> race_id
                for race in races:
                    race_id = db.upsert_race(
                        season_id=season_id,
                        race_name=race.get("race_name", ""),
                        race_order=race.get("race_order", 0),
                        track_name=race.get("track_name"),
                    )
                    race_id_map[race.get("race_order", 0)] = race_id

                # Insert results
                for result in race_results:
                    race_order = result.get("race_order", 0)
                    race_id = race_id_map.get(race_order)
                    if not race_id:
                        continue

                    driver_title = result.get("driver_title", "").strip()
                    if not driver_title:
                        continue

                    driver_pageid = title_to_pageid.get(driver_title)
                    driver_id = title_to_driver_id.get(driver_title)

                    # Try to find entry_driver_id for this season + driver
                    entry_driver_id = db.get_entry_driver_id(
                        season_id=season_id,
                        driver_pageid=driver_pageid,
                        driver_title=driver_title,
                    )

                    db.upsert_result(
                        race_id=race_id,
                        driver_id=driver_id,
                        driver_pageid=driver_pageid,
                        driver_title=driver_title,
                        entry_driver_id=entry_driver_id,
                        position=result.get("position", ""),
                        is_pole_position=result.get("is_pole_position", False),
                        is_fastest_lap=result.get("is_fastest_lap", False),
                        status=result.get("status"),
                    )

                db.log_fetch(pref.pageid, "ok", None)
                log.info("       -> Saved: %d entries, %d races, %d results", len(entries), len(races), len(race_results))

            processed += 1
            log.info("  [COMPLETED] %s", pref.title)

        except Exception as e:
            failures += 1
            log.error("  [FAILED] %s (pageid=%d)", pref.title, pref.pageid)
            log.error("  Error: %s", str(e))
            if not dry_run:
                db.log_fetch(pref.pageid, "error", str(e))

        if idx % 10 == 0 or idx == total:
            log.info("")
            log.info("=" * 80)
            log.info("PROGRESS UPDATE: %d/%d pages", idx, total)
            log.info("  Processed: %d | Skipped: %d | Failures: %d | Entries: %d",
                processed,
                skipped,
                failures,
                entries_written,
            )
            log.info("=" * 80)

    log.info("")
    log.info("=" * 80)
    log.info("SEASON PROCESSING COMPLETE")
    log.info("  Total Processed: %d | Skipped: %d | Failures: %d | Entries Written: %d",
        processed,
        skipped,
        failures,
        entries_written,
    )
    log.info("=" * 80)

    return processed, skipped, failures, entries_written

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

def main(argv: list[str]) -> int:
    args = build_arg_parser().parse_args(argv)
    log = configure_logging(args.log_level)

    log.info("")
    log.info("=" * 80)
    log.info("FIA WIKI SCRAPER - Season Data Extraction")
    log.info("=" * 80)
    log.info("Database: %s", args.db_path)
    log.info("Max pages: %d", args.max_pages)
    log.info("Resume mode: %s", "ON" if args.resume else "OFF")
    log.info("Dry run: %s", "ON" if args.dry_run else "OFF")
    log.info("=" * 80)
    log.info("")

    seed_categories = normalize_seed_categories(args, log)
    if not seed_categories:
        log.error("No valid seed categories. Provide --seed-categories or use defaults.")
        return 2

    log.info("PHASE 1: Initializing...")
    sess = requests.Session()
    sess.headers.update({"User-Agent": "fia_wiki_drivers/2.0 (MediaWiki API; requests)", "Accept": "application/json"})
    wc = WikiClient(sess, RateLimiter(args.rate_limit), log)
    log.info("  Wikipedia client initialized (rate limit: %.1f req/s)", args.rate_limit)

    db = Database(args.db_path, log)
    try:
        db.init_schema()
        log.info("  Database schema initialized")

        log.info("")
        log.info("PHASE 2: Discovering pages...")
        log.info("  Seed categories: %s", ", ".join(seed_categories))
        candidates = discover_pages(wc, seed_categories, args.max_depth, args.max_pages, log)
        if not candidates:
            log.error("No candidate pages discovered. Adjust seeds/depth.")
            return 2
        log.info("  Found %d candidate season pages", len(candidates))

        log.info("")
        log.info("PHASE 3: Fetching latest revisions...")
        latest_revids = wc.get_latest_revids([p.pageid for p in candidates])
        log.info("  Retrieved revision IDs for %d pages", len(latest_revids))
        log.info("")

        if args.dry_run:
            db.conn.execute("SAVEPOINT dryrun;")
        else:
            db.conn.execute("BEGIN;")

        try:
            log.info("PHASE 4: Processing season pages...")
            log.info("")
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

            log.info("")
            if args.dry_run:
                db.conn.execute("ROLLBACK TO SAVEPOINT dryrun;")
                db.conn.execute("RELEASE SAVEPOINT dryrun;")
                log.info("=" * 80)
                log.info("DRY RUN COMPLETE - No changes written to database")
                log.info("=" * 80)
            else:
                db.conn.commit()
                log.info("=" * 80)
                log.info("DATABASE COMMIT SUCCESSFUL")
                log.info("=" * 80)

            log.info("")
            log.info("EXECUTION COMPLETE")
            log.info("  Success rate: %.1f%% (%d/%d)",
                (processed / max(processed + failures, 1)) * 100,
                processed,
                processed + failures
            )

        except Exception as e:
            log.error("")
            log.error("=" * 80)
            log.error("FATAL ERROR OCCURRED")
            log.error("=" * 80)
            log.error("Error: %s", str(e))
            if args.dry_run:
                db.conn.execute("ROLLBACK TO SAVEPOINT dryrun;")
                db.conn.execute("RELEASE SAVEPOINT dryrun;")
            else:
                db.conn.rollback()
                log.error("Database changes rolled back")
            raise
        return 0

    finally:
        db.close()


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
