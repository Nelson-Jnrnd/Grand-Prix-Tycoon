"""Reads the two databases: worlddata.sqlite (places in every championship) and f1extra.sqlite (qualifying times, grid,
cause of retirement and weather of Formula One, made by race_pages.py)."""
import collections
import math
import os
import re
import sqlite3
from statistics import NormalDist

HERE = os.path.dirname(os.path.abspath(__file__))
WORLD = os.environ.get('WORLDDATA', os.path.join(HERE, '..', 'data', 'worlddata.sqlite'))
EXTRA = os.environ.get('F1EXTRA', os.path.join(HERE, '..', 'data', 'f1extra.sqlite'))
NORMAL = NormalDist()
STARTED = ('finished', 'Ret', 'DSQ', 'NC')
DRIVER_ERROR = re.compile('accident|spun|spin|crash|collision|gravel', re.I)
TYRES_2005 = '2005 United States Grand Prix'        # fourteen cars withdrew: not a race


def opened(path):
    return sqlite3.connect('file:%s?mode=ro' % os.path.abspath(path), uri=True)


def score(rank, n):
    """place (0 = winner) among n as a normal score: positive is good"""
    return NORMAL.inv_cdf((n - rank - .375) / (n + .25))


class Drivers:
    def __init__(self):
        db = opened(WORLD)
        self.name, self.page, self.wikidata, self.born = {}, {}, {}, {}
        for d, n, p, w, b in db.execute('select id, name, page, wikidata, born from driver'):
            self.name[d], self.page[d], self.wikidata[d] = n, p, w
            self.born[d] = int(b[:4]) + (int(b[5:7]) - 1) / 12 if b else None
        self.by_wikidata = {w: d for d, w in self.wikidata.items() if w}
        self.tier = dict(db.execute('select id, tier from series'))
        # every start: driver -> year -> [(tier, -starts, series)]
        self.raced = collections.defaultdict(dict)
        for d, y, s, n, t in db.execute('select driver_id, year, series_id, starts, tier from career where starts > 0'):
            self.raced[d].setdefault(y, []).append((t, -n, s))


def all_races():
    """Every race of every championship: [(year, series, race, [(driver, car or None, normal score)])].
    The second class of a championship is a race of its own, and a race counted by two championships is kept once."""
    db = opened(WORLD)
    drivers_class = {(s, d): c for s, d, c in db.execute('select season_id, driver_id, class from standing')}
    by_class = {s for s, in db.execute("select season_id from problem where kind = 'places_by_class'")}
    places = collections.defaultdict(list)
    for r, d, t, p in db.execute('select race_id, driver_id, team_id, position from result where position is not null '
                                 'order by race_id, position, driver_id'):
        places[r].append((d, t))
    held = collections.defaultdict(list)
    twice = set()
    races = db.execute('select a.id, s.id, s.series_id, s.year, a.date, a.circuit_id from race a join season s on s.id = a.season_id '
                       'where not a.cancelled and not a.exhibition order by s.year, s.id, a.sequence').fetchall()
    for race, season, _, _, date, circuit in races:
        if not (date and circuit):
            continue
        order = [d for d, _ in places[race]]
        for other, its_season, its_order in held[date[:8], circuit]:
            common = set(order) & set(its_order)
            if its_season != season and len(common) >= 4 and [d for d in order if d in common] == [d for d in its_order if d in common]:
                twice.add(race if len(order) <= len(its_order) else other)
        held[date[:8], circuit].append((race, season, order))
    out = []
    for race, season, series, year, _, _ in races:
        if race in twice:
            continue
        classes = collections.defaultdict(list)
        for d, t in places[race]:
            c = drivers_class.get((season, d), None if season in by_class else 1)
            if c is not None:
                classes[c].append((d, t))
        for c, field in classes.items():
            if len(field) >= 4:
                out.append((year, series, race, [(d, (t, c) if t else None, score(i, len(field))) for i, (d, t) in enumerate(field)]))
    return out


