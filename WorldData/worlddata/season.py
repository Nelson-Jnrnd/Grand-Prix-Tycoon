"""Turns one season page into entries, races, results and final standings."""
import re
import unicodedata
from collections import Counter
from datetime import date, timedelta
from itertools import combinations, groupby

from .wikitext import Cell, plain, tables

DRIVER = re.compile(r"^(race |full[- ]time )?drivers?( ?\(s\)| name)?$", re.I)
TEAM = re.compile(r"^(teams?|entrants?)( name)?$", re.I)
CONSTRUCTOR = re.compile(r"^constructors?$", re.I)
NUMBER = re.compile(r"^(car )?(no\.?|nos\.?|#|number)$", re.I)
ROUNDS = re.compile(r"^(rounds?|event|r\.|race no\.?|rds?\.?|rnds?\.?|round ?\(s\)|races?)( ?\(s\))?$", re.I)
POINTS = re.compile(r"^(total |net )?(points|pts\.?|total|tot\.?)( ?\([^)]*\))?$", re.I)
CIRCUIT = re.compile(r"^(circuits?|tracks?|venues?|race track|circuit/location|location)$", re.I)
OTHER_TITLES = re.compile(r"rookie|team|constructor|entrant|manufacturer|nation|women|female|junior|gentlem|engine|scholarship|invitation|speed", re.I)
# Names of a side competition in most championships, but of the championship itself in the German and Austrian Formula 3 Cup: a second choice.
SIDE_TITLES = re.compile(r"trophy|masters|cup\b|class b|asian|winter|b class|am class|light|pokal|dmsb", re.I)
STATUS = {"ret": "Ret", "dnf": "Ret", "dns": "DNS", "dsq": "DSQ", "ex": "DSQ", "exc": "DSQ", "wd": "WD", "w/d": "WD", "nc": "NC", "dnq": "DNQ",
          "dnpq": "DNQ", "c": "C", "dna": "DNA", "dnp": "DNP", "wth": "WD", "inj": "INJ", "po": "PO", "td": "TD", "exp": "DSQ", "rtd": "Ret",
          "dq": "DSQ", "np": "DNP", "": None}
MONTHS = {m: i for i, m in enumerate(("january february march april may june july august september october november december").split(), 1)}


def key(name):
    """Name without case, accents or punctuation, to compare spellings."""
    name = unicodedata.normalize("NFKD", name.replace("ø", "o").replace("Ø", "O").replace("ł", "l").replace("ß", "ss").replace("æ", "ae"))
    return re.sub(r"[^a-z0-9]+", " ", "".join(c for c in name if not unicodedata.combining(c)).lower()).strip()


def _header(table):
    """Index of the row that names the columns, skipping a title row across the table."""
    for i, row in enumerate(table.rows[:3]):
        if len({id(c) for c in row}) > 1 and len({id(c) for c in row if DRIVER.match(c.text)}) >= 1 \
                and sum(bool(DRIVER.match(c.text)) for c in row) == 1:
            return i
    return next((i for i, row in enumerate(table.rows[:3]) if _column(row, DRIVER) is not None), None)


def _column(row, pattern):
    found = next((i for i, c in enumerate(row) if pattern.match(c.text)), None)
    if found is None and pattern is DRIVER and row and re.match(r"rank|pos|place", row[0].text, re.I):
        return next((i for i, c in enumerate(row) if re.fullmatch(r"name", c.text, re.I)), None)     # some pages head the drivers' column "Name"
    return found


def _at(row, i):
    return row[i] if i is not None and i < len(row) else None


def _clean_name(text):
    text = re.sub(r"[†‡*^~]+|\((?:[A-Z]|F?\d)\)|\[[^\]]*\]", "", text)
    return re.sub(r"\s+\d$", "", re.sub(r"\s+", " ", text)).strip(" ,;–-")


def _people(cell):
    """Drivers named in a cell: name, page they link to, flag."""
    out, flag = [], None
    for part in cell.parts:
        flag = part.flag or flag
        found = [l for l in part.links if l.text]
        name = _clean_name(found[0].text if found else part.text)
        if len(name) > 2 and not re.match(r"(NC|TR)\b.*\d", name) and re.search(r"[^\W\d_]{2}", name) and key(name) not in ("tba", "tbc", "tbd", "tba tba", "vacant", "to be announced", "none"):
            out.append({"name": name, "page": found[0].target if found else None, "flag": flag})
            flag = None
    return out


