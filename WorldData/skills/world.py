"""One model of every race of every championship, Formula One included.

What is explained is the finishing ORDER of each race, so a place counts for what the opponents of that race are worth. Read from the last
place up: of the drivers not yet placed, the chance to be the last is exp(-u) over the sum of the others (Plackett-Luce, reversed). Read from
the winner down, one bad race of a good driver weighs far too much, and forecasts are worse (METHOD.md).
  u = scale(championship) x [ level(driver, year) + championship(driver, series) + form(driver, series, year) + circuit(driver, circuit)
                              + kind(driver, street or oval) + weekend(driver, circuit, year, series) + car(team, year, series) + car at circuit ]
Every term but the scale is drawn to zero (or to its neighbour in time) by a prior, so a driver with few races stays near the average of
those who start in the same championship. Drivers who change championship, and drivers who share a car, tie everything together.
Retirements are not places: they are left out here. One system, solved by Newton steps and conjugate gradients."""
import collections
import json
import math
import os
import re

import numpy as np

from .data import HERE, NORMAL, WORLD, opened
from .strength import AGES, group

# variances of the priors, in units of level; chosen on hidden races and hidden seasons (test_world.py)
H = dict(step=.05, start=.5, series=.03, circuit=.01, kind=.03, weekend=.06, car=.10, car_kept=.6, grow=1 / 50., level=1.,
         top_car=1.0, f1_car=1.5, top_car_circuit=.05, lap=.05, form=.02, link='order', back=1., noise=1.15)
TOP = {'f1', 'indycar', 'fe', 'irl', 'champcar', 'sf', 'fnippon'}         # championships where cars differ most
STREET = re.compile(r'^Streets? of|street|Monaco|\bPau\b|Guia|Macau|Marina Bay|Baku|Jeddah|Las Vegas|Norisring|Surfers|Adelaide Street|Port Imperial|Belle Isle'
                    r'|Exhibition Place|Albert Park|Miami International Autodrome|Gilles|E-Prix|Tempelhof|Invalides|Valencia Street|Long Beach|Sochi', re.I)


def merged_circuits(db):
    """circuit id -> (key, name, street?); two records within 2 km are one place"""
    rows = db.execute('select c.id, c.name, c.latitude, c.longitude, count(r.id) from circuit c left join race r on r.circuit_id = c.id group by c.id '
                      'order by count(r.id) desc, c.id').fetchall()
    out, seen = {}, []
    for i, name, lat, lon, _ in rows:
        key = i
        if lat is not None:
            for k, a, b in seen:
                if abs(a - lat) < .02 and abs(b - lon) * math.cos(math.radians(lat)) < .02:
                    key = k
                    break
            else:
                seen.append((i, lat, lon))
        out[i] = key
    names = {i: n for i, n, *_ in rows}
    return {i: (k, names[k]) for i, k in out.items()}, {i: bool(STREET.search(names[i])) for i in names}


OVAL = re.compile(r'Speedway|Superspeedway|Milwaukee|Oval|Nazareth|Pikes Peak|Gateway|World Wide Technology|Motor Mile|Lausitz.*oval', re.I)
NOT_OVAL = re.compile(r'Fuji|Sonoma|Infineon|Bira|Baku|Sydney|Fuji International|Charlotte Motor Speedway Road|Calder|Korea', re.I)


