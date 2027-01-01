import random
import unittest

import numpy as np

from skills.world import World, settings


def races(field, n, series, year, rng, car=lambda d: None, first=10 ** 7, noise=1.):
    out = []
    for i in range(n):
        u = {d: v - noise * np.log(rng.expovariate(1)) for d, v in field.items()}
        out.append((year, series, first + i, [(d, car(d), 0.) for d in sorted(field, key=lambda d: -u[d])]))
    return out


class TestWorld(unittest.TestCase):
    """invented drivers in championships that exist"""

    def small(self, **h):
        rng = random.Random(3)
        r = races({d: d / 4 for d in range(8)}, 12, 'f3', 2020, rng) + races({d: d / 4 for d in range(4, 12)}, 12, 'f2', 2021, rng, lambda d: (d // 2, 1), 2 * 10 ** 7)
        return World(r, {}, h=h)

    def test_slope_and_curvature(self):
        for h in (dict(back=0.), dict(back=.5), dict(back=1.), dict(link='score')):
            w = self.small(**h)
            rng = np.random.default_rng(1)
            x, v, e = rng.standard_normal(w.size) / 3, rng.standard_normal(w.size), 1e-4
            slope, times, diagonal = w.curve(x)
            self.assertAlmostEqual((w.loss(x + e * v) - w.loss(x - e * v)) / 2 / e, -slope @ v, 3)
            self.assertAlmostEqual((w.curve(x - e * v)[0] - w.curve(x + e * v)[0]) @ v / 2 / e, times(v) @ v, 2)
            self.assertAlmostEqual(times(np.eye(1, w.size, 7)[0])[7], diagonal[7], 6)

    def test_stronger_opponents_count(self):
        """A and B have exactly the same places; the opponents of A have beaten the opponents of B elsewhere"""
        rng = random.Random(5)
        strong, weak = range(10, 15), range(20, 25)
        r = races({**{d: 2. for d in strong}, **{d: 0. for d in weak}}, 30, 'f3', 2020, rng)
        for i in range(12):
            for who, field, series, first in ((1, strong, 'gb3', 2), (2, weak, 'gb3', 3)):
                l = list(field)
                rng.shuffle(l)
                l.insert(i % 5, who)
                r.append((2021, series, first * 10 ** 7 + i, [(d, None, 0.) for d in l]))
        w = World(r, {}, h=settings()[0]).fit()
        self.assertGreater(w.level(1, 2021), w.level(2, 2021) + .8)

    def test_car_is_set_apart(self):
        """two equal drivers, one in a fast and one in a slow car: most of the gap in the results goes to the car"""
        gap = []
        for seed in range(8):           # one sample of races can be lucky: the mean is tested
            rng = random.Random(seed)
            # 1 and 2 in the fast car (+3), 3 (= 2 as a driver) and 4 in the slow one; all four meet without cars the year before
            r = races({1: 4.5, 2: 3., 3: 0., 4: -1.5}, 60, 'f1', 2020, rng, lambda d: ((d + 1) // 2, 1))
            r += races({1: 1.5, 2: 0., 3: 0., 4: -1.5}, 20, 'f3', 2019, rng, first=2 * 10 ** 7)
            w = World(r, {}, h=settings()[0]).fit()
            gap.append(w.level(2, 2020) - w.level(3, 2020))
            self.assertGreater(w.value('car', 'f1', (1, 1), 2020) - w.value('car', 'f1', (2, 1), 2020), .5)
        self.assertLess(abs(np.mean(gap)), 1.)          # of the 3 that the results show

    def test_errors(self):
        """spread of the draws of a gap between two drivers = the exact one"""
        w = self.small().fit(20, .001)
        _, times, diagonal = w.curve(w.x)
        a, b = w.index['level', 2, 2020], w.index['level', 6, 2020]
        c = np.zeros(w.size)
        c[a], c[b] = 1, -1
        exact = w.gradients(times, c, diagonal, 1e-5) @ c
        q = w.draws(500, tolerance=1e-3)
        self.assertLess(abs((q[:, a] - q[:, b]).var() / exact - 1), .25)


if __name__ == '__main__':
    unittest.main()
