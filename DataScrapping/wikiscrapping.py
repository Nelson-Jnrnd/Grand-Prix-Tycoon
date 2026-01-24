#!/usr/bin/env python3
"""
fia_wiki_etl.py

Production-quality Wikipedia → SQLite ETL for FIA racing drivers.

Requirements (Python 3.11+):
  pip install requests beautifulsoup4 python-dateutil

Notes:
- Data is sourced via the MediaWiki API (primarily action=query and action=parse).
- This script performs best-effort extraction across heterogeneous Wikipedia pages.
- When results tables cannot be reliably normalized, raw row text is still stored.

Example runs:
  python fia_wiki_etl.py --db-path fia_drivers.sqlite --max-pages 2000 --max-depth 2 --rate-limit 2.0 --resume
  python fia_wiki_etl.py --max-pages 50 --dry-run --log-level DEBUG

Default discovery seeds include common FIA-related driver categories; override with --seed-categories.
"""

from __future__ import annotations

import argparse
import contextlib
import dataclasses
import datetime as dt
import logging
import re
import sqlite3
import sys
import time
from collections import deque
from typing import Any, Iterable, Optional

import requests
from bs4 import BeautifulSoup, NavigableString, Tag

try:
    from dateutil import parser as dateutil_parser  # type: ignore
except Exception:  # pragma: no cover
    dateutil_parser = None


WIKI_API = "https://en.wikipedia.org/w/api.php"
WIKI_PAGE_BASE = "https://en.wikipedia.org/wiki/"

DEFAULT_SEED_CATEGORIES = [
    # Broad “drivers” buckets
    "Category:Racing drivers by nationality",
    "Category:Formula One drivers",
    "Category:FIA Formula 2 Championship drivers",
    "Category:FIA Formula 3 Championship drivers",
    "Category:Formula E drivers",
    "Category:World Rally Championship drivers",
    "Category:World Endurance Championship drivers",
    "Category:GT World Challenge drivers",
    "Category:World Rallycross Championship drivers",
    "Category:IndyCar drivers",  # not FIA, but many pages overlap; keep as optional broadening
]

# Simple normalization for common demonyms used in infoboxes/leads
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

SERIES_NAME_MAP = {
    # common short/alternate names → canonical-ish names
    "Formula One": "Formula One",
    "F1": "Formula One",
    "FIA Formula One World Championship": "Formula One",
    "Formula 2": "Formula 2",
    "F2": "Formula 2",
    "FIA Formula 2 Championship": "Formula 2",
    "Formula 3": "Formula 3",
    "F3": "Formula 3",
    "FIA Formula 3 Championship": "Formula 3",
    "Formula E": "Formula E",
    "FIA Formula E World Championship": "Formula E",
    "World Endurance Championship": "World Endurance Championship",
    "FIA World Endurance Championship": "World Endurance Championship",
    "World Rally Championship": "World Rally Championship",
    "FIA World Rally Championship": "World Rally Championship",
    "World Rallycross Championship": "World Rallycross Championship",
    "GT World Challenge": "GT World Challenge",
}

RESULT_SECTION_HINTS = (
    "Career summary",
    "Racing record",
    "Complete results",
    "Racing career",
    "Motorsport career results",
    "Formula One results",
    "FIA results",
)

# Headers we try to recognize across racing record tables.
HEADER_ALIASES = {
    "season_year": {"year", "season"},
    "series": {"series", "championship", "category", "competition", "championship/series"},
    "team": {"team", "constructor", "entrant", "organization"},
    "car_number": {"no.", "no", "number", "car", "car no.", "car no", "race number"},
    "starts": {"starts", "races", "entries", "gps", "grands prix", "rounds"},
    "wins": {"wins", "1st", "victories"},
    "podiums": {"podiums", "podium", "top 3"},
    "poles": {"poles", "pole positions", "poles*", "pp"},
    "fastest_laps": {"fastest laps", "fl", "fastest lap"},
    "points": {"points", "pts"},
    "final_position": {"position", "pos", "standing", "rank", "final position", "championship position"},
}

DISAMBIGUATION_CATEGORY = "Category:All disambiguation pages"


@dataclasses.dataclass(frozen=True)
class PageRef:
    pageid: int
    title: str


@dataclasses.dataclass
class DriverBasic:
    pageid: int
    title: str
    url: str
    qid: Optional[str]
    full_name: Optional[str]
    birth_date: Optional[str]  # ISO-8601 date, YYYY-MM-DD
    birth_place: Optional[str]
    nationality: Optional[str]
    active_status: Optional[str]  # 'active' | 'retired' | None
    photo_file: Optional[str]
    photo_url: Optional[str]
    last_revid: int
    last_fetched_at: str  # ISO-8601 datetime


