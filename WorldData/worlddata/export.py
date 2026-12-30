"""Writes the files that the explorer page reads: a light index first, then one file per championship, read only when it is opened."""
import json
import sqlite3
from collections import defaultdict
from pathlib import Path


def _write(folder, name, records):
    """A JSON array with one record per line."""
    lines = ",\n".join(json.dumps(r, ensure_ascii=False, separators=(",", ":")) for r in records)
    (folder / f"{name}.json").write_text(f"[\n{lines}\n]\n", encoding="utf-8")


def _number(value):
    return int(value) if isinstance(value, float) and value.is_integer() else value


def run(target, folder):
    db = sqlite3.connect(target)
    if not db.execute("SELECT 1 FROM sqlite_master WHERE name = 'coverage'").fetchone():
        raise SystemExit("run audit first: the explorer shows its results")
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("*.json"):
        old.unlink()
    rows = lambda sql, *args: db.execute(sql, args).fetchall()

    def grouped(sql):
        out = defaultdict(list)
        for key, *rest in db.execute(sql):
            out[key].append([_number(v) for v in rest])
        return out

    _write(folder, "series", [dict(zip(("id", "name", "tier", "region"), r)) for r in rows("SELECT id, name, tier, region FROM series")])

    covered = defaultdict(dict)
    for series, year, item, got, expected in rows("SELECT * FROM coverage"):
        covered[series, year][item] = [got, expected]
    held = {(r[0], r[1]): r[2:] for r in rows("SELECT series_id, year, finished, page, revision, (SELECT count(*) FROM race WHERE season_id = s.id), "
                                             "(SELECT count(*) FROM problem WHERE season_id = s.id AND severity = 'error'), "
                                             "(SELECT count(*) FROM problem WHERE season_id = s.id AND severity = 'warning') FROM season s")}
    seasons = []
    for (series, year), items in covered.items():
        record = {"series": series, "year": year, "items": items}
        if (series, year) in held:
            record.update(zip(("finished", "page", "revision", "races", "errors", "warnings"), held[series, year]))
        seasons.append(record)
    _write(folder, "seasons", seasons)

    _write(folder, "drivers", [[*r] for r in rows(
        "SELECT d.id, d.name, d.country, d.born, d.page, total(c.starts), total(c.wins), min(c.year), max(c.year) FROM driver d LEFT JOIN career c ON c.driver_id = d.id "
        "GROUP BY d.id ORDER BY d.id")])
    _write(folder, "teams", [[*r] for r in rows("SELECT id, name, country, page FROM team ORDER BY id")])
    _write(folder, "circuits", [[*r] for r in rows("SELECT id, name, country, page FROM circuit ORDER BY id")])
    # One line per driver and season, with the team of most of the races.
    teams = {}
    for driver, season, team, _ in rows("SELECT r.driver_id, a.season_id, r.team_id, count(*) n FROM result r JOIN race a ON a.id = r.race_id WHERE r.team_id IS NOT NULL GROUP BY 1, 2, 3 ORDER BY n"):
        teams[driver, season] = team
    seen, careers = set(), []
    for driver, season, starts, wins, podiums, poles, place, points in rows("SELECT driver_id, season_id, starts, wins, podiums, poles, position, points FROM career"):
        seen.add((driver, season))
        careers.append([driver, season, teams.get((driver, season)), starts, wins, podiums, poles, place, _number(points)])
    for driver, season, place, points in rows("SELECT driver_id, season_id, position, points FROM standing"):
        if (driver, season) not in seen:                                # seasons that give points but no result for each race
            careers.append([driver, season, None, None, None, None, None, place, _number(points)])
    _write(folder, "careers", careers)

    _write(folder, "elsewhere", [[*map(_number, r)] for r in rows("SELECT driver_id, year, series_id, series, team, starts, wins, podiums, poles, position, points FROM elsewhere ORDER BY driver_id, year DESC")])

    _write(folder, "compared", [[*r] for r in rows("SELECT what, same, total FROM compared ORDER BY rowid")])
    entries = grouped("SELECT season_id, driver_id, team_id, entered_as, number, rounds FROM entry ORDER BY id")
    standings = grouped("SELECT season_id, driver_id, position, points, class FROM standing ORDER BY class, position IS NULL, position, points DESC")
    problems = grouped("SELECT season_id, severity, kind, detail FROM problem WHERE severity <> 'info' ORDER BY severity, kind")
    differences = grouped("SELECT season_id, driver_id, what, driver_page, database FROM difference")
    races, results = defaultdict(list), defaultdict(lambda: defaultdict(dict))
    column = {}
    for race, season, *rest in rows("SELECT id, season_id, round, code, session, circuit_id, date, cancelled, exhibition FROM race ORDER BY season_id, sequence"):
        column[race] = len(races[season])
        races[season].append(rest)
    for race, season, driver, place, status, pole, fastest in rows(
            "SELECT r.race_id, a.season_id, r.driver_id, r.position, r.status, r.pole, r.fastest_lap FROM result r JOIN race a ON a.id = r.race_id"):
        results[season][driver][column[race]] = f"{place or status}{'*' if place and status != 'finished' else ''}{'p' if pole else ''}{'f' if fastest else ''}"
    for (series,) in rows("SELECT id FROM series"):
        _write(folder, f"series-{series}", [
            {"season": season, "standings": standings[season], "races": races[season], "entries": entries[season], "problems": problems[season],
             "differences": differences[season], "results": [[d, [line.get(i, "") for i in range(len(races[season]))]] for d, line in results[season].items()]}
            for (season,) in rows("SELECT id FROM season WHERE series_id = ? ORDER BY year", series)])
    return f"{len(list(folder.glob('*.json')))} files, {sum(f.stat().st_size for f in folder.glob('*.json')) / 1e6:.1f} MB in {folder}"
