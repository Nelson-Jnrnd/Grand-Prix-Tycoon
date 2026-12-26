"""Joins every season into one SQLite file: one identity per driver, team and circuit, with the source of each season."""
import json
import re
import sqlite3
from collections import Counter, defaultdict
from pathlib import Path

from . import countries, earlier, registry, season as seasons, wiki
from .checks import STARTED, cancelled, check
from .season import key

SCHEMA = """
CREATE TABLE series  (id TEXT PRIMARY KEY, name TEXT NOT NULL, tier INTEGER NOT NULL, region TEXT NOT NULL);
CREATE TABLE season  (id TEXT PRIMARY KEY, series_id TEXT NOT NULL REFERENCES series, year INTEGER NOT NULL, finished INTEGER NOT NULL,
                      page TEXT NOT NULL, revision INTEGER NOT NULL, revised_at TEXT NOT NULL, UNIQUE (series_id, year));
CREATE TABLE driver  (id INTEGER PRIMARY KEY, name TEXT NOT NULL, page TEXT, wikidata TEXT UNIQUE, country TEXT, born TEXT,
                      born_from TEXT);
CREATE TABLE team    (id INTEGER PRIMARY KEY, name TEXT NOT NULL, page TEXT, wikidata TEXT UNIQUE, country TEXT);
CREATE TABLE circuit (id INTEGER PRIMARY KEY, name TEXT NOT NULL, page TEXT, wikidata TEXT UNIQUE, country TEXT, latitude REAL, longitude REAL);
CREATE TABLE entry   (id INTEGER PRIMARY KEY, season_id TEXT NOT NULL REFERENCES season, driver_id INTEGER NOT NULL REFERENCES driver,
                      team_id INTEGER REFERENCES team, entered_as TEXT, number TEXT, rounds TEXT);
CREATE TABLE race    (id INTEGER PRIMARY KEY, season_id TEXT NOT NULL REFERENCES season, sequence INTEGER NOT NULL, round INTEGER NOT NULL,
                      code TEXT NOT NULL, session TEXT, circuit_id INTEGER REFERENCES circuit, date TEXT, date_exact INTEGER NOT NULL, cancelled INTEGER NOT NULL,
                      UNIQUE (season_id, sequence));
CREATE TABLE result  (race_id INTEGER NOT NULL REFERENCES race, driver_id INTEGER NOT NULL REFERENCES driver, team_id INTEGER REFERENCES team,
                      position INTEGER, status TEXT NOT NULL, pole INTEGER NOT NULL, fastest_lap INTEGER NOT NULL, PRIMARY KEY (race_id, driver_id)) WITHOUT ROWID;
CREATE TABLE standing (season_id TEXT NOT NULL REFERENCES season, driver_id INTEGER NOT NULL REFERENCES driver, class INTEGER NOT NULL,
                      position INTEGER, points REAL, PRIMARY KEY (season_id, driver_id)) WITHOUT ROWID;
CREATE TABLE problem (season_id TEXT NOT NULL, severity TEXT NOT NULL, kind TEXT NOT NULL, detail TEXT NOT NULL);
CREATE INDEX result_driver ON result (driver_id);
CREATE INDEX entry_driver ON entry (driver_id);
CREATE VIEW career AS
  SELECT r.driver_id, s.id AS season_id, s.series_id, e.tier, s.year,
         SUM(r.status IN ('finished', 'Ret', 'DSQ', 'NC')) AS starts, SUM(r.position = 1) AS wins, SUM(r.position <= 3) AS podiums,
         SUM(r.pole) AS poles, SUM(r.fastest_lap) AS fastest_laps, SUM(r.status = 'Ret') AS retirements, t.position, t.points
  FROM result r JOIN race a ON a.id = r.race_id JOIN season s ON s.id = a.season_id JOIN series e ON e.id = s.series_id
       LEFT JOIN standing t ON t.season_id = s.id AND t.driver_id = r.driver_id
  WHERE NOT a.cancelled GROUP BY r.driver_id, s.id;
"""


def load_seasons(cache, only=None, log=print):
    """Parses every cached season. Yields (series, year, page, parsed)."""
    for series, year in registry.seasons(only):
        page = registry.find_page(cache, series, year)
        if page is None:
            log(f"{series['id']} {year}: no page")
            continue
        shown = {c: cache.get("call", c) for c in seasons.data_calls(page["text"])}
        yield series, year, page, seasons.parse(page["text"], year, {c: t for c, t in shown.items() if t is not None})


def link_titles(cache, only=None):
    """Every page named in the seasons. Drivers come first, the top championships and recent years before the rest: a stopped fetch is still useful."""
    rank = {}
    for series, year, _, parsed in load_seasons(cache, only, log=lambda line: None):
        weight = (series["tier"], -year)
        for group, titles in enumerate(({x["page"] for x in parsed["entries"] + parsed["standings"]}, {c["circuit_page"] for c in parsed["calendar"]},
                                        {x["team_page"] for x in parsed["entries"]})):
            for title in titles - {None}:
                rank[title] = min(rank.get(title, (9,)), (group, *weight))
    # What the first scraper already knew can wait.
    return sorted(rank, key=lambda t: (earlier.subject(t) is not None, rank[t], t))


