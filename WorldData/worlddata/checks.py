"""Tests every season against itself. A season that fails is still written, with its problems beside it."""
import re
from collections import Counter, defaultdict

from .season import key

STARTED = {"finished", "Ret", "DSQ", "NC"}


def cancelled(outcomes):
    """A race that nobody started, marked C for most of the field."""
    return bool(outcomes) and not any(o["status"] in STARTED for o in outcomes) and any(o["status"] == "C" for o in outcomes)


def check(season, finished):
    """Returns (severity, check, detail). `error` means the data is wrong or missing, `warning` means look at it."""
    out = []
    if not finished:
        return [("info", "season_not_finished", "")]
    if not season["entries"]:
        out.append(("error", "no_entries", ""))
    if not season["standings"]:
        return [*out, ("error", "no_standings", "")]
    by_race = defaultdict(list)
    for result in season["results"]:
        by_race[result["column"]].append(result)
    held = []
    for race in season["races"]:
        label = f"round {race['round']} {race['code']} {race['session']}".strip()
        outcomes = by_race[race["column"]]
        if cancelled(outcomes):
            continue
        held.append(race)
        places = Counter(o["position"] for o in outcomes if o["position"])
        if places[1] != 1:
            out.append(("error", "winners", f"{label}: {places[1]} winners"))
        for place, count in places.items():
            if count > 1 and place != 1:
                out.append(("warning", "shared_position", f"{label}: {count} drivers in position {place}"))
    # The winners come from another table of the page, filled in by hand on its own.
    if len(season["winners"]) == len(season["races"]) or len(season["winners"]) == len(held):
        races = season["races"] if len(season["winners"]) == len(season["races"]) else held
        for race, winner in zip(races, season["winners"]):
            first = [o for o in by_race[race["column"]] if o["position"] == 1]
            if winner and len(first) == 1 and key(first[0]["name"]) != key(winner["name"]) and first[0]["page"] != winner["page"] \
                    and key(first[0]["name"]).split()[-1] != key(winner["name"]).split()[-1]:
                out.append(("warning", "winner_differs", f"round {race['round']} {race['code']} {race['session']}: {first[0]['name']} in the grid, {winner['name']} in the summary"))
    elif season["winners"]:
        out.append(("warning", "race_count_differs", f"{len(season['races'])} races in the grid, {len(season['winners'])} in the summary"))
    entered = {key(e["name"]) for e in season["entries"]} | {e["page"] for e in season["entries"] if e["page"]}
    for driver in {o["name"]: o for o in season["results"] if o["status"] in STARTED}.values():
        if season["entries"] and key(driver["name"]) not in entered and driver["page"] not in entered:
            out.append(("warning", "driver_without_entry", driver["name"]))
    scores = [s["points"] for s in season["standings"] if s["class"] == 1 and s["position"] and s["points"] is not None]
    drops = sum(b > a for a, b in zip(scores, scores[1:]))
    if drops:
        out.append(("warning", "points_out_of_order", f"{drops} times"))
    if not any(c["dates"] for c in season["calendar"]):
        out.append(("warning", "no_dates", ""))
    elif max(c["round"] for c in season["calendar"]) != max(r["round"] for r in season["races"]):
        out.append(("info", "round_count_differs", f"{max(r['round'] for r in season['races'])} in the grid, {max(c['round'] for c in season['calendar'])} in the calendar"))
    odd = [e["rounds_text"] for e in season["entries"] if e["rounds_text"] and e["rounds"] is None and not re.fullmatch(r"(TBA|TBC|None|N/A|–|—|-)", e["rounds_text"], re.I)]
    if odd:
        out.append(("warning", "rounds_not_read", "; ".join(odd[:3])))
    return out
