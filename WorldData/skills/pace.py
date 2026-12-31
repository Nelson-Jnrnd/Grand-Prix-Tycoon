"""Pace of every Formula One driver in every season, from qualifying, race laps and finishing places of team-mates in one system.
In % of lap time, + = faster. Everything uses results up to `last` only."""
import collections
import math
import statistics as st

import numpy as np

from .data import TYRES_2005
from .formula_one import JOINT

# Settings, chosen by tune.py on forecasts of the seasons 2008 to 2024 only; one set without lap times, one with
#   step, early     yearly random change of a driver, settled; on the way into the 2nd and 3rd season
#   settle          share of a driver's distance to the zero of the model that lasts from the first season to the second
#   keep            the same for all other years
#   newcomer, unknown   spread of a newcomer around the junior record; without one
#   offset          lasting difference between one lap and race, per driver, each side of Pace
#   pair, source    what a pair's season holds that is not the drivers: in both sources; in each
#   fresh           what a first season holds that does not last (new circuits, new car), per newcomer
#   order           finishing ahead: normal curve of this x race pace difference
#   order_with_laps weight of a finishing order when the same race also gave lap times
#   clean           multiplies the variance of the race gaps
FREE = dict(step=.06, early=.15, settle=.6, keep=1., newcomer=.2, unknown=.1, offset=.05, pair=0., source=.05, fresh=.15, order=.5, order_with_laps=1., clean=1.)
LAPS = dict(step=.045, early=.15, settle=.6, keep=1., newcomer=.2, unknown=.1, offset=.03, pair=.05, source=.05, fresh=.15, order=2.5, order_with_laps=1., clean=1.)
# Unexplained overconfidence: only this share of a forecast gap is there the next season (tune.py, 2008 to 2024; +- 0.06 both).
# Applied to forecasts only, never to a season already driven.
LASTING = {'free': .77, 'laps': .84}
PLACES = JOINT['race']          # chance to finish ahead = normal curve of this x gap in %, for the gap of one season alone
TYPICAL = 2.                    # junior strength of a typical newcomer
SAME_WEEKEND = .27              # correlation of the two gaps of one weekend (2023 and 2024)
EFFECTS = dict(level=(-.1, .2), junior=(.3, .3), second=(.1, .1), third=(.03, .1), young=(.03, .05), old=(-.02, .03))   # prior mean, spread
OLD, YOUNG = 35, 24


def robust(values, variances, knee=1.5):
    """mean of weekends that also hold outliers, its variance, and the spread of the weekends beyond `variances`"""
    x, v = np.array(values, float), np.array(variances, float)
    m = float(np.median(x))
    s2 = SPREAD ** 2
    for _ in range(12):
        t = np.sqrt(s2 + v)
        w = np.minimum(1, knee * t / np.maximum(1e-9, abs(x - m)))
        m = float((w * x / t ** 2).sum() / (w / t ** 2).sum())
        # one pair's spread is badly known: drawn to the usual one, worth eight weekends
        s2 = (8 * SPREAD ** 2 + (np.minimum(1, w) * np.maximum(0, (x - m) ** 2 - v)).sum()) / (8 + len(x))
    return m, 1.1 / float((1 / (s2 + v)).sum())


SPREAD = .42                    # % from weekend to weekend, both sources


class Evidence:
    """what the seasons hold about pairs of team-mates; independent of the settings"""
    def __init__(self, f1, laps=None):
        self.pairs = collections.defaultdict(dict)      # year -> (a, b) -> qualifying, race: (gap, variance, weekends); order: wins, races
        laps, found = laps or {}, set()
        for year, duels in f1.duels.items():
            q, r, w = (collections.defaultdict(list) for _ in range(3))
            for a, b, gap, wet in duels:
                k = a['driver'], b['driver']
                g = laps.get((year, a['race'], *k))
                if g:
                    found.add((year, a['race'], *k))
                    r[k].append((-g[0], g[1]))
                if gap is not None and not wet:
                    q[k].append((-gap, 0.))
                if a['place'] and b['place'] and a['page'] != TYRES_2005:
                    w[k].append((a['place'] < b['place'], bool(g)))
            for k in q.keys() | r.keys() | w.keys():
                e = {}
                for name, l in (('qualifying', q[k]), ('race', r[k])):
                    if l:
                        e[name] = (*robust(*zip(*l)), len(l))
                e['order'] = [(sum(x for x, g in w[k] if g == had), sum(g == had for _, g in w[k])) for had in (False, True)]
                e['both'] = min(len(q[k]), len(r[k]))
                self.pairs[year][k] = e
        lost = laps.keys() - found
        if lost:
            raise ValueError('%d of %d race gaps belong to no pair of team-mates, first %s' % (len(lost), len(laps), min(lost)))
        self.used = len(found)


