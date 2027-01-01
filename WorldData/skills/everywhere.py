"""The level of every driver, championship by championship and circuit by circuit, out of the model of all races (world.py).
  python3 -m skills.everywhere      -> data/skills/everywhere.json, championships.json
All levels are on one scale, points of Pace: the regular Formula One drivers of the last season have 80 on average.
One point is worth the same everywhere, so a level in Formula 4 can be set beside one in Formula One."""
import collections
import json
import math
import os
import statistics as st

import numpy as np

from .data import F1, HERE, WORLD, Drivers, all_races, opened
from .estimate import MEAN, WORLD_POINT, squeeze
from .world import World
from .world import settings as load

OUT = os.path.join(HERE, '..', 'data', 'skills')
DRAWS = 40


def unit(world, model, f1, last, since=2010):
    """points of Pace per unit: the gaps between team-mates in Formula One in % of a lap (formula_one.py, v2) on the gaps of this model"""
    a, b = [], []
    for (y, d, e) in sorted({(y, p['driver'], q['driver']) for y in range(since, last + 1) for p, q, _, _ in f1.duels[y]}):
        if (d, y) in model.joint.index and (e, y) in model.joint.index:
            a.append(.8 / .022 * (model.joint.value(d, y) - model.joint.value(e, y)))
            b.append(world.level(d, y) + world.value('series', d, 'f1') - world.level(e, y) - world.value('series', e, 'f1'))
    return float(np.dot(a, b) / np.dot(b, b)), float(np.corrcoef(a, b)[0, 1]), len(a)


class Everywhere:
    def __init__(self, races, people, f1, last=9999, settings=None, points=WORLD_POINT, draws=DRAWS):
        h, scale = settings or load()
        self.w = w = World(races, people.born, last, h, f1, scale=scale).fit()
        self.people, self.points = people, points
        self.X = np.vstack([w.x, w.x + w.draws(draws)]) if draws else w.x[None]
        self.X = np.hstack([self.X, np.zeros((len(self.X), 1))])
        self.last = max(y for y, *_ in w.races)
        self.runs = collections.defaultdict(list)           # driver -> (year, series, race, circuit, kind, place, field)
        starts = collections.Counter()
        for y, s, r, f, what in w.races:
            if what == 'race':
                for i, (d, _) in enumerate(f):
                    self.runs[d].append((y, s, r, w.where[r], w.kind[r], i + 1, len(f)))
                    if y == self.last and s == 'f1':
                        starts[d] += 1
        self.regulars = sorted(d for d, n in starts.items() if n >= max(starts.values()) / 2)
        now = np.mean([self.now(d, self.last, 'f1') for d in self.regulars], 0)
        self.zero = now

    def column(self, *key):
        return self.X[:, self.w.index.get(key, self.w.size)]

    def now(self, d, year, series=None):
        """level in `year` from the seasons up to it, all draws; with the liking for a championship"""
        w = self.w
        y = [z for z in w.years[d] if z <= year][-1]
        v = self.column('level', d, y).copy()
        for u in range(y + 1, year + 1):
            v += self.column('growth', w.age_group(d, u))
        return v + self.column('series', d, series) if series else v

    def told(self, v):
        """(points, error) of a level; 80 = regular Formula One driver of the last season"""
        p = MEAN['Pace'] + self.points * (v - self.zero)
        return round(squeeze(float(p[0])), 1), round(float(p[1:].std()), 1) if len(p) > 1 else None

    def strengths(self):
        """series, year -> mean level of those who raced, weighed by races"""
        out = collections.defaultdict(lambda: [0., 0])
        for d, runs in self.runs.items():
            for (y, s), n in collections.Counter((r[0], r[1]) for r in runs).items():
                t = out[s, y]
                t[0] = t[0] + n * self.now(d, y, s)
                t[1] += n
        return {k: (v / n, n) for k, (v, n) in out.items()}

    def driver(self, d, fields):
        w, runs = self.w, self.runs[d]
        out = {'name': self.people.name[d], 'wikidata': self.people.wikidata[d], 'page': self.people.page[d], 'races': len(runs)}
        value, error = self.told(self.now(d, w.years[d][-1]))
        out['last_level'] = {'season': w.years[d][-1], 'value': value, 'error': error}
        by = collections.defaultdict(list)
        for r in runs:
            by[r[1]].append(r)
        out['championships'] = {}
        for s, l in sorted(by.items(), key=lambda e: (min(x[0] for x in e[1]), e[0])):
            years = collections.Counter(x[0] for x in l)
            v = sum(n * self.now(d, y, s) for y, n in years.items()) / len(l)
            f = sum(n * fields[s, y][0] for y, n in years.items()) / len(l)
            value, error = self.told(v)
            out['championships'][s] = {'seasons': sorted(years), 'races': len(l), 'level': value, 'error': error, 'opponents': self.told(f)[0],
                                       'mean_place': round(st.mean(x[5] for x in l), 1), 'field': round(st.mean(x[6] for x in l), 1)}
        places = collections.defaultdict(list)
        for r in runs:
            if r[3]:
                places[r[3]].append(r)
        out['circuits'] = {}
        for c, l in sorted(places.items(), key=lambda e: (-len(e[1]), self.w.circuit_name[e[0]])):
            kinds = {x[4] for x in l} - {None}
            v = self.points * (self.column('circuit', d, c) + sum(self.column('kind', d, k) for k in kinds))
            own = self.points * sum(self.column('weekend', d, c, y, s) for y, s in {(x[0], x[1]) for x in l}) / len({(x[0], x[1]) for x in l})
            out['circuits'][w.circuit_name[c]] = {'races': len(l), 'championships': sorted({x[1] for x in l}), 'gain': round(float(v[0]), 1),
                                                  'error': round(float(v[1:].std()), 1) if len(v) > 1 else None,
                                                  'shown_there': round(float((v + own)[0]), 1)}
        for k in ('street', 'oval'):
            n = sum(x[4] == k for x in runs)
            if n:
                v = self.points * self.column('kind', d, k)
                out['on_%ss' % k] = {'races': n, 'gain': round(float(v[0]), 1), 'error': round(float(v[1:].std()), 1) if len(v) > 1 else None}
        return out


