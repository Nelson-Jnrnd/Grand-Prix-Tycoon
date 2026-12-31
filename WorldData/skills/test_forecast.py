#!/usr/bin/env python3
"""Tests of the method. Every number for season Y (2012 to 2026) comes from results up to Y - 1 only; the odds are calibrated on the
forecasts of earlier seasons (from 2006). Two minutes on four cores.
  python3 -m skills.test_forecast                                  # data/skills/test_results.json, one minute on four cores
  python3 -m skills.test_forecast blind    with settings found on earlier seasons only (tune_first.py) -> test_results_blind.json
  python3 -m skills.test_forecast early    with more change in the first seasons (tune_first.py early, not adopted) -> test_results_early.json"""
import collections
import json
import math
import os
import random
import statistics as st
import sys
from multiprocessing import Pool

from skills.data import F1, TYRES_2005, Drivers, all_races
from skills.formula_one import FormulaOne, robust_mean
from skills.network import Normal
from skills.strength import Strength

F, D, R = F1(), Drivers(), all_races()
YEARS = range(2012, 2027)
# found by tune_first.py on 2006-2011, used until 2018; and on 2006-2018, used from 2019
BLIND = {2018: dict(growth=2., rookie=.72, step=.0002), 2026: dict(growth=1.5, rookie=.54, step=.0005)}


class Flat:
    """for comparison: every newcomer gets the average of the newcomers"""
    def __init__(self, strength, last):
        known = [s[0] for d, y in F.first.items() if 2000 < y <= last and (s := strength.forecast(d, y))]
        self.average = st.mean(known), .1

    def forecast(self, d, year):
        return self.average


def present_rule(last):
    """the rule of extract.py: Bradley-Terry over team-mates, half-life three seasons"""
    duels, s = collections.Counter(), collections.defaultdict(float)
    for y in F.duels:
        for a, b, _, _ in F.duels[y] if y <= last else ():
            if a['place'] and b['place']:
                k = (a['driver'], b['driver']) if a['place'] < b['place'] else (b['driver'], a['driver'])
                duels[k] += .5 ** ((last - y) / 3)
    for _ in range(600):
        slope, bend = collections.defaultdict(float), collections.defaultdict(lambda: 2.)
        for (a, b), w in duels.items():
            u = 1 / (1 + math.exp(s[a] - s[b]))
            slope[a] += w * u
            slope[b] -= w * u
            bend[a] += w * u * (1 - u)
            bend[b] += w * u * (1 - u)
        for d in bend:
            s[d] += .7 * (slope[d] - 2 * s[d]) / bend[d]
    return s


def season(year):
    strength = Strength(R, D.born, year - 1)
    chosen = next(v for y, v in BLIND.items() if year <= y) if 'blind' in sys.argv else dict(early=4., who='season 3') if 'early' in sys.argv else None
    new, flat, old = FormulaOne(F, strength, D.born, year - 1, year, chosen), FormulaOne(F, Flat(strength, year - 1), D.born, year - 1, year, chosen), present_rule(year - 1)
    e, out = new.expected, dict(pairs={}, mistakes=[], slope=new.slope, outside=[])
    for a, b in sorted({(a['driver'], b['driver']) for a, b, _, _ in F.duels[year]}):
        by_filter, by_joint, error = new.pace_gap(year, a, b)
        f, j, _ = flat.pace_gap(year, a, b)
        out['pairs'][a, b] = dict(pace=(by_filter + by_joint) / 2, filter=by_filter, joint=by_joint, error=error, flat=(f + j) / 2, craft=e.craft[a] - e.craft[b],
                                  flat_craft=flat.expected.craft[a] - flat.expected.craft[b], wet=e.wet[a] - e.wet[b], old=old[a] - old[b])
    before = {r['driver']: r['experience'] for r in reversed(F.rows) if r['year'] == year}
    for d, n in sorted(F.field[year].items()):
        if n:
            k = sum(r['error'] for r in F.rows if r['year'] == year and r['driver'] == d)
            whole, _ = new.mistake_ratio(d, year, before[d] + n / 2)
            out['mistakes'].append((d, n, k, new.mistake_ratio(None, year, 1000 if F.first[d] == 2000 else before[d] + n / 2)[0], whole))
    known = {}
    for y, s, race, field in R:
        if y == year and s != 'f1' and y >= 2012:
            cars = collections.defaultdict(list)
            for d, t, _ in field:
                if d not in known:
                    known[d] = strength.forecast(d, year)
                if t and known[d]:
                    cars[t].append(known[d][0])
            out['outside'] += [x - y for c in cars.values() for i, x in enumerate(c) for y in c[i + 1:]]
    out['outside'] = (len(out['outside']), sum(x > 0 for x in out['outside']))
    return year, out


