"""Measures a finished database: what is missing (coverage) and what looks wrong (problems, differences). Can be run again at any time.

Four tables are written beside the data:
  coverage    for each season and each thing expected of it, how many are there out of how many
  problem     gains the checks that need the whole database: ages, dates, places missing from a race
  difference  each value that the career table of a driver page gives otherwise
  compared    how many values were compared with those tables
"""
import sqlite3
from collections import Counter, defaultdict

from . import careers, registry

SCHEMA = """
DROP TABLE IF EXISTS coverage;
DROP TABLE IF EXISTS difference;
DROP TABLE IF EXISTS compared;
CREATE TABLE coverage (series_id TEXT NOT NULL REFERENCES series, year INTEGER NOT NULL, item TEXT NOT NULL, got INTEGER NOT NULL, expected INTEGER NOT NULL,
                       PRIMARY KEY (series_id, year, item)) WITHOUT ROWID;
CREATE TABLE difference (season_id TEXT NOT NULL REFERENCES season, driver_id INTEGER NOT NULL REFERENCES driver, what TEXT NOT NULL,
                         driver_page REAL NOT NULL, database REAL NOT NULL);
CREATE TABLE compared (what TEXT PRIMARY KEY, same INTEGER NOT NULL, total INTEGER NOT NULL);
"""
ITEMS = {"season": "season page", "standings": "final standings", "entries": "entry list", "results": "races with a winner", "places": "places filled in each race",
         "dates": "race dates", "circuits": "circuits", "teams": "results with a team", "countries": "countries of drivers", "births": "birth dates of drivers"}
# What a season needs before its results can be used. The rest makes it richer.
NEEDED = ("season", "standings", "entries", "results", "places")
OWN_KINDS = ("age", "date_order", "date_year", "missing_places")
AGES = (14, 82)


def coverage(db):
    """(series, year, item, got, expected) for every season that series.json expects."""
    found = {(s, y): (i, f) for i, s, y, f in db.execute("SELECT id, series_id, year, finished FROM season")}
    in_base = {r[0] for r in db.execute("SELECT id FROM series")}
    one = lambda sql, season: db.execute(sql, (season,)).fetchone()
    for series, year in registry.seasons():
        if series["id"] not in in_base:
            continue
        season, finished = found.get((series["id"], year), (None, 0))
        yield series["id"], year, "season", int(season is not None), 1
        if not season:
            continue
        races = db.execute("SELECT id, date, circuit_id FROM race WHERE season_id = ? AND NOT cancelled AND NOT exhibition", (season,)).fetchall()
        yield series["id"], year, "entries", int(one("SELECT count(*) FROM entry WHERE season_id = ?", season)[0] > 0), 1
        if finished:
            yield series["id"], year, "standings", int(one("SELECT count(*) FROM standing WHERE season_id = ?", season)[0] > 0), 1
            won = one("SELECT count(DISTINCT a.id) FROM race a JOIN result r ON r.race_id = a.id WHERE a.season_id = ? AND NOT a.cancelled AND NOT a.exhibition AND r.position = 1", season)[0]
            yield series["id"], year, "results", won, max(1, len(races))
            places, highest = one("SELECT total(n), total(top) FROM (SELECT count(DISTINCT position) n, max(position) top FROM race a JOIN result r ON r.race_id = a.id "
                                  "WHERE a.season_id = ? AND NOT a.cancelled AND NOT a.exhibition GROUP BY a.id)", season)
            yield series["id"], year, "places", int(places), int(highest)
        yield series["id"], year, "dates", sum(r[1] is not None for r in races), max(1, len(races))
        yield series["id"], year, "circuits", sum(r[2] is not None for r in races), max(1, len(races))
        teams, results = one("SELECT count(r.team_id), count(*) FROM result r JOIN race a ON a.id = r.race_id WHERE a.season_id = ?", season)
        if db.execute("SELECT 1 FROM entry WHERE season_id = ? AND team_id IS NOT NULL", (season,)).fetchone():     # some championships run all the cars themselves
            yield series["id"], year, "teams", teams, results
        countries, births, drivers = one("SELECT count(country), count(born), count(*) FROM driver WHERE id IN "
                                         "(SELECT driver_id FROM result r JOIN race a ON a.id = r.race_id WHERE a.season_id = ?1 UNION SELECT driver_id FROM standing WHERE season_id = ?1)", season)
        if drivers:
            yield series["id"], year, "countries", countries, drivers
            yield series["id"], year, "births", births, drivers


