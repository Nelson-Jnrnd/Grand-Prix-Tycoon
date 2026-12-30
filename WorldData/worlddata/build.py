"""Joins every season into one SQLite file: one identity per driver, team and circuit, with the source of each season."""
import json
import re
import sqlite3
from collections import Counter, defaultdict
from concurrent.futures import ProcessPoolExecutor
from datetime import date
from difflib import SequenceMatcher
from pathlib import Path

from . import careers, countries, earlier, registry, season as seasons, wiki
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
                      exhibition INTEGER NOT NULL, UNIQUE (season_id, sequence));
CREATE TABLE result  (race_id INTEGER NOT NULL REFERENCES race, driver_id INTEGER NOT NULL REFERENCES driver, team_id INTEGER REFERENCES team,
                      position INTEGER, status TEXT NOT NULL, pole INTEGER NOT NULL, fastest_lap INTEGER NOT NULL, PRIMARY KEY (race_id, driver_id)) WITHOUT ROWID;
CREATE TABLE standing (season_id TEXT NOT NULL REFERENCES season, driver_id INTEGER NOT NULL REFERENCES driver, class INTEGER NOT NULL,
                      position INTEGER, points REAL, PRIMARY KEY (season_id, driver_id)) WITHOUT ROWID;
CREATE TABLE elsewhere (driver_id INTEGER NOT NULL REFERENCES driver, year INTEGER NOT NULL, series_id TEXT REFERENCES series, series TEXT NOT NULL, team TEXT,
                        starts INTEGER, wins INTEGER, podiums INTEGER, poles INTEGER, fastest_laps INTEGER, points REAL, position INTEGER);
CREATE INDEX elsewhere_driver ON elsewhere (driver_id);
CREATE TABLE problem (season_id TEXT NOT NULL, severity TEXT NOT NULL, kind TEXT NOT NULL, detail TEXT NOT NULL);
CREATE INDEX result_driver ON result (driver_id);
CREATE INDEX entry_driver ON entry (driver_id);
CREATE VIEW career AS
  SELECT r.driver_id, s.id AS season_id, s.series_id, e.tier, s.year,
         SUM(r.status IN ('finished', 'Ret', 'DSQ', 'NC')) AS starts, SUM(r.position = 1) AS wins, SUM(r.position <= 3) AS podiums,
         SUM(r.pole) AS poles, SUM(r.fastest_lap) AS fastest_laps, SUM(r.status = 'Ret') AS retirements, t.position, t.points
  FROM result r JOIN race a ON a.id = r.race_id JOIN season s ON s.id = a.season_id JOIN series e ON e.id = s.series_id
       LEFT JOIN standing t ON t.season_id = s.id AND t.driver_id = r.driver_id
  WHERE NOT a.cancelled AND NOT a.exhibition GROUP BY r.driver_id, s.id;