def rounds_of(text, total):
    """'1–3, 5' -> [1, 2, 3, 5]. None when the text is not understood."""
    text = text.replace("−", "–").replace("-", "–").replace("—", "–").strip(" .*†‡")
    text = re.sub(r"\[[^\]]*\]|[‡†*]|^((TR|TE|NC\d?),\s*)+(?=All)", "", text).strip()
    if re.match(r"all?\b", text, re.I):
        return list(range(1, total + 1)) if total else None
    out, guest = set(), False
    for piece in re.split(r"[,;&/]|\band\b|(?<=\d)\s+(?=\d)", text):
        piece = re.sub(r"(?<=\d)[AB]$", "", piece.strip())         # 3A and 3B: one round run in two places on the same day
        if re.fullmatch(r"TR|TE|NC|TBA|TBC", piece):      # guest rounds that count for nothing
            guest = True
            continue
        m = re.fullmatch(r"(\d{1,2})(?:\s*–\s*(\d{1,2}))?", piece)
        if not m:
            if piece:
                return None
            continue
        out.update(range(int(m[1]), int(m[2] or m[1]) + 1))
    return sorted(out) if out or guest else None


def _entries(all_tables):
    out, seen = [], set()
    for table in all_tables:
        top = _header(table)
        if top is None:
            continue
        head = table.rows[top]
        driver, rounds = _column(head, DRIVER), _column(head, ROUNDS)
        team, constructor, number = _column(head, TEAM), _column(head, CONSTRUCTOR), _column(head, NUMBER)
        if team is None and constructor is None and rounds and driver and number != 0:
            team = 0                                     # Super Formula heads its teams "Manufacturer", others leave it blank
        about = " ".join(table.path)
        if re.search(r"standing|result|points|friday|reserve|test driver|change", about, re.I):
            continue
        if team is None and constructor is None and rounds is None:
            continue
        if rounds is None and not re.search(r"entr|team|driver|entries|line-?up", about, re.I):
            continue
        for row in table.rows[top + 1:]:
            who = _at(row, driver)
            if who is None or len({id(c) for c in row}) < 2 or DRIVER.match(who.text):
                continue
            people = _people(who)
            team_cell = _at(row, team) or _at(row, constructor) or Cell()      # French F4 has no teams
            built = _at(row, constructor)
            # An entrant's first link is often its sponsor, so the constructor says better who the team is.
            team_link = next((l for l in (built or team_cell).links if l.text), None)
            when = _at(row, rounds)
            whens = [p.text for p in when.parts] if when else []
            numbers = [p.text for p in _at(row, number).parts] if _at(row, number) else []
            for i, person in enumerate(people):
                entry = {**person, "team": team_cell.text, "team_page": team_link.target if team_link else None, "team_flag": team_cell.flag,
                         "constructor": built.text if built else None,
                         "number": (numbers[i] if len(numbers) == len(people) else " ".join(numbers)) or None,
                         "rounds_text": (whens[i] if len(whens) == len(people) else " ".join(whens)) or None}
                mark = (key(entry["name"]), entry["team"], entry["number"], entry["rounds_text"])
                if mark not in seen:
                    seen.add(mark)
                    out.append(entry)
    return out


def _entries_of_standings(table):
    """Who drove for whom, on a page without an entry list whose standings name the team."""
    top = _header(table)
    driver, team = (_column(table.rows[top], pattern) for pattern in (DRIVER, TEAM)) if top is not None else (None, None)
    if team is None:
        return []
    out = {}
    for row in table.rows[top + 1:]:
        who, cell = _at(row, driver), _at(row, team)
        if who and cell and cell.text and cell is not who and not DRIVER.match(who.text):
            for person in _people(who)[:1]:
                link = next((l for l in cell.links if l.text), None)
                out.setdefault(key(person["name"]), {**person, "team": cell.text, "team_page": link.target if link else None, "team_flag": cell.flag,
                                                     "constructor": None, "number": None, "rounds_text": None})
    return list(out.values())


