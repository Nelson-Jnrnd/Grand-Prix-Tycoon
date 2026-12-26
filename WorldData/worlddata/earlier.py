"""Wikidata items and birth dates that the first scraper had already read.

They fill in for drivers whose Wikidata item has not been read yet. On the 344 drivers known both ways, every item was the same
and 329 birth dates were: the others were corrected on Wikidata since, or the first scraper misread them.
"""
import sqlite3
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FILES = (ROOT / "GrandPrixTycoon/GrandPrixTycoon.App/Resources/Raw/data/fia_drivers.sqlite", ROOT / "fia_drivers.sqlite")
_known = None


def subject(title):
    global _known
    if _known is None:
        _known = {}
        for path in filter(Path.exists, FILES):
            db = sqlite3.connect(f"file:{path}?mode=ro&immutable=1", uri=True)
            for page, item, born in db.execute("SELECT title, qid, birth_date FROM drivers WHERE pageid > 0 AND qid IS NOT NULL"):
                if page not in _known or born and "P569" not in _known[page]["claims"]:
                    dates = [{"time": f"+{born}T00:00:00Z", "precision": 11}] if born else []
                    _known[page] = {"item": item, "page": page, "claims": {"P31": [{"id": "Q5"}], **({"P569": dates} if dates else {})}, "earlier": True}
            db.close()
    return _known.get(title)
