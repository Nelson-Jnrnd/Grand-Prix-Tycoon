"""Can the split of Pace foretell where a driver gains on the team-mate?  python3 -m skills.test_factors [--shuffles 1000]
Each season from 2010 is forecast from earlier ones (from 2006), with the priors of factors.py. The score is the log likelihood saved
against "the same gap at every circuit". False factors: the weights of the circuits dealt again among them. One minute on four cores."""
import argparse
import collections
import math
from multiprocessing import Pool

import numpy as np

from .data import F1, WORLD, Drivers, opened
from .factors import CIRCUITS, PRIOR_CORNERS, PRIOR_STREET, Factors

F, CIRCUIT = F1(), dict(opened(WORLD).execute('select id, circuit_id from race'))
P, N = (PRIOR_CORNERS, PRIOR_STREET), 1e-4      # N: a prior so narrow that the factor is off
NAME = {i: n for i, (n, _) in CIRCUITS.items()}
KINDS = {'both': P, 'corners alone': (P[0], N), 'street alone': (N, P[1])}


class Table:
    """the weekends as arrays, so that many sets of circuit weights can be tried"""
    def __init__(self, without_driver=(), without_circuit=()):
        m = Factors(F, CIRCUIT, F.last, without_driver=without_driver, without_circuit=without_circuit)
        w = m.weekends
        self.n, self.names = len(m.index), sorted({NAME[r[2]] for r in w})
        self.year = np.array([r[0] for r in w])
        self.i, self.j = (np.array([m.index[r[k]] for r in w]) for k in (3, 4))
        self.c = np.array([self.names.index(NAME[r[2]]) for r in w])
        self.gap, self.noise = np.array([r[5] for r in w]), np.array([r[6] for r in w])
        self.group = np.unique([r[0] * 10 ** 8 + r[3] * 10 ** 4 + r[4] for r in w], return_inverse=True)[1]
        by = {n: v for n, v in CIRCUITS.values()}
        from .factors import FAST_SHARE
        self.w = np.array([[by[n]['FastCorners'] - (1 - by[n]['StreetCircuits']) * FAST_SHARE, by[n]['StreetCircuits']] for n in self.names])

    def score(self, w, priors, first=2010, last=9999, parts=False):
        x = w[self.c]
        size = np.bincount(self.group)
        x = x - np.stack([np.bincount(self.group, x[:, k]) / size for k in (0, 1)], 1)[self.group]
        n, saved = self.n, collections.defaultdict(float)
        A, b = np.diag([priors[0] ** -2] * n + [priors[1] ** -2] * n), np.zeros(2 * n)
        k = np.stack([self.i, self.j, n + self.i, n + self.j], 1)
        v = np.stack([x[:, 0], -x[:, 0], x[:, 1], -x[:, 1]], 1)
        for y in np.unique(self.year):
            m = self.year == y
            if y > last:
                break
            if y >= first:
                e = np.linalg.solve(A, b)
                f = (e[k[m]] * v[m]).sum(1)
                for g, s in zip(self.group[m], (self.gap[m] ** 2 - (self.gap[m] - f) ** 2) / 2 / self.noise[m]):
                    saved[g] += s
            np.add.at(A, (k[m][:, :, None], k[m][:, None, :]), v[m][:, :, None] * v[m][:, None, :] / self.noise[m][:, None, None])
            np.add.at(b, k[m], v[m] * (self.gap[m] / self.noise[m])[:, None])
        s = np.array(list(saved.values()))
        return (float(s.sum()), float(s.std() * math.sqrt(len(s)))) if parts else float(s.sum())


def false(job):
    kind, seed = job
    return T.score(T.w[np.random.default_rng(seed).permutation(len(T.w))], KINDS[kind])


def main():
    global T
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument('--shuffles', type=int, default=1000)
    n = args.parse_args().shuffles
    people = {v: k for k, v in Drivers().name.items()}
    ids = lambda text: {i for i, name in NAME.items() if text in name}
    print('priors tried (corners, street), forecasts of 2010 to 2024 and to 2026; those of factors.py were fixed before')
    T = Table()
    for a in (N, .05, .1, .15, .2, .3):
        print('  corners %.2f |' % a, ' '.join('street %.2f: %+.1f %+.1f |' % (b, T.score(T.w, (a, b), last=2024), T.score(T.w, (a, b))) for b in (N, .05, .1, .17, .25)))
    print('forecasts of 2010 to 2026 with the priors of factors.py, against %d false factors' % n)
    for label, d, c in (('all', (), ()), ('without Pérez', {people['Sergio Pérez']}, ()), ('without Alonso', {people['Fernando Alonso']}, ()),
                        ('without Baku', (), ids('Baku')), ('without Monaco', (), ids('Monaco')), ('without Singapore', (), ids('Marina'))):
        T = Table(d, c)
        for kind in KINDS:
            real, error = T.score(T.w, KINDS[kind], parts=True)
            with Pool(4) as pool:
                f = np.array(pool.map(false, [(kind, s) for s in range(n)], 25))
            print('  %-18s %-14s %+.2f +- %.2f, false factors as good %.1f %%' % (label, kind, real, error, 100 * (f >= real).mean()), flush=True)


if __name__ == '__main__':
    main()
