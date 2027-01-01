"""Is the model of all races (world.py) better than the present method in Formula One, and outside it?
For each season Y everything is fitted on results up to Y - 1; then: who beats a team-mate in Y? Same duels and odds as test_forecast.py.
  method        version 2: team-mates in Formula One, other championships only to place newcomers
  world         the model of all races alone
  world start   version 2, but newcomers are placed by the model of all races, fitted without Formula One
  both          version 2 and world weighed together
  python3 -m skills.test_world_f1      two minutes on four cores -> data/skills/test_world.json"""
import collections
import json
import math
import os
import statistics as st
from multiprocessing import Pool

from .data import F1, Drivers, all_races
from .formula_one import FormulaOne
from .strength import Strength
from .test_forecast import clustered, logistic
from .test_world import load
from .world import Start, World

F, D, R = F1(), Drivers(), all_races()
YEARS = range(2012, 2027)


def season(year):
    h, scale = load()
    strength, world = Strength(R, D.born, year - 1), World(R, D.born, year - 1, h, F, scale=scale).fit()
    others = World([r for r in R if r[1] != 'f1'], D.born, year - 1, h, scale=scale).fit()
    old = FormulaOne(F, strength, D.born, year - 1, year)
    new = FormulaOne(F, Start(others, F.first, year - 1), D.born, year - 1, year)
    out = {}
    for a, b in sorted({(a['driver'], b['driver']) for a, b, _, _ in F.duels[year]}):
        v = [(lambda l: None if l is None else l + world.value('series', d, 'f1'))(world.level(d, year)) for d in (a, b)]
        out[a, b] = dict(pace=sum(old.pace_gap(year, a, b)[:2]) / 2, craft=old.expected.craft[a] - old.expected.craft[b], new=sum(new.pace_gap(year, a, b)[:2]) / 2,
                         new_craft=new.expected.craft[a] - new.expected.craft[b], world=0. if None in v else v[0] - v[1], lap=world.value('lap', a) - world.value('lap', b))
    duels = []
    known = {}
    for y, s, r, field in R:
        if y == year and s != 'f1' and y >= 2012:
            cars = collections.defaultdict(list)
            for d, t, _ in field:
                if t and (p := strength.forecast(d, year)) and (q := world.level(d, year)) is not None:
                    cars[t].append((d, p[0], q + world.value('series', d, s), (others.level(d, year) or 0.) + others.value('series', d, s)))
            duels += [((y, *sorted((a[0], b[0]))), a[1] - b[1], a[2] - b[2], a[3] - b[3]) for c in cars.values() for i, a in enumerate(c) for b in c[i + 1:]]
    return year, out, duels


def main():
    with Pool(4) as pool:
        got = pool.map(season, range(2026, 2005, -1), 1)
    known = {y: p for y, p, _ in got}
    out = {}
    models = {'method': (('pace', 'craft'), ('pace',)), 'world': (('world',), ('world', 'lap')), 'world start': (('new', 'new_craft'), ('new',)),
              'both': (('new', 'new_craft', 'world'), ('new', 'world'))}
    newcomer = lambda k: any(F.first[d] == k[0] and F.field[k[0]][d] >= 5 for d in k[1:])
    for which, place in enumerate(('place', 'qpos')):
        data = {y: [((y, a['driver'], b['driver']), known[y][a['driver'], b['driver']], a[place] < b[place]) for a, b, _, _ in F.duels[y] if a[place] and b[place]] for y in known}
        lost = collections.defaultdict(list)
        for name, keys in models.items():
            for y in YEARS:
                x = logistic([([p[q] for q in keys[which]], won) for z in range(2006, y) for _, p, won in data[z]])
                for k, p, won in data[y]:
                    m = sum(a * p[q] for a, q in zip(x, keys[which]))
                    lost[name].append((k, math.log(1 + math.exp(-m if won else m)), .5 if m == 0 else float((m > 0) == won)))
        for group, keep in (('all', lambda k: True), ('newcomers', newcomer)):
            t = out['%s, %s' % (('race', 'qualifying')[which], group)] = {}
            for name, l in lost.items():
                l = [v for v in l if keep(v[0])]
                t[name] = dict(duels=len(l), accuracy=round(st.mean(v[2] for v in l), 4), log_loss=round(st.mean(v[1] for v in l), 4),
                               gain=clustered([(a[0], b[1] - a[1]) for a, b in zip(l, [v for v in lost['method'] if keep(v[0])])]))
    rows = [d for _, _, l in got for d in l]
    half = {}
    for name, i in (('method', 1), ('world', 2), ('without F1', 3)):
        k = logistic([([r[i]], True) for r in rows[::7]])[0]
        half[name] = [(r[0], math.log(1 + math.exp(-k * r[i])), .5 if r[i] == 0 else float(r[i] > 0)) for r in rows]
    out['other championships, all'] = {n: dict(duels=len(l), accuracy=round(st.mean(v[2] for v in l), 4), log_loss=round(st.mean(v[1] for v in l), 4),
                                               gain=clustered([(a[0], b[1] - a[1]) for a, b in zip(l, half['method'])])) for n, l in half.items()}
    with open(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'data', 'skills', 'test_world.json'), 'w') as f:
        json.dump(out, f, indent=1)
        f.write('\n')
    for k, t in out.items():
        print(k)
        for n, v in t.items():
            print('   %-12s' % n, v)


if __name__ == '__main__':
    main()
