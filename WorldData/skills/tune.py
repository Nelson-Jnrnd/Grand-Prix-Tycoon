"""Choice of the settings of the second Pace model (pace.py): forecasts of the seasons 2008 to 2024, each from the seasons before it.
Never opens 2025 or 2026. Writes every setting tried. Two minutes on four cores.
  python3 -m skills.tune                 without lap times, for the main product
  python3 -m skills.tune --laps FOLDER [--laps-old FOLDER]     with them
At the end: the share of a forecast gap that is really there the next season (LASTING)."""
import argparse
import collections
import math
import os
import statistics as st
from multiprocessing import Pool

import numpy as np

from .data import F1, WORLD, Drivers, all_races, opened
from .pace import FREE, LAPS, Evidence, Pace
from .strength import Strength

YEARS = range(2024, 2007, -1)
ND = st.NormalDist()
KS = (.5, .7, .9, 1.1, 1.3, 1.6, 2., 2.5, 3.)       # how much a gap decides a duel is fitted, not given
GRID = dict(step=(.03, .045, .06, .08, .1), early=(.06, .1, .15, .2, .25), settle=(1., .8, .6, .4), keep=(1., .97, .94, .9), newcomer=(.1, .15, .2, .25, .3),
            unknown=(.1, .2, .35, .5), offset=(0.0001, .03, .05, .08, .12), pair=(0., .05, .08), source=(0., .03, .05, .08), fresh=(0., .1, .15, .2, .3),
            order=(.5, .7, 1., 1.3, 1.6, 2., 2.5))
WITH_LAPS = dict(order_with_laps=(0., .25, .5, 1.), clean=(1., 1.5, 2.5))


def begin(laps, old):
    global F, D, E, S
    F, D = F1(), Drivers()
    gaps = {}
    if laps:
        from . import laps as reader, race_pace
        t, _ = reader.table(F.rows, laps, old)
        gaps, _ = race_pace.all_gaps(t, F, dict(opened(WORLD).execute('select id, circuit_id from race')), 2024)
    for y in [y for y in F.duels if y > 2024]:
        del F.duels[y]
    E, S = Evidence(F, gaps), {}


def score(job):
    """season T: - log likelihood of the qualifying gaps, of the race gaps, of the duels; and the gaps themselves"""
    T, h = job
    if T not in S:
        S[T] = Strength(RACES[0], D.born, T - 1)
    m = Pace(F, E, S[T], D.born, T - 1, h, {x for k in E.pairs[T] for x in k})
    out, duels, rows = {'qualifying': 0., 'race': 0.}, np.zeros(len(KS)), []
    for (a, b), e in E.pairs[T].items():
        own = m.h['source'] ** 2 + m.common(a, b, T)
        for name, side in (('qualifying', 1), ('race', -1)):
            if name in e and e[name][2] >= 5:
                x, v = m.gap(a, b, T, side)
                v += own + e[name][1]
                out[name] += .5 * math.log(v) + (e[name][0] - x) ** 2 / 2 / v
                again = any(k in E.pairs[T - 1] for k in ((a, b), (b, a)))
                rows.append((x, v, e[name][0], again))
        x, v = m.gap(a, b, T, -1)
        won, n = (sum(z) for z in zip(*e['order']))
        for i, k in enumerate(KS):
            p = ND.cdf(k * x / math.sqrt(1 + k * k * (v + own)))
            duels[i] -= won * math.log(p) + (n - won) * math.log(1 - p)
    return out, duels, rows


RACES = []


def worker(laps, old):
    RACES.append(all_races())
    begin(laps, old)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--laps')
    parser.add_argument('--laps-old')
    args = parser.parse_args()
    grid = {**GRID, **(WITH_LAPS if args.laps else {})}
    with Pool(4, worker, (args.laps, args.laps_old)) as pool:
        def total(h):
            o = pool.map(score, [(T, h) for T in YEARS], 1)
            q, r, d = sum(x[0]['qualifying'] for x in o), sum(x[0]['race'] for x in o), float(sum(x[1] for x in o).min())
            return q + r + d / 3, 'qualifying %.1f race %.1f duels %.1f' % (q, r, d), [x for l in o for x in l[2]]     # duels repeat the gaps: a third
        h = dict(LAPS if args.laps else FREE)
        best, text, _ = total(h)
        print('start', h, round(best, 2), text, flush=True)
        for _ in range(4):
            before = best
            for k in grid:
                chosen = h[k]
                for v in grid[k]:
                    if v != h[k]:
                        new, text, _ = total({**h, k: v})
                        print('%s %s %.2f %s' % (k, v, new, text), flush=True)
                        if new < best - .05:
                            best, chosen = new, v
                h[k] = chosen
                print(' ->', k, h[k], round(best, 2), flush=True)
            if before - best < .05:
                break
        print('end', h, round(best, 2))
        rows = total(h)[2]
        for name, keep in (('all', lambda r: True), ('same pair again', lambda r: r[3]), ('new pair', lambda r: not r[3])):
            x, v, y = np.array([r[:3] for r in rows if keep(r)]).T
            print('share of a gap that lasts, %s: %.2f +- %.2f, %d gaps' % (name, (x * y / v).sum() / (x * x / v).sum(), (x * x / v).sum() ** -.5, len(x)))


if __name__ == '__main__':
    main()