class People:
    """Gives one identity to every spelling of a driver."""

    def __init__(self, cache):
        self.cache = cache
        self.subjects = {}
        self.found = {}                       # identity -> facts gathered along the way
        self.by_name = defaultdict(set)       # name key -> linked identities

    def subject(self, title):
        """What Wikidata says of a page, or what the first scraper had read of it, or only its title."""
        if not title:
            return {}
        if title not in self.subjects:
            leads = self.cache.get("leads", title)
            end = leads["page"] if leads else title
            self.subjects[title] = self.cache.get("subject", title) or end and (self.cache.get("subject", end) or earlier.subject(end)) \
                or {"item": None, "page": end or title, "claims": {}, "unread": True}
        return self.subjects[title]

    def linked(self, person):
        subject = self.subject(person["page"])
        human = any(v.get("id") == "Q5" for v in subject.get("claims", {}).get("P31", []))
        if subject.get("item") and human:
            return ("item", subject["item"])
        # Not read yet: trust a link that carries the driver's own name.
        if subject.get("unread") and set(key(person["name"]).split()) & set(key(subject["page"]).split()):
            return ("page", subject["page"])
        return None

    def learn(self, person, year):
        identity = self.linked(person)
        if identity:
            self.by_name[key(person["name"])].add(identity)
            self.by_name[key(self.subject(person["page"])["page"].split(" (")[0])].add(identity)
            self.note(identity, person, year)

    def note(self, identity, person, year):
        facts = self.found.setdefault(identity, {"names": Counter(), "flags": Counter(), "years": set(), "subject": None})
        facts["names"][person["name"]] += 1
        facts["flags"][countries.code(person["flag"])] += 1
        facts["years"].add(year)
        if identity[0] != "name":
            facts["subject"] = self.subject(person["page"])

    def identify(self, person, year):
        identity = self.linked(person)
        if identity:
            return identity
        # No page of their own: the same name, flag and period as one known driver is that driver.
        flag = countries.code(person["flag"])
        same = [i for i in self.by_name.get(key(person["name"]), ()) if self.found[i]["flags"].get(flag) or flag is None
                if min(abs(year - y) for y in self.found[i]["years"]) <= 6]
        if len(same) == 1:
            return same[0]
        identity = ("name", f"{key(person['name'])}|{flag}" if flag else key(person["name"]))
        self.note(identity, person, year)
        return identity


def _born(subject):
    for value in subject.get("claims", {}).get("P569", []):
        if value["precision"] >= 11:
            return value["time"][1:11]
    return None


def _top(counter):
    return next((k for k, _ in counter.most_common() if k), None)


