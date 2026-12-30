"""Reads the career tables that other editors keep on the page of each driver.

A season that the database has from its own page is compared with them, never corrected from them. A season that it has not,
such as one of GT or endurance racing, goes to the table `elsewhere`, apart from the results."""
import re
import sqlite3
from collections import Counter, defaultdict

from . import registry
from .season import _people
from .wikitext import tables

COLUMNS = {"races": "races", "starts": "races", "wins": "wins", "podiums": "podiums", "podium": "podiums", "poles": "poles", "flaps": "fastest_laps",
           "flap": "fastest_laps", "points": "points", "point": "points", "position": "position", "finalplacing": "position", "pos": "position",
           "series": "series", "championship": "series", "season": "season", "year": "season", "team": "team", "entrant": "team", "teams": "team"}
CHECKED = ("races", "wins", "podiums", "poles", "fastest_laps", "points", "position")


def _plain_title(title):
    """'2017 FIA Formula 3 European Championship season' -> 'fia formula 3 european championship'"""
    title = re.sub(r"\b(?:19|20)\d\d(?:[–-]\d\d(?:\d\d)?)?\b", " ", title.lower().replace("three", "3"))
    return " ".join(re.sub(r"\bseason\b|\(.*?\)|[^\w. ]", " ", title).split())


def season_names(cache):
    """Plain title -> {year: championship}, from every title that series.json knows and the pages they lead to.
    Two championships can share a title once its year is gone, as the two Eurocups of Formula Renault."""
    names = defaultdict(dict)
    for series, year in registry.seasons():
        for title in registry.titles(series, year):
            names[_plain_title(title)][year] = series["id"]
        page = registry.find_page(cache, series, year)
        if page:
            names[_plain_title(page["title"])][year] = series["id"]
        names[_plain_title(series["name"])].setdefault(year, series["id"])
    return names


def _number(text):
    m = re.match(r"\s*(\d+(?:[.,]\d+)?)", text.replace("½", ".5"))
    return float(m[1].replace(",", ".")) if m else None


def _year(text):
    m = re.match(r"\s*(\d{4})(?:\s*[–-]\s*(\d{2,4}))?", text)
    if not m:
        return None
    return int(m[1]) if not m[2] else int(m[1][:4 - len(m[2])] + m[2])


def _championship(cell, year, names):
    """The championship of a line: one held that year under this title, or else the only one that ever had it."""
    for label in [link.target for link in cell.links] + [cell.text]:
        years = names.get(_plain_title(label), {})
        if year in years:
            return years[year]
        if len(set(years.values())) == 1:
            return next(iter(years.values()))
    return None


def _lines(text):
    """(year, cells by column) of every line of the career tables."""
    for table in tables(text):
        if not table.rows:
            continue
        columns = [COLUMNS.get(re.sub(r"[^a-z]", "", c.text.lower())) for c in table.rows[0]]
        if "series" not in columns or "wins" not in columns or "season" not in columns:
            continue
        for row in table.rows[1:]:
            cells = {name: cell for name, cell in zip(columns, row) if name}
            year = _year(cells["season"].text) if {"series", "season"} <= cells.keys() else None
            if year:
                yield year, cells


def read(text, names):
    """{(championship, year): {column: number}} of the career table of one driver page. A season told in two lines (two teams) is left out."""
    seen, out = Counter(), {}
    for year, cells in _lines(text):
        series = _championship(cells["series"], year, names)
        if series:
            seen[series, year] += 1
            out[series, year] = {c: _number(cells[c].text) for c in CHECKED if c in cells}
    return {k: v for k, v in out.items() if seen[k] == 1}


def elsewhere(text, names, held, last_year):
    """(year, championship or None, name of the championship, team, {column: number}) of the seasons that the database has not from their own page."""
    told = {}
    for year, cells in _lines(text):
        name, series = re.sub(r"\s*\[[^\]]*\]|[†‡*]", "", cells["series"].text).strip(), _championship(cells["series"], year, names)
        numbers = {c: _number(cells[c].text) for c in CHECKED if c in cells}
        # A line without a race is a reserve or test role, or a season to come.
        if not name or year > last_year or f"{series}-{year}" in held or not numbers.get("races"):
            continue
        team = cells["team"].text.strip() if "team" in cells else ""
        told.setdefault((year, name, team), (year, series, name, team or None, numbers))
    return list(told.values())


NOT_HELD = re.compile(r"not (?:held|contested|run|awarded)|cancell?ed|season not|no (?:championship|season)", re.I)


def champions(text, part="", title=""):
    """({year: [(place, driver as a person, team)]}, years without a season) of the list of champions on the page of a championship.
    `part` is a regular expression for the heading or the name beside the season, for a page about several championships."""
    first = re.compile(r"(?:drivers?'? ?)?champions?$|(?:champion )?drivers?$|(?:series )?winner$|series winner|international class", re.I)
    found, idle = {}, set()
    for table in tables(text):
        if len(table.rows) < 2 or re.search(r"rookie|team|constructor|cup$|macau", table.heading, re.I):
            continue
        head = [c.text.strip() for c in table.rows[0]]
        if not head or not re.match(r"season|year", head[0], re.I):
            continue
        at = next((i for i, h in enumerate(head) if i and first.match(h)), 1 if len(head) > 1 and re.search(r"championship$", head[1], re.I) else None)
        if at is None:
            continue
        named = next((i for i, h in enumerate(head) if i != at and re.fullmatch(r"series name|championship", h, re.I)), None)
        if named is None and not re.search(part, title + " " + " ".join(table.path), re.I):
            continue
        columns = [(1, at), *((n, i) for n, name in ((2, r"second|runner"), (3, r"third")) for i, h in enumerate(head) if re.match(name, h, re.I))]
        team = next((i for i, h in enumerate(head) if re.fullmatch(r"team", h, re.I)), None)
        rows = [r for r in table.rows[1:] if named is None or named < len(r) and re.search(part, r[named].text, re.I)]
        # 2015–16 and 2016 can both be in the list: the plain year has its own season.
        for row in sorted(rows, key=lambda r: bool(re.search(r"\d[–-]\d", r[0].text))):
            year = _year(row[0].text)
            year = year and year - (year in found and year - 1 not in found and bool(re.search(r"\d[–-]\d", row[0].text)))
            if not year or at >= len(row) or re.search(r"\((?!W\))", row[0].text) or year in found:
                continue
            if NOT_HELD.search(row[at].text):
                idle.add(year)
                continue
            people = [(place, _people(row[i])[0], row[team].text if team is not None and team < len(row) and place == 1 else None)
                      for place, i in columns if i < len(row) and _people(row[i])]
            if people:
                found[year] = people
    return found, idle


def champions_of(cache, series):
    where = series.get("champions")
    title, part = (where, "") if isinstance(where, str) or not where else where
    page = cache.get("page", title) if title else None
    return champions(page["text"], part, page["title"]) if page and not page.get("missing") else ({}, set())


def pages(target):
    """The page of every driver, those with the most races first."""
    return [r[0] for r in sqlite3.connect(target).execute(
        "SELECT d.page FROM driver d LEFT JOIN result r ON r.driver_id = d.id WHERE d.page IS NOT NULL GROUP BY d.id ORDER BY count(*) DESC, d.id")]


def compare(target, cache):
    """[(series, season, driver, name, column, career table, database)] of the differences, and the number of values compared by series and column."""
    db = sqlite3.connect(target)
    names, finished = season_names(cache), {r[0] for r in db.execute("SELECT id FROM season WHERE finished")}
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
