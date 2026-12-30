"""From evidence to the points of the game: what is expected of a driver in the season after the last results.
Scale and authored choices are all here."""
import datetime
import json
import math
import statistics as st

from .formula_one import CRAFT_STEP, JOINT, TYPICAL, FormulaOne
from .strength import Strength

SKILLS = ('Pace', 'Racecraft', 'Consistency', 'WetWeather', 'TechnicalFeedback')
MEAN = dict(Pace=80, Racecraft=80, Consistency=79, WetWeather=79)       # of the field: what the 20 drivers of the game had before
PACE_POINT = .022       # % of lap time a point: the engine's 0.02 s on 90 s
RACE_FACTOR = .8        # gaps in the race are about 0.64 of qualifying gaps; the engine uses one Pace for both, so half way
CRAFT_POINT = .0145     # normal score of a race a point: gives the 20 drivers about the spread they had
MISTAKE_POINT = .305 / .5 * 100 * .5    # engine: odds of a mistake 0.7 - 0.5 c. Half of it, since c also sets lap-to-lap variation
ERROR_FACTOR = 1.25     # real errors of forecasts over the models' own (test_forecast.py)
NEWCOMER_ERROR = .30    # % of lap time: error of the pace of an F1 newcomer known only from other championships (same test)
UNMEASURED = .5         # skills nobody can see outside F1: the mean less this share of the pace deficit

RACES = [datetime.date(2027, *d) for d in ((3, 21), (4, 18), (5, 30), (7, 18), (9, 12), (11, 21))]     # of the game's first season


class GameGrowth:
    """The game lets skills grow and fade during the season. A forecast is about the average race of a season, so the level on
    1 January is the forecast less what the game itself adds by then."""
    def __init__(self, capability, own_curve):
        self.curves, self.own_curve = capability['age_curves'], own_curve
        phase = capability['progression']['experience_growth_points_per_work_day_by_curve_phase']
        self.before, self.during, self.days = phase['before_peak'], phase['during_peak'], capability['progression']['work_days_per_week']
        self.known = {}

    def by_average_race(self, d, born, skill):
        curve = self.own_curve.get(d, 'curve.driver.standard')
        key = curve, born, skill
        if key not in self.known:
            c, total = self.curves[curve]['dimensions'][skill], 0.
            for race in RACES:
                for day in range((race - datetime.date(race.year, 1, 1)).days):
                    age = race.year + day / 365 - (born or race.year - 28)      # unknown age: inside the peak
                    total += (-c['decline_per_year'] / 365 if age > c['peak_end'] else 0. if age < c['development_start'] else
                              (self.before if age < c['peak_start'] else self.during) * self.days / 7)
            self.known[key] = total / len(RACES)
        return self.known[key]


def certainty(error):
    return 'High' if error <= 3 else 'Medium' if error <= 7 else 'Low'


def cell(value, error, level, evidence):
    return {'value': max(1, round(value)), 'se': round(error, 1), 'certainty': level or certainty(error), 'evidence': evidence}


NO_ESTIMATE = {'value': None, 'se': None, 'certainty': 'none', 'evidence': 'results do not show it'}


