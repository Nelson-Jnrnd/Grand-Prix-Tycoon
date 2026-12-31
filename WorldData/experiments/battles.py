"""Racecraft: laps started within a second of the car ahead, and whether the place changed hands. Theory, part C."""
import collections
import math

import numpy as np

CLOSE = 1.0             # seconds at the start of the lap


def day_pace(t, fewest=5, unit=.35):
    """{(race, driver): (pace that day in % against the field, + = faster, variance)} from all clean laps of a race: lap number,
    tyre, tyre age and driver explain the time"""
    out = {}
    ok = t['green'] & ~t['into'] & ~t['out'] & (t['lap'] > 2) & (t['gap'] > 1.5) & (t['gap_end'] > 1.5) & (t['age'] >= 0)
    for race in sorted(set(t['race'][ok].tolist())):
        k = np.nonzero(ok & (t['race'] == race))[0]
        dry = t['tyre'][k] < 4
        k = k[dry] if dry.mean() > .5 else k[~dry]
        if len(k) < 60:
            continue
        time = 100 * np.log(t['time'][k])
        k, time = k[time < np.median(time) + 5], time[time < np.median(time) + 5]
        drivers, d = np.unique(t['driver'][k], return_inverse=True)
        laps, n = np.unique(t['lap'][k], return_inverse=True)
        a, b = len(drivers), len(laps)
        X = np.zeros((len(k), a + b + 4))
        r = np.arange(len(k))
        X[r, d], X[r, a + n] = 1, 1
        X[:, a + b] = t['age'][k] / 10
        for j, c in enumerate((1, 3, 5)):
            X[:, a + b + 1 + j] = t['tyre'][k] == c
        prior = np.diag([.5] * a + [1e-4] * b + [4., 1., 1., 1.])
        # neighbouring laps must be alike: ties lap numbers that few cars drove clean
        for j in range(b - 1):
            w = 4. / (laps[j + 1] - laps[j])
            prior[a + j, a + j] += w; prior[a + j + 1, a + j + 1] += w
            prior[a + j, a + j + 1] -= w; prior[a + j + 1, a + j] -= w
        y, w = time - np.median(time), np.ones(len(k))
        for _ in range(8):
            A = (X * w[:, None]).T @ X / unit ** 2 + prior
            z = np.linalg.solve(A, (X * w[:, None]).T @ y / unit ** 2)
            e = np.abs(y - X @ z)
            w = np.minimum(1, .5 / np.maximum(1e-9, e))
        v = np.diag(np.linalg.inv(A))
        count = np.bincount(d, minlength=a)
        m = z[:a] - np.median(z[:a])
        for i, x in enumerate(drivers):
            if count[i] >= fewest:
                out[race, x] = float(-m[i]), float(3 * v[i] + .1 ** 2)
    return out