def wrong(db):
    """(season, severity, kind, detail) of what cannot be true, seen only once all the seasons stand side by side."""
    for season, name, age in db.execute("SELECT DISTINCT s.id, d.name, s.year - CAST(substr(d.born, 1, 4) AS INTEGER) AS age FROM result r JOIN race a ON a.id = r.race_id "
                                        "JOIN season s ON s.id = a.season_id JOIN driver d ON d.id = r.driver_id WHERE d.born IS NOT NULL AND age NOT BETWEEN ? AND ?", AGES):
        yield season, "error", "age", f"{name} would be {age}"
    for season, year, date in db.execute("SELECT s.id, s.year, a.date FROM race a JOIN season s ON s.id = a.season_id WHERE CAST(substr(a.date, 1, 4) AS INTEGER) NOT BETWEEN s.year - 1 AND s.year + 1"):
        yield season, "error", "date_year", f"a race of {year} dated {date}"
    before = {}
    for season, number, date in db.execute("SELECT season_id, round, date FROM race WHERE date IS NOT NULL AND NOT exhibition ORDER BY season_id, sequence"):
        if season in before and date < before[season][1]:
            yield season, "warning", "date_order", f"round {number} on {date}, after round {before[season][0]} on {before[season][1]}"
        before[season] = (number, date)
    for season, number, code, session, n, top in db.execute(
            "SELECT a.season_id, a.round, a.code, coalesce(a.session, ''), count(DISTINCT r.position) n, max(r.position) top FROM race a JOIN result r ON r.race_id = a.id "
            "WHERE NOT a.cancelled GROUP BY a.id HAVING top - n >= 3"):
        yield season, "warning", "missing_places", f"round {number} {code} {session}".strip() + f": {top - n} of {top} places have no driver"


def run(target, cache):
    """Writes the four tables and returns the report."""
    db = sqlite3.connect(target)
    db.executescript(SCHEMA)
    db.executemany("INSERT INTO coverage VALUES (?,?,?,?,?)", list(coverage(db)))
    db.execute(f"DELETE FROM problem WHERE kind IN ({','.join('?' * len(OWN_KINDS))})", OWN_KINDS)
    db.executemany("INSERT INTO problem VALUES (?,?,?,?)", list(wrong(db)))
    compared, differences, _ = careers.compare(target, cache)
    db.executemany("INSERT INTO difference VALUES (?,?,?,?,?)", [(season, driver, what, theirs, ours) for _, season, driver, _, what, theirs, ours in differences])
    bad, total = Counter(d[4] for d in differences), Counter()
    for (_, what), n in compared.items():
        total[what] += n
    db.executemany("INSERT INTO compared VALUES (?,?,?)", [(w, total[w] - bad[w], total[w]) for w in careers.CHECKED if total[w]])
    db.commit()
    return report(db)


def usable(db):
    """Season -> True when everything needed is there: at least 95 % of it, since a place or two is often unknown even to the organisers."""
    out = defaultdict(lambda: True)
    for series, year, item, got, expected in db.execute("SELECT * FROM coverage"):
        out[series, year] &= item not in NEEDED or expected == 0 or got >= 0.95 * expected
    return out


def report(db):
    percent = lambda got, expected: f"{100 * got / expected:.1f} %" if expected else "nothing to compare"
    lines = ["# Audit of the database", "", "## What is there", "", "| Item | There | Expected | Share |", "| --- | --- | --- | --- |"]
    totals = {i: (g, e) for i, g, e in db.execute("SELECT item, sum(got), sum(expected) FROM coverage GROUP BY item")}
    lines += [f"| {name} | {totals[i][0]:,} | {totals[i][1]:,} | {percent(*totals[i])} |" for i, name in ITEMS.items() if i in totals]
    ready = usable(db)
    lines += ["", f"{sum(ready.values())} of {len(ready)} seasons have all they need: {', '.join(ITEMS[i] for i in NEEDED)}.", "", "## Seasons that lack something needed", ""]
    lacking = defaultdict(list)
    for series, year, item, got, expected in db.execute("SELECT * FROM coverage ORDER BY series_id, year"):
        if item in NEEDED and expected and got < 0.95 * expected:
            lacking[series, item].append(str(year))
    names = dict(db.execute("SELECT id, name FROM series"))
    lines += [f"- {names[s]}, {ITEMS[i]}: {', '.join(years)}" for (s, i), years in sorted(lacking.items())]
    lines += ["", "## What looks wrong", "", "| Check | Severity | Times | Seasons |", "| --- | --- | --- | --- |"]
    lines += [f"| {k} | {s} | {n} | {m} |" for k, s, n, m in db.execute("SELECT kind, severity, count(*), count(DISTINCT season_id) FROM problem WHERE severity <> 'info' GROUP BY 1, 2 ORDER BY 2, 3 DESC")]
    lines += ["", "## Compared with the career tables of driver pages", "", "| Value | Same | Compared | Share |", "| --- | --- | --- | --- |"]
    lines += [f"| {what} | {same:,} | {total:,} | {percent(same, total)} |" for what, same, total in db.execute("SELECT * FROM compared ORDER BY rowid")]
    return "\n".join(lines) + "\n"