def build(cache, target, only=None, this_year=None, log=print):
    parsed = list(load_seasons(cache, only, log))
    people = People(cache)
    for _, year, _, data in parsed:
        for person in data["entries"] + data["standings"]:
            people.learn(person, year)
    # Drivers first, so that the order of identities depends on nothing but the data.
    target = Path(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.unlink(missing_ok=True)
    db = sqlite3.connect(target)
    db.executescript(SCHEMA)
    ids = {"driver": {}, "team": {}, "circuit": {}}
    team_names, team_flags, seen_names = defaultdict(Counter), defaultdict(Counter), {}

    def number(kind, identity):
        return ids[kind].setdefault(identity, len(ids[kind]) + 1)

    def place(kind, title, name):
        subject = people.subject(title)
        if subject.get("item"):
            seen_names[kind, ("item", subject["item"])] = subject
            return ("item", subject["item"])
        return ("name", key(name))

    for series in registry.load():
        if only is None or series["id"] in only:
            db.execute("INSERT INTO series VALUES (?,?,?,?)", (series["id"], series["name"], series["tier"], series["region"]))
    race_id = 0
    for series, year, page, data in parsed:
        season_id = f"{series['id']}-{year}"
        finished = this_year is None or year < this_year or bool(data["standings"]) and _all_run(data)
        db.execute("INSERT INTO season VALUES (?,?,?,?,?,?,?)", (season_id, series["id"], year, finished, page["title"], page["revid"], page["timestamp"]))
        db.executemany("INSERT INTO problem VALUES (?,?,?,?)", [(season_id, *p) for p in check(data, finished)])
        drives = defaultdict(list)
        for entry in data["entries"]:
            driver = number("driver", people.identify(entry, year))
            team = None
            if entry["team"]:
                name = entry["constructor"] or entry["team"]
                identity = place("team", entry["team_page"], name)
                team = number("team", identity)
                team_names[identity][name] += 1
                team_flags[identity][countries.code(entry["team_flag"])] += 1
            drives[driver].append((entry["rounds"], team))
            db.execute("INSERT INTO entry VALUES (NULL,?,?,?,?,?,?)", (season_id, driver, team, entry["team"] or None, entry["number"],
                                                                     ",".join(map(str, entry["rounds"])) if entry["rounds"] else None))
        outcomes = defaultdict(list)
        for result in data["results"]:
            outcomes[result["column"]].append(result)
        where = _where(data)
        for sequence, race in enumerate(data["races"], 1):
            race_id += 1
            spot = where.get(sequence)
            circuit = None
            if spot and spot["circuit"]:
                identity = place("circuit", spot["circuit_page"], spot["circuit"])
                circuit = number("circuit", identity)
                seen_names.setdefault(("name", "circuit", identity), (spot["circuit"], spot["flag"]))
            db.execute("INSERT INTO race VALUES (?,?,?,?,?,?,?,?,?,?)", (race_id, season_id, sequence, race["round"], race["code"], race["session"] or None,
                                                                     circuit, spot["date"] if spot else None, bool(spot and spot["exact"]), cancelled(outcomes[race["column"]])))
            for result in outcomes[race["column"]]:
                driver = number("driver", people.identify(result, year))
                teams = {t for rounds, t in drives[driver] if rounds is None or race["round"] in rounds} or {t for _, t in drives[driver]}
                db.execute("INSERT OR IGNORE INTO result VALUES (?,?,?,?,?,?,?)", (race_id, driver, teams.pop() if len(teams) == 1 else None, result["position"],
                                                                                 result["status"], result["pole"], result["fastest_lap"]))
        for line in data["standings"]:
            db.execute("INSERT OR IGNORE INTO standing VALUES (?,?,?,?,?)", (season_id, number("driver", people.identify(line, year)), line["class"], line["position"], line["points"]))
    for identity, driver in ids["driver"].items():
        facts = people.found[identity]
        subject = facts["subject"] or {}
        name = re.sub(r" \(.*\)$", "", subject["page"]) if subject.get("page") else _top(facts["names"])
        db.execute("INSERT INTO driver VALUES (?,?,?,?,?,?,?)", (driver, name, subject.get("page"), subject.get("item"), _top(facts["flags"]), _born(subject),
                                                                     ("first scraper" if subject.get("earlier") else "wikidata") if _born(subject) else None))
    for identity, team in ids["team"].items():
        subject = seen_names.get(("team", identity), {})
        db.execute("INSERT INTO team VALUES (?,?,?,?,?)", (team, _top(team_names[identity]), subject.get("page"), subject.get("item"), _top(team_flags[identity])))
    for identity, circuit in ids["circuit"].items():
        subject = seen_names.get(("circuit", identity), {})
        name, flag = seen_names["name", "circuit", identity]
        spot = next(iter(subject.get("claims", {}).get("P625", [])), {})
        db.execute("INSERT INTO circuit VALUES (?,?,?,?,?,?,?)", (circuit, subject.get("page") or name, subject.get("page"), subject.get("item"),
                                                                countries.code(flag), spot.get("latitude"), spot.get("longitude")))
    db.commit()
    db.execute("VACUUM")
    db.close()
    return target


def _all_run(data):
    ran = {r["column"] for r in data["results"]}
    return all(r["column"] in ran for r in data["races"])


def _where(data):
    """Race sequence -> circuit and date. Calendars list either every race or every round."""
    races, calendar, out = data["races"], data["calendar"], {}
    if len(calendar) == len(races):
        for i, line in enumerate(calendar, 1):
            out[i] = {**line, "date": line["dates"][0] if line["dates"] else None, "exact": len(line["dates"]) == 1}
        return out
    rounds = {line["round"]: line for line in calendar}
    if len(rounds) != len(calendar) or max(rounds, default=0) != max((r["round"] for r in races), default=0):
        return out
    size = Counter(r["round"] for r in races)
    turn = Counter()
    for i, race in enumerate(races, 1):
        line = rounds.get(race["round"])
        if line:
            days = line["dates"]
            races_left = size[race["round"]] - turn[race["round"]]
            exact = len(days) == size[race["round"]] or len(days) == 1
            # Three races in two days: the last race is on the last day, the others are dated to the first.
            day = days[turn[race["round"]]] if len(days) == size[race["round"]] else (days[-1] if races_left == 1 else days[0]) if days else None
            out[i] = {**line, "date": day, "exact": exact and bool(days)}
        turn[race["round"]] += 1
    return out


def report(target):
    db = sqlite3.connect(target)
    one = lambda sql: db.execute(sql).fetchone()
    lines = [f"{table}: {one(f'SELECT count(*) FROM {table}')[0]}" for table in ("season", "driver", "team", "circuit", "race", "entry", "result", "standing")]
    lines.append("drivers with a birth date: %d, with a country: %d" % one("SELECT count(born), count(country) FROM driver"))
    lines.append("races with a date: %d, with a circuit: %d" % one("SELECT count(date), count(circuit_id) FROM race"))
    lines.append("results with a team: %d" % one("SELECT count(team_id) FROM result"))
    for severity, kind, count, where in db.execute("SELECT severity, kind, count(*), count(DISTINCT season_id) FROM problem GROUP BY 1, 2 ORDER BY 1, 3 DESC"):
        lines.append(f"{severity} {kind}: {count} in {where} seasons")
    if countries.unknown:
        lines.append("flags not known: " + ", ".join(sorted(countries.unknown)))
    return "\n".join(lines)