class World:
    def __init__(self, races, born, last=9999, h=None, f1=None, hidden=(), scale=None, poles=True):
        """races: of data.all_races(). f1: data.F1, adds its qualifying orders. hidden: races left out (to test)."""
        h = self.h = {**H, **(h or {})}
        self.born, self.last = born, last
        db = opened(WORLD)
        place, street = merged_circuits(db)
        circuit = {r: c for r, c in db.execute('select id, circuit_id from race')}
        self.where = {r: place[c][0] if c else None for r, c in circuit.items()}
        self.circuit_name = {k: n for k, n in place.values()}
        self.kind = {}
        for r, c in circuit.items():
            n = self.circuit_name.get(self.where[r], '') if c else ''
            self.kind[r] = 'street' if c and street[c] else None
        ov = {s for s in ('indycar', 'irl', 'champcar', 'indynxt', 'usf2000', 'usfpro', 'atlantic')}
        for r, s in db.execute('select a.id, s.series_id from race a join season s on s.id = a.season_id'):
            n = self.circuit_name.get(self.where[r], '')
            if s in ov and OVAL.search(n) and not NOT_OVAL.search(n):
                self.kind[r] = 'oval'
        db.close()
        use = [(y, s, r, [(d, t) for d, t, _ in f], 'race') for y, s, r, f in races if y <= last and r not in hidden]
        if f1:
            quali = collections.defaultdict(list)
            for r in f1.rows:
                if r['qpos'] and r['year'] <= last and r['race'] not in hidden:
                    quali[r['year'], r['race']].append((r['qpos'], r['driver'], (r['team'], 1) if r['team'] is not None else None))
            for (y, r), l in sorted(quali.items()):
                use.append((y, 'f1', r, [(d, t) for _, d, t in sorted(l, key=lambda x: (x[0], x[1]))], 'lap'))
        self.races = use
        self.index = index = {}
        def at(*k):
            return index.setdefault(k, len(index))
        # drivers and years
        entries = collections.Counter((d, y, s) for y, s, _, f, _ in use for d, _ in f)
        years, debut = collections.defaultdict(set), {}
        for (d, y, s), n in sorted(entries.items(), key=lambda e: (e[0][1], -e[1], e[0][0], e[0][2])):
            years[d].add(y)
            debut.setdefault(d, s)
        self.years, self.debut = {d: sorted(v) for d, v in sorted(years.items())}, debut
        for d, ys in self.years.items():
            for y in ys:
                at('level', d, y)
        # the rows of results: a column per part of u
        cols, lengths, group_of, self.groups = [], [], [], {}
        for y, s, r, field, what in use:
            c, k = self.where.get(r), self.kind.get(r)
            lengths.append(len(field))
            group_of.append(self.groups.setdefault((s, what), len(self.groups)))
            for d, t in field:
                row = [index['level', d, y], at('series', d, s), at('weekend', d, c if c else -r, y, s)]
                row.append(at('circuit', d, c) if c else -1)
                row.append(at('kind', d, k) if k else -1)
                row.append(at('car', s, t, y) if t else -1)
                row.append(at('car at', s, t, y, c) if t and c and s in TOP and h['top_car_circuit'] else -1)
                row.append(at('lap', d) if what == 'lap' else -1)
                row.append(at('form', d, s, y))
                cols.append(row)
        for s in sorted({*debut.values()}):
            at('start', s)
        for i in range(len(AGES)):
            at('growth', i)
            at('age', i)
        self.size = n = len(index)
        C = np.array(cols, np.int64)
        C[C < 0] = n                        # one more place, always zero
        self.C = C
        lengths = np.array(lengths)
        self.begin = np.concatenate([[0], np.cumsum(lengths)[:-1]])
        self.race_of = np.repeat(np.arange(len(lengths)), lengths)
        self.end = self.begin + lengths - 1
        self.width, self.place_of = int(lengths.max()), np.arange(len(C)) - self.begin[self.race_of]
        self.group_of = np.array(group_of)
        size = np.repeat(lengths, lengths)
        levels = {(i, n): 1.28 * NORMAL.inv_cdf(1 - (i + .5) / n) for n in set(lengths.tolist()) for i in range(n)}
        self.target = np.array([levels[i, n] for i, n in zip(self.place_of.tolist(), size.tolist())])
        self.group_row = self.group_of[self.race_of]
        self._priors()
        self.k = np.array([math.exp((scale or {}).get(g, 0.)) for g in self.groups])

    def age_group(self, d, year):
        b = self.born.get(d)
        return group(year - b if b else None)

    def _priors(self):
        h, index, R, I, F, V, P = self.h, self.index, 0, [], [], [], []
        rows = []
        def add(terms, variance):
            i = len(P)
            P.append(1 / variance)
            for u, f in terms:
                rows.append(i); I.append(u); F.append(f)
        for d, ys in self.years.items():
            add([(index['level', d, ys[0]], 1.), (index['start', self.debut[d]], -1.), (index['age', self.age_group(d, ys[0])], -1.)], h['start'])
            for y, z in zip(ys, ys[1:]):
                grown = collections.Counter(index['growth', self.age_group(d, u)] for u in range(y + 1, z + 1))
                add([(index['level', d, z], 1.), (index['level', d, y], -1.), *((u, -float(c)) for u, c in grown.items())], h['step'] * (z - y))
        one = dict(form=h['form'], series=h['series'], circuit=h['circuit'], kind=h['kind'], weekend=h['weekend'], lap=h['lap'], start=h['level'], growth=h['grow'], age=.1)
        one['car at'] = h['top_car_circuit'] or 1.
        for key, i in index.items():
            if key[0] == 'car':
                _, s, t, y = key
                v, before = h['f1_car'] if s == 'f1' else h['top_car'] if s in TOP else h['car'], index.get(('car', s, t, y - 1))
                if before is None:
                    add([(i, 1.)], v)
                else:
                    add([(i, 1.), (before, -h['car_kept'])], v * (1 - h['car_kept'] ** 2))
            elif key[0] in one:
                add([(i, 1.)], one[key[0]])
        self.pr, self.pi, self.pf, self.pp = np.array(rows), np.array(I), np.array(F), np.array(P)

    # ---- pieces of the likelihood
    def u(self, x):
        return np.append(x, 0.)[self.C].sum(1) * self.k[self.group_row]

    # Three ways to read an order. 'order': the two Plackett-Luce models, from the winner down and from the last up, weighed 1 - back and back:
    # alone, the first punishes a last place hard and the second overrates a win. 'score': places as normal scores, least squares.
    def evidence(self, u):
        """(loss, slope, curvature as a function, diagonal of the curvature)"""
        if self.h['link'] == 'score':
            n = (self.end - self.begin + 1)[self.race_of]
            mean = lambda v: np.bincount(self.race_of, v)[self.race_of] / n
            r, q = self.target - u, 1 / self.h['noise']
            r = r - mean(r)
            return .5 * q * (r * r).sum(), q * r, lambda w: q * (w - mean(w)), q * (1 - 1 / n)
        total = None
        for weight, sign in ((1 - self.h['back'], 1), (self.h['back'], -1)):
            if not weight:
                continue
            down, up = (self.to_come, self.so_far) if sign == 1 else (self.so_far, self.to_come)
            v = sign * u
            top = np.maximum.reduceat(v, self.begin)[self.race_of]
            e = np.exp(np.maximum(v - top, -30.))
            s = down(e)
            a = up(1 / s)
            part = (weight * (np.log(s) + top - v).sum(), weight * sign * (1 - e * a),
                    lambda w, e=e, s=s, a=a, down=down, up=up, weight=weight: weight * e * (a * w - up(down(e * w) / s / s)), weight * (e * a - e * e * up(1 / s ** 2)))
            total = part if total is None else (total[0] + part[0], total[1] + part[1], lambda w, f=total[2], g=part[2]: f(w) + g(w), total[3] + part[3])
        return total

    def grid(self, v):
        g = np.zeros((len(self.begin), self.width))
        g[self.race_of, self.place_of] = v
        return g

    def to_come(self, v):
        """sum from this place to the last, in each race"""
        return np.cumsum(self.grid(v)[:, ::-1], 1)[:, ::-1][self.race_of, self.place_of]

    def so_far(self, v):
        return np.cumsum(self.grid(v), 1)[self.race_of, self.place_of]

    def spread(self, g):
        """from rows of results back to the unknowns"""
        g = g * self.k[self.group_row]
        out = np.zeros(self.size + 1)
        for j in range(self.C.shape[1]):
            out += np.bincount(self.C[:, j], g, self.size + 1)
        return out[:-1]

    def prior_times(self, x):
        e = np.bincount(self.pr, self.pf * x[self.pi], len(self.pp)) * self.pp
        return np.bincount(self.pi, self.pf * e[self.pr], self.size)

    def loss(self, x):
        q = np.bincount(self.pr, self.pf * x[self.pi], len(self.pp))
        return float(self.evidence(self.u(x))[0] + .5 * (self.pp * q * q).sum())

    def curve(self, x):
        _, slope, bend, d = self.evidence(self.u(x))
        def times(v):
            return self.spread(bend(np.append(v, 0.)[self.C].sum(1) * self.k[self.group_row])) + self.prior_times(v)
        d = d * self.k[self.group_row] ** 2
        diagonal = np.zeros(self.size + 1)
        for j in range(self.C.shape[1]):
            diagonal += np.bincount(self.C[:, j], d, self.size + 1)
        diagonal = diagonal[:-1] + np.bincount(self.pi, self.pf ** 2 * self.pp[self.pr], self.size)
        return self.spread(slope) - self.prior_times(x), times, diagonal

    @staticmethod
    def gradients(times, b, diagonal, tolerance, limit=3000):
        x, r = np.zeros_like(b), b.copy()
        z = r / diagonal
        p, rz = z.copy(), r @ z
        goal = rz * tolerance ** 2
        for _ in range(limit):
            if rz <= goal:
                break
            ap = times(p)
            a = rz / (p @ ap)
            x += a * p
            r -= a * ap
            z = r / diagonal
            new = r @ z
            p = z + new / rz * p
            rz = new
        return x

    def fit(self, steps=40, tolerance=.02, start=None):
        x = np.zeros(self.size) if start is None else start
        before = self.loss(x)
        for i in range(steps):
            g, times, diagonal = self.curve(x)
            step = self.gradients(times, g, diagonal, tolerance)
            t = 1.
            while not (after := self.loss(x + t * step)) <= before and t > .01:
                t /= 2
            x = x + t * step
            done, before = before - after < 1e-3, after
            if done:
                break
        self.x = x
        return self

    def draws(self, n, seed=1, tolerance=.005):
        """n draws of the error of the unknowns (Gaussian around the solution): solve with the noise of the evidence and of the priors"""
        rng = np.random.default_rng(seed)
        _, times, diagonal = self.curve(self.x)
        u, out = self.u(self.x), []
        for _ in range(n):
            g = sum(math.sqrt(w) * sign * self._choice_noise(rng, sign * u, sign) for w, sign in ((1 - self.h['back'], 1), (self.h['back'], -1)) if w)
            b = self.spread(g) + np.bincount(self.pi, self.pf * (rng.standard_normal(len(self.pp)) * np.sqrt(self.pp))[self.pr], self.size)
            out.append(self.gradients(times, b, diagonal, tolerance))
        return np.array(out)

    def _choice_noise(self, rng, v, sign):
        """at each place draw a driver among those still to be placed and take off the chance of each: covariance = curvature"""
        e = np.exp(np.maximum(v - np.maximum.reduceat(v, self.begin)[self.race_of], -30.))
        down, up = (self.to_come, self.so_far) if sign == 1 else (self.so_far, self.to_come)
        s = down(e)
        rows = self.grid(s)[self.race_of]
        inside = np.arange(self.width) < (self.end - self.begin + 1)[self.race_of][:, None]
        height = (rng.random(len(e)) * s)[:, None]
        if sign == 1:                                       # sums fall with the place: the last one above the height
            pick = np.maximum((inside & (rows > height)).sum(1) - 1, self.place_of)
        else:                                               # sums rise with the place: the first one above the height
            pick = np.minimum((inside & (rows <= height)).sum(1), self.place_of)
        return np.bincount(pick + self.begin[self.race_of], minlength=len(e)) - e * up(1 / s)

    # ---- use
    def value(self, *key):
        i = self.index.get(key)
        return 0. if i is None else float(self.x[i])

    def level(self, d, year, x=None):
        """level expected in `year`, from the seasons up to it"""
        x = self.x if x is None else x
        ys = [y for y in self.years.get(d, ()) if y <= year]
        if not ys:
            return None
        v = x[self.index['level', d, ys[-1]]]
        return float(v + sum(x[self.index['growth', self.age_group(d, u)]] for u in range(ys[-1] + 1, year + 1)))