def championships(e, fields, names):
    """how strong each championship is: mean level of those who race in it, by season"""
    by = collections.defaultdict(dict)
    for (s, y), (v, n) in fields.items():
        by[s][y] = v, n
    out = []
    for s, l in by.items():
        v = sum(a * n for a, n in l.values()) / sum(n for _, n in l.values())
        value, error = e.told(v)
        recent = {y: e.told(a)[0] for y, (a, _) in sorted(l.items())}
        out.append({'id': s, 'name': names[s], 'level': value, 'error': error, 'by_season': recent})
    return sorted(out, key=lambda o: -o['level'])


def main():
    people, f1, races = Drivers(), F1(), all_races()
    from .formula_one import FormulaOne
    from .strength import Strength
    e = Everywhere(races, people, f1)
    got = unit(e.w, FormulaOne(f1, Strength(races, people.born, e.last), people.born, e.last), f1, e.last)
    print('points per unit %.1f, correlation %.2f, pairs %d' % got)
    fields = e.strengths()
    drivers = [e.driver(d, fields) for d in sorted(e.runs)]
    names = dict(opened(WORLD).execute('select id, name from series'))
    for name, content in (('everywhere.json', drivers), ('championships.json', championships(e, fields, names))):
        with open(os.path.join(OUT, name), 'w', encoding='utf-8') as f:
            f.write('[\n' + ',\n'.join(json.dumps(x, ensure_ascii=False, separators=(',', ':')) for x in content) + '\n]\n')
    print(len(drivers), 'drivers')


if __name__ == '__main__':
    main()
