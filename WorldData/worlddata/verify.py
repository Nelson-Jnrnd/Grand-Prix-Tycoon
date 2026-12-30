"""Compares Formula One with Jolpica, a database kept by other people. Used as a judge only: nothing is copied from it."""
import json
import sqlite3
import time
import urllib.error
import urllib.request

from .season import key
from .wiki import USER_AGENT


def _ask(url):
    for attempt in range(8):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": USER_AGENT}), timeout=60) as reply:
                return json.load(reply)["MRData"]
        except urllib.error.HTTPError as error:
            if error.code != 429:
                raise
            time.sleep(3 * (attempt + 1))
    raise RuntimeError(f"no answer from {url}")


def formula_one(target, years=None):
    db = sqlite3.connect(target)
    lines, all_same, all_seen = [], 0, 0
    for (year,) in db.execute("SELECT year FROM season WHERE series_id = 'f1' AND finished ORDER BY year").fetchall():
        if years and year not in years:
            continue
        judge, offset, total = {}, 0, 1
        while offset < total:
            page = _ask(f"https://api.jolpi.ca/ergast/f1/{year}/results.json?limit=100&offset={offset}")
            total, offset = int(page["total"]), offset + 100
            for race in page["RaceTable"]["Races"]:
                for r in race["Results"]:
                    judge[int(race["round"]), key(r["Driver"]["givenName"] + " " + r["Driver"]["familyName"])] = r["positionText"]
            time.sleep(0.3)
        ours = {}
        for sequence, name, position, status in db.execute(
                "SELECT a.sequence, d.name, r.position, r.status FROM result r JOIN race a ON a.id = r.race_id JOIN driver d ON d.id = r.driver_id "
                "WHERE a.season_id = ?", (f"f1-{year}",)):
            ours[sequence, key(name)] = str(position) if position else status

        def find(race, name):
            if (race, name) in ours:
                return ours[race, name]
            # Wikipedia writes Zhou Guanyu, Jolpica Guanyu Zhou. 'Alex Albon' and 'Alexander Albon', 'Carlos Sainz' and 'Carlos Sainz Jr.', 'Andrea Kimi' and 'Kimi Antonelli'
            last = name.split()[-1]
            near = [v for (r, n), v in ours.items() if r == race and last in n.split() and (sorted(n.split()) == sorted(name.split()) or n.split()[0][0] == name[0] or set(n.split()[:-1]) & set(name.split()[:-1]))]
            return near[0] if len(near) == 1 else None
        same, wrong = 0, []
        for (race, name), place in judge.items():
            mine = find(race, name)
            if mine is not None and (mine == place or not place.isdigit() and not mine.isdigit()):
                same += 1
            else:
                wrong.append(f"round {race} {name}: {place} there, {mine} here")
        all_same, all_seen = all_same + same, all_seen + len(judge)
        lines.append(f"{year}: {same} of {len(judge)} agree" + ("; " + " | ".join(wrong[:6]) if wrong else ""))
    lines.append(f"all years: {all_same} of {all_seen} agree")
    return "\n".join(lines)
