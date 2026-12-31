#!/usr/bin/env python3
"""Choice of settings of the pace estimate on the forecasts of earlier seasons only (2006 to 2011, or to 2018), one season ahead.
  python3 -m skills.tune_first          growth, rookie and step of the joint estimate; the results are BLIND in test_forecast.py
  python3 -m skills.tune_first early    do drivers in their first seasons change more than settled ones? (EARLY in formula_one.py)
Not needed to compute the skills. One to three minutes on four cores."""
import math
import statistics as st
import sys
from multiprocessing import Pool

from skills.data import F1, Drivers, all_races
from skills.formula_one import FormulaOne, Joint, robust_mean
from skills.strength import Strength

START = dict(growth=1., rookie=.6, step=.004)
F, D, R, READY = F1(), Drivers(), all_races(), {}


def prepare(year):
    s = Strength(R, D.born, year - 1)
    return year, (s, FormulaOne(F, s, D.born, year - 1, year).expected.filter)


def forecast(job):
    year, settings = job
    strength, filtered = READY[year]
    if 'early' in settings:             # the only setting that the filter shares
        filtered = FormulaOne(F, strength, D.born, year - 1, year, settings).expected.filter
    joint = Joint(F, strength, D.born, year - 1, year, settings)
    gaps, races = {}, []
    for a, b, gap, wet in F.duels[year]:
        k = a['driver'], b['driver']
        x = (filtered[k[0]] - filtered[k[1]] + joint.value(k[0], year) - joint.value(k[1], year)) / 2
        if gap is not None and not wet:
            gaps.setdefault(k, (x, []))[1].append(-gap)
        if a['place'] and b['place']:
            races.append((x, a['place'] < b['place']))
    return [(x, robust_mean(l, .5), len(l)) for x, l in gaps.values()], races


def likelihood(out):
    """- log likelihood of who finished ahead and of the season's qualifying gaps"""
    gaps, races = [g for o in out for g in o[0]], [r for o in out for r in o[1]]
    k = 1.8
    for _ in range(10):
        p = [1 / (1 + math.exp(-k * x)) for x, _ in races]
        k += sum((w - q) * x for q, (x, w) in zip(p, races)) / sum(q * (1 - q) * x * x for q, (x, _) in zip(p, races))
    race = -sum(math.log(1 / (1 + math.exp(-k * x if w else k * x))) for x, w in races)
    gap = sum((g - x) ** 2 / (.04 + .4 / n) for x, g, n in gaps) / 2
    slope = sum(x * g for x, g, _ in gaps) / sum(x * x for x, _, _ in gaps)
    return race + gap, 'race %.1f gap %.1f slope of real on forecast gaps %.2f, race %.2f' % (race, gap, slope, k)


def loss(pool, settings, last):
    return likelihood(pool.map(forecast, [(y, settings) for y in range(last, 2005, -1)], 1))


def search(pool, last, settings):
    best, h = loss(pool, settings, last), dict(settings)
    print(last, 'start', best)
    for size in (1., .5):
        for key in ('growth', 'rookie', 'step'):
            for sign in (-1, 1):
                moved = False
                while True:
                    t = {**h, key: h[key] + sign * size * dict(growth=.25, rookie=.12)[key] if key != 'step' else h[key] * math.exp(sign * size * .7)}
                    new = loss(pool, t, last)
                    if t['growth'] < 0 or t[key] > 3 or new[0] > best[0] - .1:
                        break
                    best, h, moved = new, t, True
                if moved:
                    break
    print(last, 'end', best, {k: round(v, 4) for k, v in h.items()}, flush=True)


if __name__ == '__main__':
    with Pool(4) as pool:
        READY.update(pool.map(prepare, range(2018, 2005, -1), 1))
    with Pool(4) as pool:
        if sys.argv[1:] == ['early']:
            for who in ('season 3', 'season 4', 'under 25'):
                for times in (1., 2., 4., 8., 16., 32.) if who == 'season 3' else (2., 4., 8., 16., 32.):
                    out = pool.map(forecast, [(y, {**START, 'early': times, 'who': who}) for y in range(2018, 2005, -1)], 1)
                    print(who, times, '| 2006-2011 %.1f' % likelihood(out[-6:])[0], '| 2006-2018 %.1f %s' % likelihood(out), flush=True)
        else:
            for last in map(int, sys.argv[1:] or (2011, 2018)):
                search(pool, last, START)