def logistic(rows):
    """odds of finishing ahead, no constant: rows of (numbers, won)"""
    x = [0.] * len(rows[0][0])
    for _ in range(8):
        s = Normal(len(x))
        for i in range(len(x)):
            s.add((i,), (1,), 0., 100.)
        for v, won in rows:
            m = max(-8., min(8., sum(a * b for a, b in zip(x, v))))
            p = 1 / (1 + math.exp(-m))
            s.add(range(len(x)), v, m + (won - p) / (p * (1 - p)), 1 / (p * (1 - p)))
        x = s.solve()
    return x


def clustered(items):
    """mean and standard error; items (cluster, value): the races of one pair and season move together"""
    total, count = collections.defaultdict(float), collections.Counter()
    for k, v in items:
        total[k] += v
        count[k] += 1
    n = len(items)
    m = sum(total.values()) / n
    return [round(m, 4), round(math.sqrt(sum((total[k] - m * count[k]) ** 2 for k in total)) / n, 4)]


def correlation(rows):
    """about zero, because the order inside a pair is arbitrary; rows (x, y, weight)"""
    xy, xx, yy = (sum(f(r) * r[2] for r in rows) for f in (lambda r: r[0] * r[1], lambda r: r[0] ** 2, lambda r: r[1] ** 2))
    return round(xy / math.sqrt(xx * yy), 3)


