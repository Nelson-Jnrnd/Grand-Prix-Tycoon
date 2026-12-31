"""Step 2. Formula One: pace, racecraft, wet weather and mistakes, each from differences between team-mates.
Pace is in % of lap time, positive = faster. Everything is fitted on the seasons up to `last` only."""
import collections
import math
import statistics as st

from .data import NORMAL, TYRES_2005
from .network import Filter, Normal

# --- pace, season by season (filter)
STEP, KEEP, PAIR = .06, .9, .1      # yearly step, share of the distance to the mean that is kept, noise of a pair for a season
NEWCOMER = .25                      # spread of a newcomer around the forecast from other championships
SECOND_SEASON, AGEING = .15, -.02   # change after the first season; a year from age 33
# --- pace, all seasons at once (joint). `growth` multiplies the four changes below; `rookie` = % of lap time per unit of strength.
# One set for all years: the forecasts hardly depend on it (tune_first.py). step to unknown are variances.
JOINT = dict(growth=1., rookie=.6, step=.004, newcomer=.04, unknown=.15, pair=.03, noise=.5, race=1.3)
# Variance of the yearly step, in both, times `early` for drivers who are `who`: up to their 3rd or 4th season, or under 25.
EARLY = dict(early=1., who='season 3')
YOUNG, SEASON_2, SEASON_3, SEASON_4 = .1, .15, .03, .05     # % of lap time: a year under 25; by season of F1
TYPICAL = 2.                        # strength of a typical newcomer
# --- the other skills
CRAFT_START, CRAFT_STEP, CRAFT_PAIR = .05, .03, .05
WET_START, WET_PAIR, WET_NOISE = .1, .15, .85
RECORD, HALF_LIFE = 20., 8.         # mistakes: the average weighs as much as 20 expected mistakes; memory in seasons


def robust_mean(values, knee):
    m = st.median(values)
    for _ in range(20):
        w = [1. if abs(v - m) <= knee else knee / abs(v - m) for v in values]
        m = sum(a * b for a, b in zip(w, values)) / sum(w)
    return m


def least_squares(rows, values):
    k = len(rows[0])
    s = Normal(k)
    for i in range(k):
        s.add((i,), (1,), 0., 1e9)
    for x, y in zip(rows, values):
        s.add(range(k), x, y, 1.)
    return s.solve()


def experience_curve(starts):
    return min(starts, 100) / 100


def early(settings, first, born, year):
    """how much more than a settled driver a driver may change on the way into `year`"""
    h = {**EARLY, **(settings or {})}
    young = bool(born) and year - born < 25 if h['who'] == 'under 25' else first > 2000 and year - first < int(h['who'][-1])
    return h['early'] if young else 1.


def growth(first, born, year):
    """joint: expected change on the way into `year`, % of lap time"""
    return (YOUNG if born and year - born < 25 else 0.) + {1: SEASON_2, 2: SEASON_3, 3: SEASON_4}.get(year - first, 0.)