class F1:
    """Rows of every F1 start, and `duels`: every race of two team-mates (a, b, qualifying gap a - b in %, was it wet)."""
    def __init__(self):
        db = opened(WORLD)
        db.execute("attach 'file:%s?mode=ro' as x" % os.path.abspath(EXTRA))
        keys = 'year race team driver qpos q1 q2 q3 grid end place status wet page'.split()
        self.rows = [dict(zip(keys, r)) for r in db.execute(
            """select s.year, a.id, r.team_id, r.driver_id, x.qpos, x.q1, x.q2, x.q3, x.grid, x.end, r.position, r.status, m.wet, m.page
            from result r join race a on a.id = r.race_id join season s on s.id = a.season_id join driver d on d.id = r.driver_id
            left join x.race m on m.year = s.year and m.sequence = a.sequence
            left join x.start x on x.year = s.year and x.sequence = a.sequence and x.wikidata = d.wikidata
            where s.series_id = 'f1' and not a.cancelled order by a.date, a.id, r.driver_id""")]
        races, cars = collections.defaultdict(list), collections.defaultdict(list)
        self.first, self.starts, self.before = {}, collections.Counter(), {}
        for r in self.rows:
            races[r['race']].append(r)
            if r['team'] is not None:
                cars[r['race'], r['team']].append(r)
            self.first.setdefault(r['driver'], r['year'])
            r['started'] = r['status'] in STARTED
            r['error'] = r['status'] == 'Ret' and bool(DRIVER_ERROR.search(r['end'] or ''))
            r['experience'] = self.starts[r['driver']]         # starts before this race, since 2000
            self.starts[r['driver']] += r['started']
        for field in races.values():
            placed = [r for r in field if r['place']]
            for i, r in enumerate(sorted(placed, key=lambda r: r['place'])):
                r['finish_score'] = score(i, len(placed))
            # a start from the pit lane or an unknown grid place counts as the back
            for i, r in enumerate(sorted(placed, key=lambda r: (r['grid'] or 99, r['place'], r['driver']))):
                r['grid_score'] = score(i, len(placed))
        wet = wet_sessions(races)
        self.duels = collections.defaultdict(list)
        self.field = collections.defaultdict(collections.Counter)      # year -> driver -> starts
        for r in self.rows:
            self.field[r['year']][r['driver']] += r['started']
        for car in cars.values():
            for i, a in enumerate(car):
                for b in car[i + 1:]:
                    self.duels[a['year']].append((a, b, *qualifying_gap(a, b, wet.get(a['race'], ()))))
        self.last = max(self.duels)

    def regulars(self, year):
        most = max(self.field[year].values())
        return sorted(d for d, n in self.field[year].items() if 2 * n >= most)


def wet_sessions(races):
    """Parts of qualifying run on a wet track, seen in the times: 4 % slower than the best part of the day, or 6 % slower than the
    same Grand Prix in the years around it when those agree. From 2006."""
    best = collections.defaultdict(dict)
    for field in races.values():
        r = field[0]
        if r['page']:
            best[r['page'][5:]][r['year']] = [min((q[k] for q in field if q[k]), default=None) for k in ('q1', 'q2', 'q3')]
    wet = {}
    for race, field in races.items():
        year, page = field[0]['year'], field[0]['page']
        if year < 2006 or not page:
            continue
        days = {y: min((t for t in parts if t), default=None) for y, parts in best[page[5:]].items()}
        near = sorted(t for y, t in days.items() if 0 < abs(y - year) <= 3 and t)
        usual = near[len(near) // 2] if near else None
        before, after = days.get(year - 1), days.get(year + 1)
        # the circuit must be the same: not the German races, which moved, nor the long Bahrain lap of 2010
        same = before and after and abs(before / after - 1) < .05 and page[5:] != 'German Grand Prix' and page != '2010 Bahrain Grand Prix'
        parts = {k for k, t in zip(('q1', 'q2', 'q3'), best[page[5:]][year])
                 if t and (t / days[year] > 1.04 or same and 1.06 < t / usual < 1.5)}
        if parts:
            wet[race] = parts
    return wet


def qualifying_gap(a, b, wet):
    """Gap a - b in % of lap time in the last part both ran, and whether that part was wet. 2006 to 2009: not the third part, run
    on race fuel. 2003 to 2005: two single laps taken together."""
    year = a['year']
    if 2003 <= year <= 2005:
        if year == 2005:
            pairs = [(a['q1'] + a['q2'], b['q1'] + b['q2'])] if a['q1'] and a['q2'] and b['q1'] and b['q2'] else \
                [(a['q1'], b['q1'])] if a['q1'] and b['q1'] and not (a['q2'] or b['q2']) else []
        else:
            pairs = [(a[k], b[k]) for k in ('q1', 'q2') if a[k] and b[k]]
        gaps = [g for g in (100 * math.log(x / y) for x, y in pairs) if abs(g) < 7]
        return (sum(gaps) / len(gaps) if gaps else None), False
    for k in ('q2', 'q1') if 2006 <= year <= 2009 else ('q3', 'q2', 'q1'):
        if a[k] and b[k]:
            g = 100 * math.log(a[k] / b[k])
            return (g, k in wet) if abs(g) < 7 else (None, False)
    return None, False
