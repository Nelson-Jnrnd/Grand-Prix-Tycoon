"""Tests of Pace. Each season is forecast from the seasons before it, on the same pairs of team-mates: the mean of the two models (the
published value), each model alone, and the present rule of the game. Errors by pair and season. The odds of duels are learned on
earlier forecasts only (from 2008).
  python3 -m skills.test_pace [--laps FOLDER --laps-old FOLDER]        with --laps also measures race pace gaps"""
import argparse
import collections
import math
from multiprocessing import Pool

import numpy as np

from .data import F1, WORLD, Drivers, all_races, opened
from .estimate import ERROR_FACTOR, RACE_FACTOR, Data
from .formula_one import FormulaOne
from .pace import FREE, LAPS, LASTING, Pace
from .strength import Strength


def begin(laps, old):
    global D, SETS
    f1, people, races = F1(), Drivers(), all_races()
    D, SETS = Data(f1, people, races, {}), {}
    SETS['free'] = D.evidence, FREE
    if laps:
        from .laps import table
        circuit = dict(opened(WORLD).execute('select id, circuit_id from race'))
        SETS['laps'] = Data(f1, people, races, circuit, table(f1.rows, laps, old)[0]).evidence, LAPS


def bradley_terry(f1, last):
    """the rule of the game before: team-mates, half-life three seasons"""
    duels, s = collections.Counter(), collections.defaultdict(float)
    for y in f1.duels:
        for a, b, _, _ in f1.duels[y] if y <= last else ():
            if a['place'] and b['place']:
                k = (a['driver'], b['driver']) if a['place'] < b['place'] else (b['driver'], a['driver'])
                duels[k] += .5 ** ((last - y) / 3)
    for _ in range(600):
        slope, bend = collections.defaultdict(float), collections.defaultdict(lambda: 2.)
        for (a, b), w in duels.items():
            u = 1 / (1 + math.exp(s[a] - s[b]))
            slope[a] += w * u; slope[b] -= w * u
            bend[a] += w * u * (1 - u); bend[b] += w * u * (1 - u)
        for d in bend:
            s[d] += .7 * (slope[d] - 2 * s[d]) / bend[d]
    return s


def season(T):
    """{(T, a, b): {model: (gap in units of quality gaps %, error)}}, and what happened"""
    f1, strength = D.f1, Strength(D.races, D.people.born, T - 1)
    first, rule = FormulaOne(f1, strength, D.people.born, T - 1, T), bradley_terry(f1, T - 1)
    pairs = SETS.get('laps', SETS['free'])[0].pairs[T]
    out = {}
    for (a, b), e in pairs.items():
        if not e.get('qualifying') and not e['order'][0][1] + e['order'][1][1]:
            continue
        f, j, v = first.pace_gap(T, a, b)
        out[T, a, b] = {'first': ((f + j) / 2 * RACE_FACTOR, v * ERROR_FACTOR * RACE_FACTOR), 'rule': (rule[a] - rule[b], 1.)}
    new = {d for k in out for d in k[1:]}
    for name, (evidence, h) in SETS.items():
        m = Pace(f1, evidence, strength, D.people.born, T - 1, h, new)
        for k, x in out.items():
            g, v = m.gap(k[1], k[2], T)
            x['second, ' + name] = g * LASTING[name], math.sqrt(v)
            x['mean, ' + name] = tuple((p + q) / 2 for p, q in zip(x['first'], x['second, ' + name]))
    return out, {k: pairs[k[1:]] for k in out}


def fit(rows, m):
    k = 1.
    for _ in range(30):
        p = [1 / (1 + math.exp(-k * r[2][m][0])) for r in rows]
        k += sum((r[3] - q) * r[2][m][0] for q, r in zip(p, rows)) / sum(q * (1 - q) * r[2][m][0] ** 2 for q, r in zip(p, rows))
    return k


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--laps')
    parser.add_argument('--laps-old')
    args = parser.parse_args()
    G, seen = {}, {}
    with Pool(4, begin, (args.laps, args.laps_old)) as pool:
        for g, s in pool.map(season, range(2026, 2007, -1), 1):
            G.update(g); seen.update(s)
    models = sorted(next(iter(G.values())), key=lambda m: (m[:4] != 'mean', m))
    f1 = F1()
    for lo, hi in ((2012, 2024), (2025, 2026), (2012, 2026)):
        print('\n== seasons %d to %d' % (lo, hi))
        for source in ('qualifying', 'race'):
            K = [k for k in G if lo <= k[0] <= hi and seen[k].get(source, (0, 0, 0))[2] >= 5]
            if not K:
                continue
            y, noise = np.array([seen[k][source][0] for k in K]), np.array([seen[k][source][1] for k in K])
            print('%s gap, %d pairs, error of "no gap" %.3f %%' % (source, len(K), abs(y).mean()))
            for m in models:
                if m != 'rule':
                    x, e = np.array([G[k][m] for k in K]).T
                    z = abs(y - x) / np.sqrt(e ** 2 + noise)
                    print('   %-13s error %.3f %%  slope %.2f +- %.2f  inside 1 error %.0f %%, 2 errors %.0f %%' % (
                        m, abs(y - x).mean(), x @ y / (x @ x), math.sqrt(((y - x * (x @ y / (x @ x))) ** 2 * x ** 2).sum()) / (x @ x), 100 * (z < 1).mean(), 100 * (z < 2).mean()))
        for name, key in (('qualifying', 'qpos'), ('race', 'place')):
            R = [(y, (y, a['driver'], b['driver']), G[y, a['driver'], b['driver']], a[key] < b[key]) for y in range(2008, hi + 1)
                 for a, b, _, _ in f1.duels[y] if a[key] and b[key] and (y, a['driver'], b['driver']) in G]
            lost, keys = {m: [] for m in models}, [r[1] for y in range(lo, hi + 1) for r in R if r[0] == y]
            for m in models:
                for y in range(lo, hi + 1):
                    k = fit([r for r in R if r[0] < y], m)
                    lost[m] += [math.log(1 + math.exp(-k * r[2][m][0] if r[3] else k * r[2][m][0])) for r in R if r[0] == y]
            print('%s duels, %d: log loss, and what it saves on the first model' % (name, len(keys)))
            for m in models:
                d, total = np.array(lost['first']) - lost[m], collections.defaultdict(float)
                for k, v in zip(keys, d - d.mean()):
                    total[k] += v
                print('   %-13s %.4f  %+.4f +- %.4f' % (m, np.mean(lost[m]), d.mean(), math.sqrt(sum(v * v for v in total.values())) / len(d)))


if __name__ == '__main__':
    main()