def _outcome(cell):
    """What one cell of the results grid says, or None when the driver was not there."""
    # A raised number is the place in the sprint, a raised letter is a pole or a fastest lap: keep both apart from the result.
    raw, text = cell.raw, plain(re.sub(r"<sup>|\{\{\s*sup\s*\|", " ", cell.raw, flags=re.I).replace("}}", " }}") if "<sup" in cell.raw.lower() else cell.raw)
    m = re.match(r"(\d{1,2})(?!\d)", text)
    word = re.match(r"[A-Za-z/]*", text)[0]
    if m:
        position, status = int(m[1]), "finished"
    else:
        position, status = None, None
        for size in range(len(word), 0, -1):
            if word[:size].lower() in STATUS:
                status = STATUS[word[:size].lower()]
                break
        if status is None:
            return None
    tail = text[m.end():] if m else text[len(status or ""):]
    quotes = [len(q) for q in re.findall(r"'{2,5}", raw)]
    template = re.search(r"\{\{\s*F1 race position2?\s*\|([^}]*)\}\}", raw, re.I)
    marks = [a.strip().lower() for a in template[1].split("|")[1:]] if template else []
    return {"position": position, "status": status, "pole": any(q in (3, 5) for q in quotes) or "p" in marks or "P" in tail or "<b>" in raw,
            "fastest_lap": any(q in (2, 5) for q in quotes) or "f" in marks or "F" in tail or "<i>" in raw, "text": text}


def _points(text):
    m = re.search(r"-?\d+(?:[.,]\d+)?", text.replace("−", "-"))
    fraction = {"½": 0.5, "¼": 0.25, "¾": 0.75, "⅓": 1 / 3, "⅔": 2 / 3}
    value = float(m[0].replace(",", ".")) if m else None
    extra = sum(v for k, v in fraction.items() if k in text)
    return round((value or 0) + extra, 3) if m or extra else None


def _grid_score(table):
    """How much a table looks like the drivers' championship. 0 when it is something else."""
    top = _header(table)
    if top is None or len(table.rows) < top + 4:
        return 0
    head = table.rows[top]
    points = _column(head, POINTS)
    driver = _column(head, DRIVER)
    if points is None or len(head) < 5 or not re.match(r"pos|rank|plc|^$|rk|place|#", head[0].text, re.I):
        return 0
    # One table for all classes sometimes sits under the heading of its last class.
    main_class = any(re.fullmatch(r"(championship|overall|a) class", row[0].text, re.I) for row in table.rows[top + 1:] if row)
    if driver is None or (OTHER_TITLES.search(table.heading) and not main_class and not re.match(r"\W*(overall|drivers?)\b", table.heading, re.I)):
        return 0
    good = sum(_outcome(c) is not None for row in table.rows[top + 1:] for c in row[driver + 1:])
    if SIDE_TITLES.search(table.heading) and not main_class and not re.match(r"\W*(overall|drivers?)\b", table.heading, re.I):
        main_cup = re.search(r"cup\b", table.heading, re.I) and not re.search(r"swiss|german|light", table.heading, re.I)
        return good / (100 if main_cup else 1000)
    return good + (10000 if re.search(r"driver", table.heading, re.I) else 0)


def _plain_standings(all_tables):
    """The final standings of a page that gives no result for each race."""
    for table in all_tables:
        top = _header(table)
        if top is None or OTHER_TITLES.search(table.heading) or not re.match(r"pos|rank|plc|place", table.rows[top][0].text, re.I):
            continue
        driver, points = _column(table.rows[top], DRIVER), _column(table.rows[top], POINTS)
        if points is None:
            continue
        out, last = [], None
        for row in table.rows[top + 1:]:
            people = _people(row[driver]) if driver < len(row) and len({id(c) for c in row}) >= 3 else []
            place = re.match(r"\d+", row[0].text)
            last = int(place[0]) if place else last if row[0].text in ("=", "–", "—") else None
            if people and _at(row, points):
                out.append({**people[0], "position": last, "class": 1, "points": _points(row[points].text)})
        if len(out) > 3:
            return out
    return []


def _shows_points(standings, results):
    """Whether the cells of the grid are the points of each race and not the places, as Australian pages write them."""
    leaders = [s for s in standings if s["class"] == 1 and s["points"]][:6]
    sums = [sum(r["position"] or 0 for r in results if r["name"] == s["name"]) for s in leaders]
    return len(leaders) > 3 and sum(abs(a - s["points"]) <= 0.1 * s["points"] for a, s in zip(sums, leaders)) >= len(leaders) - 1


