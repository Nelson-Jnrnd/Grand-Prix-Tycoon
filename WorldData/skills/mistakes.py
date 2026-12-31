"""Consistency: mistakes, not lap spread; needs lap times. Three kinds, counted apart: slow = an isolated lap at least 1 % slower than
the driver's own stint, alone on the track, with recovery; cut = a lap deleted for track limits; crash = retirement by a spin or an
accident without another car."""
import collections
import math
import re
import statistics as st

import numpy as np

SLOW = 1.0          # % slower than the line of the stint
ALONE = re.compile('accident|spun|spin|crash|gravel', re.I)


def lap_errors(t):
    """{(race, driver): (slow laps, clean laps looked at, deleted laps, green laps)}"""
    out = collections.defaultdict(lambda: [0, 0, 0, 0])
    order = np.lexsort((t['lap'], t['driver'], t['race']))
    ok = t['green'] & ~t['into'] & ~t['out'] & (t['lap'] > 2)
    for race, d, cut in zip(t['race'][ok], t['driver'][ok], t['deleted'][ok]):
        out[race, d][2] += int(cut)
        out[race, d][3] += 1
    stints = collections.defaultdict(list)
    for i in order:
        if ok[i] and 0 <= t['tyre'][i] < 4:
            stints[t['race'][i], t['driver'][i], t['stint'][i]].append(i)
    for (race, d, _), l in stints.items():
        l = np.array(l)
        if len(l) < 7:
            continue
        x, y = t['lap'][l].astype(float), 100 * np.log(t['time'][l])
        for j in range(1, len(l) - 1):
            near = [k for k in range(max(0, j - 4), min(len(l), j + 5)) if k != j]
            usual = np.median(y[near])
            if len(near) < 5 or t['gap'][l[j]] < 1.5 or t['lapped'][l[j]]:      # alone at the start, and not let by a leader
                continue
            out[race, d][1] += 1
            others = y[j - 1] - usual < .5 and y[j + 1] - usual < .7
            out[race, d][0] += int(y[j] - usual > SLOW and others)
    return dict(out)


def rates(rows, driver, car, start=1.):
    """Poisson: log rate = log exposure + season + experience + car of the season + driver, the last two drawn to zero with the given
    spreads. rows: (year, team, driver, experience 0-1, events, exposure). Returns ({driver: (log rate, variance)}, experience
    effect, evidence, function giving the expected events of other rows)"""
    index = {'experience': 0}
    for r in rows:
        for k in (r[0], ('car', r[0], r[1]), ('driver', r[2])):
            index.setdefault(k, len(index))
    def design(rows):
        X = np.zeros((len(rows), len(index)))
        for i, r in enumerate(rows):
            X[i, 0] = r[3]
            for k in (r[0], ('car', r[0], r[1]), ('driver', r[2])):
                if k in index:
                    X[i, index[k]] = 1
        return X
    X, n, base = design(rows), np.array([r[4] for r in rows], float), np.log(np.array([r[5] for r in rows], float))
    prior = np.diag([1 / start ** 2 if k == 'experience' else .1 if not isinstance(k, tuple) else 1 / (car if k[0] == 'car' else driver) ** 2 for k in index])
    b = np.zeros(len(index))
    mean = np.log(n.sum() / np.exp(base).sum())
    for _ in range(25):
        mu = np.exp(np.clip(X @ b + base + mean, -20, 20))
        A = (X * mu[:, None]).T @ X + prior
        step = np.linalg.solve(A, X.T @ (n - mu) - prior @ b)
        b += step * min(1, 2 / np.abs(step).max())
    mu = np.exp(X @ b + base + mean)
    evidence = float((n * np.log(mu) - mu).sum() - .5 * b @ prior @ b + .5 * (np.linalg.slogdet(prior)[1] - np.linalg.slogdet(A)[1]))
    V = np.linalg.inv(A)
    return ({k[1]: (float(b[i]), float(V[i, i])) for k, i in index.items() if isinstance(k, tuple) and k[0] == 'driver'}, (float(b[0]), float(V[0, 0] ** .5)),
            evidence, lambda rows: np.exp(design(rows) @ b + mean) * np.array([r[5] for r in rows], float))


SPREADS = dict(crash=dict(driver=.1, car=.3), slow=dict(driver=.25, car=.3), cut=dict(driver=.3, car=.3))       # chosen on 2020 to 2024


class Combined:
    """mean log rate of the three kinds. Accidents: experience and hardly any own record; the two others: own record"""
    def __init__(self, f1, errors, last):
        self.f1, self.kinds = f1, {}
        for kind, h in SPREADS.items():
            l = self.rows(f1, errors, kind, last)
            if l:
                own, experience, _, _ = rates(l, **h)
                self.kinds[kind] = own, experience[0] if kind == 'crash' else 0.

    @staticmethod
    def rows(f1, errors, kind, last):
        total = collections.defaultdict(lambda: [0, 0, []])
        for r in f1.rows:
            if r['year'] > last or not r['started'] or r['team'] is None:
                continue
            m = errors.get((r['race'], r['driver']))
            if kind == 'crash':
                n, of = int(r['status'] == 'Ret' and bool(ALONE.search(r['end'] or '')) and 'ollision' not in r['end']), 1
            elif m and (kind == 'slow' or r['year'] >= 2023):       # before, nobody wrote down the deleted laps
                n, of = m[:2] if kind == 'slow' else m[2:]
            else:
                continue
            t = total[r['year'], r['team'], r['driver']]
            t[0] += n; t[1] += of; t[2].append(experienced(f1, r['driver'], r['experience']))
        return [(*k, st.mean(x), n, of) for k, (n, of, x) in sorted(total.items()) if of]

    def rate(self, d, starts):
        """log rate against an average driver, and its variance"""
        l = [(own.get(d, (0., SPREADS[k]['driver'] ** 2)), effect) for k, (own, effect) in self.kinds.items()]
        return sum(m + e * experienced(self.f1, d, starts) for (m, _), e in l) / len(l), sum(v for (_, v), _ in l) / len(l) ** 2

    def points(self, d, year, field, starts, spread):
        """points above the mean of the field, `spread` points for one true spread of the field (that of the estimates plus their doubt)"""
        l = [self.rate(k, starts(k)) for k in field]
        true = math.sqrt(st.pvariance([m for m, _ in l]) + st.mean(v for _, v in l))
        m, v = self.rate(d, starts(d))
        return -(m - st.mean(m for m, _ in l)) * spread / true, math.sqrt(v) * spread / true, 'experience and accidents alone' + (', slow laps, laps deleted' if len(self.kinds) > 1 else '')


def experienced(f1, d, starts):
    """0 at the first start, 1 from the hundredth; those already there in 2000 count as experienced"""
    return 1. if f1.first.get(d) == 2000 else min(starts, 100) / 100