def measured(e, source):
    """gap of a pair in one season from that season alone, in %, and its error: qualifying, places and, if there, race laps; no prior,
    no other season. None without a lap time. The grid helps the finish, so the sources are not quite independent and the error a little small"""
    names = [k for k in ('qualifying', 'race') if k in e]
    if not names:
        return None
    cov = np.diag([e[k][1] + source ** 2 for k in names])
    if len(names) == 2:
        q, r = e['qualifying'], e['race']
        cov[0, 1] = cov[1, 0] = SAME_WEEKEND * math.sqrt(q[1] * r[1]) * e['both'] / math.sqrt(q[2] * r[2])
    W = np.linalg.inv(cov)
    weight, pull = float(W.sum()), float((W @ [e[k][0] for k in names]).sum())
    won, races = (sum(o[i] for o in e['order']) for i in (0, 1))
    gap, information, nd = pull / weight, 0., st.NormalDist()
    for _ in range(50):
        m = max(-3., min(3., PLACES * gap))
        p, f = nd.cdf(m), nd.pdf(m)
        information = races * (PLACES * f) ** 2 / (p * (1 - p))
        slope = PLACES * f * (won / p - (races - won) / (1 - p))
        gap += (pull - weight * gap + slope) / (weight + information)
    return gap, 1 / math.sqrt(weight + information)


