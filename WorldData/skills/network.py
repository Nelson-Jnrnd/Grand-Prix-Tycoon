"""Two ways to turn differences between team-mates into a value per driver."""
import math


class Filter:
    """Season by season: one number per driver, a random step a season, seen only as differences. Full covariance (Kalman)."""
    def __init__(self, step):
        self.mean, self.cov, self.seen, self.step = {}, {}, {}, step

    def add(self, d, year, mean, variance):
        if d not in self.mean:
            self.mean[d], self.cov[d], self.seen[d] = mean, {d: variance}, year

    def advance(self, drivers, year, keep=1., change=None, noise=None):
        """move the drivers of a season to that season: back towards their mean by `keep`, a step (`noise` multiplies its variance), a known change"""
        old = [d for d in drivers if self.seen[d] < year]
        middle = sum(self.mean[d] for d in drivers) / len(drivers)
        for d in old:
            self.mean[d] = middle + keep * (self.mean[d] - middle) + (change(d) if change else 0.)
            for k in list(self.cov[d]):
                if k == d:
                    self.cov[d][d] *= keep * keep
                else:
                    self.cov[d][k] *= keep
                    self.cov[k][d] *= keep
            self.cov[d][d] += self.step ** 2 * min(year - self.seen[d], 4) * (noise(d) if noise else 1.)
            self.seen[d] = year

    def variance(self, a, b):
        return self.cov[a][a] + self.cov[b][b] - 2 * self.cov[a].get(b, 0.)

    def see(self, a, b, difference, variance, robust=False):
        ca, cb = self.cov[a], self.cov[b]
        h = {k: ca.get(k, 0.) - cb.get(k, 0.) for k in {**ca, **cb}}
        surprise, v = difference - self.mean[a] + self.mean[b], h[a] - h[b]
        if robust:
            variance *= max(1., abs(surprise) / (2 * math.sqrt(v + variance)))
        for k in h:
            gain = h[k] / (v + variance)
            self.mean[k] += gain * surprise
            row = self.cov[k]
            for j in h:
                row[j] = row.get(j, 0.) - gain * h[j]


class Normal:
    """Sparse Gaussian system for all seasons at once: add statements (sum of factor x unknown = value +- variance), then solve."""
    def __init__(self, n):
        self.n, self.a, self.b = n, [{} for _ in range(n)], [0.] * n

    def add(self, unknowns, factors, value, variance):
        for i, f in zip(unknowns, factors):
            self.b[i] += f * value / variance
            for j, g in zip(unknowns, factors):
                if j >= i:
                    self.a[i][j] = self.a[i].get(j, 0.) + f * g / variance

    def copy(self):
        s = Normal(self.n)
        s.a, s.b = [dict(r) for r in self.a], list(self.b)
        return s

    def solve(self):
        rows, self.factor = self.a, []
        for i in range(self.n):
            row = rows[i]
            d = row.pop(i)
            rest = sorted(row.items())
            for k, (j, v) in enumerate(rest):
                target, f = rows[j], v / d
                for jj, w in rest[k:]:
                    target[jj] = target.get(jj, 0.) - f * w
            self.factor.append((d, rest))
        self.x = self.apply(self.b)
        return self.x

    def apply(self, b):
        y = list(b)
        for i, (d, rest) in enumerate(self.factor):
            if y[i]:
                for j, a in rest:
                    y[j] -= a * y[i] / d
        x = [0.] * self.n
        for i in range(self.n - 1, -1, -1):
            d, rest = self.factor[i]
            x[i] = (y[i] - sum([a * x[j] for j, a in rest])) / d
        return x

    def variance(self, terms):
        """variance of a sum of factor x unknown; terms: {unknown: factor}"""
        b = [0.] * self.n
        for i, f in terms.items():
            b[i] += f
        x = self.apply(b)
        return sum(f * x[i] for i, f in terms.items())
