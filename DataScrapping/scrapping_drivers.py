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
import json
import logging
import os
import re
import sqlite3
import sys
import time
import unicodedata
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
    "https://en.wikipedia.org/wiki/Category:Formula_Renault_seasons",
    "https://en.wikipedia.org/wiki/Category:Formula_4_seasons",
    "https://en.wikipedia.org/wiki/Category:IndyCar_Series_seasons",
    "https://en.wikipedia.org/wiki/Category:Indy_NXT_seasons",
    "https://en.wikipedia.org/wiki/Category:Indy_Lights_seasons",

    # Formula E (FIA World Championship)
    "https://en.wikipedia.org/wiki/Category:Formula_E_seasons",
    # Endurance (FIA World Endurance Championship)
    # Major non-FIA series (useful overlap)
    # UK single-seater development series
    # F1 Academy
    # Formula 4
]

DEMONYM_TO_COUNTRY = {
    # United Kingdom variants
    "British": "United Kingdom",
    "English": "United Kingdom",
    "Scottish": "United Kingdom",
    "Welsh": "United Kingdom",
    # Europe
    "Irish": "Ireland",
    "Austrian": "Austria",
    "Belgian": "Belgium",
    "Bulgarian": "Bulgaria",
    "Croatian": "Croatia",
    "Czech": "Czech Republic",
    "Danish": "Denmark",
    "Dutch": "Netherlands",
    "Estonian": "Estonia",
    "Finnish": "Finland",
    "French": "France",
    "German": "Germany",
    "Greek": "Greece",
    "Hungarian": "Hungary",
    "Icelandic": "Iceland",
    "Italian": "Italy",
    "Latvian": "Latvia",
    "Lithuanian": "Lithuania",
    "Luxembourgish": "Luxembourg",
    "Maltese": "Malta",
    "Monégasque": "Monaco",
    "Norwegian": "Norway",
    "Polish": "Poland",
    "Portuguese": "Portugal",
    "Romanian": "Romania",
    "Russian": "Russia",
    "Serbian": "Serbia",
    "Slovak": "Slovakia",
    "Slovenian": "Slovenia",
    "Spanish": "Spain",
    "Swedish": "Sweden",
    "Swiss": "Switzerland",
    "Ukrainian": "Ukraine",
    # Americas
    "American": "United States",
    "Argentine": "Argentina",
    "Argentinian": "Argentina",
    "Brazilian": "Brazil",
    "Canadian": "Canada",
    "Chilean": "Chile",
    "Colombian": "Colombia",
    "Mexican": "Mexico",
    "Peruvian": "Peru",
    "Venezuelan": "Venezuela",
    "Uruguayan": "Uruguay",
    # Asia
    "Chinese": "China",
    "Indian": "India",
    "Indonesian": "Indonesia",
    "Israeli": "Israel",
    "Japanese": "Japan",
    "Malaysian": "Malaysia",
    "Pakistani": "Pakistan",
    "Saudi": "Saudi Arabia",
    "Singaporean": "Singapore",
    "South Korean": "South Korea",
    "Korean": "South Korea",
    "Thai": "Thailand",
    "Vietnamese": "Vietnam",
    "Filipino": "Philippines",
    "Emirati": "United Arab Emirates",
    # Oceania
    "Australian": "Australia",
    "New Zealander": "New Zealand",
    # Africa
    "South African": "South Africa",
    "Egyptian": "Egypt",
    "Moroccan": "Morocco",
    "Algerian": "Algeria",
    "Tunisian": "Tunisia",
    "Kenyan": "Kenya",
    "Nigerian": "Nigerian",
    "Zimbabwean": "Zimbabwe",
    # Middle East
    "Turkish": "Turkey",
    "Lebanese": "Lebanon",
    "Jordanian": "Jordan",
    "Qatari": "Qatar",
    "Kuwaiti": "Kuwait",
    "Bahraini": "Bahrain",
    # Other
    "Liechtensteiner": "Liechtenstein",
    "Andorran": "Andorra",
    "San Marinese": "San Marino",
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


# Tier determination based on root category
# Maps root category patterns to tier numbers (1-6)
TIER_MAPPING = {
    # Tier 1 — Global top-tier professional championships
    "formula_one": 1,
    "formula_1": 1,
    "formula one": 1,
    "formula e": 1,
    "indycar_series": 1,
    "indycar series": 1,
    "super formula": 1,
    "super_formula": 1,
    "champ car": 1,
    "cart_world_series": 1,

    # Tier 2 — Primary "final-step" feeder championships
    "formula_two": 2,
    "formula two": 2,
    "formula 2": 2,
    "gp2": 2,
    "indy_nxt": 2,
    "indy nxt": 2,
    "indy_lights": 2,
    "indy lights": 2,

    # Tier 3 — International "mid-tier" feeder championships
    "formula_three": 3,
    "formula three": 3,
    "formula 3": 3,
    "gp3": 3,
    "super_formula_lights": 3,
    "super formula lights": 3,
    "formula_renault_3.5": 3,
    "formula_v8_3.5": 3,

    # Tier 4 — Regional pre-F3 championships (Formula Regional level)
    "formula_regional": 4,
    "formula regional": 4,

    # Tier 5 — Entry single-seaters (Formula 4 level)
    "formula_4": 5,
    "formula 4": 5,
    "formula_four": 5,
    "formula four": 5,
    "f4_": 5,
    "w_series": 5,
    "w series": 5,

    # Tier 6 — Grassroots and national club formula
    "formula_ford": 6,
    "formula ford": 6,
    "formula_vee": 6,
    "formula vee": 6,
    "usf2000": 6,
    "usf_2000": 6,
    "usf_juniors": 6,
    "usf juniors": 6,
}


def determine_tier_from_root(root: str) -> Optional[int]:
    """
    Determine the tier of a racing series based on its root category.

    Args:
        root: The root seed category (e.g., "Category:Formula_One_seasons")

    Returns:
        Tier number (1-6) or None if unable to determine
    """
    if not root:
        return None

    # Normalize the root for matching
    root_lower = root.lower().replace("category:", "").replace("_", " ").strip()

    # Remove "seasons" suffix if present
    root_lower = re.sub(r"\s*seasons?\s*$", "", root_lower)

    # Try exact and partial matches
    for pattern, tier in TIER_MAPPING.items():
        if pattern in root_lower:
            return tier

    # Special handling for Formula Renault (can be Tier 3 or Tier 5/6 depending on variant)
    if "formula renault" in root_lower or "formula_renault" in root_lower:
        # Formula Renault 3.5 is Tier 3, others are typically Tier 5 or 6
        if "3.5" in root_lower or "v8" in root_lower:
            return 3
        elif "2.0" in root_lower:
            return 5
        elif "1.6" in root_lower:
            return 6
        else:
            # Default Formula Renault to Tier 5 (similar to F4 level)
            return 5

    return None


# Region patterns in series names (for fallback inference)
REGION_NAME_PATTERNS = {
    # Americas
    "americas": "Americas",
    "american": "Americas",
    "us ": "Americas",
    "usa": "Americas",
    "united states": "Americas",
    "canadian": "Canada",
    "brazil": "Americas",
    "mexican": "Americas",
    "nacam": "Americas",  # North America, Central America, Mexico

    # Europe
    "european": "Europe",
    "euro ": "Europe",
    "euroformula": "Europe",
    "british": "United Kingdom",
    "italian": "Italy",
    "german": "Germany",
    "french": "France",
    "spanish": "Spain",
    "cez": "Central Europe",  # Central European Zone

    # Asia
    "japanese": "Japan",
    "japan": "Japan",
    "chinese": "China",
    "china": "China",
    "indian": "India",
    "india": "India",
    "korean": "South Korea",
    "south east asia": "Southeast Asia",
    "sea ": "Southeast Asia",

    # Oceania
    "oceania": "Oceania",
    "australian": "Australia",
    "new zealand": "New Zealand",

    # Middle East
    "middle east": "Middle East",
    "uae": "United Arab Emirates",

    # Global / International
    "world": "International",
    "fia formula": "International",  # FIA Formula 1/2/3 are international
    "indycar": "Americas",
    "indy nxt": "Americas",
}


# Valid regions for series table
VALID_REGIONS = {
    "Europe",
    "Africa",
    "Asia",
    "Middle East",
    "Oceania",
    "North America",
    "Latin America and the Caribbean",
    "International",
}

# Country to region mapping for resolving region from country name
COUNTRY_TO_REGION: dict[str, str] = {
    # Europe
    "Albania": "Europe",
    "Andorra": "Europe",
    "Armenia": "Europe",
    "Austria": "Europe",
    "Azerbaijan": "Europe",
    "Belarus": "Europe",
    "Belgium": "Europe",
    "Bosnia and Herzegovina": "Europe",
    "Bulgaria": "Europe",
    "Croatia": "Europe",
    "Cyprus": "Europe",
    "Czech Republic": "Europe",
    "Czechia": "Europe",
    "Denmark": "Europe",
    "Estonia": "Europe",
    "Finland": "Europe",
    "France": "Europe",
    "Georgia": "Europe",
    "Germany": "Europe",
    "Greece": "Europe",
    "Hungary": "Europe",
    "Iceland": "Europe",
    "Ireland": "Europe",
    "Italy": "Europe",
    "Kazakhstan": "Europe",  # Transcontinental, often races in Europe
    "Kosovo": "Europe",
    "Latvia": "Europe",
    "Liechtenstein": "Europe",
    "Lithuania": "Europe",
    "Luxembourg": "Europe",
    "Malta": "Europe",
    "Moldova": "Europe",
    "Monaco": "Europe",
    "Montenegro": "Europe",
    "Netherlands": "Europe",
    "North Macedonia": "Europe",
    "Norway": "Europe",
    "Poland": "Europe",
    "Portugal": "Europe",
    "Romania": "Europe",
    "Russia": "Europe",  # Transcontinental, motorsport mostly in European part
    "San Marino": "Europe",
    "Serbia": "Europe",
    "Slovakia": "Europe",
    "Slovenia": "Europe",
    "Spain": "Europe",
    "Sweden": "Europe",
    "Switzerland": "Europe",
    "Turkey": "Europe",  # Transcontinental, often races in European championships
    "Ukraine": "Europe",
    "United Kingdom": "Europe",
    "UK": "Europe",
    "Great Britain": "Europe",
    "England": "Europe",
    "Scotland": "Europe",
    "Wales": "Europe",
    "Vatican City": "Europe",

    # North America
    "United States": "North America",
    "USA": "North America",
    "U.S.": "North America",
    "U.S.A.": "North America",
    "Canada": "North America",

    # Latin America and the Caribbean
    "Mexico": "Latin America and the Caribbean",
    "Guatemala": "Latin America and the Caribbean",
    "Belize": "Latin America and the Caribbean",
    "Honduras": "Latin America and the Caribbean",
    "El Salvador": "Latin America and the Caribbean",
    "Nicaragua": "Latin America and the Caribbean",
    "Costa Rica": "Latin America and the Caribbean",
    "Panama": "Latin America and the Caribbean",
    "Cuba": "Latin America and the Caribbean",
    "Jamaica": "Latin America and the Caribbean",
    "Haiti": "Latin America and the Caribbean",
    "Dominican Republic": "Latin America and the Caribbean",
    "Puerto Rico": "Latin America and the Caribbean",
    "Trinidad and Tobago": "Latin America and the Caribbean",
    "Bahamas": "Latin America and the Caribbean",
    "Barbados": "Latin America and the Caribbean",
    "Colombia": "Latin America and the Caribbean",
    "Venezuela": "Latin America and the Caribbean",
    "Ecuador": "Latin America and the Caribbean",
    "Peru": "Latin America and the Caribbean",
    "Bolivia": "Latin America and the Caribbean",
    "Chile": "Latin America and the Caribbean",
    "Argentina": "Latin America and the Caribbean",
    "Uruguay": "Latin America and the Caribbean",
    "Paraguay": "Latin America and the Caribbean",
    "Brazil": "Latin America and the Caribbean",
    "Suriname": "Latin America and the Caribbean",
    "Guyana": "Latin America and the Caribbean",

    # Asia
    "China": "Asia",
    "Japan": "Asia",
    "South Korea": "Asia",
    "Korea": "Asia",
    "North Korea": "Asia",
    "Mongolia": "Asia",
    "Taiwan": "Asia",
    "Hong Kong": "Asia",
    "Macau": "Asia",
    "Philippines": "Asia",
    "Vietnam": "Asia",
    "Thailand": "Asia",
    "Malaysia": "Asia",
    "Singapore": "Asia",
    "Indonesia": "Asia",
    "Myanmar": "Asia",
    "Cambodia": "Asia",
    "Laos": "Asia",
    "Brunei": "Asia",
    "Timor-Leste": "Asia",
    "India": "Asia",
    "Pakistan": "Asia",
    "Bangladesh": "Asia",
    "Sri Lanka": "Asia",
    "Nepal": "Asia",
    "Bhutan": "Asia",
    "Afghanistan": "Asia",

    # Middle East
    "Saudi Arabia": "Middle East",
    "United Arab Emirates": "Middle East",
    "UAE": "Middle East",
    "Qatar": "Middle East",
    "Bahrain": "Middle East",
    "Kuwait": "Middle East",
    "Oman": "Middle East",
    "Yemen": "Middle East",
    "Iraq": "Middle East",
    "Iran": "Middle East",
    "Jordan": "Middle East",
    "Israel": "Middle East",
    "Palestine": "Middle East",
    "Lebanon": "Middle East",
    "Syria": "Middle East",
    "Egypt": "Middle East",  # Often grouped with Middle East for racing

    # Africa
    "Morocco": "Africa",
    "Algeria": "Africa",
    "Tunisia": "Africa",
    "Libya": "Africa",
    "Sudan": "Africa",
    "South Sudan": "Africa",
    "Ethiopia": "Africa",
    "Eritrea": "Africa",
    "Somalia": "Africa",
    "Kenya": "Africa",
    "Uganda": "Africa",
    "Tanzania": "Africa",
    "Rwanda": "Africa",
    "Burundi": "Africa",
    "Democratic Republic of the Congo": "Africa",
    "Republic of the Congo": "Africa",
    "Central African Republic": "Africa",
    "Cameroon": "Africa",
    "Nigeria": "Africa",
    "Ghana": "Africa",
    "Ivory Coast": "Africa",
    "Senegal": "Africa",
    "Mali": "Africa",
    "Burkina Faso": "Africa",
    "Niger": "Africa",
    "Chad": "Africa",
    "South Africa": "Africa",
    "Namibia": "Africa",
    "Botswana": "Africa",
    "Zimbabwe": "Africa",
    "Zambia": "Africa",
    "Malawi": "Africa",
    "Mozambique": "Africa",
    "Angola": "Africa",
    "Madagascar": "Africa",
    "Mauritius": "Africa",

    # Oceania
    "Australia": "Oceania",
    "New Zealand": "Oceania",
    "Papua New Guinea": "Oceania",
    "Fiji": "Oceania",
    "Samoa": "Oceania",
    "Tonga": "Oceania",
    "Vanuatu": "Oceania",
    "Solomon Islands": "Oceania",
    "New Caledonia": "Oceania",
    "Guam": "Oceania",
}


def _resolve_single_country_to_region(country: str) -> Optional[str]:
    """
    Resolve a region from a single country name.

    Args:
        country: Single country name to look up

    Returns:
        One of the valid regions or None if not found
    """
    if not country:
        return None

    country = country.strip()
    if not country:
        return None

    # Try exact match first
    if country in COUNTRY_TO_REGION:
        return COUNTRY_TO_REGION[country]

    # Try case-insensitive match
    country_lower = country.lower()
    for c, region in COUNTRY_TO_REGION.items():
        if c.lower() == country_lower:
            return region

    # Try partial match for compound names (e.g., "United States of America")
    for c, region in COUNTRY_TO_REGION.items():
        if c.lower() in country_lower or country_lower in c.lower():
            return region

    return None


def resolve_region_from_country(country: Optional[str]) -> Optional[str]:
    """
    Resolve a region from a country name or multiple country names.

    Handles cases where the country field contains multiple countries
    separated by commas, slashes, semicolons, or "and".

    Args:
        country: Country name(s) to look up (e.g., "United Kingdom", "France, Germany", "Italy/Spain")

    Returns:
        One of the valid regions or None if not found.
        If multiple countries resolve to the same region, returns that region.
        If countries resolve to different regions, returns None (ambiguous).
    """
    if not country:
        return None

    # Split by common delimiters: comma, slash, semicolon, " and "
    # Also handle cases like "United Kingdom and Ireland"
    delimiters_pattern = r'[,;/]|\s+and\s+|\s+&\s+'
    parts = re.split(delimiters_pattern, country, flags=re.IGNORECASE)

    # Clean up parts
    parts = [p.strip() for p in parts if p.strip()]

    if not parts:
        return None

    # If only one country, resolve directly
    if len(parts) == 1:
        return _resolve_single_country_to_region(parts[0])

    # Multiple countries - collect all resolved regions
    resolved_regions: set[str] = set()
    for part in parts:
        region = _resolve_single_country_to_region(part)
        if region:
            resolved_regions.add(region)

    # If all countries resolve to the same region, return it
    if len(resolved_regions) == 1:
        return resolved_regions.pop()

    # If no regions resolved, return None
    if len(resolved_regions) == 0:
        return None

    # Multiple different regions - ambiguous, return the first one found
    # (prioritize based on order in the original string)
    for part in parts:
        region = _resolve_single_country_to_region(part)
        if region:
            return region

    return None


def infer_region_from_series_name(series_name: str) -> Optional[str]:
    """
    Try to infer region from the series name.

    Args:
        series_name: Name of the series (e.g., "F4 British Championship")

    Returns:
        Region string or None if unable to infer
    """
    if not series_name:
        return None

    name_lower = series_name.lower()

    for pattern, region in REGION_NAME_PATTERNS.items():
        if pattern in name_lower:
            return region

    return None


def _extract_value_from_infobox_cell(td) -> Optional[str]:
    """
    Helper to extract a value from an infobox table cell.

    Handles multiple countries by collecting all flag icon country names
    and joining them with commas.
    """
    # Try to extract from flag icons first - collect ALL countries
    countries_from_flags: list[str] = []
    for span in td.find_all("span", class_=re.compile(r"flagicon")):
        for link in span.find_all("a", href=True):
            text = link.get_text(strip=True)
            if text and text not in countries_from_flags:
                countries_from_flags.append(text)

    if countries_from_flags:
        return ", ".join(countries_from_flags)

    # Try to extract from links (collect all relevant links)
    countries_from_links: list[str] = []
    for link in td.find_all("a", href=True):
        href = link.get("href", "")
        if href.startswith("/wiki/") and "file:" not in href.lower():
            text = link.get_text(strip=True)
            if text and len(text) > 1 and text not in countries_from_links:
                countries_from_links.append(text)

    if countries_from_links:
        # If multiple links, join them; if single, return as-is
        return ", ".join(countries_from_links) if len(countries_from_links) > 1 else countries_from_links[0]

    # Fallback to text content (may already contain multiple countries separated by delimiters)
    text = td.get_text(strip=True)
    if text and len(text) > 1 and len(text) < 100:  # Increased limit for multiple countries
        return text

    return None


def extract_region_and_country_from_series_wiki(
    series_name: str,
    wc: "WikiClient",
    log: logging.Logger,
) -> tuple[Optional[str], Optional[str]]:
    """
    Fetch the series Wikipedia page and extract region and country from its infobox.

    Priority for region:
    1. Use the "region" field from the page if it's a valid region
    2. Resolve region from the "country" field if no direct region found

    Args:
        series_name: Name of the series to look up
        wc: WikiClient instance
        log: Logger instance

    Returns:
        Tuple of (region, country) where region is one of VALID_REGIONS or None,
        and country is the country name or None
    """
    try:
        # Try to resolve the series name to a Wikipedia page
        title_to_pageid = wc.resolve_titles_to_pageids([series_name])

        if not title_to_pageid or series_name not in title_to_pageid:
            log.debug(f"No Wikipedia page found for series: {series_name}")
            return (None, None)

        pageid = title_to_pageid[series_name]

        # Fetch the page HTML
        parsed = wc.parse_page_html(pageid)
        parse_obj = parsed.get("parse", {}) or {}
        html = parse_obj.get("text", "") or ""

        if not html:
            log.debug(f"Could not fetch HTML for series: {series_name}")
            return (None, None)

        soup = BeautifulSoup(html, "html.parser")

        # Find infobox
        infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
        if not infobox:
            log.debug(f"No infobox found for series: {series_name}")
            return (None, None)

        region_from_page: Optional[str] = None
        country_from_page: Optional[str] = None

        # Look for region and country fields separately in infobox
        for row in infobox.find_all("tr"):
            th = row.find("th")
            td = row.find("td")
            if not th or not td:
                continue

            key = th.get_text(strip=True).lower()

            # Check for region field specifically
            if "region" in key and region_from_page is None:
                value = _extract_value_from_infobox_cell(td)
                if value:
                    # Normalize and check if it's a valid region
                    for valid_region in VALID_REGIONS:
                        if value.lower() == valid_region.lower():
                            region_from_page = valid_region
                            break

            # Check for country field specifically
            if country_from_page is None and any(x in key for x in ["country", "nation", "based in", "headquarters"]):
                value = _extract_value_from_infobox_cell(td)
                if value:
                    country_from_page = value

        # Determine final region
        final_region = region_from_page
        if not final_region and country_from_page:
            # Try to resolve region from country
            final_region = resolve_region_from_country(country_from_page)
            if final_region:
                log.debug(f"Resolved region '{final_region}' from country '{country_from_page}' for series '{series_name}'")

        if region_from_page:
            log.debug(f"Found region '{region_from_page}' directly from infobox for series '{series_name}'")
        if country_from_page:
            log.debug(f"Found country '{country_from_page}' from infobox for series '{series_name}'")

        return (final_region, country_from_page)

    except Exception as e:
        log.debug(f"Error extracting region/country for series '{series_name}': {e}")
        return (None, None)


def determine_series_region_and_country(
    series_name: str,
    wc: Optional["WikiClient"],
    log: logging.Logger,
) -> tuple[Optional[str], Optional[str]]:
    """
    Determine the region and country for a series by:
    1. First trying to fetch from the series Wikipedia page (region field, then country field)
    2. Falling back to inference from the series name for region

    Args:
        series_name: Name of the series
        wc: WikiClient instance (optional)
        log: Logger instance

    Returns:
        Tuple of (region, country) where region is one of VALID_REGIONS or None,
        and country is the country name from Wikipedia or None
    """
    region: Optional[str] = None
    country: Optional[str] = None

    # Try to extract from Wikipedia first
    if wc:
        region, country = extract_region_and_country_from_series_wiki(series_name, wc, log)
        if region:
            log.debug(f"Extracted region '{region}' from Wikipedia for series '{series_name}'")

    # Fall back to name inference for region if not found
    if not region:
        inferred_region = infer_region_from_series_name(series_name)
        if inferred_region:
            # Try to map the inferred region to a valid region
            region = resolve_region_from_country(inferred_region)
            if region:
                log.debug(f"Inferred and resolved region '{region}' from name for series '{series_name}'")

    # If country is actually a valid region, swap it to region and set country to None
    if country and country in VALID_REGIONS:
        region = country
        country = None
        log.debug(f"Moved '{region}' from country to region for series '{series_name}'")

    return (region, country)


# Global cache for country names loaded from file
_COUNTRIES_CACHE: Optional[list[str]] = None
_COUNTRIES_MULTIWORD_CACHE: Optional[list[str]] = None


def load_countries() -> tuple[list[str], list[str]]:
    """
    Load country names from countries.txt file.
    Returns a tuple of (all_countries, multiword_countries).

    Multi-word countries are returned separately for proper matching
    (check these first to avoid partial matches like "United" matching "United Kingdom").

    Results are cached globally to avoid repeated file reads.
    """
    global _COUNTRIES_CACHE, _COUNTRIES_MULTIWORD_CACHE

    # Return cached values if available
    if _COUNTRIES_CACHE is not None and _COUNTRIES_MULTIWORD_CACHE is not None:
        return _COUNTRIES_CACHE, _COUNTRIES_MULTIWORD_CACHE

    countries_file = os.path.join(os.path.dirname(__file__), "countries.txt")
    all_countries = []

    try:
        with open(countries_file, "r", encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                # Skip empty lines and comments
                if not line or line.startswith("#"):
                    continue
                all_countries.append(line)
    except FileNotFoundError:
        # Fallback to basic list if file not found
        all_countries = [
            "United States", "United Kingdom", "France", "Germany", "Italy",
            "Spain", "Brazil", "Argentina", "Australia", "Canada", "Japan",
            "China", "India", "Russia", "Mexico", "Netherlands", "Belgium",
            "Switzerland", "Austria", "Sweden", "Norway", "Denmark", "Finland",
            "Poland", "Portugal", "Ireland", "Monaco", "New Zealand",
        ]

    # Separate multi-word countries (for matching priority)
    multiword_countries = [c for c in all_countries if " " in c]

    # Cache the results
    _COUNTRIES_CACHE = all_countries
    _COUNTRIES_MULTIWORD_CACHE = multiword_countries

    return all_countries, multiword_countries


@dataclass(frozen=True)
class PageRef:
    pageid: int
    title: str
    source_kind: str  # Category:... where first discovered
    root: str  # Root seed category (for tier determination)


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
    nationality: Optional[str]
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
              nationality TEXT,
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
              url TEXT,
              country TEXT,
              base TEXT,
              photo_url TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_drivers_pageid ON drivers(pageid);
            CREATE INDEX IF NOT EXISTS idx_drivers_qid ON drivers(qid);
            CREATE INDEX IF NOT EXISTS idx_drivers_last_name ON drivers(last_name);
            CREATE INDEX IF NOT EXISTS idx_drivers_source_kind ON drivers(source_kind);

            CREATE INDEX IF NOT EXISTS idx_teams_name_norm ON teams(name_norm);

            CREATE TABLE IF NOT EXISTS tracks (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              full_name TEXT NOT NULL,
              full_name_norm TEXT NOT NULL UNIQUE,
              country TEXT,
              locality TEXT,
              url TEXT,
              photo_url TEXT,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_tracks_full_name_norm ON tracks(full_name_norm);

            CREATE TABLE IF NOT EXISTS series (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              name_norm TEXT NOT NULL UNIQUE,
              wikipedia_pageid INTEGER,
              wikipedia_title TEXT,
              region TEXT,
              country TEXT,
              tier INTEGER,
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
              rounds TEXT,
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
              name TEXT,
              round_name TEXT NOT NULL,
              round_order INTEGER NOT NULL,
              track_id INTEGER,
              created_at TEXT NOT NULL,
              updated_at TEXT NOT NULL,
              FOREIGN KEY(season_id) REFERENCES seasons(id) ON DELETE CASCADE,
              FOREIGN KEY(track_id) REFERENCES tracks(id) ON DELETE SET NULL,
              UNIQUE(season_id, round_order)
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

        # Migration: Add rounds column if it doesn't exist (for existing databases)
        cursor = self.conn.execute("PRAGMA table_info(entry_drivers)")
        columns = [row[1] for row in cursor.fetchall()]
        if 'rounds' not in columns:
            self.log.info("Adding 'rounds' column to entry_drivers table")
            self.conn.execute("ALTER TABLE entry_drivers ADD COLUMN rounds TEXT")
            self.conn.commit()

    def get_driver_by_pageid(self, pageid: int) -> Optional[sqlite3.Row]:
        return self.conn.execute("SELECT * FROM drivers WHERE pageid = ?", (pageid,)).fetchone()

    def upsert_driver(self, d: DriverBasic) -> int:
        self.conn.execute(
            """
            INSERT INTO drivers
              (pageid, title, url, source_kind, qid, full_name, first_name, last_name,
               birth_date, nationality,
               car_number, photo_url, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(pageid) DO UPDATE SET
              title=excluded.title,
              url=excluded.url,
              source_kind=excluded.source_kind,
              qid=excluded.qid,
              full_name=excluded.full_name,
              first_name=excluded.first_name,
              last_name=excluded.last_name,
              birth_date=excluded.birth_date,
              nationality=excluded.nationality,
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
                d.nationality,
                d.car_number,
                d.photo_url,
                d.last_revid,
                d.last_fetched_at,
            ),
        )
        row = self.conn.execute("SELECT id FROM drivers WHERE pageid = ?", (d.pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def generate_synthetic_pageid(self, name: str) -> int:
        """
        Generate a synthetic negative pageid for drivers without Wikipedia pages.
        Uses a hash of the normalized name to ensure consistency.
        Negative to distinguish from real Wikipedia pageids.
        """
        import hashlib
        name_norm = name.lower().strip()
        # Use MD5 hash truncated to fit in a reasonable integer range
        hash_val = int(hashlib.md5(name_norm.encode('utf-8')).hexdigest()[:15], 16)
        return -abs(hash_val)  # Make it negative

    def get_driver_by_synthetic_name(self, name: str) -> Optional[sqlite3.Row]:
        """Get a driver by their synthetic pageid (for non-wiki drivers)."""
        synthetic_pageid = self.generate_synthetic_pageid(name)
        return self.conn.execute("SELECT * FROM drivers WHERE pageid = ?", (synthetic_pageid,)).fetchone()

    def upsert_driver_without_wiki(
        self,
        name: str,
        source_kind: str,
        nationality: Optional[str] = None,
    ) -> int:
        """
        Create or update a driver entry for drivers without Wikipedia pages.
        Uses a synthetic negative pageid based on the name hash.
        """
        synthetic_pageid = self.generate_synthetic_pageid(name)
        first_name, last_name = split_first_last(name)
        now = now_iso()

        self.conn.execute(
            """
            INSERT INTO drivers
              (pageid, title, url, source_kind, qid, full_name, first_name, last_name,
               birth_date, nationality,
               car_number, photo_url, last_revid, last_fetched_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(pageid) DO UPDATE SET
              source_kind=COALESCE(excluded.source_kind, source_kind),
              nationality=COALESCE(excluded.nationality, nationality),
              last_fetched_at=excluded.last_fetched_at
            """,
            (
                synthetic_pageid,
                name,  # title = display name
                "",    # url = empty (no Wikipedia page)
                source_kind,
                None,  # qid = None
                name,  # full_name = display name
                first_name,
                last_name,
                None,  # birth_date = None
                nationality,
                None,  # car_number = None
                None,  # photo_url = None
                0,     # last_revid = 0 (no Wikipedia revision)
                now,
            ),
        )
        row = self.conn.execute("SELECT id FROM drivers WHERE pageid = ?", (synthetic_pageid,)).fetchone()
        assert row is not None
        return int(row["id"])

    def log_fetch(self, pageid: int, status: str, error_message: Optional[str] = None) -> None:
        self.conn.execute(
            "INSERT INTO fetch_log(pageid, status, error_message, fetched_at) VALUES (?, ?, ?, ?)",
            (pageid, status, error_message, now_iso()),
        )

    def upsert_team(
        self,
        team_name: str,
        url: Optional[str] = None,
        country: Optional[str] = None,
        base: Optional[str] = None,
        photo_url: Optional[str] = None,
    ) -> int:
        name = normalize_display_text(team_name)
        name_norm = normalize_team_key(name)
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO teams(name, name_norm, url, country, base, photo_url, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(name_norm) DO UPDATE SET
              name=excluded.name,
              url=COALESCE(excluded.url, url),
              country=COALESCE(excluded.country, country),
              base=COALESCE(excluded.base, base),
              photo_url=COALESCE(excluded.photo_url, photo_url),
              updated_at=excluded.updated_at
            """,
            (name, name_norm, url, country, base, photo_url, now, now),
        )
        row = self.conn.execute("SELECT id FROM teams WHERE name_norm = ?", (name_norm,)).fetchone()
        assert row is not None
        team_id = int(row["id"])
        return team_id

    def team_needs_enrichment(self, team_name: str) -> bool:
        """Check if a team needs Wikipedia enrichment (missing url, country, base, or photo_url)"""
        name_norm = normalize_team_key(normalize_display_text(team_name))
        row = self.conn.execute(
            "SELECT url, country, base, photo_url FROM teams WHERE name_norm = ?",
            (name_norm,)
        ).fetchone()

        if not row:
            # Team doesn't exist yet, needs enrichment
            return True

        # Needs enrichment if any of the fields are NULL
        return not (row["url"] or row["country"] or row["base"] or row["photo_url"])

    def upsert_track(
        self,
        full_name: str,
        url: Optional[str] = None,
        country: Optional[str] = None,
        locality: Optional[str] = None,
        photo_url: Optional[str] = None,
    ) -> int:
        """
        Upsert a track by its full Wikipedia title.

        Args:
            full_name: Wikipedia canonical title of the track (e.g., "Silverstone Circuit")
            url: Wikipedia URL
            country: Country name
            locality: Locality description
            photo_url: Photo URL

        Returns:
            Track ID
        """
        full_name_norm = normalize_team_key(full_name)
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO tracks(full_name, full_name_norm, url, country, locality, photo_url, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(full_name_norm) DO UPDATE SET
              full_name=excluded.full_name,
              url=COALESCE(excluded.url, url),
              country=COALESCE(excluded.country, country),
              locality=COALESCE(excluded.locality, locality),
              photo_url=COALESCE(excluded.photo_url, photo_url),
              updated_at=excluded.updated_at
            """,
            (full_name, full_name_norm, url, country, locality, photo_url, now, now),
        )
        row = self.conn.execute("SELECT id FROM tracks WHERE full_name_norm = ?", (full_name_norm,)).fetchone()
        assert row is not None
        track_id = int(row["id"])
        return track_id

    def track_needs_enrichment(self, track_full_name: str) -> bool:
        """Check if a track needs Wikipedia enrichment (missing url, country, locality, or photo_url)"""
        full_name_norm = normalize_team_key(track_full_name)
        row = self.conn.execute(
            "SELECT url, country, locality, photo_url FROM tracks WHERE full_name_norm = ?",
            (full_name_norm,)
        ).fetchone()

        if not row:
            # Track doesn't exist yet, needs enrichment
            return True

        # Needs enrichment if any of the fields are NULL
        return not (row["url"] or row["country"] or row["locality"] or row["photo_url"])

    def get_track_id(self, track_full_name: str) -> Optional[int]:
        """Get track ID by full Wikipedia title, returns None if track not found"""
        full_name_norm = normalize_team_key(track_full_name)
        row = self.conn.execute(
            "SELECT id FROM tracks WHERE full_name_norm = ?",
            (full_name_norm,)
        ).fetchone()

        if row:
            return int(row["id"])
        return None

    def get_track_id_by_url(self, track_url: str) -> Optional[int]:
        """Get track ID by Wikipedia URL, returns None if track not found"""
        if not track_url:
            return None

        # Normalize the URL to just get the page title
        # URLs are like: https://en.wikipedia.org/wiki/Silverstone_Circuit
        if "/wiki/" in track_url:
            track_title = track_url.split("/wiki/")[-1].replace("_", " ")
            track_title_norm = normalize_team_key(track_title)

            row = self.conn.execute(
                "SELECT id FROM tracks WHERE full_name_norm = ?",
                (track_title_norm,)
            ).fetchone()

            if row:
                return int(row["id"])

        # If not found by title from URL, try exact URL match
        row = self.conn.execute(
            "SELECT id FROM tracks WHERE url = ?",
            (track_url,)
        ).fetchone()

        if row:
            return int(row["id"])

        return None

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
    
    def upsert_series(
        self,
        *,
        name: str,
        wikipedia_pageid: Optional[int] = None,
        wikipedia_title: Optional[str] = None,
        region: Optional[str] = None,
        country: Optional[str] = None,
        tier: Optional[int] = None,
    ) -> int:
        disp = normalize_display_text(name)
        norm = normalize_series_key(disp)
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO series(name, name_norm, wikipedia_pageid, wikipedia_title, region, country, tier, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(name_norm) DO UPDATE SET
              name=excluded.name,
              wikipedia_pageid=COALESCE(excluded.wikipedia_pageid, series.wikipedia_pageid),
              wikipedia_title=COALESCE(excluded.wikipedia_title, series.wikipedia_title),
              region=COALESCE(excluded.region, series.region),
              country=COALESCE(excluded.country, series.country),
              tier=COALESCE(excluded.tier, series.tier),
              updated_at=excluded.updated_at
            """,
            (disp, norm, wikipedia_pageid, wikipedia_title, region, country, tier, now, now),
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
        rounds: Optional[list[int]] = None,
        position: Optional[str] = None,
        points: Optional[float] = None,
    ) -> None:
        now = now_iso()

        # Serialize rounds to JSON
        rounds_json: Optional[str] = None
        if rounds is not None:
            rounds_json = json.dumps(rounds)

        self.conn.execute(
            """
            INSERT INTO entry_drivers(entry_id, driver_id, driver_pageid, driver_title, rounds, position, points, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(entry_id, driver_pageid, driver_title) DO UPDATE SET
              driver_id=COALESCE(excluded.driver_id, entry_drivers.driver_id),
              rounds=COALESCE(excluded.rounds, entry_drivers.rounds),
              position=COALESCE(excluded.position, entry_drivers.position),
              points=COALESCE(excluded.points, entry_drivers.points),
              updated_at=excluded.updated_at
            """,
            (entry_id, driver_id, driver_pageid, driver_title, rounds_json, position, points, now, now),
        )

    def upsert_race(
        self,
        *,
        season_id: int,
        round_name: str,
        round_order: int,
        track_id: Optional[int] = None,
        name: Optional[str] = None,
    ) -> int:
        """
        Upsert a race.

        Args:
            season_id: Season ID
            round_name: Display name of the race (e.g., "British Grand Prix")
            round_order: Order of the race in the season
            track_id: Track ID (foreign key to tracks table)
            name: Wikipedia title of the race (e.g., "2019 British Grand Prix")

        Returns:
            Race ID
        """
        now = now_iso()
        self.conn.execute(
            """
            INSERT INTO races(season_id, name, round_name, round_order, track_id, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(season_id, round_order) DO UPDATE SET
              name=excluded.name,
              round_name=excluded.round_name,
              track_id=excluded.track_id,
              updated_at=excluded.updated_at
            """,
            (season_id, name, round_name, round_order, track_id, now, now),
        )
        row = self.conn.execute(
            "SELECT id FROM races WHERE season_id=? AND round_order=?",
            (season_id, round_order),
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
        round_order: Optional[int] = None,
    ) -> Optional[int]:
        """
        Find entry_driver_id for a given season + driver + race round.

        If round_order is provided, matches against entry_driver.rounds:
        - NULL rounds = matches all races
        - JSON array rounds = matches if round_order is in the array

        If round_order is None, returns first match (backward compatible).
        """
        if round_order is None:
            # Backward compatible: no round filtering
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

        # Round-aware matching: fetch all candidates and filter in Python
        rows = self.conn.execute(
            """
            SELECT ed.id, ed.rounds
            FROM entry_drivers ed
            JOIN entries e ON ed.entry_id = e.id
            WHERE e.season_id = ?
              AND ed.driver_pageid IS ?
              AND ed.driver_title IS ?
            """,
            (season_id, driver_pageid, driver_title),
        ).fetchall()

        if not rows:
            return None

        # Filter by round_order
        for row in rows:
            rounds_json = row["rounds"]

            # NULL rounds = all races
            if rounds_json is None:
                return int(row["id"])

            # Parse JSON and check if round_order is included
            try:
                rounds = json.loads(rounds_json)
                if round_order in rounds:
                    return int(row["id"])
            except (json.JSONDecodeError, TypeError) as e:
                self.log.warning(
                    "Invalid JSON in entry_drivers.rounds for id=%d: %s",
                    row["id"], rounds_json
                )
                continue

        # No match found
        return None


def chunked(items: list[int], n: int) -> Iterable[list[int]]:
    for i in range(0, len(items), n):
        yield items[i : i + n]


def now_iso() -> str:
    return dt.datetime.now().replace(microsecond=0).isoformat() + "Z"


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


def extract_country_from_wiki_link(link_href: str, link_text: str) -> Optional[str]:
    """
    Extract country name from a Wikipedia link.
    Returns None if the link doesn't appear to be a country/location.

    Priority:
    1. Check if href links directly to a country page (exact match)
    2. Check if link text exactly matches a country name

    Note: Only exact matches are used to avoid false positives like:
    - "Indiana" matching "India"
    - "New England" matching "England"
    """
    # Load country patterns from centralized file
    all_countries, _ = load_countries()

    # PRIORITY 1: Check if the href links to a country page
    # Extract the page title from the href (e.g., "/wiki/India" -> "India")
    if link_href and "/wiki/" in link_href:
        page_title = link_href.split("/wiki/")[-1]
        page_title = page_title.split("#")[0]  # Remove anchor
        page_title = unquote(page_title).replace("_", " ")

        # Check if page title exactly matches a country
        for country in all_countries:
            if page_title.lower() == country.lower():
                return country

    # If no text, we can't check text-based matching
    if not link_text:
        return None

    # Normalize the link text
    text = link_text.strip()

    # Check if it's directly in DEMONYM_TO_COUNTRY
    if text in DEMONYM_TO_COUNTRY:
        return DEMONYM_TO_COUNTRY[text]

    # PRIORITY 2: Check if the link text exactly matches a country
    for country in all_countries:
        if text.lower() == country.lower():
            return country

    return None


def extract_country_from_flag_icon(cell: Tag, log: Optional[logging.Logger] = None) -> Optional[str]:
    """
    Extract country name from flag icons in a table cell.
    Wikipedia often uses <span class="flagicon"> or flag images.

    Handles patterns like:
    <span class="flagicon"><span class="mw-image-border"><a href="/wiki/Argentina" title="Argentina"><img alt="Argentina" /></a></span></span>
    """
    countries = []

    # Check for links within the flagicon
    for link in cell.find_all("a", href=True):
        href = link.get("href", "")
        # Try multiple sources for the country name:
        # 1. Link text
        # 2. Link title attribute
        # 3. Alt attribute of contained img
        text = link.get_text(strip=True)
        if log:
            log.debug(f"Checking flagicon link: href='{href}', text='{text}'")
        if not text:
            text = link.get("title", "").strip()
        if not text:
            img = link.find("img")
            if img:
                text = img.get("alt", "").strip()

        country = extract_country_from_wiki_link(href, text)
        if country and country not in countries:
            countries.append(country)

    # Look for flag images with alt text (directly in the cell, not in flagicon spans)
    for img in cell.find_all("img"):
        # Skip if already processed in a flagicon span
        parent_span = img.find_parent("span", class_=re.compile(r"flagicon"))
        if parent_span:
            continue

        alt = img.get("alt", "").strip()
        if alt:
            # First try direct country name match (e.g., alt="Argentina")
            country = extract_country_from_wiki_link("", alt)
            if country and country not in countries:
                countries.append(country)
            elif "flag" in alt.lower():
                # Extract country from alt text like "Flag of France"
                country_match = re.search(r"flag\s+of\s+(.+?)(?:\s+icon)?$", alt, re.IGNORECASE)
                if country_match:
                    country_text = country_match.group(1).strip()
                    country = extract_country_from_wiki_link("", country_text)
                    if country and country not in countries:
                        countries.append(country)
    return ", ".join(countries) if countries else None


def extract_country_from_birth_place(
    cell: Tag,
    wc: Optional["WikiClient"] = None,
    log: Optional[logging.Logger] = None
) -> Optional[str]:
    """
    Extract country from birth place by parsing Wikipedia links.
    Birth places often have format: "City, Country" with links to both.

    If a WikiClient is provided and no country is found in the cell text,
    this function will navigate to the first linked page (e.g., city page)
    and extract the country from its infobox.
    """
    countries = []

    # First, try to extract from flag icons (common in Wikipedia infoboxes)
    flag_country = extract_country_from_flag_icon(cell)
    if flag_country:
        return flag_country

    # Look for Wikipedia links in the cell
    links = cell.find_all("a", href=True)
    first_city_link = None  # Track the first non-country link (likely a city)

    for link in links:
        href = link.get("href", "")
        text = link.get_text(strip=True)

        # Skip non-wiki links
        if not href.startswith("/wiki/"):
            continue

        # Skip file/category/flag links
        if any(x in href.lower() for x in ["file:", "category:", "flag"]):
            continue

        # Track first link as potential city link
        if not first_city_link:
            first_city_link = link

        country = extract_country_from_wiki_link(href, text)
        if country and country not in countries:
            countries.append(country)

    # If we found countries from links, return the last one (usually the country is last)
    if countries:
        return countries[-1]

    # Fallback: parse text for common country names
    cell_text = cell.get_text(" ", strip=True)

    # If we have WikiClient and a city link, fetch the city page and extract country from its infobox
    if wc and log and first_city_link:
        city_title = first_city_link.get("title", "")
        if not city_title:
            # Extract title from href
            href = first_city_link.get("href", "")
            if "/wiki/" in href:
                city_title = href.split("/wiki/")[-1].replace("_", " ")

        if city_title:
            if log:
                log.debug(f"No country found in cell text, checking city page '{city_title}' for country")

            try:
                # Fetch the city page
                city_title_map = wc.resolve_titles_to_pageids([city_title])
                if city_title in city_title_map:
                    city_pageid = city_title_map[city_title]
                    city_parsed = wc.parse_page_html(city_pageid)
                    city_html = city_parsed.get("parse", {}).get("text", "")

                    if city_html:
                        city_soup = BeautifulSoup(city_html, "html.parser")
                        city_infobox = city_soup.find("table", class_=re.compile(r"\binfobox\b"))

                        if city_infobox:
                            # Look for Country field in city infobox
                            for city_row in city_infobox.find_all("tr"):
                                city_th = city_row.find("th")
                                city_td = city_row.find("td")

                                if not city_th or not city_td:
                                    continue

                                city_key = clean_cell_text(city_th).lower()

                                if "country" in city_key or "nation" in city_key:
                                    # Try to extract country from this field
                                    city_country = extract_country_from_flag_icon(city_td)
                                    if not city_country:
                                        # Try extracting from links/text in the country field
                                        # (but don't recurse with wc to avoid infinite loops)
                                        city_country = extract_country_from_birth_place(city_td)

                                    if city_country:
                                        if log:
                                            log.debug(f"Extracted country '{city_country}' from city page '{city_title}'")
                                        return city_country
            except Exception as e:
                if log:
                    log.debug(f"Error fetching country from city page '{city_title}': {e}")


        # Common patterns: "City, Country" or "City, State, Country"
    # Look for country names at the end of the text
    all_countries, multiword_countries = load_countries()

    # Check multi-word countries first (to avoid partial matches)
    for country_name in multiword_countries:
        # Use word boundaries to avoid partial matches (e.g., "India" in "Indiana")
        pattern = r'\b' + re.escape(country_name) + r'\b'
        if re.search(pattern, cell_text, re.IGNORECASE):
            return country_name

    # Then check single-word countries
    for country_name in all_countries:
        if " " not in country_name:  # Skip multi-word (already checked)
            # Use word boundaries to avoid partial matches
            pattern = r'\b' + re.escape(country_name) + r'\b'
            if re.search(pattern, cell_text, re.IGNORECASE):
                return country_name
    return None


def parse_location_field(location_text: str) -> tuple[Optional[str], Optional[str]]:
    """
    Parse a location string like "Irungattukottai, Chennai, India" into (locality, country).

    Returns:
        (locality, country) tuple where:
        - locality: the parts before the country (e.g., "Chennai, India" or "Irungattukottai, Chennai")
        - country: the recognized country name

    Examples:
        "Chennai, India" -> ("Chennai", "India")
        "Irungattukottai, Chennai, India" -> ("Irungattukottai, Chennai", "India")
        "Silverstone, England, United Kingdom" -> ("Silverstone, England", "United Kingdom")
    """
    if not location_text or location_text.strip() in {"—", "-", "–", ""}:
        return None, None

    # Clean the text
    text = location_text.strip()

    # Load countries from centralized file
    country_patterns, _ = load_countries()

    # Split by comma
    parts = [p.strip() for p in text.split(",")]

    if len(parts) == 1:
        # No commas, check if the whole thing is a country
        for country in country_patterns:
            if parts[0].lower() == country.lower():
                return None, country
        # Not a recognized country, treat as locality
        return parts[0], None

    # Check if the last part is a recognized country
    last_part = parts[-1]
    for country in country_patterns:
        if last_part.lower() == country.lower():
            # Last part is a country
            locality_parts = parts[:-1]
            locality = ", ".join(locality_parts) if locality_parts else None
            return locality, country

    # Country not recognized in last part
    # Return everything as locality, no country
    return text, None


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
    Normalize to a stable lookup key: lowercase, alnum+space only, no accents.
    Intended for grouping / dedup, not for display.
    """
    t = normalize_display_text(s).lower()
    # Strip accents/diacritics (e.g., "Miní" -> "mini")
    t = unicodedata.normalize("NFD", t)
    t = "".join(c for c in t if unicodedata.category(c) != "Mn")
    t = re.sub(r"[^a-z0-9 ]+", " ", t)
    t = re.sub(r"\s+", " ", t).strip()
    return t


def normalize_team_key(team: str) -> str:
    return normalize_key(team)


def normalize_series_key(series: str) -> str:
    return normalize_key(series)


def title_to_full_name(title: str) -> str:
    t = title.strip()
    # Remove one or more trailing parenthetical groups, e.g., "(R)", "(R)(C)", "(1)"
    t = re.sub(r"(\s*\([^)]*\))+\s*$", "", t).strip()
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
    # If the title contains "seasons" plural, it's not a season page but a category or list page
    if "seasons" in t:
        return False
    if "grand prix" in t:
        return False
    if "esport" in t or "simracing" in t or "sim racing" in t:
        return False
    if "testing" in t:
        return False
    # TODO only for debug purpose => validate only if it year is 2026
    #if not re.search(r"\b(2026)\b", t):
    #    return False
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

    # Queue stores (cat_title, depth, root) where root is the original seed category
    q: deque[tuple[str, int, str]] = deque((cat, 0, cat) for cat in seed_categories)
    logger.info(
        "Discovery start: seed_categories=%d max_depth=%d max_pages=%d",
        len(seed_categories),
        max_depth,
        max_pages,
    )

    while q and len(out) < max_pages:
        cat_title, depth, root = q.popleft()
        if cat_title in visited_cats:
            continue
        visited_cats.add(cat_title)

        try:
            if depth < max_depth:
                for m in wc.category_members(cat_title, cmtype="subcat", cmlimit=500):
                    subcat = m.get("title")
                    if subcat and subcat not in visited_cats:
                        q.append((subcat, depth + 1, root))

            for m in wc.category_members(cat_title, cmtype="page", cmlimit=500):
                if len(out) >= max_pages:
                    break
                if m.get("ns") != 0:
                    continue

                pageid = int(m["pageid"])
                title = str(m["title"])
                if pageid in seen_pageids:
                    continue
                if not likely_season_series_page(title, logger):
                    continue
                seen_pageids.add(pageid)
                out.append(PageRef(pageid=pageid, title=title, source_kind=cat_title, root=root))

        except Exception as e:
            logger.warning("Discovery error for %s: %s", cat_title, e)

        if len(visited_cats) % 25 == 0:
            logger.info("Discovery progress: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))

    logger.info("Discovery done: visited_cats=%d candidate_pages=%d", len(visited_cats), len(out))
    return out


def normalize_car_number(raw: Optional[str]) -> Optional[str]:
    """
    Normalize and validate car number.
    - Returns None for "TBA" or similar placeholders
    - Extracts only the first number if multiple numbers present (e.g., "4 (2017) 1 (2018)")
    - Returns None if no valid number found
    """
    if not raw:
        return None

    # Normalize whitespace
    s = re.sub(r"\s+", " ", raw).strip()

    # Check for TBA or similar placeholders
    if s.upper() in {"TBA", "TBD", "N/A", "NONE", "–", "—", "-"}:
        return None

    # Extract the first number from the string
    # Pattern matches numbers, including those followed by year ranges in parentheses
    # Example: "4 (2017) 1 (2018 - present)" -> extract "4"
    # Example: "1 (2018 - present)" -> extract "1"
    match = re.search(r"^(\d{1,3})", s)
    if match:
        return match.group(1)

    # If we have multiple numbers with year annotations, take the first one
    # Pattern: "number (year) number (year)"
    match = re.search(r"(\d{1,3})\s*\(\d{4}", s)
    if match:
        return match.group(1)

    # Fallback: try to find any number
    match = re.search(r"\b(\d{1,3})\b", s)
    if match:
        return match.group(1)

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
            if val:
                return normalize_car_number(val)
    return None


def extract_car_number_from_text(soup: BeautifulSoup) -> Optional[str]:
    text = re.sub(r"\s+", " ", soup.get_text(" ", strip=True))
    # Look for patterns like "car number is 44" or "car number: 44"
    m = re.search(r"\bcar number\b\s*(?:is|:)?\s*([^\.\n]+?)(?:\.|$)", text, flags=re.IGNORECASE)
    if m:
        return normalize_car_number(m.group(1))
    return None


def extract_team_base_from_infobox(
    infobox: Tag,
    wc: Optional["WikiClient"] = None,
    log: Optional[logging.Logger] = None
) -> Optional[str]:
    """
    Extract team base/headquarters location from Wikipedia infobox.
    Looks for fields like: base, headquarters, hq, location, based in
    """
    for row in infobox.find_all("tr"):
        th = row.find("th")
        td = row.find("td")
        if not th or not td:
            continue

        key = clean_cell_text(th).lower()

        # Check for various base-related field names
        if any(x in key for x in ["base", "headquarters", "hq", "location", "based in", "based at"]):
            # Try to extract country from the cell
            country = extract_country_from_birth_place(td, wc, log)
            if country:
                return country

            # Fallback to text extraction
            val_text = clean_cell_text(td)
            if val_text and val_text not in {"—", "-", "–"}:
                return val_text[:100]

    return None


def extract_team_details_from_wiki(
    team_name: str,
    wc: "WikiClient",
    log: logging.Logger,
    team_wiki_title: Optional[str] = None,
    team_country: Optional[str] = None,
) -> dict[str, Any]:
    """
    Fetch and extract team details from Wikipedia.
    Returns dict with: name, name_norm, url, country, base, photo_url

    Args:
        team_name: Display name of the team
        wc: WikiClient instance
        log: Logger instance
        team_wiki_title: Optional Wikipedia page title extracted from season page links.
                        If provided, this is used directly instead of searching by team_name.
        team_country: Optional country extracted from flag icon in season page.
                     If not provided, will attempt to extract from infobox or base field.

    Handles redirects properly by using resolve_titles_to_pageids which follows
    normalization and redirects to get the canonical pageid, then parse_page_html
    returns the canonical title.
    """
    try:
        # Use team_wiki_title if provided (from season page link), otherwise use team_name
        lookup_title = team_wiki_title if team_wiki_title else team_name

        # Resolve team name to pageid (handles redirects and normalization)
        title_to_pageid = wc.resolve_titles_to_pageids([lookup_title])

        if not title_to_pageid or lookup_title not in title_to_pageid:
            log.debug(f"No Wikipedia page found for team: {team_name} (lookup: {lookup_title})")
            return {
                "name": team_name,
                "name_norm": normalize_team_key(team_name),
                "url": None,
                "country": team_country,
                "base": None,
                "photo_url": None,
            }

        pageid = title_to_pageid[lookup_title]

        # Fetch the page HTML using parse_page_html (also handles redirects)
        parsed = wc.parse_page_html(pageid)
        parse_obj = parsed.get("parse", {}) or {}
        html = parse_obj.get("text", "") or ""

        # Get canonical title from parse result (this is the redirected/normalized title)
        canonical_title = parse_obj.get("title", team_name)

        # Use canonical title for URL
        url = WIKI_PAGE_BASE + canonical_title.replace(" ", "_")

        # If the title contains "in formula one", we truncate it for better display
        if " in formula one" in canonical_title.lower():
            canonical_title = re.sub(r"\s*in formula one\s*", "", canonical_title, flags=re.IGNORECASE).strip()

        if not html:
            log.debug(f"Could not fetch HTML for team: {team_name}")
            return {
                "name": canonical_title,
                "name_norm": normalize_team_key(canonical_title),
                "url": url,
                "country": team_country,
                "base": None,
                "photo_url": None,
            }

        soup = BeautifulSoup(html, "html.parser")

        # Extract details from infobox
        base = None
        photo_url = None
        country = team_country  # Use provided country from season page

        infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
        if infobox:
            # Extract photo from all images in the infobox (some pages have multiple images, we take the first non-flag image)
            for img in infobox.find_all("img"):
                # Skip flag icons
                parent_span = img.find_parent("span", class_=re.compile(r"flagicon"))
                if parent_span:
                    continue

                img_src = img.get("src", "")
                if img_src:
                    # Wikipedia image URLs can be relative, so we prepend the base URL if needed
                    if img_src.startswith("//"):
                        img_src = "https:" + img_src
                    elif img_src.startswith("/"):
                        img_src = WIKI_PAGE_BASE + img_src
                    photo_url = img_src
                    break  # Take the first valid image

            # Extract base
            base = extract_team_base_from_infobox(infobox, wc, log)

            # Extract country if not provided (fallback to infobox or base)
            if not country:
                # Try to find country in infobox rows
                for row in infobox.find_all("tr"):
                    th = row.find("th")
                    td = row.find("td")
                    if not th or not td:
                        continue
                    key = clean_cell_text(th).lower()
                    # Look for country-related fields
                    if any(x in key for x in ["country", "nation"]):
                        country = extract_country_from_flag_icon(td)
                        if not country:
                            country = extract_country_from_birth_place(td, wc, log)
                        if country:
                            break

            # Fallback: extract country from base if still not found
            if not country and base:
                # Try to parse country from base field
                country = extract_country_from_wiki_link("", base)

        return {
            "name": canonical_title,  # Use Wikipedia canonical title (after redirects)
            "name_norm": normalize_team_key(canonical_title),
            "url": url,  # URL based on canonical title
            "country": country,
            "base": base,
            "photo_url": photo_url,
        }

    except Exception as e:
        log.warning(f"Error extracting team details for {team_name}: {e}")
        return {
            "name": team_name,
            "name_norm": normalize_team_key(team_name),
            "url": None,
            "country": team_country,
            "base": None,
            "photo_url": None,
        }


def resolve_track_wiki_title_from_race_article(
    race_wiki_title: str,
    wc: "WikiClient",
    log: logging.Logger,
) -> Optional[str]:
    """
    If the wiki title appears to be a race/GP article (contains a year),
    extract the actual track wiki title from the Location field.

    Args:
        race_wiki_title: Wikipedia title that might be a race article
        wc: WikiClient instance
        log: Logger instance

    Returns:
        The resolved track wiki title, or None if unable to resolve
    """
    import re

    # Check if the title contains a year (19xx or 20xx)
    if not re.search(r'\b(19|20)\d{2}\b', race_wiki_title):
        return None
    # Hardcode Indianapolis 500
    if re.search(r'\bIndianapolis\s?500\b', race_wiki_title, re.IGNORECASE):
        return "Indianapolis Motor Speedway"
    log.debug(f"Track wiki title '{race_wiki_title}' appears to be a race article, resolving to actual track...")

    try:
        # Resolve the race article title to pageid
        title_to_pageid = wc.resolve_titles_to_pageids([race_wiki_title])

        if not title_to_pageid or race_wiki_title not in title_to_pageid:
            log.warning(f"Could not resolve race article '{race_wiki_title}'")
            return None

        pageid = title_to_pageid[race_wiki_title]

        # Fetch the race page HTML
        parsed = wc.parse_page_html(pageid)
        parse_obj = parsed.get("parse", {}) or {}
        html = parse_obj.get("text", "") or ""

        if not html:
            log.warning(f"Could not fetch HTML for race article '{race_wiki_title}'")
            return None

        soup = BeautifulSoup(html, "html.parser")

        # Find the infobox
        infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
        if not infobox:
            log.warning(f"No infobox found in race article '{race_wiki_title}'")
            return None

        # Look for Location field in the infobox
        rows = infobox.find_all("tr")
        for row in rows:
            th = row.find("th")
            td = row.find("td")

            if not th or not td:
                continue

            key = clean_cell_text(th).lower()

            # Check if this is the Location field
            if key in ["location", "locality"] or key.startswith("location "):
                # Clone the cell and remove flag icons
                tmp = BeautifulSoup(str(td), "html.parser")
                for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                    span.decompose()

                # Find the first wiki link (should be the track)
                first_link = tmp.find("a", href=True)
                if first_link and first_link.get("href", "").startswith("/wiki/"):
                    resolved_title = first_link.get("title", "")
                    if resolved_title:
                        log.debug(f"Resolved track wiki title from '{race_wiki_title}' to '{resolved_title}'")
                        return resolved_title

        log.warning(f"Could not find track link in Location field of '{race_wiki_title}'")
        return None

    except Exception as e:
        log.warning(f"Error resolving track wiki title from race article '{race_wiki_title}': {e}")
        return None


def extract_track_details_from_wiki(
    track_name: str,
    wc: "WikiClient",
    log: logging.Logger,
    track_wiki_title: Optional[str] = None,
    track_country: Optional[str] = None,
) -> dict[str, Any]:
    """
    Fetch and extract track details from Wikipedia.
    Returns dict with: name, name_norm, full_name, url, country, locality, photo_url

    Args:
        track_name: Display name of the track
        wc: WikiClient instance
        log: Logger instance
        track_wiki_title: Optional Wikipedia page title extracted from season page links.
        track_country: Optional country extracted from flag icon in season page.

    Handles redirects properly via WikiClient methods.
    """
    try:
        # Use track_wiki_title if provided, otherwise use track_name
        lookup_title = track_wiki_title if track_wiki_title else track_name

        # If lookup_title appears to be a race article (contains a year), resolve it to the actual track
        if lookup_title:
            resolved_title = resolve_track_wiki_title_from_race_article(lookup_title, wc, log)
            if resolved_title:
                lookup_title = resolved_title

        # Resolve track name to pageid (handles redirects and normalization)
        title_to_pageid = wc.resolve_titles_to_pageids([lookup_title])

        if not title_to_pageid or lookup_title not in title_to_pageid:
            log.debug(f"No Wikipedia page found for track: {track_name} (lookup: {lookup_title})")
            return {
                "name": track_name,
                "name_norm": normalize_team_key(track_name),
                "full_name": None,
                "url": None,
                "country": track_country,
                "locality": None,
                "photo_url": None,
            }

        pageid = title_to_pageid[lookup_title]

        # Fetch the page HTML
        parsed = wc.parse_page_html(pageid)
        parse_obj = parsed.get("parse", {}) or {}
        html = parse_obj.get("text", "") or ""

        # Get canonical title from parse result
        canonical_title = parse_obj.get("title", track_name)
        url = WIKI_PAGE_BASE + canonical_title.replace(" ", "_")

        if not html:
            log.debug(f"Could not fetch HTML for track: {track_name}")
            return {
                "name": canonical_title,
                "name_norm": normalize_team_key(canonical_title),
                "full_name": canonical_title,
                "url": url,
                "country": track_country,
                "locality": None,
                "photo_url": None,
            }

        soup = BeautifulSoup(html, "html.parser")

        # Extract details from infobox
        country = track_country  # Use provided country from season page
        locality = None
        photo_url = None

        infobox = soup.find("table", class_=re.compile(r"\binfobox\b"))
        if infobox:
            # Extract photo
            img = infobox.find("img")
            if img and img.get("src"):
                photo_url = "https:" + img.get("src")

            # Extract location details from infobox
            for row in infobox.find_all("tr"):
                th = row.find("th")
                td = row.find("td")
                if not th or not td:
                    continue
                key = clean_cell_text(th).lower()

                # Extract locality and country from Location field
                # Use exact/prefix matching to avoid false matches (e.g., "capacity" contains "city")
                if key in ["location", "locality"] or key.startswith("location "):
                    # First try to extract country from flag icon (before removing flags)
                    flag_country = extract_country_from_flag_icon(td)

                    # Clone the cell and remove flag icons to get clean text
                    tmp = BeautifulSoup(str(td), "html.parser")
                    for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                        span.decompose()
                    for img in tmp.select("img"):
                        alt = (img.get("alt") or "").lower()
                        if "flag" in alt:
                            img.decompose()

                    # Get the text content (without flag text)
                    location_text = clean_cell_text(tmp)
                    log.debug(f"Extracted location text for track '{track_name}': {location_text}")

                    # Parse the location text
                    parsed_locality, parsed_country = parse_location_field(location_text)

                    # Set locality from parsed result
                    if parsed_locality:
                        locality = parsed_locality[:100]

                    # Set country: prefer flag country, then parsed country, then existing country
                    if not country:
                        if flag_country:
                            country = flag_country
                        elif parsed_country:
                            country = parsed_country
                        else:
                            # If still no country, try to extract from locality link
                            first_link = tmp.find("a", href=True)
                            if first_link and first_link.get("href", "").startswith("/wiki/"):
                                locality_title = first_link.get("title", "")
                                if locality_title:
                                    log.debug(f"No country found in location text, checking locality page '{locality_title}'")
                                    try:
                                        # Fetch the locality page
                                        locality_title_map = wc.resolve_titles_to_pageids([locality_title])
                                        if locality_title in locality_title_map:
                                            locality_pageid = locality_title_map[locality_title]
                                            locality_parsed = wc.parse_page_html(locality_pageid)
                                            locality_html = locality_parsed.get("parse", {}).get("text", "")

                                            if locality_html:
                                                locality_soup = BeautifulSoup(locality_html, "html.parser")
                                                locality_infobox = locality_soup.find("table", class_=re.compile(r"\binfobox\b"))

                                                if locality_infobox:
                                                    # Look for Country field in locality infobox
                                                    for loc_row in locality_infobox.find_all("tr"):
                                                        loc_th = loc_row.find("th")
                                                        loc_td = loc_row.find("td")

                                                        if not loc_th or not loc_td:
                                                            continue

                                                        loc_key = clean_cell_text(loc_th).lower()

                                                        if "country" in loc_key or "nation" in loc_key:
                                                            # Try to extract country from this field
                                                            loc_country = extract_country_from_flag_icon(loc_td)
                                                            if not loc_country:
                                                                loc_country = extract_country_from_birth_place(loc_td)

                                                            if loc_country:
                                                                country = loc_country
                                                                log.debug(f"Extracted country '{country}' from locality page '{locality_title}'")
                                                                break
                                    except Exception as e:
                                        log.debug(f"Error fetching country from locality page '{locality_title}': {e}")

                # Extract country from dedicated country field if not provided
                if not country and any(x in key for x in ["country", "nation"]):
                    country = extract_country_from_flag_icon(td)
                    if not country:
                        country = extract_country_from_birth_place(td, wc, log)

        return {
            "name": canonical_title,
            "name_norm": normalize_team_key(canonical_title),
            "full_name": canonical_title,
            "url": url,
            "country": country,
            "locality": locality,
            "photo_url": photo_url,
        }

    except Exception as e:
        log.warning(f"Error extracting track details for {track_name}: {e}")
        return {
            "name": track_name,
            "name_norm": normalize_team_key(track_name),
            "full_name": None,
            "url": None,
            "country": track_country,
            "locality": None,
            "photo_url": None,
        }


def extract_driver_basics_from_soup(
    *,
    soup: BeautifulSoup,
    title: str,
    pageid: int,
    source_kind: str,
    qid: Optional[str],
    latest_revid: int,
    wc: Optional["WikiClient"] = None,
    log: Optional[logging.Logger] = None,
) -> DriverBasic:
    url = WIKI_PAGE_BASE + title.replace(" ", "_")

    full_name = title_to_full_name(title)
    first_name, last_name = split_first_last(full_name)

    birth_date: Optional[str] = None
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
                # Try to extract from flag icons first
                flag_country = extract_country_from_flag_icon(td)
                if flag_country:
                    nationality = flag_country
                else:
                    # Fallback to text normalization
                    nationality = normalize_nationality(val_text)

            elif key.startswith("born"):
                # Extract birth date
                bday = td.find("span", class_="bday")
                if bday and bday.get_text(strip=True):
                    birth_date = parse_iso_date(bday.get_text(strip=True))
                else:
                    time_tag = td.find("time")
                    if time_tag and time_tag.get("datetime"):
                        birth_date = parse_iso_date(str(time_tag.get("datetime")))
                    if not birth_date:
                        birth_date = parse_iso_date(val_text)

                # Extract nationality from birth place if we don't have it yet
                if not nationality:
                    birth_place_country = extract_country_from_birth_place(td, wc, log)
                    if birth_place_country:
                        nationality = birth_place_country

    # Fallback: extract nationality from lead paragraph
    if not nationality:
        lead_p = soup.find("p")
        lead_text = lead_p.get_text(" ", strip=True).lower() if lead_p else ""
        m = re.search(r"\bis an?\s+([a-z\-]+)\s+(racing|rally|formula)\s+driver\b", lead_text)
        if m:
            nationality = normalize_nationality(m.group(1).capitalize())

    if not car_number:
        car_number = extract_car_number_from_text(soup)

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
        nationality=nationality,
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


def _get_direct_table_rows(table: Tag) -> List[Tag]:
    """
    Get only direct child <tr> elements of a table, ignoring nested tables.
    Handles tables with or without <tbody>/<thead>/<tfoot> wrappers.
    """
    rows = []
    for child in table.children:
        if getattr(child, 'name', None) == "tr":
            rows.append(child)
        elif getattr(child, 'name', None) in ("tbody", "thead", "tfoot"):
            rows.extend(child.find_all("tr", recursive=False))
    return rows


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
    t = (title or "").strip().replace("–", "-")
    t = re.sub(r"\s+", " ", t)

    # Remove leading cross-year prefix like "2024-25 " / "2024/25 " / "2024-2025 "
    t = re.sub(
        r"^\s*(?:19|20)\d{2}\s*[-/]\s*(?:(?:19|20)\d{2}|\d{2})\s+",
        "",
        t,
    )

    # Remove leading single-year prefix like "2024 "
    t = re.sub(r"^\s*(?:19|20)\d{2}\s+", "", t)

    # Remove a dangling separator if present (rare input like "2024 - Name")
    t = re.sub(r"^\s*[-/]\s*", "", t)
    return t.strip()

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

    # Clean up series name: remove trailing "season" and apply proper title case
    series_name = clean_series_name(series_name)

    return series_name, year


def clean_series_name(name: str) -> str:
    """
    Clean up a series name by:
    1. Removing trailing "season" only
    2. Applying proper title case (but preserving acronyms like F1, F2, F3, F4, GP2, GP3)
    """
    if not name:
        return name

    # Remove trailing "season" only (case-insensitive)
    name = re.sub(r'\s+season\s*$', '', name, flags=re.IGNORECASE)

    # Apply title case while preserving common racing acronyms
    acronyms = {'F1', 'F2', 'F3', 'F4', 'GP2', 'GP3', 'FIA', 'WEC', 'DTM', 'NASCAR', 'IMSA', 'WRC', 'IndyCar', 'CART', 'IRL', 'USF', 'NXT'}

    words = name.split()
    result_words = []
    for word in words:
        # Check if word (or word without punctuation) is an acronym
        word_clean = re.sub(r'[^\w]', '', word).upper()
        if word_clean in acronyms or word.upper() in acronyms:
            # Preserve the acronym as uppercase
            result_words.append(word.upper() if word_clean in acronyms else word)
        elif word.isupper() and len(word) <= 4:
            # Short all-caps words are likely acronyms, keep them
            result_words.append(word)
        else:
            # Apply title case
            result_words.append(word.capitalize())

    return ' '.join(result_words)


def find_first_entries_table(soup: BeautifulSoup, log: logging.Logger) -> Optional[Tag]:
    # Prefer these headings in this order
    heading_keywords = [
        "teams and drivers",
        "entries",
        "drivers and teams",
        "teams and cars",
        "driver lineup",
        "driver entries",
        "team and driver chart",
        "confirmed entries",
        "entry list",
        "participants",
        "drivers",  # For championships without teams
    ]
    headings = soup.find_all(["h2", "h3", "h4"])
    for hk in heading_keywords:
        for h in headings:
            if hk in find_heading_text(h).lower():
                for t in iter_tables_after_heading(h):
                    cls = " ".join(t.get("class") or [])
                    if "wikitable" in cls:
                        return t
    # Fallback: pick first wikitable that looks like entries
    # First try: tables with both Driver + Team columns
    for t in soup.find_all("table", class_=re.compile(r"wikitable")):
        header = t.find("tr")
        if not header:
            continue
        htxt = normalize_header(header.get_text(" ", strip=True))
        if ("driver" in htxt or "drivers" in htxt) and ("team" in htxt or "constructor" in htxt):
            return t
    # Second try: tables with just Driver column (for championships without teams)
    for t in soup.find_all("table", class_=re.compile(r"wikitable")):
        header = t.find("tr")
        if not header:
            continue
        htxt = normalize_header(header.get_text(" ", strip=True))
        if "driver" in htxt or "drivers" in htxt:
            return t
    return None

def parse_rounds_column(text: Optional[str], total_rounds: int, log: logging.Logger) -> Optional[list[int]]:
    """
    Parse rounds from entry table cell.

    Args:
        text: Raw cell text (e.g., "1–5, 8–9, 11", "All", "1-3")
        total_rounds: Total number of races in the season (used for validation, 0 to skip)
        log: Logger instance

    Returns:
        List of round numbers, or None to indicate "all rounds"

    Examples:
        "1–5, 8" -> [1, 2, 3, 4, 5, 8]
        "All" -> None
        "3" -> [3]
        "" -> None
        "invalid" -> None (logs warning)
    """
    if not text:
        return None

    text = normalize_display_text(text).strip()

    # Handle "All" or empty
    if not text or text.lower() in ["all", "—", "-", "–"]:
        return None

    rounds: set[int] = set()

    # Split by comma or semicolon
    segments = re.split(r'[,;]', text)

    for segment in segments:
        segment = segment.strip()
        if not segment:
            continue

        # Check for range: "1–5" or "1-5"
        range_match = re.match(r'^(\d+)\s*[–\-]\s*(\d+)$', segment)
        if range_match:
            start = int(range_match.group(1))
            end = int(range_match.group(2))
            if start > end:
                log.warning("Invalid round range: %s (start > end)", segment)
                continue
            rounds.update(range(start, end + 1))
        else:
            # Single number
            single_match = re.match(r'^(\d+)$', segment)
            if single_match:
                rounds.add(int(single_match.group(1)))
            else:
                log.warning("Could not parse round segment: '%s' in text '%s'", segment, text)
                # Continue parsing other segments rather than failing entirely

    if not rounds:
        log.warning("No valid rounds parsed from '%s', treating as 'all rounds'", text)
        return None

    # Validate rounds are within season bounds
    if total_rounds > 0:
        invalid_rounds = [r for r in rounds if r < 1 or r > total_rounds]
        if invalid_rounds:
            log.warning("Rounds %s exceed season total of %d, keeping anyway", invalid_rounds, total_rounds)

    return sorted(list(rounds))

def extract_entries_from_season_page(soup: BeautifulSoup, log: logging.Logger) -> list[dict[str, Any]]:
    """
    Returns list of dict:
      {car_number, team_name, team_norm, team_wiki_title, team_country, driver_titles:[...]}
    - team_wiki_title: Wikipedia page title extracted from team link (e.g., "Trident Racing" for display name "Trident")
    - team_country: Country extracted from flag icon in team cell
    - driver_titles: Wikipedia article titles (not display text) when available.
    Handles rowspans/colspans in the entries table.
    """

    def _preview(s: str, n: int = 140) -> str:
        s = re.sub(r"\s+", " ", (s or "")).strip()
        return s if len(s) <= n else (s[: n - 3] + "...")

    def _extract_multi_row_headers(rows: list[Tag], log: logging.Logger) -> tuple[list[str], int]:
        """
        Extract headers from potentially multi-row header structure.
        Handles both rowspan and colspan attributes.

        The number of header rows is determined by the maximum rowspan value in the first header row,
        not by checking for <th> elements (since data rows may also contain <th>).

        Returns: (list of collapsed header texts, index of last header row)
        """
        # Find first header row (prefer rows with scope="col", otherwise first row with th)
        first_header_idx = None
        for i, r in enumerate(rows):
            if r.find("th", attrs={"scope": "col"}):
                # Skip if it contains only 1 cell with rowspan equal to total rows (likely a single header cell spanning entire table)
                ths = r.find_all(["th", "td"], recursive=False)
                if len(ths) == 1 and _span_int(ths[0], "colspan") >= len(rows):
                    log.warning("Skipping row %d as header because it has a single <th scope='col'> with colspan=%d >= total rows=%d: %s",
                                i, _span_int(ths[0], "colspan"), len(rows), _preview(r.get_text(" ", strip=True)))
                    continue
                first_header_idx = i
                break

        # Fallback: if no scope="col", just find first row with any <th>
        if first_header_idx is None:
            for i, r in enumerate(rows):
                if r.find("th"):
                    # Check if it contains only 1 cell with rowspan equal to total rows (likely a single header cell spanning entire table)
                    ths = r.find_all(["th", "td"], recursive=False)
                    if len(ths) == 1 and _span_int(ths[0], "colspan") > 1:
                        log.warning("Skipping row %d as header because it has a single <th> with colspan=%d > 1: %s",
                                    i, _span_int(ths[0], "colspan"), _preview(r.get_text(" ", strip=True)))
                        continue
                    first_header_idx = i
                    break

        if first_header_idx is None:
            return [], -1

        # Analyze first header row to determine how many rows make up the header
        first_row = rows[first_header_idx]
        first_row_cells = first_row.find_all(["th", "td"], recursive=False)
        if not first_row_cells:
            return [], -1

        # Determine number of header rows based on maximum rowspan in first row
        max_rowspan = max(_span_int(c, "rowspan") for c in first_row_cells)
        num_header_rows = max_rowspan

        # Ensure we don't go beyond the table
        if first_header_idx + num_header_rows > len(rows):
            num_header_rows = len(rows) - first_header_idx

        # Extract the header rows
        header_rows = rows[first_header_idx : first_header_idx + num_header_rows]

        log.debug("Multi-row headers: first_header_idx=%d, max_rowspan=%d, num_header_rows=%d",
                  first_header_idx, max_rowspan, num_header_rows)

        # Build a 2D grid to handle rowspan/colspan
        # First pass: determine total columns needed by looking at first row
        max_cols = sum(_span_int(c, "colspan") for c in first_row_cells)

        if max_cols == 0:
            return [], -1

        # Create grid: grid[row_idx][col_idx] = text or None
        grid = [[None for _ in range(max_cols)] for _ in range(num_header_rows)]

        # Fill the grid
        for row_idx, row in enumerate(header_rows):
            cells = row.find_all(["th", "td"], recursive=False)
            col_idx = 0

            for cell in cells:
                # Skip columns that are already occupied by previous rowspans
                while col_idx < max_cols and grid[row_idx][col_idx] is not None:
                    col_idx += 1

                if col_idx >= max_cols:
                    break

                text = normalize_display_text(clean_cell_text(cell))
                colspan = _span_int(cell, "colspan")
                rowspan = _span_int(cell, "rowspan")

                # Fill the grid for this cell's span
                for r in range(row_idx, min(row_idx + rowspan, num_header_rows)):
                    for c in range(col_idx, min(col_idx + colspan, max_cols)):
                        grid[r][c] = text

                col_idx += colspan

        # Collapse grid vertically: for each column, keep only the most detailed (last non-empty) value
        # This gives us "No." instead of "Race drivers No.", "Driver name" instead of "Race drivers Driver name"
        final_headers = []
        for col_idx in range(max_cols):
            # Find the last non-empty value in this column (most specific header)
            header_text = ""
            for row_idx in range(num_header_rows - 1, -1, -1):  # Iterate from bottom to top
                text = grid[row_idx][col_idx]
                if text:
                    header_text = text
                    break
            final_headers.append(header_text)

        last_header_idx = first_header_idx + num_header_rows - 1
        log.debug("Multi-row headers: found %d header rows, %d columns", num_header_rows, max_cols)
        log.debug("Multi-row headers grid:\n%s", "\n".join(str(row) for row in grid))
        return final_headers, last_header_idx

    def _split_cell_by_br(cell: Optional[Tag]) -> list[Tag]:
        """
        Split a cell containing <br/> tags into multiple virtual cells.
        Returns a list of Tag objects, each representing one segment.
        """
        if cell is None:
            return [None]

        # Parse the cell HTML
        cell_html = str(cell)

        # Check if it contains <br> tags
        if "<br" not in cell_html.lower():
            return [cell]

        # Split by <br> tags
        soup_temp = BeautifulSoup(cell_html, "html.parser")

        # Get the cell tag (td or th)
        cell_tag = soup_temp.find(["td", "th"])
        if not cell_tag:
            return [cell]

        # Iterate through all children and split on <br>
        segments = []
        current_segment = []

        for child in cell_tag.children:
            if hasattr(child, 'name') and child.name == 'br':
                # Found a <br>, save current segment
                if current_segment:
                    # Create a new tag with the accumulated content
                    new_tag = BeautifulSoup(f"<{cell_tag.name}></{cell_tag.name}>", "html.parser").find(cell_tag.name)
                    # Copy attributes from original cell (except rowspan/colspan)
                    for attr, value in cell_tag.attrs.items():
                        if attr not in ['rowspan', 'colspan']:
                            new_tag[attr] = value

                    for item in current_segment:
                        if hasattr(item, 'name') and item.name is not None:
                            # It's a tag, clone it
                            cloned = BeautifulSoup(str(item), "html.parser").find()
                            if cloned is not None:
                                new_tag.append(cloned)
                        else:
                            # It's a text node (NavigableString)
                            text = str(item).strip()
                            if text:  # Only append non-empty text
                                new_tag.append(text)
                    segments.append(new_tag)
                    current_segment = []
            else:
                current_segment.append(child)

        # Add the last segment
        if current_segment:
            new_tag = BeautifulSoup(f"<{cell_tag.name}></{cell_tag.name}>", "html.parser").find(cell_tag.name)
            # Copy attributes from original cell (except rowspan/colspan)
            for attr, value in cell_tag.attrs.items():
                if attr not in ['rowspan', 'colspan']:
                    new_tag[attr] = value

            for item in current_segment:
                if hasattr(item, 'name') and item.name is not None:
                    # It's a tag, clone it
                    cloned = BeautifulSoup(str(item), "html.parser").find()
                    if cloned is not None:
                        new_tag.append(cloned)
                else:
                    # It's a text node (NavigableString)
                    text = str(item).strip()
                    if text:  # Only append non-empty text
                        new_tag.append(text)
            segments.append(new_tag)

        return segments if segments else [cell]

    def _extract_drivers_from_cell(drivers_cell: Optional[Tag], log: logging.Logger) -> list[dict[str, Any]]:
        """
        Extract driver information from a cell.
        Returns list of dicts: {title, display_name, has_wiki, nationality}
        """
        drivers: list[dict[str, Any]] = []

        if drivers_cell is None:
            return drivers

        cell_html = str(drivers_cell)
        cell_soup = BeautifulSoup(cell_html, "html.parser")

        # Strategy: Parse the cell looking for [flag][driver] patterns
        # Patterns to handle:
        # 1. <span class="flagicon">...</span> <a href="/wiki/Driver">Name</a>
        # 2. <span class="flagicon">...</span> Name (plain text, no link)
        # 3. <a href="/wiki/Driver">Name</a> (no flag)
        # 4. Name (plain text, no flag)
        driver_segments: list[dict[str, Any]] = []

        # First pass: Find all flagicons and extract nationality
        # We'll build a list of (flag_elem, nationality) to match with drivers
        flag_nationalities: list[tuple[Any, str]] = []
        for span in cell_soup.find_all("span", class_=re.compile(r"flagicon|flag")):
            nat = extract_country_from_flag_icon(span, log)
            if nat:
                flag_nationalities.append((span, nat))

        # Second pass: Find all driver wiki links
        wiki_drivers_found: set[str] = set()
        for a in cell_soup.find_all("a", href=True):
            if _is_flagicon_link(a):
                continue
            wiki_key = _wiki_page_key_from_href(a.get("href", ""))
            if wiki_key:
                driver_title = wiki_key.replace("_", " ")
                display_name = normalize_display_text(a.get_text(strip=True))

                # Find nationality: look for the closest preceding flag
                nationality = None
                for flag_span, flag_nat in flag_nationalities:
                    # Check if this flag comes before the link in the HTML
                    # by comparing their positions in the original HTML string
                    flag_str = str(flag_span)
                    a_str = str(a)
                    if cell_html.find(flag_str) < cell_html.find(a_str):
                        # Simple heuristic: use the closest preceding flag
                        nationality = flag_nat

                driver_segments.append({
                    "title": driver_title,
                    "display_name": display_name or driver_title,
                    "has_wiki": True,
                    "nationality": nationality
                })
                wiki_drivers_found.add(driver_title.lower())

        # Third pass: Find plain text driver names (not in links)
        # For each flag, look at the text immediately following it
        for flag_span, flag_nat in flag_nationalities:
            # Get the next sibling text/elements after this flag
            next_sibling = flag_span.next_sibling
            driver_name_parts = []

            while next_sibling:
                if hasattr(next_sibling, 'name'):
                    # It's a tag
                    if next_sibling.name == 'span' and any('flag' in c for c in next_sibling.get('class', [])):
                        # Next flag, stop
                        break
                    elif next_sibling.name == 'br':
                        # Line break, stop
                        break
                    elif next_sibling.name == 'a':
                        # Check if it's a wiki driver link
                        wiki_key = _wiki_page_key_from_href(next_sibling.get("href", ""))
                        if wiki_key:
                            # This is a wiki driver link, already handled
                            break
                        # Otherwise might be a reference link, skip it
                    elif next_sibling.name == 'sup':
                        # Reference/citation, skip but continue
                        pass
                    else:
                        # Some other element, get its text
                        text = next_sibling.get_text(strip=True)
                        if text:
                            driver_name_parts.append(text)
                else:
                    # It's a text node
                    text = str(next_sibling).strip()
                    if text:
                        driver_name_parts.append(text)

                next_sibling = next_sibling.next_sibling

            # Combine and clean the driver name
            if driver_name_parts:
                raw_name = " ".join(driver_name_parts)
                # Clean up: remove reference numbers like [1], [12], etc.
                raw_name = re.sub(r'\[\d+\]', '', raw_name)
                driver_name = normalize_display_text(raw_name)

                # Skip if empty or already found as wiki driver
                if driver_name and len(driver_name) >= 2:
                    if driver_name.lower() not in wiki_drivers_found:
                        # Skip round indicators like "1", "2-3", "All"
                        if not re.fullmatch(r"(all|\d+(?:\s*[–-]\s*\d+)?(?:\s*,\s*\d+(?:\s*[–-]\s*\d+)?)*)", driver_name.lower()):
                            driver_segments.append({
                                "title": driver_name,
                                "display_name": driver_name,
                                "has_wiki": False,
                                "nationality": flag_nat
                            })
                            wiki_drivers_found.add(driver_name.lower())

        # Fourth pass: Handle any remaining text that might be drivers without flags
        # Clone and remove elements we've already processed
        tmp2 = BeautifulSoup(cell_html, "html.parser")

        # Remove flag constructs
        for span in tmp2.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
            span.decompose()
        for img in tmp2.select("img"):
            alt = (img.get("alt") or "").lower()
            if "flag" in alt:
                img.decompose()

        # Remove all links (wiki drivers and reference links)
        for a in tmp2.find_all("a"):
            a.decompose()

        # Remove sup elements (references)
        for sup in tmp2.find_all("sup"):
            sup.decompose()

        # Get remaining text, split by common separators
        remaining_text = tmp2.get_text(separator="|", strip=True)
        text_parts = re.split(r'[|,\n]+', remaining_text)

        for part in text_parts:
            part = normalize_display_text(part.strip())
            if not part or part in {"—", "-", "–", ""} or len(part) < 3:
                continue
            if re.fullmatch(r"(all|\d+(?:\s*[–-]\s*\d+)?(?:\s*,\s*\d+(?:\s*[–-]\s*\d+)?)*)", part.lower()):
                continue
            if part.lower() in wiki_drivers_found:
                continue

            # Driver without flag or wiki link
            driver_segments.append({
                "title": part,
                "display_name": part,
                "has_wiki": False,
                "nationality": None
            })
            wiki_drivers_found.add(part.lower())

        # De-dup preserving order
        seen_titles: set[str] = set()
        for d in driver_segments:
            title_key = d["title"].lower()
            if title_key not in seen_titles:
                seen_titles.add(title_key)
                drivers.append(d)

        # Filter obvious non-driver entries
        drivers = [
            d for d in drivers
            if not re.fullmatch(r"(all|\d+\s*[–-]\s*\d+(?:\s*,\s*\d+\s*[–-]\s*\d+)*)", d["title"].strip().lower())
        ]

        return drivers

    t = find_first_entries_table(soup, log)
    if not t:
        log.info("Entries: no table selected (find_first_entries_table returned None)")
        return []

    rows = _get_direct_table_rows(t)
    if not rows:
        return []

    # Extract headers (handles multi-row headers with rowspan/colspan)
    expanded_headers, last_header_idx = _extract_multi_row_headers(rows, log)

    if not expanded_headers or last_header_idx < 0:
        log.info("Entries: no headers found")
        return []

    if len(expanded_headers) <= 1:
        log.info("Entries: header has only %d column(s), skipping", len(expanded_headers))
        return []

    expected_cols = len(expanded_headers)
    norm_headers = [normalize_header(h) for h in expanded_headers]

    log.debug("Entries: raw_headers=%r", expanded_headers)
    log.debug("Entries: norm_headers=%r", norm_headers)
    log.debug("Entries: expected_cols=%d last_header_idx=%d", expected_cols, last_header_idx)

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

    idx_team = idx_of("team", "constructor", "entrant", "teams")
    idx_no = idx_of("no", "no.", "number", "#", "car", "car no", "car number")
    # Note: some tables use "Drivers" not "Driver"
    idx_drivers = idx_of("drivers", "driver")
    idx_rounds = idx_of("rounds", "round", "round(s)")

    # Only driver column is strictly required - some championships have no teams
    # (all drivers use provided identical cars)
    if idx_drivers is None:
        log.warning("Entries: missing required driver column; headers=%r", norm_headers)
        return []

    # Log if optional columns are missing
    if idx_team is None:
        log.info("Entries: no team column found - championship may not have teams; headers=%r", norm_headers)
    if idx_no is None:
        log.info("Entries: no car number column found; headers=%r", norm_headers)
    if idx_rounds is None:
        log.info("Entries: no rounds column found - all entries will span entire season; headers=%r", norm_headers)
    else:
        log.info("Entries: found rounds column at index %d", idx_rounds)

    out: list[dict[str, Any]] = []

    # Carry-forward state for rowspans: col_index -> (cell_tag, text, remaining_rows)
    span_state: Dict[int, Tuple[Tag, str, int]] = {}

    data_rows = rows[last_header_idx + 1 :]
    log.debug("Entries: data_rows=%d", len(data_rows))

    for ridx, r in enumerate(data_rows, start=1):
        # if r only has 1 cell that spans all columns, it's likely a section divider, skip it
        if len(r.find_all(["td", "th"], recursive=False)) == 1 and _span_int(r.find(["td", "th"]), "colspan") >= expected_cols:
            log.debug("Entries: skipping row %d - single cell with colspan >= expected_cols, likely a section divider", ridx)
            continue
        # Expand to virtual row
        virtual_text, virtual_cells, span_state = _expand_row_to_virtual(
            r,
            expected_cols=expected_cols,
            span_state=span_state,
            clean_text_fn=lambda cell: normalize_display_text(clean_cell_text(cell)),
        )

        # Check that none of the cells contain "driver" (case-insensitive) - if so, it's likely a subheader or invalid row, skip it
        if any("driver" in (t or "").lower() for t in virtual_text):
            log.debug("Entries: skipping row %d - driver column contains 'driver', likely a subheader or invalid row", ridx)
            continue
        # Small preview for early rows to validate alignment
        if ridx <= 8:
            log.debug(
                "Entries: row_preview[%d] vcols=%d vtexts=%r",
                ridx,
                len(virtual_text),
                [ _preview(x, 80) for x in virtual_text ],
            )

        # Handle optional columns - team and car number may not exist
        team_cell = virtual_cells[idx_team] if idx_team is not None else None
        no_cell = virtual_cells[idx_no] if idx_no is not None else None
        drivers_cell = virtual_cells[idx_drivers]

        # Extract team info (common for all entries in this row)
        team_country: Optional[str] = None
        if team_cell is not None:
            team_country = extract_country_from_flag_icon(team_cell)

        team_name: Optional[str] = None
        team_wiki_title: Optional[str] = None
        if team_cell is not None:
            # Work on a shallow clone to avoid mutating soup
            tmp = BeautifulSoup(str(team_cell), "html.parser")

            # Remove common flag/icon constructs
            for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                span.decompose()
            for img in tmp.select("img"):
                alt = (img.get("alt") or "").lower()
                if "flag" in alt:
                    img.decompose()

            # Extract team name from remaining text (after removing flags)
            team_name = normalize_display_text(tmp.get_text(separator=" ", strip=True))
            if team_name in {"—", "-", "–", ""}:
                team_name = None

            # Extract first valid wiki link (for team_wiki_title)
            for a in tmp.find_all("a", href=True):
                k = _wiki_page_key_from_href(a.get("href", ""))
                if k:
                    team_wiki_title = k.replace("_", " ")
                    break  # Take first valid wiki link

        team_norm = normalize_team_key_from_cell(team_cell, team_name or "") if team_cell else None

        # Check if drivers cell contains <br/> tags (multiple drivers in one cell)
        drivers_cell_html = str(drivers_cell) if drivers_cell else ""
        has_br_in_drivers = "<br" in drivers_cell_html.lower()
        if has_br_in_drivers:
            log.debug("Entries: row %d has <br/> separated drivers, splitting...", ridx)
            # Split drivers, car numbers, and rounds cells by <br/>
            driver_segments = _split_cell_by_br(drivers_cell)
            number_segments = _split_cell_by_br(no_cell) if no_cell else [None] * len(driver_segments)

            # Split rounds cell if it exists
            rounds_cell = virtual_cells[idx_rounds] if idx_rounds is not None else None
            rounds_segments = _split_cell_by_br(rounds_cell) if rounds_cell else [None] * len(driver_segments)

            # Ensure we have matching counts
            if len(number_segments) < len(driver_segments):
                # Pad with None if car numbers are fewer
                number_segments.extend([None] * (len(driver_segments) - len(number_segments)))
            if len(rounds_segments) < len(driver_segments):
                # Pad with None if rounds are fewer
                rounds_segments.extend([None] * (len(driver_segments) - len(rounds_segments)))

            log.debug("Entries: row %d split into %d driver segments", ridx, len(driver_segments))

            # Process each driver-number-rounds triplet separately
            for seg_idx, (driver_seg, number_seg, rounds_seg) in enumerate(zip(driver_segments, number_segments, rounds_segments)):
                # Extract car number for this segment
                car_number = None
                if number_seg:
                    number_text = normalize_display_text(clean_cell_text(number_seg))
                    if number_text and number_text not in {"—", "-", "–"}:
                        car_number = number_text

                # Extract rounds for this segment
                rounds: Optional[list[int]] = None
                if rounds_seg:
                    rounds_text = normalize_display_text(clean_cell_text(rounds_seg))
                    rounds = parse_rounds_column(rounds_text, total_rounds=0, log=log)

                # Skip empty entries if the number is not a valid car number
                if car_number and not re.fullmatch(r"\d+", car_number):
                    log.info("Entries: row %d segment %d - skipping, car_number '%s' is not numeric", ridx, seg_idx, car_number)
                    continue

                # Extract driver info for this segment
                drivers_for_segment = _extract_drivers_from_cell(driver_seg, log)

                # Skip if we have no meaningful data
                if not team_name and not drivers_for_segment and not car_number:
                    continue

                # Create entry for this driver-number pair
                driver_titles = [d["title"] for d in drivers_for_segment]
                log.debug(
                    "Entries: row %d segment %d - extracted entry with car_number=%r, team_name=%r, team_wiki_title=%r, team_country=%r, driver_titles=%r, rounds=%r",
                    ridx,
                    seg_idx,
                    car_number,
                    team_name,
                    team_wiki_title,
                    team_country,
                    driver_titles,
                    rounds,
                )
                out.append({
                    "car_number": (car_number[:20] if car_number else None),
                    "team_name": team_name,
                    "team_norm": (normalize_team_key(team_norm) if team_norm else None),
                    "team_wiki_title": team_wiki_title,
                    "team_country": team_country,
                    "driver_titles": driver_titles,
                    "drivers": drivers_for_segment,
                    "rounds": rounds,  # None = all rounds, or list[int]
                })

            # Skip the normal processing below
            continue

        # Normal processing: single driver/number in cell
        no_text = virtual_text[idx_no] if idx_no is not None else None
        car_number = normalize_display_text(no_text) if no_text else None
        if car_number in {"—", "-", "–"}:
            car_number = None

        # Extract rounds if column exists
        rounds: Optional[list[int]] = None
        if idx_rounds is not None:
            rounds_text = virtual_text[idx_rounds]
            rounds = parse_rounds_column(rounds_text, total_rounds=0, log=log)

        # Extract drivers from the drivers cell, including those without Wikipedia pages
        # Store as list of dicts: {title, has_wiki, nationality}
        drivers = _extract_drivers_from_cell(drivers_cell, log)
        driver_titles = [d["title"] for d in drivers]

        if not team_name and not drivers and not car_number:
            continue
        # Skip empty entries if the number of drivers is not a number
        if car_number and not re.fullmatch(r"\d+", car_number):
           continue
        
        log.debug(
            "Entries: row %d - extracted entry with car_number=%r, team_name=%r, team_wiki_title=%r, team_country=%r, driver_titles=%r",
            ridx,
            car_number,
            team_name,
            team_wiki_title,
            team_country,
            driver_titles,
        )
        out.append(
            {
                "car_number": (car_number[:20] if car_number else None),
                "team_name": team_name,
                "team_norm": (normalize_team_key(team_norm) if team_norm else None),
                "team_wiki_title": team_wiki_title,
                "team_country": team_country,
                "driver_titles": driver_titles,  # Keep for backward compatibility
                "drivers": drivers,  # New: list of {title, display_name, has_wiki, nationality}
                "rounds": rounds,  # None = all rounds, or list[int]
            }
        )

    log.info("Entries: extracted_entries=%d", len(out))
    return out


def find_championship_table(soup: BeautifulSoup) -> Optional[Tag]:
    """
    Find the drivers' championship table in the season page.
    Looks for headings like "Drivers' Championship" or "Drivers' standings".
    Validates that the table has both a position column and a driver column.
    """
    heading_keywords = [
        "drivers' championship",
        "drivers championship",
        "drivers' standings",
        "drivers standings",
        "driver standings",
        "driver championship",
        "standings",
        "championship standings",
        "results and standings",
        "full series results",
        "drivers' cup",
        "championship class"
    ]
    headings = soup.find_all(["h2", "h3", "h4"])
    for hk in heading_keywords:
        for h in headings:
            if hk in find_heading_text(h).lower():
                for t in iter_tables_after_heading(h):
                    cls = " ".join(t.get("class") or [])
                    if "wikitable" in cls:
                        # Validate that this table has Pos and Driver columns
                        header_row = t.find("tr")
                        if header_row:
                            headers = header_row.find_all(["th", "td"])
                            header_texts = [clean_cell_text(h).lower() for h in headers]

                            has_position = any(
                                text in ["pos.", "pos", "position"]
                                for text in header_texts
                            )
                            has_driver = any(
                                "driver" in text
                                for text in header_texts
                            )

                            # Only return this table if it has both required columns
                            if has_position and has_driver:
                                return t
                            # Otherwise continue looking for other tables
    return None


def extract_race_results_from_championship_table(
    soup: BeautifulSoup,
    log: logging.Logger,
    entries: Optional[list[dict[str, Any]]] = None,
) -> dict[str, Any]:
    """
    Extract race results from the drivers' championship table.

    Args:
        soup: BeautifulSoup parsed page
        log: Logger instance
        entries: Optional list of entries from extract_entries_from_season_page.
                 If provided, results will be matched to entries by normalized driver title.

    Returns:
        dict with:
          - races: list of {round_name, round_order, track_name, track_wiki_title, track_country}
          - results: list of {driver_title, round_name, position, is_pole, is_fastest_lap, status}
          - standings: list of {driver_title, position, points}
    """

    # Build lookup map from normalized driver names to original driver title from entries
    # This allows matching "Valentino Mini" to "Valentino Miní" and using the entry's title
    normalized_to_entry_title: dict[str, str] = {}
    if entries:
        for entry in entries:
            for driver in entry.get("drivers", []):
                driver_title = driver.get("title", "")
                if driver_title:
                    normalized = normalize_key(driver_title)
                    if normalized and normalized not in normalized_to_entry_title:
                        normalized_to_entry_title[normalized] = driver_title
            # Also check driver_titles for backward compatibility
            for driver_title in entry.get("driver_titles", []):
                if driver_title:
                    normalized = normalize_key(driver_title)
                    if normalized and normalized not in normalized_to_entry_title:
                        normalized_to_entry_title[normalized] = driver_title
        log.debug("Championship: built driver lookup with %d normalized keys from %d entries",
                  len(normalized_to_entry_title), len(entries))

    def _is_bold(cell: Tag) -> bool:
        """Check if cell text is bold (pole position indicator), contains 'P' suffix, or has superscript P"""
        if cell.find("b") is not None:
            return True
        # Check for superscript P (e.g., <sup>P</sup>)
        for sup in cell.find_all("sup"):
            if "P" in sup.get_text().upper():
                return True
        # Check for P suffix in cell text (e.g., "1P", "1PF")
        text = clean_cell_text(cell).upper()
        return bool(re.search(r"\d+[†‡]*P", text) or re.search(r"^P\d", text))

    def _is_italic(cell: Tag) -> bool:
        """Check if cell text is italic (fastest lap indicator), contains 'F' suffix, or has superscript F"""
        if cell.find("i") is not None:
            return True
        # Check for superscript F (e.g., <sup>F</sup>)
        for sup in cell.find_all("sup"):
            if "F" in sup.get_text().upper():
                return True
        # Check for F suffix in cell text (e.g., "1F", "1PF")
        text = clean_cell_text(cell).upper()
        return bool(re.search(r"\d+[†‡]*[P]?F", text) or re.search(r"^F\d", text))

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

        # Strip P, F suffixes and trailing special characters like * before checking status
        # e.g., "RetP", "Ret*", "Ret *" should all be "Retired"
        text_for_status = re.sub(r"[\s*PF†‡]+$", "", text, flags=re.IGNORECASE)
        text_lower = text_for_status.lower()
        for abbr, status in status_map.items():
            if text_lower == abbr:
                return (text_for_status, status)

        # Extract numeric position (with optional dagger symbols, P/F suffixes, and trailing *)
        # This handles cases like "15", "15†", "15 L", "P15", "1P", "1F", "1PF", "19*", etc.
        match = re.search(r"\d+[†‡]*[PF*\s]*", text, flags=re.IGNORECASE)
        if match:
            # Remove dagger symbols, P/F suffixes, asterisks, and whitespace from position
            position = re.sub(r"[†‡PFpf*\s]", "", match.group())
            return (position, None)

        return (text, None)
        
    def _get_track_data_from_cell(cell: Tag) -> dict[str, Optional[str]]:
        """Extract track data from race header cell: display name, Wiki title, country"""
        # Extract country from flag icon
        track_country = extract_country_from_flag_icon(cell)

        # Extract track Wikipedia link (excluding flag links)
        track_wiki_title: Optional[str] = None
        track_name: Optional[str] = None

        # Clone cell and remove flags to get track link
        tmp = BeautifulSoup(str(cell), "html.parser")
        for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
            span.decompose()
        for img in tmp.select("img"):
            alt = (img.get("alt") or "").lower()
            if "flag" in alt:
                img.decompose()

        # Extract track name from remaining text
        track_name_text = tmp.get_text(strip=True)
        if track_name_text and track_name_text not in {"—", "-", "–"}:
            track_name = track_name_text

        # Extract first valid wiki link for track_wiki_title
        links = tmp.find_all("a", href=True)
        for link in links:
            href = link.get("href", "")
            k = _wiki_page_key_from_href(href)
            if k:
                track_wiki_title = k.replace("_", " ")
                break

        if not track_name and not track_wiki_title:
            log.info("Championship: no track name found in cell %r", clean_cell_text(cell))

        return {
            "track_name": track_name,
            "track_wiki_title": track_wiki_title,
            "track_country": track_country,
        }

    t = find_championship_table(soup)
    if not t:
        log.info("Championship: no table found")
        return {"races": [], "results": [], "standings": []}

    rows = _get_direct_table_rows(t)
    if not rows:
        return {"races": [], "results": [], "standings": []}

    # Find header rows (there might be two header rows for race names and race numbers)
    # Header rows typically have mostly <th> elements and no driver links
    header_rows = []
    header_row_indices = []
    last_header_idx = -1
    for i, r in enumerate(rows):
        cells = r.find_all(["th", "td"], recursive=False)
        ths = r.find_all("th", recursive=False)

        if not cells:
            continue

        # A header row should have mostly <th> elements (not just position column)
        # Data rows have only 1-2 <th> elements (position and possibly points)
        th_ratio = len(ths) / len(cells) if cells else 0

        # Check if this looks like a data row (has a driver link in second cell)
        is_data_row = False
        if len(cells) >= 2:
            # Remove flags and check for driver links
            tmp = BeautifulSoup(str(cells[1]), "html.parser")
            for span in tmp.select("span.flagicon, span.flag, span.flagicon-image, span.mw-image-border"):
                span.decompose()
            for img in tmp.select("img"):
                if "flag" in (img.get("alt") or "").lower():
                    img.decompose()

            # If second cell has a wiki link (likely a driver), it's a data row
            for a in tmp.find_all("a", href=True):
                href = a.get("href", "")
                if "/wiki/" in href and not any(x in href.lower() for x in ["flag", "file:", "category:"]):
                    is_data_row = True
                    break

        # Header rows have high ratio of <th> elements and no driver links
        # Also, we expect header rows to be contiguous at the top of the table (no data rows in between)
        if ths and th_ratio > 0.5 and not is_data_row and (last_header_idx == -1 or i == last_header_idx + 1):
            header_rows.append(r)
            header_row_indices.append(i)
            last_header_idx = i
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
    round_counter = 1 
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
        elif text_lower == "":
            log.debug("Championship: skipping empty header cell at col_idx=%d (not incrementing to avoid shifting subsequent columns)", col_idx)
            continue

        # If this cell has colspan > 1, it likely represents a round with multiple races
        if colspan >= 2:
            # Extract round name and track data
            round_name = text
            track_data = _get_track_data_from_cell(cell)

            # For each races (R1, R2, R3, etc.)
            for race_num in range(1, colspan + 1):
                race_col_indices.append(col_idx + race_num - 1)
                races.append({
                    "round_name": f"{round_name} R{race_num}" if colspan > 1 else round_name,
                    "round_order": round_counter,
                    "track_name": track_data.get("track_name"),
                    "track_wiki_title": track_data.get("track_wiki_title"),
                    "track_country": track_data.get("track_country"),
                })
        else: # Single column stands for a 1 race weekend
            race_col_indices.append(col_idx)

            # Extract track data
            track_data = _get_track_data_from_cell(cell)

            races.append({
                "round_name": text,
                "round_order": round_counter,
                "track_name": track_data.get("track_name"),
                "track_wiki_title": track_data.get("track_wiki_title"),
                "track_country": track_data.get("track_country"),
            })

        round_counter += 1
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

            # Prefer /wiki targets if available
            for a in tmp.find_all("a", href=True):
                k = _wiki_page_key_from_href(a.get("href", ""))
                if k:
                    driver_title = k.replace("_", " ")
                    break

            # Fall back to cell text if no wiki link found
            if not driver_title:
                driver_title = tmp.get_text(separator=" ", strip=True)

        # Normalize the driver name before any further processing
        if driver_title:
            driver_title = normalize_display_text(driver_title)

        if not driver_title:
            continue

        # Filter out obvious non names
        banned_keywords = [
            "circuit", "international", "autodrome", "autodromo", "autódromo",
            "speedway", "raceway", "ring", "park", "track", "arena"
        ]
        driver_title_lower = driver_title.lower()
        is_likely_banned = any(keyword in driver_title_lower for keyword in banned_keywords)

        if is_likely_banned:
            log.debug("Championship: skipping likely banned name: %s", driver_title)
            continue

        # Extract championship position and points
        driver_position = None
        driver_points = None

        if pos_col_idx is not None and pos_col_idx < len(cells):
            pos_text = clean_cell_text(cells[pos_col_idx]).strip()
            if pos_text and pos_text.lower() in ["position", "pos", "pos."]:
                log.info("Championship: skipping position cell with header text '%s' for driver '%s'", pos_text, driver_title)
                continue  # Skip if position cell contains header text
            if pos_text and pos_text.lower() not in ["", "—", "-", "–"]:
                driver_position = pos_text

        if pts_col_idx is not None and pts_col_idx < len(cells):
            pts_text = clean_cell_text(cells[pts_col_idx]).strip()
            if pts_text and pts_text.lower() in ["points", "pts"]:
                continue  # Skip if points cell contains header text
            if pts_text and pts_text.lower() not in ["", "—", "-", "–"]:
                # Try to parse as float
                try:
                    driver_points = float(pts_text.replace(",", ""))
                except (ValueError, AttributeError):
                    pass

        # Match driver to entry using normalized key and use entry's driver_title if found
        driver_normalized = normalize_key(driver_title)
        if driver_normalized in normalized_to_entry_title:
            driver_title = normalized_to_entry_title[driver_normalized]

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
                    "round_name": races[race_idx]["round_name"],
                    "round_order": races[race_idx]["round_order"],
                    "position": position,
                    "is_pole_position": is_pole,
                    "is_fastest_lap": is_fastest_lap,
                    "status": status,
                })

    # Log unique drivers extracted
    unique_drivers = sorted(set(r["driver_title"] for r in results))
    log.info("Championship: extracted %d results for %d drivers", len(results), len(unique_drivers))
    log.info("Championship: extracted standings for %d drivers", len(standings))

    if log.isEnabledFor(logging.DEBUG):
        log.debug("Championship: drivers extracted: %s", ", ".join(unique_drivers[:20]))
        if len(unique_drivers) > 20:
            log.debug("Championship: ... and %d more", len(unique_drivers) - 20)

    return {"races": races, "results": results, "standings": standings}


def process_season_pages(
    wc: WikiClient,
    db: Database,
    season_pages: list[PageRef],
    latest_revids: dict[int, int],
    *,
    resume: bool,
    dry_run: bool,
    enable_enrichment: bool,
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
            championship_data = extract_race_results_from_championship_table(soup, log, entries)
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
            title_to_driver_id: dict[str, int] = {}

            if enable_enrichment:
                log.info("  [4/5] Enriching driver data...")
            else:
                log.info("  [4/5] Skipping driver enrichment (disabled)")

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
            # Filter out obvious track/circuit names
            track_keywords = [
                "circuit", "international", "autodrome", "autodromo", "autódromo",
                "speedway", "raceway", "ring", "park", "track", "arena"
            ]
            for r in race_results:
                t = r.get("driver_title", "").strip()
                if not t:
                    continue
                toSkip = False
                for driver_title in all_driver_titles:
                    if normalize_key(driver_title) == normalize_key(t):
                        toSkip = True
                        break
                if toSkip:
                    continue

                # Filter out names that look like tracks/circuits
                t_lower = t.lower()
                is_likely_track = any(keyword in t_lower for keyword in track_keywords)

                if is_likely_track:
                    log.warning("       Filtering out potential track name from drivers: %s", t)
                    continue

                all_driver_titles.append(t)

            if enable_enrichment:
                log.info("       -> Found %d unique drivers to enrich", len(all_driver_titles))
            else:
                log.info("       -> Found %d unique drivers (enrichment skipped)", len(all_driver_titles))

            # Resolve titles -> pageids once (for entry_drivers and to fetch latest revids)
            title_to_pageid: dict[str, int] = wc.resolve_titles_to_pageids(all_driver_titles) if all_driver_titles else {}

            if enable_enrichment:
                # Prepare driver enrichment: only those that resolve to pageids
                driver_pageids: list[int] = list({pid for pid in title_to_pageid.values()})
                driver_latest_revids: dict[int, int] = wc.get_latest_revids(driver_pageids) if driver_pageids else {}
                driver_meta: dict[int, dict[str, Any]] = (
                    wc.get_pageprops_and_categories(driver_pageids) if driver_pageids else {}
                )

                # Enrich + upsert drivers fully (reuse your existing method)
                # We do this before writing entry_drivers so we can always store driver_id.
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
                        log.info("       Enriching driver: %s (pageid=%d)", title, pageid)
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
                            wc=wc,
                            log=log,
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
            if enable_enrichment:
                # --- Update drivers that have Wikipedia but no nationality with flag nationality ---
                # Build a map of ALL driver titles -> nationality from flags in entries
                driver_flag_nationality_map: dict[str, Optional[str]] = {}
                for e in entries:
                    for driver_info in e.get("drivers", []) or []:
                        title = driver_info.get("title", "").strip()
                        nationality = driver_info.get("nationality")
                        if title and nationality and title not in driver_flag_nationality_map:
                            driver_flag_nationality_map[title] = nationality

                # Update wiki drivers that were enriched but have no nationality
                drivers_nationality_updated = 0
                for title, driver_id in title_to_driver_id.items():
                    if title in driver_flag_nationality_map:
                        flag_nationality = driver_flag_nationality_map[title]
                        if flag_nationality and not dry_run:
                            # Check if driver currently has no nationality
                            driver_row = db.conn.execute(
                                "SELECT nationality FROM drivers WHERE id = ?", (driver_id,)
                            ).fetchone()
                            if driver_row and not driver_row["nationality"]:
                                db.conn.execute(
                                    "UPDATE drivers SET nationality = ? WHERE id = ? AND nationality IS NULL",
                                    (flag_nationality, driver_id)
                                )
                                log.debug("       Updated nationality for %s from flag: %s", title, flag_nationality)
                                drivers_nationality_updated += 1

                if drivers_nationality_updated > 0:
                    log.info("       -> Updated nationality from flags for %d drivers", drivers_nationality_updated)

                # --- Create driver entries for non-wiki drivers ---
                # These are drivers that don't have Wikipedia pages but appear in entries
                drivers_without_wiki = 0

                # Use the same flag nationality map for non-wiki drivers
                driver_nationality_map = driver_flag_nationality_map

                # Create driver entries for non-wiki drivers
                for title in all_driver_titles:
                    if title in title_to_pageid:
                        # Already has Wikipedia page, skip
                        continue
                    if title in title_to_driver_id:
                        # Already processed, skip
                        continue

                    # Check if we already have this driver (by synthetic pageid)
                    existing = db.get_driver_by_synthetic_name(title)
                    if existing:
                        title_to_driver_id[title] = int(existing["id"])
                        drivers_skipped += 1
                        continue

                    # Get nationality from entries if available
                    nationality = driver_nationality_map.get(title)

                    try:
                        if not dry_run:
                            log.debug("       Creating non-wiki driver: %s (nationality: %s)", title, nationality or "unknown")
                            driver_id = db.upsert_driver_without_wiki(
                                name=title,
                                source_kind=pref.source_kind,
                                nationality=nationality,
                            )
                            title_to_driver_id[title] = driver_id
                            drivers_without_wiki += 1
                    except Exception as e:
                        log.warning("       Failed to create non-wiki driver: %s - %s", title, e)

                if drivers_without_wiki > 0:
                    log.info("       -> Created %d drivers without Wikipedia pages", drivers_without_wiki)

            # --- Enrich teams from Wikipedia ---
            team_details_cache: dict[str, dict[str, Any]] = {}

            if enable_enrichment:
                log.info("  [4.5/5] Enriching team data...")
                # Map team_name -> (team_wiki_title, team_country) from season page
                team_name_to_data: dict[str, tuple[Optional[str], Optional[str]]] = {}
                for e in entries:
                    team_name = e.get("team_name")
                    if team_name:
                        # Prefer first occurrence data
                        if team_name not in team_name_to_data:
                            team_name_to_data[team_name] = (e.get("team_wiki_title"), e.get("team_country"))

                teams_to_enrich: list[str] = []
                for team_name in team_name_to_data.keys():
                    if db.team_needs_enrichment(team_name):
                        teams_to_enrich.append(team_name)

                log.info("       -> Found %d teams, %d need enrichment", len(team_name_to_data), len(teams_to_enrich))

                teams_enriched = 0
                teams_failed = 0

                for team_name in teams_to_enrich:
                    team_wiki_title, team_country = team_name_to_data.get(team_name, (None, None))
                    log.debug("       Enriching team: %s (wiki: %s, country: %s)", team_name, team_wiki_title or "search by name", team_country or "extract")
                    team_details = extract_team_details_from_wiki(team_name, wc, log, team_wiki_title=team_wiki_title, team_country=team_country)
                    team_details_cache[team_name] = team_details

                    # Check if enrichment was successful (has at least one non-None field)
                    has_data = any([
                        team_details.get("url"),
                        team_details.get("country"),
                        team_details.get("base"),
                        team_details.get("photo_url")
                    ])

                    if has_data:
                        teams_enriched += 1
                    else:
                        teams_failed += 1

                log.info("       -> Enriched: %d, Failed: %d", teams_enriched, teams_failed)
            else:
                log.info("  [4.5/5] Skipping team enrichment (disabled)")

            # --- Enrich tracks from Wikipedia ---
            track_name_to_full_name: dict[str, str] = {}  # track_name -> full_name (canonical title)
            track_details_cache: dict[str, dict[str, Any]] = {}  # track_name -> track_details

            if enable_enrichment:
                log.info("  [4.6/5] Enriching track data...")
                # Map track_name -> (track_wiki_title, track_country) from championship data
                # We'll use track_name as a temporary key, but will resolve to full Wikipedia title
                track_name_to_data: dict[str, tuple[Optional[str], Optional[str]]] = {}
                for race in championship_data.get("races", []):
                    track_name = race.get("track_name")
                    if track_name:
                        # Prefer first occurrence data
                        if track_name not in track_name_to_data:
                            track_name_to_data[track_name] = (race.get("track_wiki_title"), race.get("track_country"))

                # Resolve track names to canonical Wikipedia titles and check which need enrichment
                tracks_to_enrich: list[tuple[str, str, Optional[str]]] = []  # (track_name, track_wiki_title, track_country)

                for track_name, (track_wiki_title, track_country) in track_name_to_data.items():
                    # Get the canonical title by enriching (which resolves race articles)
                    track_details = extract_track_details_from_wiki(track_name, wc, log, track_wiki_title=track_wiki_title, track_country=track_country)
                    full_name = track_details.get("full_name") or track_name
                    track_name_to_full_name[track_name] = full_name

                    # Check if this track needs enrichment by its canonical title
                    if db.track_needs_enrichment(full_name):
                        tracks_to_enrich.append((track_name, track_wiki_title, track_country))

                log.info("       -> Found %d tracks, %d need enrichment", len(track_name_to_data), len(tracks_to_enrich))

                track_details_cache: dict[str, dict[str, Any]] = {}  # track_name -> track_details
                tracks_enriched = 0
                tracks_failed = 0

                for track_name, track_wiki_title, track_country in tracks_to_enrich:
                    log.info("       Enriching track: %s (wiki: %s, country: %s)", track_name, track_wiki_title or "search by name", track_country or "extract")
                    track_details = extract_track_details_from_wiki(track_name, wc, log, track_wiki_title=track_wiki_title, track_country=track_country)
                    track_details_cache[track_name] = track_details

                    # Check if enrichment was successful (has at least one non-None field)
                    has_data = any([
                        track_details.get("url"),
                        track_details.get("country"),
                        track_details.get("locality"),
                        track_details.get("photo_url")
                    ])

                    if has_data:
                        tracks_enriched += 1
                    else:
                        tracks_failed += 1

                log.info("       -> Enriched: %d, Failed: %d", tracks_enriched, tracks_failed)
            else:
                log.info("  [4.6/5] Skipping track enrichment (disabled)")

            if not dry_run:
                log.info("  [5/5] Writing to database...")
                # --- Upsert series + season ---
                # Determine tier from root category
                series_tier = determine_tier_from_root(pref.root)
                log.debug("       Series tier from root '%s': %s", pref.root, series_tier)

                # Determine region and country from series Wikipedia page or name
                series_region, series_country = determine_series_region_and_country(series_name, wc, log)
                log.debug("       Series region for '%s': %s, country: %s", series_name, series_region, series_country)

                series_id = db.upsert_series(
                    name=series_name,
                    region=series_region,
                    country=series_country,
                    tier=series_tier,
                )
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
                    team_id = None
                    if team_name:
                        # Use cached team details if available
                        team_details = team_details_cache.get(team_name)
                        if team_details:
                            team_id = db.upsert_team(
                                team_name=team_details["name"],
                                url=team_details.get("url"),
                                country=team_details.get("country"),
                                base=team_details.get("base"),
                                photo_url=team_details.get("photo_url"),
                            )
                        else:
                            # Team didn't need enrichment, check if we have country from season page
                            team_country = e.get("team_country")
                            team_id = db.upsert_team(team_name, country=team_country)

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

                        # Get Wikipedia pageid if available, otherwise use synthetic pageid
                        driver_pageid = title_to_pageid.get(dt_title)
                        if driver_pageid is None:
                            # Use synthetic pageid for non-wiki drivers
                            driver_pageid = db.generate_synthetic_pageid(dt_title)

                        driver_id = title_to_driver_id.get(dt_title)

                        # Get position and points from standings if available
                        standing_info = driver_standings_map.get(dt_title, {})
                        position = standing_info.get("position")
                        points = standing_info.get("points")

                        # Extract rounds from entry dict
                        entry_rounds = e.get("rounds")  # None or list[int]

                        db.upsert_entry_driver(
                            entry_id=entry_id,
                            driver_pageid=driver_pageid,
                            driver_title=dt_title,
                            driver_id=driver_id,
                            rounds=entry_rounds,
                            position=position,
                            points=points,
                        )

                # --- Upsert tracks ---
                log.debug("       Upserting tracks")
                if enable_enrichment:
                    for track_name in track_name_to_data.keys():
                        full_name = track_name_to_full_name.get(track_name, track_name)
                        track_details = track_details_cache.get(track_name)

                        if track_details:
                            # Upsert track by its canonical Wikipedia title
                            db.upsert_track(
                                full_name=track_details.get("full_name") or full_name,
                                url=track_details.get("url"),
                                country=track_details.get("country"),
                                locality=track_details.get("locality"),
                                photo_url=track_details.get("photo_url"),
                            )
                        else:
                            # Track didn't need enrichment, use basic info
                            track_wiki_title, track_country = track_name_to_data.get(track_name, (None, None))
                            db.upsert_track(full_name=full_name, country=track_country)

                # --- Upsert races and results ---
                # Clear existing races + results for this season
                db.conn.execute(
                    "DELETE FROM results WHERE race_id IN (SELECT id FROM races WHERE season_id=?)",
                    (season_id,),
                )
                db.conn.execute("DELETE FROM races WHERE season_id=?", (season_id,))

                # Insert races
                race_id_map: dict[int, int] = {}  # round_order -> race_id
                for race in races:
                    # Look up track_id by canonical full_name
                    track_id: Optional[int] = None
                    track_name = race.get("track_name")

                    if track_name:
                        # Get the canonical full_name for this track
                        full_name = track_name_to_full_name.get(track_name)

                        if full_name:
                            # Look up track by its canonical Wikipedia title
                            track_id = db.get_track_id(full_name)
                            if track_id:
                                log.debug("       Found track by full_name: %s -> track_id=%d", full_name, track_id)

                        if not track_id:
                            # Fall back to URL lookup if available
                            if track_name in track_details_cache:
                                track_url = track_details_cache[track_name].get("url")
                                if track_url:
                                    track_id = db.get_track_id_by_url(track_url)
                                    if track_id:
                                        log.debug("       Found track by URL: %s -> track_id=%d", track_url, track_id)

                        if not track_id:
                            log.warning("       Could not find track_id for track: %s (full_name: %s)", track_name, full_name)

                    # Get race Wikipedia title (if available)
                    race_wiki_title = race.get("track_wiki_title")  # This might be the race article title

                    race_id = db.upsert_race(
                        season_id=season_id,
                        round_name=race.get("round_name", ""),
                        round_order=race.get("round_order", 0),
                        track_id=track_id,
                        name=race_wiki_title,
                    )
                    race_id_map[race.get("round_order", 0)] = race_id

                # Insert results
                for result in race_results:
                    round_order = result.get("round_order", 0)
                    race_id = race_id_map.get(round_order)
                    if not race_id:
                        continue

                    driver_title = result.get("driver_title", "").strip()
                    if not driver_title:
                        continue

                    # Get Wikipedia pageid if available, otherwise use synthetic pageid
                    driver_pageid = title_to_pageid.get(driver_title)
                    if driver_pageid is None:
                        # Use synthetic pageid for non-wiki drivers
                        driver_pageid = db.generate_synthetic_pageid(driver_title)

                    driver_id = title_to_driver_id.get(driver_title)

                    # Try to find entry_driver_id for this season + driver + race round
                    entry_driver_id = db.get_entry_driver_id(
                        season_id=season_id,
                        driver_pageid=driver_pageid,
                        driver_title=driver_title,
                        round_order=round_order,
                    )

                    # Add warning if no match found
                    if not entry_driver_id:
                        log.warning(
                            "No entry_driver found for season_id=%d, driver='%s', round_order=%d - result will not be linked to team",
                            season_id, driver_title, round_order
                        )
                        entry_driver_id = db.get_entry_driver_id(
                            season_id=season_id,
                            driver_pageid=driver_pageid,
                            driver_title=driver_title,
                        )
                        if entry_driver_id:
                            log.warning(
                                "Taking entry_driver for whole season for driver='%s': entry_driver_id=%d",
                                driver_title, entry_driver_id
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
    p.add_argument("--no-enrichment", dest="enable_enrichment", action="store_false", default=True, help="Disable enrichment of drivers, teams, and tracks from Wikipedia (enrichment is enabled by default)")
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
    log.info("Enrichment: %s", "ON" if args.enable_enrichment else "OFF")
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
                enable_enrichment=args.enable_enrichment,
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