class Pace:
    def __init__(self, f1, evidence, strength, born, last, settings=None, newcomers=()):
        h = self.h = {**FREE, **(settings or {})}
        self.f1, self.last = f1, last
        seasons = collections.defaultdict(set)
        for y, pairs in evidence.pairs.items():
            if y <= last:
                for k in pairs:
                    for d in k:
                        seasons[d].add(y)
        for y, c in f1.field.items():
            if y <= last:
                for d, n in c.items():
                    if n:
                        seasons[d].add(y)
        self.raced = {d: sorted(ys) for d, ys in seasons.items()}
        for d in list(seasons):                         # and what is expected of each the season after
            seasons[d] |= {y + 1 for y in seasons[d]}
        for d in newcomers:
            seasons[d].add(last + 1)
        first = {d: min(ys) for d, ys in seasons.items()}
        self.index = {}
        for y, d in sorted((y, d) for d, ys in seasons.items() for y in ys):
            self.index[d, y] = len(self.index)
        for d in sorted(seasons):
            self.index['offset', d] = len(self.index)
        for e in EFFECTS:
            self.index[e] = len(self.index)
        n = len(self.index)
        P, b = np.zeros((n, n)), np.zeros(n)
        def add(terms, value, variance):
            for u, f in terms:
                b[u] += f * value / variance
                for v, g in terms:
                    P[u, v] += f * g / variance
        i = self.index
        for e, (m, s) in EFFECTS.items():
            add([(i[e], 1.)], m, s * s)
        for d, ys in sorted(seasons.items()):
            ys = sorted(ys)
            add([(i['offset', d], 1.)], 0., h['offset'] ** 2)
            s = strength.forecast(d, ys[0]) if ys[0] > 2000 else None
            if ys[0] == 2000:
                add([(i[d, 2000], 1.)], 0., .25 ** 2)
            elif s:
                add([(i[d, ys[0]], 1.), (i['level'], -1.), (i['junior'], TYPICAL - s[0])], 0., h['newcomer'] ** 2)
            else:
                add([(i[d, ys[0]], 1.), (i['level'], -1.)], 0., h['unknown'] ** 2)
            for y, z in zip(ys, ys[1:]):
                keep = h['keep'] ** (z - y) * (h['settle'] if y == first[d] > 2000 else 1.)
                terms, v = collections.Counter(), 0.
                for u in range(y + 1, z + 1):
                    new = first[d] > 2000 and u - first[d] <= 2
                    v += (h['early'] if new else h['step']) ** 2
                    if new:
                        terms['second' if u - first[d] == 1 else 'third'] += 1
                    age = u - born[d] if born.get(d) else 28
                    if age < YOUNG or age >= OLD:
                        terms['young' if age < YOUNG else 'old'] += 1
                add([(i[d, z], 1.), (i[d, y], -keep)] + [(i[t], -c) for t, c in sorted(terms.items())], 0., v)
        own = h['source'] ** 2
        orders = []
        for y in sorted(evidence.pairs):
            if y > last:
                continue
            for (a, c), e in sorted(evidence.pairs[y].items()):
                common = self.common(a, c, y)
                pace, off = ((i[a, y], 1.), (i[c, y], -1.)), ((i['offset', a], 1.), (i['offset', c], -1.))
                rows, values, cov = [], [], np.zeros((2, 2))
                for name, sign in (('qualifying', 1), ('race', -1)):
                    if name in e:
                        m, v, _ = e[name]
                        rows.append([*pace, *((u, sign * f) for u, f in off)])
                        values.append(m)
                        cov[len(rows) - 1, len(rows) - 1] = v * (h['clean'] if name == 'race' else 1.) + own
                if rows:
                    k = len(rows)
                    if k == 2:
                        q, r = e['qualifying'], e['race']
                        cov[0, 1] = cov[1, 0] = SAME_WEEKEND * math.sqrt(q[1] * r[1] * h['clean']) * e['both'] / math.sqrt(q[2] * r[2])
                    W = np.linalg.inv(cov[:k, :k] + common)
                    for x in range(k):
                        for z in range(k):
                            for u, f in rows[x]:
                                b[u] += f * W[x, z] * values[z]
                                for t, g in rows[z]:
                                    P[u, t] += f * g * W[x, z]
                (w0, n0), (w1, n1) = e['order']
                won, races = w0 + h['order_with_laps'] * w1, n0 + h['order_with_laps'] * n1
                if races > 0 and h['order']:
                    orders.append(([*pace, *((u, -f) for u, f in off)], won, races, common))
        base, right = P, b
        x = np.linalg.solve(base, right)
        nd = st.NormalDist()
        for _ in range(6 if orders else 0):
            P, b = base.copy(), right.copy()
            k = h['order']
            for terms, won, races, common in orders:
                m = max(-3., min(3., k * sum(f * x[u] for u, f in terms)))
                p, f = nd.cdf(m), nd.pdf(m)
                info = races * f * f / (p * (1 - p))
                value = (m + (won / p - (races - won) / (1 - p)) * f / info) / k
                variance = 1 / info / k ** 2 + common + own
                for u, g in terms:
                    b[u] += g * value / variance
                    for v, q in terms:
                        P[u, v] += g * q / variance
            x = np.linalg.solve(P, b)
        self.x, self.cov = x, np.linalg.inv(P)

    def common(self, a, b, year):
        """variance of a pair's season that is not the drivers"""
        return self.h['pair'] ** 2 + self.h['fresh'] ** 2 * sum(self.f1.first.get(d) == year > 2000 for d in (a, b))

    def effects(self):
        return {e: (round(float(self.x[self.index[e]]), 3), round(float(self.cov[self.index[e], self.index[e]] ** .5), 3)) for e in EFFECTS}

    def combination(self, terms):
        """mean and variance of a sum of factor x unknown"""
        v = np.zeros(len(self.x))
        for k, f in terms.items():
            v[self.index[k]] += f
        return float(v @ self.x), float(v @ self.cov @ v)

    def gap(self, a, b, year, side=0):
        """a less b in % and variance; side 1 = qualifying, -1 = race, 0 = Pace"""
        return self.combination({(a, year): 1., (b, year): -1., ('offset', a): side, ('offset', b): -side})

    def to_field(self, d, year, field, side=0):
        terms = collections.Counter({(k, year): -1 / len(field) for k in field})
        terms[d, year] += 1
        if side:
            terms.update({('offset', k): -side / len(field) for k in field})
            terms['offset', d] += side
        return self.combination(terms)