class Joint:
    """Pace of every driver and season in one system: dry qualifying gaps and who finishes ahead."""
    def __init__(self, f1, strength, born, last, target=None, settings=None):
        h = {**JOINT, **(settings or {})}
        gaps, wins, seasons = collections.defaultdict(list), {}, collections.defaultdict(set)
        for year in sorted(f1.duels):
            if year > last:
                continue
            for a, b, gap, wet in f1.duels[year]:
                k = year, a['driver'], b['driver']
                seasons[k[1]].add(year)
                seasons[k[2]].add(year)
                if gap is not None and not wet:
                    gaps[k].append(-gap)
                if a['place'] and b['place'] and a['page'] != TYRES_2005:
                    w = wins.setdefault(k, [0, 0])
                    w[0] += a['place'] < b['place']
                    w[1] += 1
        for y in (last, target) if target else (last,):     # also a driver without a team-mate in the data
            for d in f1.field[y]:
                seasons[d].add(y)
        self.first = {d: min(ys) for d, ys in seasons.items()}
        self.index = {(d, y): i for i, (y, d) in enumerate(sorted((y, d) for d, ys in seasons.items() for y in ys))}
        base = Normal(len(self.index))
        for d, ys in sorted(seasons.items()):
            ys = sorted(ys)
            s = strength.forecast(d, ys[0])
            known = s is not None and ys[0] > 2000
            base.add((self.index[d, ys[0]],), (1,), h['rookie'] * (s[0] - TYPICAL) if known else 0., h['newcomer'] if known else h['unknown'])
            for y, z in zip(ys, ys[1:]):
                between = range(y + 1, z + 1)
                base.add((self.index[d, z], self.index[d, y]), (1, -1), h['growth'] * sum(growth(ys[0], born.get(d), u) for u in between),
                         h['step'] * sum(early(settings, f1.first[d], born.get(d), u) for u in between))
        for (y, a, b), g in gaps.items():
            base.add((self.index[a, y], self.index[b, y]), (1, -1), robust_mean(g, .5), h['noise'] / len(g) + h['pair'])
        x, k = [0.] * base.n, h['race']
        for _ in range(5):              # chance to finish ahead = normal curve of k x pace difference
            s = base.copy()
            for (y, a, b), (won, n) in wins.items():
                i, j = self.index[a, y], self.index[b, y]
                m = max(-3., min(3., k * (x[i] - x[j])))
                p, f = NORMAL.cdf(m), NORMAL.pdf(m)
                information = n * f * f / (p * (1 - p))
                s.add((i, j), (k, -k), m + (won / p - (n - won) / (1 - p)) * f / information, 1 / information)
            x = s.solve()
        self.system, self.settings = s, h

    def value(self, d, year):
        return self.system.x[self.index[d, year]]

    def variance(self, terms):
        return self.system.variance({self.index[k]: f for k, f in terms.items()})


class Season:
    """What is believed of the drivers of one season: pace, racecraft, wet, mistakes"""
    def __init__(self, **items):
        self.__dict__.update(items)