"""


def _spellings():
    """Names that Wikipedia itself writes in two ways, for drivers who have no page to tell that they are one person."""
    return {key(k): v for k, v in json.loads((registry.ROOT / "names.json").read_text(encoding="utf-8"))["same_person"].items()}


def _one_spelling(parsed):
    """The entry list and the results of one page often spell a driver in two ways. Someone who entered and is never seen in the results,
    and someone in the results who never entered, of one country and with nearly one name, are one person."""
    entered, seen = ({key(p["name"]): p for p in people} for people in (parsed["entries"], parsed["standings"]))
    pages = [{p["page"] for p in people.values()} - {None} for people in (entered, seen)]
    missing = {k: p for k, p in entered.items() if k not in seen and p["page"] not in pages[1]}
    extra = {k: p for k, p in seen.items() if k not in entered and p["page"] not in pages[0]}
    for old, person in missing.items():
        close = [k for k, p in extra.items() if countries.code(p["flag"]) == countries.code(person["flag"]) and not (p["page"] and person["page"])
                 and (SequenceMatcher(None, old, k).ratio() >= 0.88 or set(old.split()) <= set(k.split()) or set(k.split()) <= set(old.split()))]
        if len(close) == 1:
            spelling = extra.pop(close[0])
            for entry in parsed["entries"]:
                if key(entry["name"]) == old:
                    entry["name"], entry["page"] = spelling["name"], entry["page"] or spelling["page"]


def _load(job):
    """One season, read by a process of its own. None when no page was found."""
    folder, spellings, series, year = job
    cache = wiki.Cache(folder)
    page = registry.find_page(cache, series, year)
    if page is None:
        return None
    shown = {c: cache.get("call", c) for c in seasons.data_calls(page["text"])}
    parsed = seasons.parse(page["text"], year, {c: t for c, t in shown.items() if t is not None}, series.get("main_table", {}).get(str(year)))
    for person in parsed["entries"] + parsed["standings"] + parsed["results"]:
        person["name"] = spellings.get(key(person["name"]), person["name"])
    _one_spelling(parsed)
    return page, parsed


def load_seasons(cache, only=None, log=print):
    """Parses every cached season. Yields (series, year, page, parsed)."""
    wanted, spellings = list(registry.seasons(only)), _spellings()
    with ProcessPoolExecutor() as readers:
        for (series, year), found in zip(wanted, readers.map(_load, [(cache.folder, spellings, s, y) for s, y in wanted], chunksize=4)):
            if found is None:
                log(f"{series['id']} {year}: no page")
                continue
            yield series, year, *found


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
        self.births = {}
        self.by_name = defaultdict(set)       # name key -> linked identities
        self.namesakes = set()                # name keys that two drivers of one season share

    def subject(self, title):
        """What Wikidata says of a page, or what the first scraper had read of it, or only its title."""
        if not title:
            return {}
        if title not in self.subjects:
            leads = self.cache.get("leads", title)
            read = self.cache.get("page", title) or {}         # a page that was read says itself where its title leads
            if read.get("missing"):                  # a red link says no more than the name it shows
                self.subjects[title] = {}
                return {}
            end = leads["page"] if leads else read.get("title") or title
            self.subjects[title] = self.cache.get("subject", title) or end and (self.cache.get("subject", end) or earlier.subject(end)) \
                or {"item": None, "page": end or title, "claims": {}, "unread": True}
        return self.subjects[title]

    def linked(self, person, year):
        subject = self.subject(person["page"])
        born = self.born(subject)
        # A link can lead to a namesake: someone of another century is not the driver.
        if born and not 10 <= year - int(born[:4]) <= 85:
            return None
        return self._linked(person)

    def _linked(self, person):
        subject = self.subject(person["page"])
        human = any(v.get("id") == "Q5" for v in subject.get("claims", {}).get("P31", []))
        if subject.get("item") and human:
            return ("item", subject["item"])
        # Not read yet: trust a link that carries the driver's own name.
        if subject.get("unread") and set(key(person["name"]).split()) & set(key(subject["page"]).split()):
            return ("page", subject["page"])
        return None

    def learn(self, person, year):
        identity = self.linked(person, year)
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

    def known(self, person, year):
        """Someone without a link: the same name, flag and period as one known driver is that driver."""
        flag = countries.code(person["flag"])
        name = key(person["name"])
        same = [i for i in self.by_name.get(name, ()) if self.found[i]["flags"].get(flag) or flag is None or name not in self.namesakes
                if min(abs(year - y) for y in self.found[i]["years"]) <= (25 if flag and self.found[i]["flags"].get(flag) else 6)]
        same = [i for i in same if not (born := self.born(self.found[i]["subject"])) or 13 <= year - int(born[:4]) <= 85]
        return same[0] if len(same) == 1 else None

    def born(self, subject):
        """The birth date of a known driver: their own page first, then Wikidata."""
        title = (subject or {}).get("page")
        if title and title not in self.births:
            self.births[title] = born_on_page((self.cache.get("page", title) or {}).get("text", "")) or _born(subject)
        return self.births.get(title)

    def follow(self, person, year):
        """Adds the years without a link to a known driver, so that a long career holds together from one year to the next."""
        identity = None if self.linked(person, year) else self.known(person, year)
        if identity:
            self.found[identity]["years"].add(year)

    def identify(self, person, year):
        identity = self.linked(person, year) or self.known(person, year)
        if identity:
            return identity
        # Young drivers change the licence they race under, so the flag tells two people apart only where both are on one list.
        # Chinese and Korean names come with the family name first or last.
        flag, name = countries.code(person["flag"]), " ".join(sorted(key(person["name"]).split()))
        identity = ("name", f"{name}|{flag}" if flag and key(person["name"]) in self.namesakes else name)
        self.note(identity, person, year)
        return identity


MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"]


def _born(subject):
    for value in subject.get("claims", {}).get("P569", []):
        if value["precision"] >= 11:
            return value["time"][1:11]
    return None


def born_on_page(text):
    """The birth date of the box at the top of a driver page, which many people read and correct: right where Wikidata sometimes is not."""
    found = re.search(r"\{\{\s*(?:birth[ _-]date(?:[ _]and[ _]age)?|bda|birth-date and age)\s*\|([^{}]*)\}\}", text, re.I)
    numbers = [a.strip() for a in found[1].split("|") if "=" not in a] if found else []
    try:
        return date(*map(int, numbers[:3])).isoformat()
    except (TypeError, ValueError):
        pass
    # Pages without the box say it in the first sentence.
    said = re.search(r"\((?:[^()]{0,60}?\b)?born:? (?:(\d{1,2}) ([A-Z][a-z]+)|([A-Z][a-z]+) (\d{1,2}),?) (\d{4})\b", text[:6000])
    try:
        return date(int(said[5]), MONTHS.index((said[2] or said[3])[:3]) + 1, int(said[1] or said[4])).isoformat() if said else None
    except ValueError:
        return None


def _top(counter):
    return next((k for k, _ in counter.most_common() if k), None)


def build(cache, target, only=None, this_year=None, log=print):
    parsed = list(load_seasons(cache, only, log))
    people = People(cache)
    for _, year, _, data in parsed:
        for person in data["entries"] + data["standings"]:
            people.learn(person, year)
        listed = defaultdict(set)
        for person in data["standings"]:
            listed[key(person["name"])].add((person["flag"], person["position"]))
        people.namesakes |= {name for name, rows in listed.items() if len({flag for flag, _ in rows}) > 1 and len(rows) > 1}
    told = {(s["id"], year): rows for s in registry.load() if only is None or s["id"] in only for year, rows in careers.champions_of(cache, s)[0].items()}
    for (_, year), rows in told.items():
        for _, person, _ in rows:
            people.learn(person, year)
    for _, year, _, data in sorted(parsed, key=lambda p: p[1]):
        for person in data["entries"] + data["standings"]:
            people.follow(person, year)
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
        db.executemany("INSERT INTO problem VALUES (?,?,?,?)", [(season_id, *p) for p in check(data, finished, told.get((series["id"], year)))])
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
            db.execute("INSERT INTO race VALUES (?,?,?,?,?,?,?,?,?,?,?)", (race_id, season_id, sequence, race["round"], race["code"], race["session"] or None,
                                                                     circuit, spot["date"] if spot else None, bool(spot and spot["exact"]), cancelled(outcomes[race["column"]]), not race["round"]))
            for result in outcomes[race["column"]]:
                driver = number("driver", people.identify(result, year))
                teams = {t for rounds, t in drives[driver] if rounds is None or race["round"] in rounds} or {t for _, t in drives[driver]}
                db.execute("INSERT OR IGNORE INTO result VALUES (?,?,?,?,?,?,?)", (race_id, driver, teams.pop() if len(teams) == 1 else None, result["position"],
                                                                                 result["status"], result["pole"], result["fastest_lap"]))
        if data["entries"]:
            db.executemany("INSERT INTO problem VALUES (?, 'warning', 'driver_without_entry', ?)", [(season_id, who) for (who,) in {
                (r["name"],) for r in data["results"] if r["status"] in STARTED and ids["driver"][people.identify(r, year)] not in drives}])
        for line in data["standings"]:
            db.execute("INSERT OR IGNORE INTO standing VALUES (?,?,?,?,?)", (season_id, number("driver", people.identify(line, year)), line["class"], line["position"], line["points"]))
    # A year without a season page still has a champion, on the page of the championship.
    held = {(s["id"], y) for s, y, _, _ in parsed}
    for series in registry.load():
        if only is not None and series["id"] not in only:
            continue
        for year in range(series["from"], series["to"] + 1):
            for position, person, team in told.get((series["id"], year), []) if (series["id"], year) not in held else []:
                db.execute("INSERT INTO elsewhere (driver_id, year, series_id, series, team, position) VALUES (?,?,?,?,?,?)",
                           (number("driver", people.identify(person, year)), year, series["id"], series["name"], team, position))
    names, held, in_base = careers.season_names(cache), {f"{s['id']}-{y}" for s, y, _, _ in parsed}, {r[0] for r in db.execute("SELECT id FROM series")}
    last_year = this_year or date.today().year
    abroad = {key(n): (day, f"{language} Wikipedia") for n, day, language, _ in json.loads((registry.ROOT / "births.json").read_text(encoding="utf-8"))["births"]}
    for identity, driver in ids["driver"].items():
        facts = people.found[identity]
        subject = facts["subject"] or {}
        name = re.sub(r" \(.*\)$", "", subject["page"]) if subject.get("page") else _top(facts["names"])
        own_page = (cache.get("page", subject["page"]) if subject.get("page") else None) or {}
        born, born_from = born_on_page(own_page.get("text", "")), "page"
        known = {(y, s) for y, s in db.execute("SELECT year, series_id FROM elsewhere WHERE driver_id = ? AND position = 1", (driver,))}
        db.executemany("INSERT INTO elsewhere VALUES (?,?,?,?,?,?,?,?,?,?,?,?)", [
            (driver, year, championship if championship in in_base else None, title, team, *(row.get(c) for c in careers.CHECKED))
            for year, championship, title, team, row in careers.elsewhere(own_page.get("text", ""), names, held, last_year) if (year, championship) not in known])
        if not born and _born(subject):
            born, born_from = _born(subject), "first scraper" if subject.get("earlier") else "wikidata"
        if not born and key(name) in abroad:
            born, born_from = abroad[key(name)]
        db.execute("INSERT INTO driver VALUES (?,?,?,?,?,?,?)", (driver, name, subject.get("page"), subject.get("item"), _top(facts["flags"]), born,
                                                                     born_from if born else None))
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
    counting = [i for i, race in enumerate(races, 1) if race["round"]]
    if len(calendar) == len(counting):
        for i, line in zip(counting, calendar):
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
    lines = [f"{table}: {one(f'SELECT count(*) FROM {table}')[0]}" for table in ("season", "driver", "team", "circuit", "race", "entry", "result", "standing", "elsewhere")]
    lines.append("drivers with a birth date: %d, with a country: %d" % one("SELECT count(born), count(country) FROM driver"))
    lines.append("races with a date: %d, with a circuit: %d" % one("SELECT count(date), count(circuit_id) FROM race"))
    lines.append("results with a team: %d" % one("SELECT count(team_id) FROM result"))
    for severity, kind, count, where in db.execute("SELECT severity, kind, count(*), count(DISTINCT season_id) FROM problem GROUP BY 1, 2 ORDER BY 1, 3 DESC"):
        lines.append(f"{severity} {kind}: {count} in {where} seasons")
    if countries.unknown:
        lines.append("flags not known: " + ", ".join(sorted(countries.unknown)))
    return "\n".join(lines)