def battles(t, qualifying, faults=()):
    """one row a battle: (year, race, attacker, defender, passed, speed difference %, tyre age difference, softer, lap, gap)"""
    pace, where, out = day_pace(t), {}, []
    for i in range(len(t['lap'])):
        where[t['race'][i], t['driver'][i], t['lap'][i]] = i
    def speed(race, d):
        """clean laps of the day, drawn to the qualifying gap to the field"""
        q = qualifying.get((race, d))
        r = pace.get((race, d))
        if r is None:
            return None if q is None else .6 * q
        w = .35 ** 2 / (.35 ** 2 + r[1])
        return w * r[0] + (1 - w) * (.6 * q if q is not None else 0.)
    use = t['green'] & ~t['into'] & ~t['out'] & (t['lap'] > 1) & (t['gap'] < CLOSE) & (t['ahead'] != -1)
    counted = {}
    for i in np.nonzero(use)[0]:
        race, a, d, n = t['race'][i], t['driver'][i], t['ahead'][i], t['lap'][i]
        j = [where.get((race, x, m)) for x, m in ((d, n), (a, n + 1), (d, n + 1))]
        if None in j or t['team'][i] == t['team'][j[0]]:
            continue
        if any(t['into'][k] or t['out'][k] or not t['green'][k] for k in j):
            continue
        k = [where.get((race, x, n + 1)) for x in (a, d)]
        end = [t['end'][x] for x in k]
        slow = max(t['time'][k[0]] / t['time'][i], t['time'][k[1]] / t['time'][j[0]], t['time'][j[0]] / t['time'][i])
        if not end[0] or not end[1] or slow > 1.08:           # someone in trouble: not a battle
            continue
        s = speed(race, a), speed(race, d)
        if None in s:
            continue
        soft = {1: 1, 2: 0, 3: -1}
        if counted.get((race, a, d)) == n - 1:                  # the same two cars, one lap later: the same trial
            continue
        counted[race, a, d] = n
        out.append((int(t['year'][i]), race, a, d, end[0] < end[1], s[0] - s[1],
                    float(t['age'][j[0]] - t['age'][i]) if t['age'][i] >= 0 and t['age'][j[0]] >= 0 else 0.,
                    soft.get(t['tyre'][i], 0) - soft.get(t['tyre'][j[0]], 0), int(n), float(t['gap'][i]), t['team'][i], t['team'][j[0]]))
    return out


def craft(rows, circuit, spread=.2, car=.3, team=.2, place=.7):
    """logistic model of the pass: circuit, year, speed, tyres, the car of the season, what a team's cars keep, the two drivers. Returns the coefficients,
    {driver: (skill in log-odds, variance)}, a function giving the log-odds of other rows, the evidence for the spreads"""
    who, cars = sorted({r[2] for r in rows} | {r[3] for r in rows}), sorted({(r[0], x) for r in rows for x in r[10:12]})
    spots, years = sorted({circuit[r[1]] for r in rows}), sorted({r[0] for r in rows})
    index = {}
    for k in ['one', 'speed', 'age', 'soft', 'gap', 'early'] + [('spot', c) for c in spots] + years + [('car', *c) for c in cars] + [('team', c) for c in sorted({c[1] for c in cars})] + [('driver', d) for d in who]:
        index[k] = len(index)
    def design(rows):
        X = np.zeros((len(rows), len(index)))
        for i, (y, r, a, d, _, s, age, soft, lap, gap, ca, cd) in enumerate(rows):
            X[i, :6] = 1, s, age / 10, soft, gap - .6, lap < 6
            for u, f in ((('spot', circuit[r]), 1), (y if y in index else years[-1], 1), (('car', y, ca), 1), (('car', y, cd), -1), (('team', ca), 1), (('team', cd), -1), (('driver', a), 1), (('driver', d), -1)):
                if u in index:
                    X[i, index[u]] = f
        return X
    size = dict(spot=place, car=car, team=team, driver=spread)
    prior = np.diag([1 / (10. if k == 'one' else 3. if isinstance(k, str) else .5 if not isinstance(k, tuple) else size[k[0]]) ** 2 for k in index])
    X, won = design(rows), np.array([r[4] for r in rows], float)
    b = np.zeros(len(index))
    for _ in range(12):
        p = 1 / (1 + np.exp(-X @ b))
        A = (X * (p * (1 - p))[:, None]).T @ X + prior
        b += np.linalg.solve(A, X.T @ (won - p) - prior @ b)
    p = 1 / (1 + np.exp(-X @ b))
    cov = np.linalg.inv(A)
    evidence = float(np.where(won > 0, np.log(p), np.log(1 - p)).sum() - .5 * b @ prior @ b + .5 * (np.linalg.slogdet(prior)[1] - np.linalg.slogdet(A)[1]))
    return b[:6], {k[1]: (float(b[i]), float(cov[i, i])) for k, i in index.items() if isinstance(k, tuple) and k[0] == 'driver'}, lambda rows: design(rows) @ b, evidence
