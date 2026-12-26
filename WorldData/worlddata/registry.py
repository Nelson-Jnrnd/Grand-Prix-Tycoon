"""Which seasons exist, and under which page titles they may be found."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def load():
    return json.loads((ROOT / "series.json").read_text(encoding="utf-8"))["series"]


def titles(series, year):
    split = f"{year - 1}–{year % 100:02d}"
    return [t.replace("{y-}", split).replace("{y}", str(year)) for t in series["titles"]]


def seasons(only=None):
    for series in load():
        if only is None or series["id"] in only:
            for year in range(series["from"], series["to"] + 1):
                if year not in series.get("not_held", []):
                    yield series, year


def find_page(cache, series, year):
    """The first title that leads to a page about this very season."""
    for title in titles(series, year):
        page = cache.get("page", title)
        if page and not page.get("missing") and (str(year) in page["title"] or f"–{year % 100:02d}" in page["title"]):
            return page
    return None