class Estimate:
    """skills expected in the season after `last`, from the results up to `last`. With `growth`: the level at the start of that
    season in the game; without: the average of the season"""
    def __init__(self, f1, drivers, races, last, game=(), growth=None):
        self.f1, self.people, self.last = f1, drivers, last
        self.strength = Strength(races, drivers.born, last)
        self.model = FormulaOne(f1, self.strength, drivers.born, last)
        self.game, self.growth = sorted(game), growth

    def field(self, year):
        """whom a driver is measured against: the regular drivers of the season, or the drivers of the game in the last one"""
        return self.game if self.game and year == self.last else self.f1.regulars(year)

    def grown(self, d, skill):
        """points the game adds by the average race, beyond what it adds to the field"""
        if not self.growth:
            return 0.
        g = lambda k: self.growth.by_average_race(k, self.people.born.get(k), skill)
        return g(d) - st.mean(g(k) for k in self.field(self.last))

    def formula_one(self, d, year):
        """a driver of Formula One in the season after `year`, against the field of `year`"""
        m, field = self.model, self.field(year)
        now, points = m.after[year], RACE_FACTOR / PACE_POINT
        starts = lambda k: sum(n[k] for y, n in self.f1.field.items() if y <= year)
        average = lambda f: st.mean(f(k) for k in field)
        pace, error = m.pace_to_field(year, d, field)
        half = max(self.f1.field[year].values()) / 2        # experience in the middle of the coming season
        ratio = lambda k: m.mistake_ratio(k, year + 1, starts(k) + half)[0]
        r, relative = m.mistake_ratio(d, year + 1, starts(d) + half)
        middle = average(ratio)
        errors, n = sum(k for y, k, _ in m.mistakes[d] if y <= year), starts(d)
        base = {k: MEAN[k] - self.grown(d, k) for k in MEAN}
        return {
            'Pace': cell(base['Pace'] + pace * points, error * ERROR_FACTOR * points, None, 'qualifying and races against team-mates, %d starts' % n),
            'Racecraft': cell(base['Racecraft'] + (now.craft[d] - average(now.craft.get)) / CRAFT_POINT, math.sqrt(now.craft_var[d] + CRAFT_STEP ** 2) / CRAFT_POINT,
                              None if n >= 40 else 'Low', 'finish against the team-mate, less what start and pace explain'),
            'Consistency': cell(base['Consistency'] + MISTAKE_POINT * (1 - r / middle), MISTAKE_POINT * r / middle * relative, 'Low',
                                '%d accidents, spins and collisions in %d starts, and experience' % (errors, n)),
            'WetWeather': cell(base['WetWeather'] + (now.wet[d] - average(now.wet.get)) * points, math.sqrt(now.wet_var[d]) * points, 'Low',
                               'wet qualifying and races against the team-mate, beyond pace'),
            'TechnicalFeedback': dict(NO_ESTIMATE)}

    def elsewhere(self, d):
        """a driver of other championships: the pace a newcomer of that strength has shown in Formula One"""
        m, field = self.model, self.field(self.last)
        strength, variance = self.strength.forecast(d, self.last + 1)
        base, by_strength = m.line.copy().solve()
        seen = sorted(s[0] for k, y in self.f1.first.items() if 2000 < y <= self.last and (s := self.strength.forecast(k, y)))
        lowest = seen[len(seen) // 20]
        below = max(0., lowest - strength)          # under the weakest newcomers the line is a guess: half the slope, more doubt
        x = strength - TYPICAL + below / 2
        theirs = [m.next_pace(self.last, k) for k in field]
        by_filter = base + by_strength * x - st.mean(t[0] for t in theirs)
        by_joint = JOINT['rookie'] * x - st.mean(t[1] for t in theirs)
        slope = (by_strength + JOINT['rookie']) / 2
        points = RACE_FACTOR / PACE_POINT
        pace = MEAN['Pace'] + (by_filter + by_joint) / 2 * points
        error = math.sqrt(NEWCOMER_ERROR ** 2 + slope ** 2 * variance + (slope * below / 2) ** 2) * points
        out = {'Pace': cell(pace - self.grown(d, 'Pace'), error, 'Low', 'places in %d seasons of other championships, on one scale' % len(self.strength.years[d]))}
        for k in ('Racecraft', 'Consistency', 'WetWeather'):
            out[k] = {'value': round(MEAN[k] - UNMEASURED * max(0., MEAN['Pace'] - pace) - self.grown(d, k)), 'se': None, 'certainty': 'not measured',
                      'evidence': 'the mean less half of the pace deficit'}
        out['TechnicalFeedback'] = dict(NO_ESTIMATE)
        return out

    def person(self, d, basis, year, skills):
        p = self.people
        active = max(y for y in p.raced[d] if y <= self.last)
        return {'name': p.name[d], 'wikidata': p.wikidata[d], 'page': p.page[d], 'last_series': min(p.raced[d][active])[2], 'last_season': active,
                'basis': basis, 'value_season': year + 1, 'value_is': 'level at the start of the season' if self.growth else 'average of the season', 'skills': skills}

    def linked(self):
        """drivers tied to Formula One through drivers who raced in the same championships and seasons"""
        fields = {}
        for d, years in self.people.raced.items():
            for y, l in years.items():
                for _, _, s in l:
                    if y <= self.last:
                        fields.setdefault((s, y), []).append(d)
        mine = {}
        for k, l in fields.items():
            for d in l:
                mine.setdefault(d, []).append(k)
        found, todo, done = set(), [('f1', self.last)], set()
        while todo:
            k = todo.pop()
            if k in done:
                continue
            done.add(k)
            for d in fields[k]:
                if d not in found:
                    found.add(d)
                    todo += mine[d]
        return found

    def all(self, f1_since, active_since):
        p, out = self.people, []
        for d in sorted(self.model.mistakes):
            year = self.model.mistakes[d][-1][0]
            if year >= f1_since:
                out.append(self.person(d, 'Formula One', year, self.formula_one(d, year)))
        in_f1, linked = {o['wikidata'] for o in out}, self.linked()
        for d in sorted(self.strength.years):
            if self.strength.years[d][-1] >= active_since and d in linked and not (p.wikidata[d] and p.wikidata[d] in in_f1):
                out.append(self.person(d, 'other championships', self.last, self.elsewhere(d)))
        return out


def write(path, content):
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(content, f, ensure_ascii=False, indent=1)
        f.write('\n')
