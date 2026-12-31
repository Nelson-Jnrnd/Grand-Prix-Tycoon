"""Race pace: for each weekend and pair of team-mates, how much faster one was on laps that both drove at the same time, each alone
on the track."""
import collections
import math

import numpy as np

CLEAR = 1.5         # seconds behind the car ahead, at both ends of the lap
SLOWEST = 1.05      # times the pair's best lap
FEWEST = 8          # laps for a weekend to count
KNEE = 1.5          # Huber, in robust standard deviations
BLOCK = 5           # neighbouring laps taken together: they are not independent


def pairs(t, wet=False, clear=CLEAR):
    """a before b by number, as in F1.duels. [(year, race, a, b, laps [(lap, difference % (a slower: +), age difference, compound a, compound b)])]"""
    ok = t['green'] & ~t['into'] & ~t['out'] & ~t['lapped'] & (t['lap'] > 2) & (t['gap'] > clear) & (t['gap_end'] > clear)
    ok &= (t['tyre'] >= 4) if wet else (t['tyre'] < 4) & (t['tyre'] >= 0)
    out, team = [], t['team']
    by = collections.defaultdict(dict)
    for i in np.nonzero(ok)[0]:
        by[t['year'][i], t['race'][i], team[i]].setdefault(t['driver'][i], {})[t['lap'][i]] = i
    for (y, r, _), cars in sorted(by.items(), key=lambda k: str(k[0])):
        cars = sorted(cars.items(), key=lambda c: c[0])
        for i, (a, la) in enumerate(cars):
            for b, lb in cars[i + 1:]:
                both = sorted(la.keys() & lb.keys())
                if not both:
                    continue
                best = min(min(t['time'][la[n]], t['time'][lb[n]]) for n in both)
                l = [(n, 100 * (t['time'][la[n]] - t['time'][lb[n]]) / best, t['age'][la[n]] - t['age'][lb[n]], t['tyre'][la[n]], t['tyre'][lb[n]])
                     for n in both if max(t['time'][la[n]], t['time'][lb[n]]) < SLOWEST * best and (not wet or t['tyre'][la[n]] == t['tyre'][lb[n]])]
                if l:
                    out.append((y, r, a, b, l))
    return out


def weekends(found, circuit, fewest=FEWEST, spread=.03):
    """{(year, race, a, b): (gap %, variance of it from the laps, laps)}, + = a slower. Wear and compounds are shared by all pairs of
    a season; wear also differs by circuit, drawn to the season with `spread` (% a lap)."""
    out = {}
    for year in sorted({f[0] for f in found}):
        mine = [f for f in found if f[0] == year and len(f[4]) >= fewest]
        if not mine:
            continue
        places = sorted({circuit[f[1]] for f in mine})
        n, m = len(mine), len(places)
        rows, y, group, lap = [], [], [], []
        for i, f in enumerate(mine):
            for k, d, age, ca, cb in f[4]:
                x = np.zeros(4 + m)
                x[0] = age / 10
                x[4 + places.index(circuit[f[1]])] = age / 10
                for c, s in ((ca, 1), (cb, -1)):
                    if c in (1, 3):
                        x[1 + (c == 3)] += s
                rows.append(x); y.append(d); group.append(i); lap.append(k)
        X, y, group, lap = np.array(rows), np.array(y), np.array(group), np.array(lap)
        w, prior = np.ones(len(y)), np.diag([1., 1., 1., 1.] + [1 / (10 * spread) ** 2] * m)
        s = .4
        for _ in range(30):
            total = np.bincount(group, w, n)
            mx = np.array([np.bincount(group, w * X[:, j], n) for j in range(X.shape[1])]).T / total[:, None]
            my = np.bincount(group, w * y, n) / total
            Z, v = X - mx[group], y - my[group]
            b = np.linalg.solve((Z * w[:, None]).T @ Z / s ** 2 + prior, (Z * w[:, None]).T @ v / s ** 2)
            g = my - mx @ b
            e = y - X @ b - g[group]
            s = 1.4826 * float(np.median(np.abs(e)))
            w = np.minimum(1, KNEE * s / np.maximum(1e-9, np.abs(e)))
        for i, f in enumerate(mine):
            k = group == i
            blocks = collections.defaultdict(list)
            for u, p, q in zip(lap[k], e[k], w[k]):
                blocks[u // BLOCK].append(p * q)
            v = sum(sum(l) ** 2 for l in blocks.values()) / w[k].sum() ** 2         # errors of a block move together
            usual = 2. * s * s / k.sum()                                            # few blocks: drawn to the usual value
            out[f[:4]] = float(g[i]), (len(blocks) * v + 4 * usual) / (len(blocks) + 4), int(k.sum())
        out['wear', year] = b[:3] / np.array([10, 1, 1]), s
    return out


def all_gaps(t, f1, circuit, last=9999):
    """from the table of laps.py: ({(year, race, a, b): (gap, variance, laps)}, the table with the team of each car)"""
    team = {(r['race'], r['driver']): r['team'] for r in f1.rows}
    who = list(zip(t['race'].tolist(), t['driver'].tolist()))
    keep = np.array([team.get(k) is not None and y <= last for k, y in zip(who, t['year'].tolist())])
    t = {k: v[keep] for k, v in t.items()}
    t['team'] = np.array([team[k] for k, ok in zip(who, keep) if ok])
    return {k: v for k, v in weekends(pairs(t), circuit).items() if k[0] != 'wear'}, t
