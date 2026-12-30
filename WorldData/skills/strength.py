"""Step 1. One model of the finishing orders of all championships.

    normal score = strength(driver, year) + car(team, year) + race + chance

A driver's strength moves from year to year by a random step plus a change by age. It starts at a level proper to the championship
of the debut. Drivers who change championship tie the championships together. Solved by conjugate gradients."""
import collections

NOISE, FORM = .7, .04           # variance of one result; of the form of a season in one championship
STEP, START = .04, .3           # variance of the yearly step; of a newcomer around the level of the championship
CAR, CAR_KEPT = .03, .6         # variance of the cars of a championship; share of it that lasts to the next year
F1_CAR, F1_NOISE, F1_UNIT = .4, .45, .7      # Formula One: cars differ more, so one unit of driver is a smaller step in places
AGES = (0, 16, 17, 18, 19, 20, 21, 23, 26, 30, 34, 38, 99)      # upper ends of the age groups, 0 = birth date unknown


def group(age):
    return 0 if age is None else next(i for i, top in enumerate(AGES) if i and age <= top or i == len(AGES) - 1)


class Strength:
    def __init__(self, races, born, last, skip=('f1',), tolerance=1e-3):
        self.born = born
        races = [r for r in races if r[0] <= last and r[1] not in skip]
        entries = collections.Counter((d, y, s) for y, s, _, field in races for d, _, _ in field)
        self.years = collections.defaultdict(set)
        debut = {}
        for (d, y, s), n in sorted(entries.items(), key=lambda e: (e[0][1], -e[1], e[0][0], e[0][2])):
            self.years[d].add(y)
            debut.setdefault(d, s)
        self.years = {d: sorted(ys) for d, ys in sorted(self.years.items())}
        # the unknowns
        index = {}
        for d, ys in self.years.items():
            for y in ys:
                index[d, y] = len(index)
        node = dict(index)
        for y, s, _, field in races:
            for _, t, _ in field:
                if t:
                    index.setdefault(('car', s, t, y), len(index))
        for s in sorted(set(debut.values())):
            index['level', s] = len(index)
        for i in range(len(AGES)):
            index['growth', i] = len(index)
        for i in range(len(AGES)):
            index['debut age', i] = len(index)
        size = len(index)                       # one more place, always zero, stands for "no car"
        right, diagonal, results, priors = [0.] * (size + 1), [1e-9] * (size + 1), [], []
        for y, s, _, field in races:
            unit = F1_UNIT if s == 'f1' else 1.
            noise = (F1_NOISE if s == 'f1' else NOISE) / unit ** 2
            who = [node[d, y] for d, _, _ in field]
            car = [index['car', s, t, y] if t else size for _, t, _ in field]
            w = [1 / (noise + FORM * entries[d, y, s]) for d, _, _ in field]
            total = sum(w)
            mean = sum(a * z for a, (_, _, z) in zip(w, field)) / total / unit
            for i, t, a, (_, _, z) in zip(who, car, w, field):
                right[i] += a * (z / unit - mean)
                right[t] += a * (z / unit - mean)
                diagonal[i] += a * (1 - a / total)
                diagonal[t] += a * (1 - a / total)
            results.append((who, car, w, total))
        # what is believed before the results: (unknowns, factors, precision) of quantities that are about zero
        for d, ys in self.years.items():
            priors.append(((node[d, ys[0]], index['level', debut[d]], index['debut age', self.age_group(d, ys[0])]), (1, -1, -1), 1 / START))
            for y, z in zip(ys, ys[1:]):
                grown = collections.Counter(index['growth', self.age_group(d, u)] for u in range(y + 1, z + 1))
                priors.append(((node[d, z], node[d, y], *grown), (1, -1, *(-n for n in grown.values())), 1 / STEP / (z - y)))
        for key, i in index.items():
            if key[0] == 'car':
                _, s, t, y = key
                spread, before = F1_CAR if s == 'f1' else CAR, index.get(('car', s, t, y - 1))
                priors.append(((i,), (1,), 1 / spread) if before is None else
                              ((i, before), (1, -CAR_KEPT), 1 / spread / (1 - CAR_KEPT ** 2)))
            elif key[0] in ('level', 'growth', 'debut age'):
                priors.append(((i,), (1,), {'level': 2., 'growth': 50., 'debut age': 10.}[key[0]]))
        for ix, factors, p in priors:
            for i, f in zip(ix, factors):
                diagonal[i] += f * f * p

        def times(x):
            out = [0.] * (size + 1)
            for who, car, w, total in results:
                v = [x[i] + x[t] for i, t in zip(who, car)]
                mean = sum([a * b for a, b in zip(w, v)]) / total
                for i, t, a, b in zip(who, car, w, v):
                    g = a * (b - mean)
                    out[i] += g
                    out[t] += g
            for ix, factors, p in priors:
                e = 0.
                for i, f in zip(ix, factors):
                    e += f * x[i]
                e *= p
                for i, f in zip(ix, factors):
                    out[i] += f * e
            out[size] = 0.
            return out

        right[size] = 0.
        x, left = [0.] * (size + 1), right[:]
        z = [a / b for a, b in zip(left, diagonal)]
        p, rz = z[:], sum(a * b for a, b in zip(left, z))
        goal = rz * tolerance ** 2
        while rz > goal:
            ap = times(p)
            step = rz / sum([a * b for a, b in zip(p, ap)])
            x = [a + step * b for a, b in zip(x, p)]
            left = [a - step * b for a, b in zip(left, ap)]
            z = [a / b for a, b in zip(left, diagonal)]
            new = sum([a * b for a, b in zip(left, z)])
            p, rz = [a + new / rz * b for a, b in zip(z, p)], new
        self.value = {k: x[i] for k, i in index.items()}
        self.spread = {k: 1 / diagonal[i] for k, i in node.items()}      # approximate variance

    def age_group(self, d, year):
        b = self.born.get(d)
        return group(year - b if b else None)

    def forecast(self, d, year):
        """(strength expected in `year` from the seasons before it, variance), or None for an unknown driver"""
        before = [y for y in self.years.get(d, ()) if y < year]
        if not before:
            return None
        y = before[-1]
        return (self.value[d, y] + sum(self.value['growth', self.age_group(d, u)] for u in range(y + 1, year + 1)),
                self.spread[d, y] + STEP * (year - y))
