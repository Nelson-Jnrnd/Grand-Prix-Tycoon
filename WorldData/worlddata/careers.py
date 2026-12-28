"""Compares every season with the career tables that other editors keep on the page of each driver. Nothing is copied from them."""
import re
import sqlite3
from collections import Counter, defaultdict

from . import registry
from .wikitext import tables

COLUMNS = {"races": "races", "starts": "races", "wins": "wins", "podiums": "podiums", "podium": "podiums", "poles": "poles", "flaps": "fastest_laps",
           "flap": "fastest_laps", "points": "points", "point": "points", "position": "position", "finalplacing": "position", "pos": "position",
           "series": "series", "championship": "series", "season": "season", "year": "season"}
CHECKED = ("races", "wins", "podiums", "poles", "fastest_laps", "points", "position")


def _plain_title(title):
    """'2017 FIA Formula 3 European Championship season' -> 'fia formula 3 european championship'"""
    title = re.sub(r"\b(?:19|20)\d\d(?:[–-]\d\d(?:\d\d)?)?\b", " ", title.lower().replace("three", "3"))
    return " ".join(re.sub(r"\bseason\b|\(.*?\)|[^\w. ]", " ", title).split())


def _season_names(cache):
    """Plain title -> championship, from every title that series.json knows and the pages they lead to."""
    names = {}
    for series, year in registry.seasons():
        for title in registry.titles(series, year):
            names[_plain_title(title)] = series["id"]
        page = registry.find_page(cache, series, year)
        if page:
            names[_plain_title(page["title"])] = series["id"]
        names[_plain_title(series["name"])] = series["id"]
    return names


def _number(text):
    m = re.match(r"\s*(\d+(?:[.,]\d+)?)", text.replace("½", ".5"))
    return float(m[1].replace(",", ".")) if m else None


def _year(text):
    m = re.match(r"\s*(\d{4})(?:\s*[–-]\s*(\d{2,4}))?", text)
    if not m:
        return None
    return int(m[1]) if not m[2] else int(m[1][:4 - len(m[2])] + m[2])


def read(text, names):
    """{(championship, year): {column: number}} of the career table of one driver page. A season told in two lines (two teams) is left out."""
    seen, out = Counter(), {}
    for table in tables(text):
        if not table.rows:
            continue
        columns = [COLUMNS.get(re.sub(r"[^a-z]", "", c.text.lower())) for c in table.rows[0]]
        if "series" not in columns or "wins" not in columns or "season" not in columns:
            continue
        for row in table.rows[1:]:
            cells = {name: cell for name, cell in zip(columns, row) if name}
            if not {"series", "season"} <= cells.keys():
                continue
            year = _year(cells["season"].text)
            labels = [link.target for link in cells["series"].links] + [cells["series"].text]
            series = next((names[p] for label in labels if (p := _plain_title(label)) in names), None)
            if series and year:
                seen[series, year] += 1
                out[series, year] = {c: _number(cells[c].text) for c in CHECKED if c in cells}
    return {k: v for k, v in out.items() if seen[k] == 1}


def pages(target):
    """The page of every driver, those with the most races first."""
    return [r[0] for r in sqlite3.connect(target).execute(
        "SELECT d.page FROM driver d LEFT JOIN result r ON r.driver_id = d.id WHERE d.page IS NOT NULL GROUP BY d.id ORDER BY count(*) DESC, d.id")]


def compare(target, cache):
    """[(series, season, driver, name, column, career table, database)] of the differences, and the number of values compared by series and column."""
    db = sqlite3.connect(target)
    names, finished = _season_names(cache), {r[0] for r in db.execute("SELECT id FROM season WHERE finished")}
    # The career table of a driver of a second class counts wins in that class, the database counts places among all the cars.
    second = {(s, d) for s, d in db.execute("SELECT season_id, driver_id FROM standing WHERE class > 1")}
    ours = defaultdict(dict)
    for driver, season, *values in db.execute("SELECT driver_id, season_id, starts, wins, podiums, poles, fastest_laps, points, position FROM career"):
        ours[driver][season] = dict(zip(CHECKED, values))
    compared, wrong, absent = Counter(), [], []
    for driver, name, title in db.execute("SELECT id, name, page FROM driver WHERE page IS NOT NULL ORDER BY id").fetchall():
        page = cache.get("page", title)
        if not page or page.get("missing"):
            continue
        for (series, year), told in read(page["text"], names).items():
            season = f"{series}-{year}"
            if (season, driver) in second or season not in finished or not told.get("races"):
                continue
            mine = ours[driver].get(season)
            if mine is None:
                absent.append((season, name))
                continue
            for column in CHECKED:
                a, b = told.get(column), mine[column]
                if a is None or b is None:
                    continue
                compared[series, column] += 1
                if a != b:
                    wrong.append((series, season, driver, name, column, a, b))
    return compared, wrong, absent


def report(target, cache):
    compared, wrong, absent = compare(target, cache)
    bad = Counter((w[0], w[4]) for w in wrong)
    lines = ["championship  " + "  ".join(f"{c:>12}" for c in CHECKED)]
    for series in sorted({s for s, _ in compared}):
        lines.append(f"{series:<12}  " + "  ".join(f"{compared[series, c] - bad[series, c]:>5}/{compared[series, c]:<6}" for c in CHECKED))
    total = sum(compared.values())
    lines.append(f"{total - len(wrong)} of {total} values agree; {len(absent)} seasons of a career table are not in the database")
    return "\n".join(lines)