class FormulaOne:
    """Learns the seasons to `last`. `target` = last + 1 also gives what is expected of the drivers of that season."""
    def __init__(self, f1, strength, born, last, target=None, settings=None):
        self.f1, self.strength, self.born, self.last, self.settings = f1, strength, born, last, settings
        self.pace, self.craft, self.wet = Filter(STEP), Filter(CRAFT_STEP), Filter(0.)
        self.line = Normal(2)                       # pace of a newcomer = line[0] + line[1] x (strength - TYPICAL)
        self.line.add((0,), (1,), -.1, .15 ** 2)
        self.line.add((1,), (1,), 0., .2 ** 2)
        self.race_rows, self.wet_rows, self.slope, self.after = [], [], 1., {}
        self.mistakes = collections.defaultdict(list)       # driver -> [(year, mistakes, expected of the average)]
        self.joint = Joint(f1, strength, born, last, target, settings)
        for year in range(min(f1.duels), last + 1):
            self.learn(year, self.enter(year))
        self.experience = self.fit_experience()
        if target:
            self.enter(target)
            self.expected = self.belief(target)

    def enter(self, year):
        drivers = sorted(self.f1.field[year])
        a, b = self.line.copy().solve()
        newcomers = {}
        for d in drivers:
            if d not in self.pace.mean:
                s = self.strength.forecast(d, year) if year > 2000 else None
                newcomers[d] = s[0] - TYPICAL if s else None
                self.pace.add(d, year, 0. if year == 2000 else a + b * newcomers[d] if s else a, (.15 if year == 2000 else NEWCOMER) ** 2)
            self.craft.add(d, year, 0., CRAFT_START ** 2)
            self.wet.add(d, year, 0., WET_START ** 2)

        self.pace.advance(drivers, year, KEEP, lambda d: self.change(d, year), lambda d: early(self.settings, self.f1.first[d], self.born.get(d), year))
        self.craft.advance(drivers, year)
        return newcomers

    def change(self, d, year):
        """filter: expected change on the way into `year`, % of lap time"""
        return (SECOND_SEASON if self.f1.first[d] > 2000 and len([y for y, _, _ in self.mistakes[d] if y < year]) == 1 else
                AGEING if year - (self.born.get(d) or 1990) >= 33 else 0.)

    def learn(self, year, newcomers):
        dry, rain = collections.defaultdict(list), collections.defaultdict(list)
        for a, b, gap, wet in self.f1.duels[year]:
            if gap is not None:
                (rain if wet else dry)[a['driver'], b['driver']].append(-gap)
        enough = min(8, max(map(len, dry.values())))
        noise = 1.4826 * st.median(abs(g - st.median(l)) for l in dry.values() if len(l) >= enough for g in l)
        seen = [(a, b, robust_mean(l, noise), PAIR ** 2 + 1.2 * noise ** 2 / len(l)) for (a, b), l in sorted(dry.items())]
        for a, b, gap, v in seen:
            for d, other, sign in ((a, b, 1), (b, a, -1)):
                if newcomers.get(d) is not None and other not in newcomers:
                    self.line.add((0, 1), (1, newcomers[d]), sign * gap + self.pace.mean[other], self.pace.cov[other][other] + v + NEWCOMER ** 2)
        for a, b, gap, v in seen:
            self.pace.see(a, b, gap, v, robust=True)
        pace = dict(self.pace.mean)
        # racecraft: the finish that start and pace do not explain
        races = [(a, b, a['grid_score'] - b['grid_score'], pace[a['driver']] - pace[b['driver']], a['finish_score'] - b['finish_score'])
                 for a, b, _, _ in self.f1.duels[year] if a['place'] and b['place'] and a['page'] != TYRES_2005]
        self.race_rows += [r[2:] for r in races]
        self.grid_effect, self.pace_effect = g, p = least_squares([r[:2] for r in self.race_rows], [r[2] for r in self.race_rows])
        chance = st.mean((z - g * x - p * y) ** 2 for x, y, z in self.race_rows)
        left, left_wet = collections.defaultdict(list), collections.defaultdict(list)
        for a, b, x, y, z in races:
            k = a['driver'], b['driver']
            left[k].append(z - g * x - p * y)
            if a['wet']:
                left_wet[k].append(z - g * x - p * y)
        for (a, b), l in sorted(left.items()):
            self.craft.see(a, b, st.mean(l), CRAFT_PAIR ** 2 + chance / len(l))
        # wet: pace gaps grow by one slope for all; what is left belongs to the drivers
        self.wet_rows += [(pace[a] - pace[b], g) for (a, b), l in rain.items() for g in l]
        for _ in range(30):
            w = [min(1., .8 / max(1e-9, abs(g - self.slope * x))) for x, g in self.wet_rows]
            self.slope = (sum(q * x * g for q, (x, g) in zip(w, self.wet_rows)) + .5) / (sum(q * x * x for q, (x, _) in zip(w, self.wet_rows)) + .5)
        own = collections.defaultdict(list)
        for (a, b), l in rain.items():
            own[a, b] += [max(-2.5, min(2.5, g - self.slope * (pace[a] - pace[b]))) for g in l]
        for (a, b), l in left_wet.items():      # one normal score in a race is close to 1 % of lap time
            own[a, b] += [z - self.craft.mean[a] + self.craft.mean[b] for z in l]
        for (a, b), l in sorted(own.items()):
            self.wet.see(a, b, st.mean(l), WET_PAIR ** 2 + WET_NOISE ** 2 / len(l))
        # mistakes
        starts = [r for r in self.f1.rows if r['year'] == year and r['started']]
        rate = sum(r['error'] for r in starts) / len(starts)
        for d in sorted({r['driver'] for r in starts}):
            own_starts = [r for r in starts if r['driver'] == d]
            self.mistakes[d].append((year, sum(r['error'] for r in own_starts), [(rate, self.experience_of(r)) for r in own_starts]))
        self.after[year] = self.belief(year)

    def experience_of(self, r):
        """0 at the first start, 1 from the hundredth; those already there in 2000 count as experienced"""
        return 1. if self.f1.first[r['driver']] == 2000 else experience_curve(r['experience'])

    def fit_experience(self):
        """b in: rate of mistakes = season rate x exp(-b x experience), scaled to the season. Poisson, by steps, held by a wide prior"""
        b, seasons = 0., collections.defaultdict(list)
        for l in self.mistakes.values():
            for y, k, e in l:
                seasons[y].append((k, e))
        for _ in range(12):
            slope, bend = -b / .5 ** 2, 1 / .5 ** 2
            for l in seasons.values():
                w = [(math.exp(-b * x), x) for _, e in l for _, x in e]
                total = sum(a for a, _ in w)
                mean = sum(a * x for a, x in w) / total
                square = sum(a * x * x for a, x in w) / total
                k = sum(k for k, _ in l)
                # x of those who made the mistakes: spread over the starts of each driver-season
                slope += k * mean - sum(n * st.mean(x for _, x in e) for n, e in l)
                bend += k * (square - mean ** 2)
            b += slope / bend
        self.season_scale = {y: sum(len(e) for _, e in l) / sum(math.exp(-b * x) for _, e in l for _, x in e) for y, l in seasons.items()}
        return b

    def mistake_ratio(self, d, year, starts):
        """mistakes a start expected of d before season `year` with that many starts behind, 1 = the field; relative error"""
        k = e = 0.
        for y, n, expected in self.mistakes.get(d, ()):
            if y < year:
                w = .5 ** ((year - 1 - y) / HALF_LIFE)
                k += w * n
                e += w * sum(rate * self.season_scale[y] * math.exp(-self.experience * x) for rate, x in expected)
        own = (RECORD + k) / (RECORD + e)
        x = 1. if self.f1.first.get(d) == 2000 else experience_curve(starts)
        scale = st.mean(list(self.season_scale.values())[-5:])
        return scale * math.exp(-self.experience * x) * own, 1 / math.sqrt(RECORD + k)

    def belief(self, year):
        """what is known at this moment of the drivers of a season"""
        drivers = sorted(self.f1.field[year])
        field = self.f1.regulars(year)
        return Season(field=field, filter={d: self.pace.mean[d] for d in drivers}, craft={d: self.craft.mean[d] for d in drivers},
                      wet={d: self.wet.mean[d] for d in drivers}, slope=self.slope,
                      filter_cov={a: {b: self.pace.cov[a].get(b, 0.) for b in drivers} for a in drivers},
                      craft_var={d: self.craft.cov[d][d] for d in drivers}, wet_var={d: self.wet.cov[d][d] for d in drivers})

    def pace_gap(self, year, a, b):
        """forecast or belief: a less b in %, by filter, by joint, and the model's own standard error of their mean"""
        s = self.expected if year > self.last else self.after[year]
        c = s.filter_cov
        error = (math.sqrt(c[a][a] + c[b][b] - 2 * c[a][b]) + math.sqrt(self.joint.variance({(a, year): 1., (b, year): -1.}))) / 2
        return s.filter[a] - s.filter[b], self.joint.value(a, year) - self.joint.value(b, year), error

    def next_pace(self, year, d):
        """what is expected of d the season after `year`, seen from the end of `year`: by filter, by joint, % of lap time.
        Both have an arbitrary zero: only differences between drivers of that season mean something"""
        g = self.joint.settings['growth'] * growth(self.joint.first[d], self.born.get(d), year + 1)
        return KEEP * self.after[year].filter[d] + self.change(d, year + 1), self.joint.value(d, year) + g

    def contrast(self, year, weights, ahead=True):
        """sum of weight x pace over drivers of season `year` (weights add up to 0), in % (mean of filter and joint), and the model's
        own standard error: forecast for the season after, or with ahead=False as seen in that season"""
        s, w = self.after[year], sorted(weights.items())
        values = [self.next_pace(year, k) if ahead else (s.filter[k], self.joint.value(k, year)) for k, _ in w]
        gap = sum(x * (v[0] + v[1]) / 2 for (_, x), v in zip(w, values))
        step = sum(x * x * early(self.settings, self.f1.first[k], self.born.get(k), year + 1) for k, x in w) if ahead else 0.
        v = (KEEP ** 2 if ahead else 1.) * sum(x * y * s.filter_cov[a][b] for a, x in w for b, y in w) + STEP ** 2 * step
        u = self.joint.variance({(k, year): x for k, x in w}) + self.joint.settings['step'] * step
        return gap, (math.sqrt(max(v, 0)) + math.sqrt(u)) / 2
