"""Pace split into three ratings that a circuit mixes: SlowCorners, FastCorners, StreetCircuits. See METHOD_FACTORS.md.

A dry qualifying gap to the team-mate, less the average gap of the pair's season, is explained by two lasting differences of each driver:
  d = FastCorners less SlowCorners,  h = StreetCircuits less an average open circuit        (% of lap time, + = faster)
  gap(circuit) = level of the pair's season + x (d_i - d_j) + w_street (h_i - h_j) + noise,   x = w_fast - (1 - w_street) FAST_SHARE
Priors draw both to zero. Everything uses seasons up to `last` only, and only the qualifying times of data/f1extra.sqlite."""
import collections
import json
import os
import statistics as st

import numpy as np

from .estimate import PACE_POINT
from .pace import robust

RATINGS = ('SlowCorners', 'FastCorners', 'StreetCircuits')
FIRST = 2006                    # first season with one format of qualifying
FAST_SHARE = .486               # average share of the fast corners in the corner time
PRIOR_CORNERS, PRIOR_STREET = .15, .17      # spread of d and h between drivers, %. This is the shrinkage
CUT, USUAL, WORTH = 1., .43, 8  # a gap further than CUT % from the pair's average is cut; usual noise of one weekend, worth WORTH weekends
ENOUGH = 8                      # dry weekends of a pair in a season
OTHER_LAYOUT = {(2010, 18), (2020, 18, 'last')}    # Sakhir: long lap of 2010, outer lap of the second race of 2020
# `game` version: the measured profiles times one common factor, as large as these two allow: points between a driver's best and worst game
# circuit, median of the drivers who have a profile, and most for anyone. Under FLAT dry weekends (three seasons) there is no profile.
SWING, TOP, FLAT = 3.5, 8., 60
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'circuit_weights.json'), encoding='utf-8') as f:
    WEIGHTS = json.load(f)
CIRCUITS = {i: (c['circuit'], c['weights']) for c in WEIGHTS['circuits'] for i in c['circuit_ids']}
GAME = {name: c['weights'] for name, c in WEIGHTS['game_circuits'].items()}
MEAN_WEIGHT = {k: st.mean(w[k] for w in GAME.values()) for k in RATINGS}        # Pace = this mix of the three = average of the six circuits


def at(ratings, weights):
    return sum(weights[k] * ratings[k] for k in RATINGS)


def ratings(pace, d, h):
    """three ratings from Pace and a profile, all in points, so that the average over the six game circuits is Pace"""
    out = {'SlowCorners': -FAST_SHARE * d, 'FastCorners': (1 - FAST_SHARE) * d, 'StreetCircuits': h}
    shift = pace - at(out, MEAN_WEIGHT)
    return {k: v + shift for k, v in out.items()}


def circuits(profile):
    return {name: at(profile, w) for name, w in GAME.items()}


def swing(d, h):
    v = circuits(ratings(0., d, h)).values()
    return max(v) - min(v)


def common_factor(profiles):
    """of (weekends, d, h) of the drivers of the game"""
    s = [swing(d, h) for n, d, h in profiles if n >= FLAT]
    return min(SWING / st.median(s), TOP / max(s))


def for_game(n, d, h, factor):
    """same direction, size chosen for the game"""
    if n < FLAT or not (d or h):
        return 0., 0.
    k = min(factor, TOP / swing(d, h))
    return k * d, k * h


class Factors:
    def __init__(self, f1, circuit, last, priors=(PRIOR_CORNERS, PRIOR_STREET), without_driver=(), without_circuit=(), weights=None):
        weights = weights or {i: w for i, (_, w) in CIRCUITS.items()}
        outer = max((r['race'] for r in f1.rows if r['year'] == 2020 and circuit[r['race']] == 18), default=None)
        self.weekends = []          # (year, race, circuit id, a, b, gap less the pair's season, noise variance, x, w_street), the last two less their mean
        for year in sorted(f1.duels):
            if not FIRST <= year <= last:
                continue
            pairs = collections.defaultdict(list)
            for a, b, gap, wet in f1.duels[year]:
                c = circuit[a['race']]
                if gap is None or wet or c not in weights or (year, c) in OTHER_LAYOUT or a['race'] == outer or c in without_circuit \
                        or a['driver'] in without_driver or b['driver'] in without_driver:
                    continue
                pairs[a['driver'], b['driver']].append((a['race'], c, -gap))
            for (a, b), l in sorted(pairs.items()):
                if len(l) < ENOUGH:
                    continue
                g = np.array([v for *_, v in l])
                g = np.clip(g - robust(g, np.zeros(len(g)))[0], -CUT, CUT)
                g -= g.mean()
                w = np.array([[weights[c]['FastCorners'] - (1 - weights[c]['StreetCircuits']) * FAST_SHARE, weights[c]['StreetCircuits']] for _, c, _ in l])
                w -= w.mean(0)
                noise = (float(g @ g) + WORTH * USUAL ** 2) / (len(g) + WORTH - 1)
                self.weekends += [(year, race, c, a, b, float(v), noise, float(x), float(s)) for (race, c, _), v, (x, s) in zip(l, g, w)]
        self.index = {d: i for i, d in enumerate(sorted({d for r in self.weekends for d in r[3:5]}))}
        n = len(self.index)
        self.P, self.b = np.diag([priors[0] ** -2] * n + [priors[1] ** -2] * n), np.zeros(2 * n)
        for r in self.weekends:
            k, v = self.row(r)
            self.P[np.ix_(k, k)] += np.outer(v, v) / r[6]
            self.b[k] += v * r[5] / r[6]
        self.cov = np.linalg.inv(self.P)
        self.x = self.cov @ self.b

    def row(self, r):
        i, j, n = self.index[r[3]], self.index[r[4]], len(self.index)
        return [i, j, n + i, n + j], np.array([r[7], -r[7], r[8], -r[8]])

    def profile(self, d):
        """d, h in points and their covariance; None without enough qualifying"""
        if d not in self.index:
            return None
        k = [self.index[d], len(self.index) + self.index[d]]
        return self.x[k] / PACE_POINT, self.cov[np.ix_(k, k)] / PACE_POINT ** 2

    def weeks(self, d):
        return sum(d in r[3:5] for r in self.weekends)

    def errors(self, d):
        """standard error of each rating of `measured` less Pace, in points"""
        error = float(self.profile(d)[1][1, 1]) ** .5
        return {k: abs(v) * error for k, v in ratings(0., 0., 1.).items()}

    def evidence(self, d, which):
        """points that each weekend gives to d (which 0) or h (1) of a driver: they add up to the value"""
        line = self.cov[self.index[d] + which * len(self.index)]
        out = []
        for r in self.weekends:
            k, v = self.row(r)
            out.append((float(line[k] @ v) * r[5] / r[6] / PACE_POINT, r))
        return out
