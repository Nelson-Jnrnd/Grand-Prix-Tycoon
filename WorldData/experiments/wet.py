"""WetWeather: what team-mates gain on each other on a wet track beyond their dry gap. Theory, part E."""
import collections

import numpy as np


NOISE = .95            # % from one wet session to another


def sessions(f1, race_gaps, dry, last, noise=NOISE):
    """[(year, a, b, wet gap less dry gap in %, + = a gains in the wet, variance)]; dry(year, a, b, side) -> (gap, variance)"""
    out = []
    for year in sorted(f1.duels):
        if year > last:
            continue
        for a, b, gap, wet in f1.duels[year]:
            k = a['driver'], b['driver']
            if gap is not None and wet:
                g, v = dry(year, *k, 1)
                out.append((year, *k, max(-2., min(2., -gap - g)), v + noise ** 2))
            r = race_gaps.get((year, a['race'], *k))
            if r:
                g, v = dry(year, *k, -1)
                out.append((year, *k, max(-2., min(2., -r[0] - g)), v + r[1] + .5 ** 2))
    return out


def fit(rows, spread, usual=.0):
    """{driver: (extra in the wet, variance)}, log evidence. Gaps also grow by a common share in the wet: that is not skill"""
    who = sorted({d for r in rows for d in r[1:3]})
    i = {d: n for n, d in enumerate(who)}
    P, b, e = np.eye(len(who)) / spread ** 2, np.zeros(len(who)), 0.
    for _, a, c, g, v in rows:
        h = np.zeros(len(who)); h[i[a]], h[i[c]] = 1, -1
        P += np.outer(h, h) / v; b += h * g / v; e -= .5 * (np.log(v) + g * g / v)
    x = np.linalg.solve(P, b); V = np.linalg.inv(P)
    e += .5 * b @ x - .5 * np.linalg.slogdet(P)[1] - len(who) * np.log(spread)
    return {d: (float(x[n]), float(V[n, n])) for d, n in i.items()}, float(e)