def main():
    with Pool(4) as pool:
        known = dict(pool.map(season, range(2026, 2005, -1), 1))
    pair = lambda y, a, b: known[y]['pairs'][a['driver'], b['driver']]
    newcomer = lambda k: any(F.first[d] == k[0] and F.field[k[0]][d] >= 5 for d in k[1:])
    out, gain = {}, {}
    race, quali = collections.defaultdict(list), collections.defaultdict(list)
    for y in known:
        for a, b, _, _ in F.duels[y]:
            k = y, a['driver'], b['driver']
            if a['place'] and b['place']:
                race[y].append((k, pair(y, a, b), a['place'] < b['place'], a['grid_score'] - b['grid_score'], a, b))
            if a['qpos'] and b['qpos']:
                quali[y].append((k, pair(y, a, b), a['qpos'] < b['qpos'], 0., a, b))
    models = {'method': ('pace', 'craft'), 'filter alone': ('filter', 'craft'), 'joint alone': ('joint', 'craft'), 'no junior record': ('flat', 'flat_craft'),
              'present rule': ('old',), 'pace without racecraft': ('pace',)}
    for name, data in (('race', race), ('qualifying', quali)):
        lost = {}
        for model, keys in models.items():
            keys = keys if name == 'race' else keys[:1]
            if name == 'qualifying' and model == 'pace without racecraft':
                continue
            for y in YEARS:
                x = logistic([([p[q] for q in keys], won) for z in range(2006, y) for _, p, won, *_ in data[z]])
                for k, p, won, *_ in data[y]:
                    m = sum(a * p[q] for a, q in zip(x, keys))
                    lost.setdefault(model, []).append((k, math.log(1 + math.exp(-m if won else m)), .5 if m == 0 else float((m > 0) == won)))
        for group, keep in (('all', lambda k: True), ('newcomers', newcomer)):
            table = {}
            for model, l in lost.items():
                l = [v for v in l if keep(v[0])]
                table[model] = dict(duels=len(l), accuracy=round(st.mean(v[2] for v in l), 4), log_loss=round(st.mean(v[1] for v in l), 4))
                if model != 'method':
                    ours = [v for v in lost['method'] if keep(v[0])]
                    table[model]['gain of the method'] = clustered([(a[0], b[1] - a[1]) for a, b in zip(ours, l)])
            out['%s, %s' % (name, group)] = table
    # size of the gaps and their errors
    gaps = collections.defaultdict(list)
    for y in known:
        for a, b, gap, wet in F.duels[y]:
            if gap is not None and not wet:
                gaps[y, a['driver'], b['driver']].append(-gap)
    noise = {y: 1.4826 * st.median(abs(g - st.median(l)) for k, l in gaps.items() if k[0] == y and len(l) >= 8 for g in l) for y in known}
    seen = {k: (known[k[0]]['pairs'][k[1:]], st.median(l), robust_mean(l, noise[k[0]]), 1.2 * noise[k[0]] ** 2 / len(l)) for k, l in gaps.items() if len(l) >= 5}
    late = {k: v for k, v in seen.items() if k[0] >= 2012}
    size = lambda rows: dict(pairs=len(rows), method=round(st.mean(abs(m - p['pace']) for p, m, _, _ in rows), 3), filter=round(st.mean(abs(m - p['filter']) for p, m, _, _ in rows), 3),
                             joint=round(st.mean(abs(m - p['joint']) for p, m, _, _ in rows), 3), no_junior_record=round(st.mean(abs(m - p['flat']) for p, m, _, _ in rows), 3),
                             no_gap=round(st.mean(abs(m) for _, m, _, _ in rows), 3), real_over_forecast=round(sum(m * p['pace'] for p, m, _, _ in rows) / sum(p['pace'] ** 2 for p, _, _, _ in rows), 2))
    out['season gap in %, mean error'] = {'all': size(list(late.values())), 'newcomers': size([v for k, v in late.items() if newcomer(k)])}
    missed = lambda rows: math.sqrt(max(0, st.mean((g - p['pace']) ** 2 - n for p, _, g, n in rows)))
    claimed = lambda rows: math.sqrt(st.mean(p['error'] ** 2 for p, *_ in rows))
    out['error of a forecast gap in %, measurement noise removed'] = {
        name: dict(real=round(missed(rows), 3), claimed_by_the_models=round(claimed(rows), 3), factor=round(missed(rows) / claimed(rows), 2))
        for name, rows in (('settled drivers, 2006-2011', [v for k, v in seen.items() if k[0] < 2012 and not newcomer(k)]), ('settled drivers', [v for k, v in late.items() if not newcomer(k)]),
                           ('with a newcomer', [v for k, v in late.items() if newcomer(k)]))}
    # racecraft given the grid as well
    lost = {}
    for name, keys in (('grid', ()), ('grid and pace', ('pace',)), ('grid, pace and racecraft', ('pace', 'craft'))):
        for y in YEARS:
            x = logistic([([g] + [p[q] for q in keys], won) for z in range(2006, y) for _, p, won, g, *_ in race[z]])
            for k, p, won, g, a, b in race[y]:
                m = sum(u * v for u, v in zip(x, [g] + [p[q] for q in keys]))
                lost.setdefault(name, []).append((k, math.log(1 + math.exp(-m if won else m))))
    champion = D.by_wikidata['Q2239218']        # the strongest value in racecraft and wet: does the result hold without?
    diff = [(a[0], b[1] - a[1]) for a, b in zip(lost['grid, pace and racecraft'], lost['grid and pace'])]
    out['racecraft'] = {'log loss': {n: round(st.mean(v for _, v in l), 4) for n, l in lost.items()}, 'gain': clustered(diff),
                        'gain without the strongest driver': clustered([v for v in diff if champion not in v[0]])}
    # mistakes
    rows = {'constant': [], 'experience': [], 'experience and own record': []}
    for y in YEARS:
        m = known[y]['mistakes']
        for i, name in enumerate(rows):
            weight = [n * (1., x[0], x[1])[i] for _, n, _, *x in m]
            scale = sum(k for _, _, k, *_ in m) / sum(weight)       # the rate of the season itself is not what is tested
            rows[name] += [(d, k * math.log(w * scale) - w * scale) for (d, n, k, *_), w in zip(m, weight)]
    total = lambda a, b: (lambda g, l: [round(g[0] * len(l), 1), round(g[1] * len(l), 1)])(clustered(l := [(p[0], p[1] - q[1]) for p, q in zip(rows[a], rows[b])]), l)
    out['mistakes, gain in log likelihood (clusters: drivers)'] = {'mistakes': sum(k for y in YEARS for _, _, k, *_ in known[y]['mistakes']), 'experience over constant': total('experience', 'constant'),
                                                                   'own record over experience': total('experience and own record', 'experience'), 'both': total('experience and own record', 'constant')}
    # wet
    out['wet'] = {}
    for name, skip in (('all', None), ('without the strongest driver', champion)):
        e, own = collections.defaultdict(list), collections.defaultdict(list)
        for y in YEARS:
            for a, b, gap, wet in F.duels[y]:
                if wet and gap is not None and skip not in (a['driver'], b['driver']):
                    p, k = pair(y, a, b), (y, a['driver'], b['driver'])
                    e['dry pace less no difference'].append((k, abs(-gap) - abs(-gap - p['pace'])))
                    e['growth of the gap'].append((k, abs(-gap - p['pace']) - abs(-gap - known[y]['slope'] * p['pace'])))
                    e['own part'].append((k, abs(-gap - known[y]['slope'] * p['pace']) - abs(-gap - known[y]['slope'] * p['pace'] - p['wet'])))
                    own[k].append((p['wet'], max(-2.5, min(2.5, -gap - known[y]['slope'] * p['pace']))))
        out['wet'][name] = dict(duels=len(e['own part']), lower_error_in_percent_of_lap={n: clustered(l) for n, l in e.items()},
                                correlation_of_own_part=correlation([(l[0][0], st.mean(v for _, v in l), len(l)) for l in own.values()]))
    n, right = (sum(known[y]['outside'][i] for y in YEARS) for i in (0, 1))
    out['team-mates outside Formula One'] = dict(duels=n, accuracy=round(right / n, 4))
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'data', 'skills', 'test_results%s.json' % ''.join('_' + a for a in sys.argv[1:])), 'w') as f:
        json.dump(out, f, indent=1)
        f.write('\n')
    print(json.dumps(out, indent=1))


if __name__ == '__main__':
    main()
