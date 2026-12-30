"""Which seasons exist, and under which page titles they may be found."""
import json
import re
from pathlib import Path

# Wikipedia tells the small Formula Renault championships of a year on one page, one section each.
SHARED = "{y} Formula Renault seasons"
ROOT = Path(__file__).resolve().parent.parent


def load():
    return json.loads((ROOT / "series.json").read_text(encoding="utf-8"))["series"]


def titles(series, year):
    split = f"{year - 1}–{year % 100:02d}"
    own = [series["pages"][str(year)]] if str(year) in series.get("pages", {}) else []
    return own + [t.replace("{y-}", split).replace("{y}", str(year)) for t in series["titles"] + ([SHARED] if "section" in series else [])]


def seasons(only=None):
    for series in load():
        if only is None or series["id"] in only:
            for year in range(series["from"], series["to"] + 1):
                if year not in series.get("not_held", []):
                    yield series, year


def find_page(cache, series, year):
    """The first title that leads to a page about this very season. A page that `pages` names is taken as it is."""
    own = cache.get("page", series.get("pages", {}).get(str(year), ""))
    if own and not own.get("missing"):
        return own
    for title in titles(series, year):
        page = cache.get("page", title)
        if page and not page.get("missing") and page["title"] != SHARED.format(y=year) and (str(year) in page["title"] or f"–{year % 100:02d}" in page["title"]):
            return page
    return _section(cache, series["section"], year) if "section" in series else None


def _section(cache, wanted, year):
    """The shared page of a year, cut down to the section whose heading has the words in `wanted` (a regular expression)."""
    page = cache.get("page", SHARED.format(y=year))
    if not page or page.get("missing") or str(year) not in page["title"]:
        return None
    parts = re.split(r"^(={2,6}[^=\n].*?)=+[ \t]*$", page["text"], flags=re.M)
    for heading, text in zip(parts[1::2], parts[2::2]):
        if re.search(wanted, heading, re.I) and not re.search(r"winter|club class", heading, re.I) and re.search(r"\bpos\b", text, re.I):
            return {**page, "text": text}
    return None