@dataclasses.dataclass
class DriverResultRow:
    series_name: str
    season_year: Optional[int]
    team: Optional[str]
    car_number: Optional[str]
    starts: Optional[int]
    wins: Optional[int]
    podiums: Optional[int]
    poles: Optional[int]
    fastest_laps: Optional[int]
    points: Optional[float]
    final_position: Optional[str]
    notes: Optional[str]
    source_table: Optional[str]
    source_row_raw: str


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
                    backoff = float(retry_after) if retry_after and retry_after.isdigit() else (2 ** attempt)
                    self.log.warning("HTTP %s for %s; backing off %.1fs", r.status_code, params.get("action"), backoff)
                    time.sleep(backoff)
                    continue
                r.raise_for_status()
                data = r.json()
                if "error" in data:
                    raise RuntimeError(f"MediaWiki API error: {data['error']}")
                return data
            except Exception as e:
                last_err = e
                backoff = min(60.0, (2 ** attempt))
                self.log.warning("Request failed (attempt %d/%d): %s; backoff %.1fs", attempt + 1, retries, e, backoff)
                time.sleep(backoff)
        raise RuntimeError(f"Request failed after {retries} attempts: {last_err}")

    def category_members(self, category_title: str, cmtype: str, cmlimit: int = 500) -> Iterable[dict[str, Any]]:
        """
        Yields category members. cmtype is one of: 'page', 'subcat', 'file' or a pipe-separated list.
        """
        cont: Optional[str] = None
        while True:
            params = {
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
            members = data.get("query", {}).get("categorymembers", [])
            for m in members:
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
            pages = data.get("query", {}).get("pages", [])
            for p in pages:
                if "missing" in p:
                    continue
                revs = p.get("revisions") or []
                if revs:
                    out[int(p["pageid"])] = int(revs[0]["revid"])
        return out

    def get_pageprops_and_categories(self, pageids: list[int]) -> dict[int, dict[str, Any]]:
        out: dict[int, dict[str, Any]] = {}
        for chunk in chunked(pageids, 50):
            params = {
                "action": "query",
                "format": "json",
                "pageids": "|".join(str(x) for x in chunk),
                "prop": "pageprops|categories",
                "ppprop": "wikibase_item|disambiguation",
                "cllimit": 500,
                "formatversion": "2",
            }
            data = self._request(params)
            pages = data.get("query", {}).get("pages", [])
            for p in pages:
                if "missing" in p:
                    continue
                cats = [c.get("title", "") for c in (p.get("categories") or []) if c.get("title")]
                out[int(p["pageid"])] = {
                    "title": p.get("title"),
                    "pageprops": p.get("pageprops") or {},
                    "categories": cats,
                }
        return out

    def parse_page_html(self, pageid: int) -> dict[str, Any]:
        """
        Uses action=parse to obtain HTML (in API response), plus revid, categories, etc.
        """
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


def chunked(items: list[int], n: int) -> Iterable[list[int]]:
    for i in range(0, len(items), n):
        yield items[i : i + n]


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
              qid TEXT,
              full_name TEXT,
              birth_date TEXT,
              birth_place TEXT,
              nationality TEXT,
              active_status TEXT,
              photo_file TEXT,
              photo_url TEXT,
              last_revid INTEGER NOT NULL,
              last_fetched_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS series (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL UNIQUE
            );

            CREATE TABLE IF NOT EXISTS driver_results (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              driver_id INTEGER NOT NULL,
              series_id INTEGER NOT NULL,
              season_year INTEGER,
              team TEXT,
              car_number TEXT,
              starts INTEGER,
              wins INTEGER,
              podiums INTEGER,
              poles INTEGER,
              fastest_laps INTEGER,
              points REAL,
              final_position TEXT,
              notes TEXT,
              source_table TEXT,
              source_row_raw TEXT NOT NULL,
              FOREIGN KEY(driver_id) REFERENCES drivers(id) ON DELETE CASCADE,
              FOREIGN KEY(series_id) REFERENCES series(id) ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS fetch_log (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              pageid INTEGER NOT NULL,
              status TEXT NOT NULL,
              error_message TEXT,
              fetched_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_drivers_pageid ON drivers(pageid);
            CREATE INDEX IF NOT EXISTS idx_drivers_qid ON drivers(qid);
            CREATE INDEX IF NOT EXISTS idx_results_driver_series_year ON driver_results(driver_id, series_id, season_year);
            """
        )
        self.conn.commit()

    def get_driver_by_pageid(self, pageid: int) -> Optional[sqlite3.Row]:
        cur = self.conn.execute("SELECT * FROM drivers WHERE pageid = ?", (pageid,))
        return cur.fetchone()

    def upsert_driver(self, d: DriverBasic) -> int:
        cur = self.conn.execute(
            """
            INSERT INTO drivers
              (pageid, title, url, qid, full_name, birth_date, birth_place, nationality,
               active_status, photo_file, photo_url, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(pageid) DO UPDATE SET
              title=excluded.title,
              url=excluded.url,
              qid=excluded.qid,
              full_name=excluded.full_name,
              birth_date=excluded.birth_date,
              birth_place=excluded.birth_place,
              nationality=excluded.nationality,
              active_status=excluded.active_status,
              photo_file=excluded.photo_file,
              photo_url=excluded.photo_url,
              last_revid=excluded.last_revid,
              last_fetched_at=excluded.last_fetched_at
            """,
            (
                d.pageid,
                d.title,
                d.url,
                d.qid,
                d.full_name,
                d.birth_date,
                d.birth_place,
                d.nationality,
                d.active_status,
                d.photo_file,
                d.photo_url,
                d.last_revid,
                d.last_fetched_at,
            ),
        )
        self.conn.commit()
        # Retrieve internal driver id
        cur2 = self.conn.execute("SELECT id FROM drivers WHERE pageid = ?", (d.pageid,))
        row = cur2.fetchone()
        assert row is not None
        return int(row["id"])

    def get_or_create_series_id(self, name: str) -> int:
        name = name.strip()
        cur = self.conn.execute("SELECT id FROM series WHERE name = ?", (name,))
        row = cur.fetchone()
        if row:
            return int(row["id"])
        cur2 = self.conn.execute("INSERT INTO series(name) VALUES (?)", (name,))
        self.conn.commit()
        return int(cur2.lastrowid)

    def clear_results_for_driver(self, driver_id: int) -> None:
        self.conn.execute("DELETE FROM driver_results WHERE driver_id = ?", (driver_id,))
        self.conn.commit()

    def insert_results(self, driver_id: int, rows: list[DriverResultRow]) -> None:
        for r in rows:
            sid = self.get_or_create_series_id(r.series_name)
            self.conn.execute(
                """
                INSERT INTO driver_results
                  (driver_id, series_id, season_year, team, car_number, starts, wins, podiums,
                   poles, fastest_laps, points, final_position, notes, source_table, source_row_raw)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    driver_id,
                    sid,
                    r.season_year,
                    r.team,
                    r.car_number,
                    r.starts,
                    r.wins,
                    r.podiums,
                    r.poles,
                    r.fastest_laps,
                    r.points,
                    r.final_position,
                    r.notes,
                    r.source_table,
                    r.source_row_raw,
                ),
            )
        self.conn.commit()

    def log_fetch(self, pageid: int, status: str, error_message: Optional[str] = None) -> None:
        self.conn.execute(
            "INSERT INTO fetch_log(pageid, status, error_message, fetched_at) VALUES (?, ?, ?, ?)",
            (pageid, status, error_message, now_iso()),
        )
        self.conn.commit()

    def quality_report(self) -> dict[str, Any]:
        c = self.conn.cursor()
        total = c.execute("SELECT COUNT(*) AS n FROM drivers").fetchone()["n"]
        missing_dob = c.execute("SELECT COUNT(*) AS n FROM drivers WHERE birth_date IS NULL OR birth_date = ''").fetchone()[
            "n"
        ]
        missing_name = c.execute(
            "SELECT COUNT(*) AS n FROM drivers WHERE full_name IS NULL OR full_name = ''"
        ).fetchone()["n"]
        zero_results = c.execute(
            """
            SELECT COUNT(*) AS n
            FROM drivers d
            LEFT JOIN driver_results r ON r.driver_id = d.id
            GROUP BY d.id
            HAVING COUNT(r.id) = 0
            """
        ).fetchall()
        zero_results_count = len(zero_results)

        by_series = c.execute(
            """
            SELECT s.name, COUNT(*) AS n
            FROM driver_results r
            JOIN series s ON s.id = r.series_id
            GROUP BY s.name
            ORDER BY n DESC
            LIMIT 20
            """
        ).fetchall()

        return {
            "drivers_total": total,
            "drivers_missing_birth_date": int(missing_dob),
            "drivers_missing_full_name": int(missing_name),
            "drivers_with_zero_result_rows": int(zero_results_count),
            "top_series_by_rowcount": [(row["name"], int(row["n"])) for row in by_series],
        }


def now_iso() -> str:
    return dt.datetime.utcnow().replace(microsecond=0).isoformat() + "Z"


def canonical_series(name: str) -> str:
    n = re.sub(r"\s+", " ", (name or "").strip())
    if not n:
        return "Unknown"
    return SERIES_NAME_MAP.get(n, n)


def normalize_nationality(raw: Optional[str]) -> Optional[str]:
    if not raw:
        return None
    s = re.sub(r"\s+", " ", raw).strip()
    # Infobox sometimes has multiple nationalities separated by /, and sometimes demonyms
    parts = [p.strip() for p in re.split(r"[/,;]| and ", s) if p.strip()]
    normed: list[str] = []
    for p in parts:
        normed.append(DEMONYM_TO_COUNTRY.get(p, p))
    return ", ".join(dict.fromkeys(normed)) if normed else None


def parse_iso_date(text: str) -> Optional[str]:
    """
    Attempt to parse a date from free-form text; returns YYYY-MM-DD if possible.
    """
    if not text:
        return None
    t = text.strip()
    # Prefer explicit ISO-like tokens
    m = re.search(r"\b(\d{4})-(\d{2})-(\d{2})\b", t)
    if m:
        return f"{m.group(1)}-{m.group(2)}-{m.group(3)}"
    # Common long form
    try:
        # Try a couple of deterministic formats first
        for fmt in ("%d %B %Y", "%B %d, %Y", "%d %b %Y", "%b %d, %Y"):
            with contextlib.suppress(ValueError):
                d = dt.datetime.strptime(t, fmt).date()
                return d.isoformat()
    except Exception:
        pass
    # Fallback to dateutil if available
    if dateutil_parser is not None:
        with contextlib.suppress(Exception):
            d = dateutil_parser.parse(t, fuzzy=True, dayfirst=False).date()
            # Reject obviously invalid years
            if 1800 <= d.year <= dt.date.today().year:
                return d.isoformat()
    return None


def clean_cell_text(cell: Tag) -> str:
    # Remove reference superscripts and nowrap artifacts
    for sup in cell.find_all("sup", class_=re.compile(r"reference")):
        sup.decompose()
    for span in cell.find_all("span", class_=re.compile(r"nowrap")):
        span.unwrap()
    text = cell.get_text(" ", strip=True)
    text = re.sub(r"\s+", " ", text).strip()
    return text


def likely_driver_page(title: str, categories: list[str], pageprops: dict[str, Any]) -> bool:
    # Exclude disambiguation
    if pageprops.get("disambiguation") is not None:
        return False
    if any(c == DISAMBIGUATION_CATEGORY for c in categories):
        return False

    t = title.lower()
    if "(racing driver)" in t or "(rally driver)" in t or "(formula one)" in t:
        return True

    # Category heuristics (broad on purpose)
    cat_text = " ".join(c.lower() for c in categories)
    if "drivers" in cat_text and any(
        k in cat_text
        for k in (
            "racing",
            "formula",
            "rally",
            "endurance",
            "gt",
            "touring",
            "kart",
            "motorsport",
            "world championship",
        )
    ):
        return True
    # Also accept if it appears in well-known driver categories
    if any("drivers" in c.lower() for c in categories) and any(
        s in cat_text for s in ("formula one", "world rally", "formula e", "endurance", "fia formula")
    ):
        return True

    return False


def discover_pages(
    wc: WikiClient,
    seed_categories: list[str],
    max_depth: int,
    max_pages: int,
    logger: logging.Logger,
) -> list[PageRef]:
    """
    BFS over categories. Collect ns=0 pages; enqueue ns=14 subcategories.
    """
    visited_cats: set[str] = set()
    seen_pageids: set[int] = set()
    out: list[PageRef] = []

    q: deque[tuple[str, int]] = deque()
    for cat in seed_categories:
        # Ensure category prefix
        cat_title = cat if cat.startswith("Category:") else f"Category:{cat}"
        q.append((cat_title, 0))

    logger.info("Discovery start: %d seed categories, max_depth=%d, max_pages=%d", len(seed_categories), max_depth, max_pages)

    while q and len(out) < max_pages:
        cat_title, depth = q.popleft()
        if cat_title in visited_cats:
            continue
        visited_cats.add(cat_title)

        # Collect subcats and pages separately to reduce API calls.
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
                pageid = int(m["pageid"])
                title = str(m["title"])
                if pageid in seen_pageids:
                    continue
                seen_pageids.add(pageid)
                out.append(PageRef(pageid=pageid, title=title))
        except Exception as e:
            logger.warning("Discovery error for %s: %s", cat_title, e)
            continue

        if len(visited_cats) % 50 == 0:
            logger.info("Discovery progress: visited_cats=%d, candidate_pages=%d", len(visited_cats), len(out))

    logger.info("Discovery done: visited_cats=%d, candidate_pages=%d", len(visited_cats), len(out))
    return out


def extract_basic_and_results(
    parsed: dict[str, Any],
    title: str,
    pageid: int,
    qid: Optional[str],
    latest_revid: int,
    logger: logging.Logger,
) -> tuple[DriverBasic, list[DriverResultRow]]:
    """
    Extract driver basics and results from action=parse response.
    """
    parse_obj = parsed.get("parse", {})
    html = parse_obj.get("text", "")
    soup = BeautifulSoup(html, "html.parser")

    url = WIKI_PAGE_BASE + title.replace(" ", "_")

    categories = [c.get("category", "") for c in (parse_obj.get("categories") or []) if c.get("category")]
    cat_text = " ".join(c.lower() for c in categories)

    infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
    full_name, birth_date, birth_place, nationality, photo_file, photo_url = (None, None, None, None, None, None)

    if infobox:
        # Extract image reference
        a_file = infobox.find("a", class_=re.compile(r"\bmw-file-description\b"))
        if a_file and a_file.get("title", "").startswith("File:"):
            photo_file = a_file.get("title")
        img = infobox.find("img")
        if img and img.get("src"):
            photo_url = "https:" + img.get("src")

        # Extract key-value rows
        for row in infobox.find_all("tr"):
            th = row.find("th")
            td = row.find("td")
            if not th or not td:
                continue
            key = clean_cell_text(th).lower()
            val_text = clean_cell_text(td)

            if not val_text:
                continue

            if key in ("name", "full name"):
                full_name = val_text
            elif key.startswith("nationality"):
                nationality = normalize_nationality(val_text)
            elif key.startswith("born"):
                # born cell often contains a bday or time tag
                bday = td.find("span", class_="bday")
                if bday and bday.get_text(strip=True):
                    birth_date = parse_iso_date(bday.get_text(strip=True))
                else:
                    time_tag = td.find("time")
                    if time_tag and time_tag.get("datetime"):
                        birth_date = parse_iso_date(str(time_tag.get("datetime")))
                    if not birth_date:
                        # fallback: try parse from leading part of born text
                        birth_date = parse_iso_date(val_text)

                # place of birth is often after date; try split by ")" or " in "
                # Example: "21 May 1990 (age 33) City, Country"
                place_guess = re.sub(r"\(.*?\)", "", val_text).strip()
                # Remove date if present
                if birth_date:
                    place_guess = place_guess.replace(birth_date, "").strip()
                # Remove common date renderings (month names etc.) by cutting after year if present
                place_guess = re.sub(r"^\s*\d{1,2}\s+[A-Za-z]+\s+\d{4}\s*", "", place_guess).strip()
                place_guess = re.sub(r"^\s*[A-Za-z]+\s+\d{1,2},\s+\d{4}\s*", "", place_guess).strip()
                if place_guess:
                    birth_place = place_guess

    # Lead-based active/retired inference (best-effort)
    active_status: Optional[str] = None
    lead_p = soup.find("p")
    lead_text = lead_p.get_text(" ", strip=True).lower() if lead_p else ""
    if re.search(r"\bis an?\b.*\b(racing|rally|formula)\s+driver\b", lead_text):
        active_status = "active"
    elif re.search(r"\bwas an?\b.*\b(racing|rally|formula)\s+driver\b", lead_text):
        active_status = "retired"
    else:
        # categories sometimes contain explicit retirement wording
        if "retired" in cat_text and "driver" in cat_text:
            active_status = "retired"

    # If full_name is still missing, try first heading
    if not full_name:
        h1 = soup.find(["h1", "h2"])
        if h1:
            full_name = clean_cell_text(h1)[:300]

    # If nationality missing, attempt from first sentence demonym
    if not nationality and lead_text:
        # "X is a British racing driver"
        m = re.search(r"\bis an?\s+([a-z\-]+)\s+(racing|rally|formula)\s+driver\b", lead_text)
        if m:
            dem = m.group(1).capitalize()
            nationality = normalize_nationality(dem)

    basics = DriverBasic(
        pageid=pageid,
        title=title,
        url=url,
        qid=qid,
        full_name=full_name,
        birth_date=birth_date,
        birth_place=birth_place,
        nationality=nationality,
        active_status=active_status,
        photo_file=photo_file,
        photo_url=photo_url,
        last_revid=latest_revid,
        last_fetched_at=now_iso(),
    )

    # Results extraction: identify likely sections and parse wikitables.
    results: list[DriverResultRow] = []
    results.extend(extract_results_from_tables(soup, logger))

    return basics, results


def extract_results_from_tables(soup: BeautifulSoup, logger: logging.Logger) -> list[DriverResultRow]:
    """
    Best-effort extraction of structured racing record / results tables.
    Strategy:
      - Find headings that match RESULT_SECTION_HINTS.
      - Collect nearby wikitable elements until next heading of same/higher level.
      - For each table, parse a grid (rowspan/colspan), infer headers, map columns.
      - If series column missing, use heading/subheading text as series context where plausible.
      - Always store source_row_raw.
    """
    rows_out: list[DriverResultRow] = []

    # Build a list of candidate (context_label, table_tag) pairs
    candidates: list[tuple[str, Tag]] = []

    headings = soup.find_all(re.compile(r"^h[2-4]$"))
    for h in headings:
        label = h.get_text(" ", strip=True)
        if not label:
            continue
        if any(hint.lower() in label.lower() for hint in RESULT_SECTION_HINTS):
            # collect tables until next heading h2/h3/h4
            nxt = h.find_next_sibling()
            while nxt and (not isinstance(nxt, Tag) or not re.match(r"^h[2-4]$", nxt.name)):
                if isinstance(nxt, Tag) and nxt.name == "table" and "wikitable" in (nxt.get("class") or []):
                    candidates.append((label, nxt))
                nxt = nxt.find_next_sibling()

    # Fallback: if no section-matched tables, take a limited set of all wikitables
    if not candidates:
        all_tables = soup.find_all("table", class_=re.compile(r"\bwikitable\b"))
        for t in all_tables[:25]:
            candidates.append(("Wikitable", t))

    for context_label, table in candidates:
        try:
            rows_out.extend(parse_results_table(table, context_label))
        except Exception as e:
            logger.debug("Failed to parse table under '%s': %s", context_label, e)

    return rows_out


def parse_results_table(table: Tag, context_label: str) -> list[DriverResultRow]:
    grid, header_rows = table_to_grid(table)
    if not grid or len(grid) <= 1:
        return []

    headers = infer_headers(grid, header_rows)
    if not headers:
        return []

    mapped = map_headers(headers)
    # If mapping is very weak, skip but still might be useful: store raw rows as Unknown series.
    # Here we treat “weak” as no year/season and no series and no position/points.
    weak_mapping = all(k not in mapped for k in ("season_year", "series", "final_position", "points"))

    source_table = context_label

    out: list[DriverResultRow] = []
    for r in grid[header_rows:]:
        # Skip empty rows
        raw_cells = [c.strip() for c in r]
        if not any(raw_cells):
            continue

        source_row_raw = " | ".join(raw_cells)

        def get(colkey: str) -> Optional[str]:
            idx = mapped.get(colkey)
            if idx is None or idx >= len(r):
                return None
            val = r[idx].strip()
            return val if val else None

        year = parse_int(get("season_year")) if "season_year" in mapped else None
        series = get("series")
        team = get("team")
        car_no = get("car_number")
        starts = parse_int(get("starts"))
        wins = parse_int(get("wins"))
        podiums = parse_int(get("podiums"))
        poles = parse_int(get("poles"))
        fl = parse_int(get("fastest_laps"))
        points = parse_float(get("points"))
        pos = get("final_position")

        notes = None
        # If the row contains footnote-like markers or dashes, keep a brief note
        if any("†" in c or "*" in c for c in raw_cells):
            notes = "Contains footnote markers."

        series_name: str
        if series:
            series_name = canonical_series(series)
        else:
            # Use context label as series hint if it looks like a series name
            # Otherwise keep Unknown.
            series_name = canonical_series(context_label) if context_label and context_label != "Wikitable" else "Unknown"

        if weak_mapping:
            # Still store raw; do not attempt to overfit
            out.append(
                DriverResultRow(
                    series_name=series_name,
                    season_year=year,
                    team=team,
                    car_number=car_no,
                    starts=starts,
                    wins=wins,
                    podiums=podiums,
                    poles=poles,
                    fastest_laps=fl,
                    points=points,
                    final_position=pos,
                    notes=notes,
                    source_table=source_table,
                    source_row_raw=source_row_raw,
                )
            )
            continue

        # Require at least one informative signal to store (year or pos or points or starts)
        if year is None and (pos is None and points is None and starts is None):
            continue

        out.append(
            DriverResultRow(
                series_name=series_name,
                season_year=year,
                team=team,
                car_number=car_no,
                starts=starts,
                wins=wins,
                podiums=podiums,
                poles=poles,
                fastest_laps=fl,
                points=points,
                final_position=pos,
                notes=notes,
                source_table=source_table,
                source_row_raw=source_row_raw,
            )
        )

    return out


def parse_int(v: Optional[str]) -> Optional[int]:
    if v is None:
        return None
    s = v.strip()
    if not s or s in ("—", "-", "–", "NA", "N/A"):
        return None
    s = re.sub(r"[^\d\-]", "", s)
    if not s or s == "-":
        return None
    try:
        return int(s)
    except Exception:
        return None


def parse_float(v: Optional[str]) -> Optional[float]:
    if v is None:
        return None
    s = v.strip()
    if not s or s in ("—", "-", "–", "NA", "N/A"):
        return None
    s = s.replace(",", "")
    m = re.search(r"-?\d+(?:\.\d+)?", s)
    if not m:
        return None
    try:
        return float(m.group(0))
    except Exception:
        return None


def normalize_header_text(h: str) -> str:
    h = h.strip().lower()
    h = re.sub(r"\s+", " ", h)
    h = h.replace("\xa0", " ")
    return h


def map_headers(headers: list[str]) -> dict[str, int]:
    """
    Returns mapping from canonical keys to column index based on HEADER_ALIASES.
    """
    norm = [normalize_header_text(h) for h in headers]
    mapping: dict[str, int] = {}

    for key, aliases in HEADER_ALIASES.items():
        for i, h in enumerate(norm):
            if h in aliases:
                mapping[key] = i
                break
        if key not in mapping:
            # partial matching (e.g., "Starts (entries)")
            for i, h in enumerate(norm):
                if any(a in h for a in aliases):
                    mapping[key] = i
                    break

    # Special case: year sometimes appears as "Season" or "Year(s)"
    if "season_year" not in mapping:
        for i, h in enumerate(norm):
            if re.fullmatch(r"year\(s\)|years|year", h):
                mapping["season_year"] = i
                break

    return mapping


def table_to_grid(table: Tag) -> tuple[list[list[str]], int]:
    """
    Convert HTML table into a rectangular text grid considering rowspan/colspan.
    Returns (grid, header_rows_count) where header_rows_count is the number of leading rows treated as header.
    """
    trs = table.find_all("tr")
    if not trs:
        return [], 0

    # Determine header rows: consecutive leading rows that contain <th>
    header_rows = 0
    for tr in trs:
        if tr.find("th"):
            header_rows += 1
        else:
            break
    header_rows = max(1, min(header_rows, 3))  # keep it bounded

    # Build grid with span handling
    grid: list[list[str]] = []
    spans: dict[tuple[int, int], tuple[str, int]] = {}  # (r, c) -> (text, remaining_rows)

    for r_i, tr in enumerate(trs):
        row_cells: list[str] = []
        c_i = 0

        # Fill in carried-over spans
        def take_span_if_any() -> None:
            nonlocal c_i
            while (r_i, c_i) in spans:
                txt, remaining = spans[(r_i, c_i)]
                row_cells.append(txt)
                if remaining <= 1:
                    del spans[(r_i, c_i)]
                else:
                    spans[(r_i + 1, c_i)] = (txt, remaining - 1)
                    del spans[(r_i, c_i)]
                c_i += 1

        take_span_if_any()

        for cell in tr.find_all(["th", "td"], recursive=False):
            take_span_if_any()
            text = clean_cell_text(cell)

            rowspan = int(cell.get("rowspan", 1) or 1)
            colspan = int(cell.get("colspan", 1) or 1)

            for _ in range(colspan):
                row_cells.append(text)
                if rowspan > 1:
                    spans[(r_i + 1, c_i)] = (text, rowspan - 1)
                c_i += 1

        take_span_if_any()
        grid.append(row_cells)

    # Make rectangular by padding to max width
    width = max((len(r) for r in grid), default=0)
    for r in grid:
        if len(r) < width:
            r.extend([""] * (width - len(r)))

    return grid, header_rows


def infer_headers(grid: list[list[str]], header_rows: int) -> list[str]:
    """
    Combine up to header_rows rows into a single header list by concatenation when needed.
    """
    if not grid:
        return []
    header_rows = max(1, min(header_rows, len(grid)))
    headers = [""] * len(grid[0])

    for r in range(header_rows):
        for c, val in enumerate(grid[r]):
            val = val.strip()
            if not val:
                continue
            if headers[c]:
                # Avoid duplicating identical labels
                if val.lower() not in headers[c].lower():
                    headers[c] = f"{headers[c]} {val}".strip()
            else:
                headers[c] = val

    # If still too empty, treat first row as header
    if sum(1 for h in headers if h.strip()) < max(2, len(headers) // 4):
        headers = [h.strip() for h in grid[0]]

    return [re.sub(r"\s+", " ", h).strip() for h in headers]


def build_arg_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description=(
            "Collect FIA (and FIA-adjacent) racing driver data from Wikipedia and store it in SQLite.\n\n"
            "Key features:\n"
            "- Category-driven discovery (seed categories, subcategory traversal)\n"
            "- Incremental runs using stored page revids (--resume)\n"
            "- Best-effort parsing of infobox + career/results tables\n"
            "- Raw row retention for imperfect parses\n"
        ),
        formatter_class=argparse.RawTextHelpFormatter,
    )
    p.add_argument("--db-path", default="fia_drivers.sqlite", help="SQLite database path (default: fia_drivers.sqlite)")
    p.add_argument(
        "--seed-categories",
        action="append",
        default=[],
        help="Seed Wikipedia categories (repeatable). Example: --seed-categories 'Category:Formula One drivers'",
    )
    p.add_argument("--max-depth", type=int, default=2, help="Max subcategory traversal depth (default: 2)")
    p.add_argument("--max-pages", type=int, default=5000, help="Max pages to discover/process (default: 5000)")
    p.add_argument("--rate-limit", type=float, default=2.0, help="Requests per second (default: 2.0)")
    p.add_argument("--resume", action="store_true", help="Skip pages already processed at the same latest revid")
    p.add_argument("--dry-run", action="store_true", help="Run extraction but do not write changes to the database")
    p.add_argument("--log-level", default="INFO", help="Logging level: DEBUG, INFO, WARNING, ERROR (default: INFO)")
    return p


def main(argv: list[str]) -> int:
    args = build_arg_parser().parse_args(argv)

    logging.basicConfig(
        level=getattr(logging, args.log_level.upper(), logging.INFO),
        format="%(asctime)s %(levelname)s %(message)s",
    )
    log = logging.getLogger("fia_wiki_etl")

    seed_categories = args.seed_categories if args.seed_categories else DEFAULT_SEED_CATEGORIES
    seed_categories = [c if c.startswith("Category:") else f"Category:{c}" for c in seed_categories]

    sess = requests.Session()
    sess.headers.update(
        {
            "User-Agent": "fia_wiki_etl/1.0 (https://example.invalid; contact: none) requests",
            "Accept": "application/json",
        }
    )

    wc = WikiClient(sess, RateLimiter(args.rate_limit), log)

    db = Database(args.db_path, log)
    try:
        db.init_schema()

        # Discovery
        candidates = discover_pages(wc, seed_categories, args.max_depth, args.max_pages, log)
        if not candidates:
            log.error("No candidate pages discovered. Consider changing --seed-categories or --max-depth.")
            return 2

        # Pre-filter: fetch categories/pageprops in batches and keep likely driver pages
        log.info("Pre-filtering %d pages using categories/pageprops heuristics", len(candidates))
        pageids = [c.pageid for c in candidates]
        meta = wc.get_pageprops_and_categories(pageids)

        likely: list[PageRef] = []
        for c in candidates:
            m = meta.get(c.pageid)
            if not m:
                continue
            if likely_driver_page(c.title, m.get("categories", []), m.get("pageprops", {})):
                likely.append(c)

        if not likely:
            log.error("All candidates filtered out as unlikely drivers. Try broader categories or higher depth.")
            return 2

        log.info("Likely driver pages after filter: %d", len(likely))

        # Latest revids
        latest_revids = wc.get_latest_revids([p.pageid for p in likely])

        processed = 0
        skipped = 0
        failures = 0
        total = min(len(likely), args.max_pages)

        # If dry-run: use a SAVEPOINT and roll back at end
        if args.dry_run:
            db.conn.execute("SAVEPOINT dryrun;")

        for idx, pref in enumerate(likely[:total], start=1):
            latest_revid = latest_revids.get(pref.pageid)
            if not latest_revid:
                skipped += 1
                continue

            existing = db.get_driver_by_pageid(pref.pageid)
            if args.resume and existing is not None and int(existing["last_revid"]) == int(latest_revid):
                skipped += 1
                if idx % 100 == 0:
                    log.info("Progress: %d/%d processed=%d skipped=%d failures=%d", idx, total, processed, skipped, failures)
                continue

            # QID from pageprops if present
            qid = None
            with contextlib.suppress(Exception):
                qid = (meta.get(pref.pageid, {}).get("pageprops", {}) or {}).get("wikibase_item")

            try:
                parsed = wc.parse_page_html(pref.pageid)

                # Basic sanity: ensure an infobox exists (further reduces non-biographies)
                html = parsed.get("parse", {}).get("text", "")
                soup = BeautifulSoup(html, "html.parser")
                if not soup.find("table", class_=re.compile(r"\binfobox\b")):
                    # Still allow: some pages do not have standard infoboxes, but many do.
                    # Keep but log at debug level.
                    log.debug("No infobox found for %s (pageid=%d)", pref.title, pref.pageid)

                basics, results = extract_basic_and_results(
                    parsed=parsed,
                    title=pref.title,
                    pageid=pref.pageid,
                    qid=qid,
                    latest_revid=int(latest_revid),
                    logger=log,
                )

                if not args.dry_run:
                    driver_id = db.upsert_driver(basics)
                    # Replace results per driver on each successful refresh (simplifies incremental correctness)
                    db.clear_results_for_driver(driver_id)
                    if results:
                        db.insert_results(driver_id, results)
                    db.log_fetch(pref.pageid, "ok", None)

                processed += 1
            except Exception as e:
                failures += 1
                log.warning("Failed page %s (pageid=%d): %s", pref.title, pref.pageid, e)
                if not args.dry_run:
                    db.log_fetch(pref.pageid, "error", str(e))

            if idx % 50 == 0:
                log.info("Progress: %d/%d processed=%d skipped=%d failures=%d", idx, total, processed, skipped, failures)

        if args.dry_run:
            db.conn.execute("ROLLBACK TO SAVEPOINT dryrun;")
            db.conn.execute("RELEASE SAVEPOINT dryrun;")
            log.info("Dry-run complete: no database changes committed.")

        # Quality report
        if not args.dry_run:
            report = db.quality_report()
            log.info("Data quality report:")
            log.info("  drivers_total=%d", report["drivers_total"])
            log.info("  drivers_missing_birth_date=%d", report["drivers_missing_birth_date"])
            log.info("  drivers_missing_full_name=%d", report["drivers_missing_full_name"])
            log.info("  drivers_with_zero_result_rows=%d", report["drivers_with_zero_result_rows"])
            log.info("  top_series_by_rowcount (up to 20):")
            for name, n in report["top_series_by_rowcount"]:
                log.info("    %s: %d", name, n)

        log.info("Done. processed=%d skipped=%d failures=%d db=%s", processed, skipped, failures, args.db_path)
        return 0

    finally:
        db.close()


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