def _races(table):
    top = _header(table)
    head = table.rows[top]
    driver, points = _column(head, DRIVER), max(i for i, c in enumerate(head) if POINTS.match(c.text))
    sub = table.rows[top + 1] if len(table.rows) > top + 1 and all(c.header for c in table.rows[top + 1][driver + 1:]) \
        and table.rows[top + 1][driver].text == head[driver].text else None
    races, round_number, previous = [], 0, None
    for i in range(driver + 1, len(head)):
        cell = head[i]
        if i == points or not cell.text or POINTS.match(cell.text) or TEAM.match(cell.text) or NUMBER.match(cell.text) \
                or re.match(r"(drop|pen\b|penalt|bonus|net|gross|chassis|class|country|entrant|competitor|constructor|status|best|wins|poles|gap|g\. ?pts|grad|cars?\.?$|no\.?$)", cell.text, re.I):
            continue
        same_event = previous is not None and (cell is previous or (cell.colspan == previous.colspan == 1 and cell.links and previous.links and cell.links[0].target == previous.links[0].target))
        if not same_event:
            round_number += 1
        previous = cell
        label = sub[i].text if sub and i < len(sub) and sub[i].text != cell.text else ""
        code = _clean_name(cell.links[0].text if cell.links else cell.parts[0].text if cell.parts else cell.text)
        races.append({"column": i, "round": round_number, "code": code, "session": label, "page": cell.links[0].target if cell.links else None})
    first = top + (2 if sub else 1)
    return driver, points, races, table.rows[first:]


def _standings(table):
    driver, points, races, rows = _races(table)
    standings, results, last, seen, group, lowest = [], [], None, set(), 1, 0
    for row in rows:
        if len(row) <= driver or len({id(c) for c in row}) < 4 or DRIVER.match(row[driver].text):
            continue
        people = _people(row[driver])
        if not people:
            continue
        person = people[0]
        place = re.match(r"\d+", row[0].text)
        if place and int(place[0]) == 1 and lowest > 1:
            group, lowest = group + 1, 0             # a second class under the first one, as in British Formula 3
        last = int(place[0]) if place else (last if row[0].text in ("", "=", "–", "—", '"') and last and row[0].text != "" else None)
        lowest = max(lowest, last or 0)
        score = _at(row, points)
        if not any(key(s["name"]) == key(person["name"]) and s["position"] == last for s in standings):
            standings.append({**person, "position": last, "class": group, "points": _points(score.text) if score else None})
        for race in races:
            outcome = _outcome(row[race["column"]]) if race["column"] < len(row) else None
            mark = (key(person["name"]), race["column"], outcome and outcome["text"])
            if outcome and mark not in seen:         # a driver of two cars has two rows with the same results
                seen.add(mark)
                results.append({**person, "column": race["column"], **outcome})
    return races, standings, results


def _day(text, year):
    found = re.findall(r"(\d{1,2})(?:st|nd|rd|th)?\s+([A-Z][a-z]+)|([A-Z][a-z]+)\s+(\d{1,2})", text)
    for d1, m1, m2, d2 in reversed(found):
        month = MONTHS.get((m1 or m2).lower())
        if month:
            stated = re.search(r"\b(19|20)\d\d\b", text)
            try:
                return date(int(stated[0]) if stated else year, month, int(d1 or d2)).isoformat()
            except ValueError:
                pass
    return None


def _calendar(all_tables, year):
    """One line per race listed in the calendar: round, circuit, date."""
    best = []
    for table in all_tables:
        if not table.rows or re.search(r"change|cancel|postpone", table.heading, re.I):
            continue
        for top, head in enumerate(table.rows[:2]):
            texts = [c.text for c in head]
            round_at, where = _column(head, ROUNDS), _column(head, CIRCUIT)
            days = [i for i, t in enumerate(texts) if re.match(r"(date|sprint|feature|race|main|qualifying race)", t, re.I) and not re.search(r"name|title|winner", t, re.I)]
            circuit = next((i for i, t in enumerate(texts) if re.match(r"(circuit|track)", t, re.I)), where)
            if round_at is None or circuit is None or not days:
                continue
            lines = []
            for row in table.rows[top + 1:]:
                number = re.match(r"\d{1,2}(?!\d)", row[round_at].text)
                if not number or circuit >= len(row):
                    continue
                link = next((l for l in row[circuit].links if l.text), None)
                dates = list(dict.fromkeys(d for i in days if i < len(row) for d in [_day(row[i].text, year)] if d))
                lines.append({"round": int(number[0]), "circuit": link.text if link else row[circuit].text,
                              "circuit_page": link.target if link else None, "place": " ".join(c.text for c in row if c.flag) or None, "flag": next((c.flag for c in row if c.flag), None), "dates": dates})
            if sum(bool(l["dates"]) for l in lines) > sum(bool(l["dates"]) for l in best):
                best = lines
            break
    # A season that starts before New Year: the page gives days without a year, so the early rounds came out a year late.
    for earlier, later in reversed(list(zip(best, best[1:]))):
        if earlier["dates"] and later["dates"] and date.fromisoformat(earlier["dates"][0]) > date.fromisoformat(later["dates"][-1]) + timedelta(days=200):
            earlier["dates"] = [str(int(d[:4]) - 1) + d[4:] for d in earlier["dates"]]
    return best


