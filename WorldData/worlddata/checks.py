"""Tests every season against itself. A season that fails is still written, with its problems beside it."""
import re
from collections import Counter, defaultdict

from .season import key

STARTED = {"finished", "Ret", "DSQ", "NC"}


def cancelled(outcomes):
    """A race that nobody started, marked C for most of the field."""
    return bool(outcomes) and not any(o["status"] in STARTED for o in outcomes) and any(o["status"] == "C" for o in outcomes)


def _same(one, other):
    """The page of a championship often shortens a name or drops an accent: one shared word is enough."""
    return one["page"] and one["page"] == other["page"] or bool(set(key(one["name"]).split()) & set(key(other["name"]).split()))


def check(season, finished, champions=None):
    """Returns (severity, check, detail). `error` means the data is wrong or missing, `warning` means look at it."""
    out = []
    if not finished:
        return [("info", "season_not_finished", "")]
    if not season["entries"]:
        out.append(("error", "no_entries", ""))
    elif not season.get("entries_listed", True):
        out.append(("info", "entries_from_standings", "the page has no entry list, the teams come from the standings"))
    if not season["standings"]:
        return [*out, ("error", "no_standings", "")]
    first = [s for s in season["standings"] if s["class"] == 1 and s["position"] == 1]
    told = [person for place, person, _ in champions or [] if place == 1]
    if first and told and not any(_same(s, told[0]) for s in first):
        out.append(("warning", "champion_differs", f"{first[0]['name']} in the season, {told[0]['name']} on the page of the championship"))
    if not season["races"]:
        return [*out, ("warning", "no_race_results", "the grid gives points, not places" if season["points_grid"] else "the page has only the final standings")]
    by_race = defaultdict(list)
    for result in season["results"]:
        by_race[result["column"]].append(result)
    classes = {key(s["name"]): s["class"] for s in season["standings"]}
    by_class = False
    held, counting = [], [r for r in season["races"] if r["round"]]
    for race in season["races"]:
        label = f"round {race['round']} {race['code']} {race['session']}".strip()
        outcomes = by_race[race["column"]]
        if cancelled(outcomes):
            continue
        if race["round"]:
            held.append(race)
        places = Counter(o["position"] for o in outcomes if o["position"])
        firsts = Counter(classes.get(key(o["name"])) for o in outcomes if o["position"] == 1)
        if places[1] > 1 and max(firsts.values()) == 1:
            by_class = True
            continue
        if places[1] != 1:
            out.append(("error", "winners", f"{label}: {places[1]} winners"))
        for place, count in places.items():
            if count > 1 and place != 1:
                out.append(("warning", "shared_position", f"{label}: {count} drivers in position {place}"))
    if by_class:
        out.append(("info", "places_by_class", "the grid gives the places within each class"))
    # The winners come from another table of the page, filled in by hand on its own.
    same = [races for races in (season["races"], counting, held) if len(races) == len(season["winners"])]
    if same:
        races = same[0]
        for race, winner in zip(races, season["winners"]):
            first = [o for o in by_race[race["column"]] if o["position"] == 1]
            if winner and len(first) == 1 and key(first[0]["name"]) != key(winner["name"]) and first[0]["page"] != winner["page"] \
                    and key(first[0]["name"]).split()[-1] != key(winner["name"]).split()[-1]:
                out.append(("warning", "winner_differs", f"round {race['round']} {race['code']} {race['session']}: {first[0]['name']} in the grid, {winner['name']} in the summary"))
    elif season["winners"]:
        out.append(("warning", "race_count_differs", f"{len(season['races'])} races in the grid, {len(season['winners'])} in the summary"))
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
