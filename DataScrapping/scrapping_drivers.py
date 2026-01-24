#!/usr/bin/env python3
"""
fia_wiki_drivers.py

Wikipedia (MediaWiki API) → SQLite ETL for racing drivers.
This version focuses ONLY on drivers (no series/results tables).

Requirements (Python 3.11+):
  pip install requests beautifulsoup4 python-dateutil

Run:
  python fia_wiki_drivers.py --db-path fia_drivers.sqlite --max-pages 5000 --max-depth 1 --rate-limit 2.0 --resume
  python fia_wiki_drivers.py --max-pages 50 --dry-run --log-level DEBUG

Discovery:
- Traverses Wikipedia categories (seed categories + subcategories up to --max-depth).
- Tracks the "source category" where each page was first discovered.
- Uses MediaWiki API (action=query, action=parse).
- Filters pages with heuristics (driver-related categories, avoids disambiguation).

Incremental runs:
- Stores last_revid and last_fetched_at.
- With --resume, skips pages when the latest revid matches the stored last_revid.

Schema:
- drivers (basic info + car_number + first_name/last_name + source_category)
- fetch_log (per page fetch status/errors)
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
    "https://en.wikipedia.org/wiki/Category:Formula_One_drivers_by_nationality",
    "https://en.wikipedia.org/wiki/Category:FIA_Formula_2_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:FIA_Formula_Two_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:FIA_Formula_3_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:FIA_Formula_3_European_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Formula_3_Euro_Series_drivers",
    "https://en.wikipedia.org/wiki/Category:GP2_Series_drivers",
    "https://en.wikipedia.org/wiki/Category:GP3_Series_drivers",

    # FIA-affiliated / international single-seater championships
    "https://en.wikipedia.org/wiki/Category:Euroformula_Open_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:F3_Asian_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Toyota_Racing_Series_drivers",

    # Formula E (FIA World Championship)
    "https://en.wikipedia.org/wiki/Category:Formula_E_drivers",

    # Endurance (FIA World Endurance Championship)
    "https://en.wikipedia.org/wiki/Category:FIA_World_Endurance_Championship_drivers",

    # Major non-FIA single-seater feeder / regional series (useful overlap)
    "https://en.wikipedia.org/wiki/Category:IndyCar_Series_drivers",
    "https://en.wikipedia.org/wiki/Category:Indy_Lights_drivers",
    "https://en.wikipedia.org/wiki/Category:Super_Formula_drivers",
    "https://en.wikipedia.org/wiki/Category:USF_Pro_2000_Championship_drivers",

    # UK single-seater development series
    "https://en.wikipedia.org/wiki/Category:GB4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:BRDC_British_Formula_3_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:British_Formula_Three_Championship_drivers",

    # F1 Academy (women-focused single-seater series)
    "https://en.wikipedia.org/wiki/Category:F1_Academy_drivers",

    # Formula 4 national/regional championships
    "https://en.wikipedia.org/wiki/Category:ADAC_Formula_4_drivers",
    "https://en.wikipedia.org/wiki/Category:British_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Italian_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:UAE_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Chinese_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Brazilian_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Danish_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Indian_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Japanese_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:Spanish_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:United_States_F4_Championship_drivers",
    "https://en.wikipedia.org/wiki/Category:South_East_Asian_F4_Championship_drivers",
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
    "da", "de", "del", "della", "der", "den", "di", "do", "dos", "das", "du",
    "la", "le", "lo", "van", "von", "vel", "ter", "ten", "al", "el",
    "bin", "binti", "ibn", "st", "st.", "mac", "mc", "o'",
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
                    backoff = float(retry_after) if (retry_after and retry_after.isdigit()) else float(2 ** attempt)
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
                backoff = min(60.0, float(2 ** attempt))
                self.log.warning("Request failed (attempt %d/%d): %s; backoff %.1fs", attempt + 1, retries, e, backoff)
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
            round_idx = 0

            while True:
                round_idx += 1
                params = dict(base_params)
                if cont:
                    # MediaWiki continuation: feed all returned continue keys back in
                    params.update(cont)
                    self.log.info(
                        "Categories continuation: round=%d chunk_size=%d continue_keys=%s",
                        round_idx, len(chunk), sorted(cont.keys())
                    )

                data = self._request(params)

                pages = data.get("query", {}).get("pages", []) or []
                self.log.info(
                    "Categories fetch: round=%d pages_returned=%d has_continue=%s",
                    round_idx, len(pages), "continue" in data
                )

                for p in pages:
                    if "missing" in p:
                        self.log.info("No page found for pageid=%d; skipping", p["pageid"])
                        continue

                    pageid = int(p["pageid"])
                    entry = out.setdefault(
                        pageid,
                        {
                            "title": p.get("title"),
                            "pageprops": p.get("pageprops") or {},
                            "categories": [],
                        },
                    )

                    # Title/pageprops should be stable; update if newly seen
                    if not entry.get("title") and p.get("title"):
                        entry["title"] = p.get("title")
                    if p.get("pageprops"):
                        entry["pageprops"] = p.get("pageprops") or entry.get("pageprops") or {}

                    new_cats = [
                        c.get("title", "")
                        for c in (p.get("categories") or [])
                        if c.get("title")
                    ]
                    if new_cats:
                        # De-dup while preserving order
                        existing = set(entry["categories"])
                        added = 0
                        for c in new_cats:
                            if c not in existing:
                                entry["categories"].append(c)
                                existing.add(c)
                                added += 1
                        self.log.info(
                            "Categories merge: pageid=%d added=%d total=%d",
                            pageid, added, len(entry["categories"])
                        )
                    else:
                        # This can happen on intermediate rounds due to continuation.
                        self.log.info("No categories in this round: pageid=%d round=%d", pageid, round_idx)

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

            CREATE INDEX IF NOT EXISTS idx_drivers_pageid ON drivers(pageid);
            CREATE INDEX IF NOT EXISTS idx_drivers_qid ON drivers(qid);
            CREATE INDEX IF NOT EXISTS idx_drivers_last_name ON drivers(last_name);
            CREATE INDEX IF NOT EXISTS idx_drivers_source_category ON drivers(source_category);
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
        self.conn.commit()
        row = self.conn.execute("SELECT id FROM drivers WHERE pageid = ?", (d.pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def log_fetch(self, pageid: int, status: str, error_message: Optional[str] = None) -> None:
        self.conn.execute(
            "INSERT INTO fetch_log(pageid, status, error_message, fetched_at) VALUES (?, ?, ?, ?)",
            (pageid, status, error_message, now_iso()),
        )
        self.conn.commit()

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
        return {
            "drivers_total": total,
            "drivers_missing_birth_date": missing_dob,
            "drivers_missing_full_name": missing_name,
            "drivers_missing_first_or_last": missing_first_last,
            "drivers_missing_car_number": missing_carno,
        }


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
    try:
        for fmt in ("%d %B %Y", "%B %d, %Y", "%d %b %Y", "%b %d, %Y"):
            with contextlib.suppress(ValueError):
                return dt.datetime.strptime(t, fmt).date().isoformat()
    except Exception:
        pass
    if dateutil_parser is not None:
        with contextlib.suppress(Exception):
            d = dateutil_parser.parse(t, fuzzy=True, dayfirst=False).date()
            if 1800 <= d.year <= dt.date.today().year:
                return d.isoformat()
    return None


def clean_cell_text(cell: Tag) -> str:
    for sup in cell.find_all("sup", class_=re.compile(r"reference")):
        sup.decompose()
    for span in cell.find_all("span", class_=re.compile(r"nowrap")):
        span.unwrap()
    return re.sub(r"\s+", " ", cell.get_text(" ", strip=True)).strip()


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


def likely_driver_page(title: str, categories: list[str], pageprops: dict[str, Any], logger: logging.Logger) -> bool:
    if pageprops.get("disambiguation") is not None:
        logger.info("Excluding disambiguation page: %s", title)
        return False
    if any(c == DISAMBIGUATION_CATEGORY for c in categories):
        logger.info("Excluding disambiguation page via category: %s", title)
        return False

    t = title.lower()
    if "(racing driver)" in t or "(rally driver)" in t or "(formula one)" in t:
        return True
    cat_text = " ".join(c.lower() for c in categories)
    logger.info("Category text for %s: %s", title, cat_text)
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

    logger.info("Discovery start: seed_categories=%d max_depth=%d max_pages=%d", len(seed_categories), max_depth, max_pages)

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
                pageid = int(m["pageid"])
                title = str(m["title"])
                if pageid in seen_pageids:
                    continue
                seen_pageids.add(pageid)
                # record the first category we saw it in (source category)
                out.append(PageRef(pageid=pageid, title=title, source_category=cat_title))
        except Exception as e:
            logger.warning("Discovery error for %s: %s", cat_title, e)

        if len(visited_cats) % 25 == 0:
            logger.info("Discovery progress: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))

    logger.info("Discovery done: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))
    # TODO remove excessive logging
    logger.info("Discovered pages: %s", ", ".join(f"{p.title}({p.pageid})" for p in out))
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


def extract_driver_basics(
    parsed: dict[str, Any],
    title: str,
    pageid: int,
    source_category: str,
    qid: Optional[str],
    latest_revid: int,
) -> DriverBasic:
    parse_obj = parsed.get("parse", {}) or {}
    html = parse_obj.get("text", "") or ""
    soup = BeautifulSoup(html, "html.parser")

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

            if key in {"name", "full name"}:
                if len(val_text) >= 3:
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


def build_arg_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description=(
            "Collect racing driver data from Wikipedia categories (MediaWiki API) and store it in SQLite.\n\n"
            "This version extracts only driver basics (no results/series).\n"
            "Includes drivers.source_category to record where each driver was first discovered.\n"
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


def main(argv: list[str]) -> int:
    args = build_arg_parser().parse_args(argv)

    logging.basicConfig(
        level=getattr(logging, args.log_level.upper(), logging.INFO),
        format="%(asctime)s %(levelname)s %(message)s",
    )
    log = logging.getLogger("fia_wiki_drivers")

    seed_raw = args.seed_categories if args.seed_categories else DEFAULT_SEED_CATEGORIES
    seed_categories: list[str] = []
    for s in seed_raw:
        with contextlib.suppress(Exception):
            seed_categories.append(normalize_category_input(s))

    if not seed_categories:
        log.error("No valid seed categories. Provide --seed-categories or use defaults.")
        return 2

    sess = requests.Session()
    sess.headers.update({"User-Agent": "fia_wiki_drivers/1.0 (MediaWiki API; requests)", "Accept": "application/json"})
    wc = WikiClient(sess, RateLimiter(args.rate_limit), log)

    db = Database(args.db_path, log)
    try:
        db.init_schema()

        candidates = discover_pages(wc, seed_categories, args.max_depth, args.max_pages, log)
        if not candidates:
            log.error("No candidate pages discovered. Adjust seeds/depth.")
            return 2

        log.info("Pre-filtering %d candidate pages using categories/pageprops heuristics", len(candidates))
        pageids = [c.pageid for c in candidates]
        meta = wc.get_pageprops_and_categories(pageids)

        likely: list[PageRef] = []
        for c in candidates:
            m = meta.get(c.pageid)
            log.info("Metadata for pageid=%d: %s", c.pageid, m)
            if not m:
                # TODO remove excessive logging
                log.info("No metadata for pageid=%d; skipping", c.pageid)
                continue
            if likely_driver_page(c.title, m.get("categories", []), m.get("pageprops", {}), log):
                likely.append(c)
                # TODO remove excessive logging
            else:
                log.info("Filtered out unlikely driver page: %s (pageid=%d)", c.title, c.pageid)

        if not likely:
            log.error("All candidates filtered out as unlikely driver pages.")
            return 2

        log.info("Likely driver pages after filter: %d", len(likely))

        latest_revids = wc.get_latest_revids([p.pageid for p in likely])

        if args.dry_run:
            db.conn.execute("SAVEPOINT dryrun;")

        processed = 0
        skipped = 0
        failures = 0
        total = min(len(likely), int(args.max_pages))

        for idx, pref in enumerate(likely[:total], start=1):
            latest_revid = latest_revids.get(pref.pageid)
            if not latest_revid:
                skipped += 1
                continue

            existing = db.get_driver_by_pageid(pref.pageid)
            if args.resume and existing is not None and int(existing["last_revid"]) == int(latest_revid):
                skipped += 1
                if idx % 200 == 0:
                    log.info("Progress: %d/%d processed=%d skipped=%d failures=%d", idx, total, processed, skipped, failures)
                continue

            qid = None
            with contextlib.suppress(Exception):
                qid = (meta.get(pref.pageid, {}).get("pageprops", {}) or {}).get("wikibase_item")

            try:
                parsed = wc.parse_page_html(pref.pageid)
                basics = extract_driver_basics(
                    parsed=parsed,
                    title=pref.title,
                    pageid=pref.pageid,
                    source_category=pref.source_category,
                    qid=qid,
                    latest_revid=int(latest_revid),
                )

                if not args.dry_run:
                    db.upsert_driver(basics)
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

        if not args.dry_run:
            report = db.quality_report()
            log.info("Data quality report:")
            log.info("  drivers_total=%d", report["drivers_total"])
            log.info("  drivers_missing_birth_date=%d", report["drivers_missing_birth_date"])
            log.info("  drivers_missing_full_name=%d", report["drivers_missing_full_name"])
            log.info("  drivers_missing_first_or_last=%d", report["drivers_missing_first_or_last"])
            log.info("  drivers_missing_car_number=%d", report["drivers_missing_car_number"])

        log.info("Done. processed=%d skipped=%d failures=%d db=%s", processed, skipped, failures, args.db_path)
        return 0

    finally:
        db.close()


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