def _fits(code, line):
    """Whether a column code may stand for this circuit: MOH for Mid-Ohio, STP for the streets of St. Petersburg."""
    letters, place = iter(key(line["circuit"] + " " + (line["place"] or "")).replace(" ", "")), key(re.sub(r"\d+$", "", code)).replace(" ", "")
    return all(c in letters for c in place[:3])


def _mark_exhibitions(races, calendar):
    """Races that count for nothing stand in the grid but not in the calendar: they get round 0, and the others the round of the calendar."""
    extra = len(races) - len(calendar)
    if not calendar or not 0 < extra <= 4 or len({c["round"] for c in calendar}) == len(calendar) and extra > 2:
        return
    groups = [list(g) for _, g in groupby(races, key=lambda r: r["round"])]
    best = None
    for count in (1, 2):
        for out in combinations(range(len(groups)), count):
            if sum(len(groups[i]) for i in out) != extra:
                continue
            kept = [r for i, g in enumerate(groups) if i not in out for r in g]
            fit = sum(_fits(r["code"], line) for r, line in zip(kept, calendar))
            if fit >= 0.8 * len(kept) and (best is None or fit > best[0]):
                best = (fit, kept)
    if best:
        for race in races:
            race["round"] = 0
        for race, line in zip(best[1], calendar):
            race["round"] = line["round"]


def _winners(all_tables):
    """Winners in the race-by-race summary, which other editors keep apart from the results grid."""
    for table in all_tables:
        if re.search(r"rookie", table.heading, re.I):
            continue
        for top, head in enumerate(table.rows[:2]):
            at = next((i for i, c in enumerate(head) if re.match(r"(winning driver|race winner|winners?$|driver winner)", c.text, re.I)), None)
            if at is not None and len(table.rows) > top + 2:
                out = []
                for row in table.rows[top + 1:]:
                    if at < len(row) and not re.match(r"winning driver|driver$|race winner", row[at].text, re.I) and re.match(r"\d{1,2}(?!\d)", row[0].text):
                        people = _people(row[at])
                        out.append(people[0] if people else None)
                return out
    return []


DATA_CALL = re.compile(r"\{\{\s*(?:F\d|SF)R\d{4}\s*\|[^{}]*\}\}")


def data_calls(text):
    """Calls to the templates that hold results outside the page, as in the 2020 Formula One season."""
    return sorted(set(DATA_CALL.findall(text)))


def parse(text, year, expansions=None, main_table=None):
    """`main_table` is the heading of the standings to read, for the few pages that hold several championships."""
    if expansions:
        text = DATA_CALL.sub(lambda m: expansions.get(m[0], m[0]), text)
    all_tables = tables(text)
    ranked = sorted((t for t in all_tables if not main_table or main_table.lower() in t.heading.lower()), key=_grid_score, reverse=True)
    races, standings, results = _standings(ranked[0]) if ranked and _grid_score(ranked[0]) else ([], [], [])
    if not results:                                  # a grid that nobody filled in: only its points count
        races = []
    points_grid = _shows_points(standings, results)
    if points_grid:
        races, results = [], []
    standings = standings or _plain_standings(all_tables)
    firsts = Counter(s["class"] for s in standings if s["position"] == 1)
    for line in standings:                           # some pages number everyone without points 1
        if line["position"] == 1 and line["points"] is None and firsts[line["class"]] > 2:
            line["position"] = None
    calendar = _calendar(all_tables, year)
    if len(calendar) == len(races):                  # Formula E counts two races on one weekend as two rounds: the calendar knows
        for race, line in zip(races, calendar):
            race["round"] = line["round"]
    else:
        _mark_exhibitions(races, calendar)
    entries = _entries(all_tables)
    listed = bool(entries)
    if not entries:
        entries = next((e for t in [t for t in ranked if _grid_score(t)] + all_tables if (e := _entries_of_standings(t))), [])
    total = max([r["round"] for r in races] + [c["round"] for c in calendar], default=0)
    for entry in entries:
        entry["rounds"] = rounds_of(entry["rounds_text"], total) if entry["rounds_text"] else None
    return {"entries": entries, "races": races, "results": results, "standings": standings, "calendar": calendar, "winners": _winners(all_tables),
            "points_grid": points_grid, "entries_listed": listed}