class Start:
    """Where a newcomer of Formula One stands, from other championships, on the scale that formula_one.py and pace.py expect (TYPICAL = mean newcomer).
    `world` must be fitted without Formula One: else the first seasons there would count twice. draws: errors of each driver, else one for all."""
    SLOPE, VARIANCE = .4, .1

    def __init__(self, world, first, last, draws=0):
        self.world, self.years, self.last, self.errors = world, world.years, last, None
        newcomers = [d for d, y in first.items() if 2000 < y <= last + 1 and min(world.years.get(d, (9999,))) < y]
        self.middle = sum(world.level(d, first[d] - 1) for d in newcomers) / len(newcomers)
        if draws:
            at = [world.index['level', d, [y for y in world.years[d] if y < first[d]][-1]] for d in newcomers]
            e = world.draws(draws)
            self.errors = e - e[:, at].mean(1)[:, None]         # against the mean newcomer: what moves everybody alike does not count

    def forecast(self, d, year):
        v = self.world.level(d, year - 1)
        if v is None:
            return None
        last = [y for y in self.years[d] if y < year][-1]
        more = self.world.h['step'] * (year - last)
        known = self.VARIANCE if self.errors is None else self.SLOPE ** 2 * (float(self.errors[:, self.world.index['level', d, last]].var()) + more)
        return 2. + self.SLOPE * (v - self.middle), known


def settings():
    with open(os.path.join(HERE, 'world_settings.json')) as f:
        s = json.load(f)
    return s['variances'], {tuple(g.split('/')): v for g, v in s['scale'].items()}
