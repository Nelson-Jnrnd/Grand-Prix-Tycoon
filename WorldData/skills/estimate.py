"""From evidence to the points of the game: what is expected of a driver in the season after the last results.
Scale and authored choices are all here."""
import collections
import datetime
import json
import math
import statistics as st

from .formula_one import CRAFT_STEP, JOINT, TYPICAL, FormulaOne
from .pace import FREE, LAPS, LASTING, Evidence, Pace, measured
from .world import Start, World, settings

SKILLS = ('Pace', 'Racecraft', 'Consistency', 'WetWeather', 'TechnicalFeedback')
MEAN = dict(Pace=80, Racecraft=80, Consistency=79, WetWeather=79)       # of the field: what the 20 drivers of the game had before
PACE_POINT = .022       # % of lap time a point: the engine's 0.02 s on 90 s
RACE_FACTOR = .8        # gaps in the race are about 0.64 of qualifying gaps; the engine uses one Pace for both, so half way
CRAFT_POINT = .0145     # normal score of a race a point: gives the 20 drivers about the spread they had
MISTAKE_POINT = .305 / .5 * 100 * .5    # engine: odds of a mistake 0.7 - 0.5 c. Half of it, since c also sets lap-to-lap variation
ERROR_FACTOR = 1.25     # real errors of forecasts over the first model's own (test_forecast.py); the second needs none (test_pace.py)
NEWCOMER_ERROR = .30    # % of lap time: error of the pace of an F1 newcomer known only from other championships (same test)
PROMOTED = .10          # %: teams promote drivers they judge better than their record. Assumed, taken off all who never raced in F1
ALL_RACES = .25        # share of the model of all races in the Pace of a Formula One driver (test_mix.py: 0 to .3 are equal, more is worse)
WORLD_POINT = 12.0      # points of Pace for one unit of that model, from the gaps of team-mates in Formula One (everywhere.py)
SPREAD = 4.5            # points of Consistency with laps that stand for one true spread between drivers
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


def cell(value, error, status, evidence, **more):
    """status: measured, not proven, or a filled-in average: not measured"""
    return {'value': round(value, 2), 'se': None if error is None else round(error, 1), 'certainty': 'none' if error is None else certainty(error) if status == 'measured' else 'Low',
            'status': status, 'evidence': evidence, **more}


def filled(k, why):
    return cell(MEAN[k], None, 'not measured', why)


NO_ESTIMATE = {'value': None, 'se': None, 'certainty': 'none', 'status': 'not measurable', 'evidence': 'results do not show it'}


def squeeze(value):
    """below 40 points the scale would run out: bent so that it never reaches 0 and the order stays"""
    return value if value >= 40 else 40 * math.exp((value - 40) / 40)


class Data:
    """everything read once: results, and with lap times the race gaps of team-mates and the mistakes"""
    def __init__(self, f1, people, races, circuit, laps=None):
        self.f1, self.people, self.races, self.circuit, self.laps, self.gaps, self.errors = f1, people, races, circuit, laps is not None, {}, {}
        if self.laps:
            from . import mistakes, race_pace
            self.gaps, table = race_pace.all_gaps(laps, f1, circuit)
            self.errors = mistakes.lap_errors(table)
        self.evidence = Evidence(f1, self.gaps)


class Estimate:
    """skills expected in the season after `last`, from the results up to `last`. With `growth`: the level at the start of that
    season in the game; without: the average of the season"""
    def __init__(self, data, last, game=(), growth=None, draws=0):
        self.data, self.f1, self.people, self.last = data, data.f1, data.people, last
        h, scale = settings()
        others = World([r for r in data.races if r[1] != 'f1'], self.people.born, last, h, scale=scale).fit()
        self.strength = Start(others, self.f1.first, last, draws)
        self.world = World(data.races, self.people.born, last, h, self.f1, scale=scale).fit()       # every race of every championship
        self.model = FormulaOne(self.f1, self.strength, self.people.born, last)
        self.second = Pace(self.f1, data.evidence, self.strength, self.people.born, last, LAPS if data.laps else FREE)
        self.lasting = LASTING['laps' if data.laps else 'free']
        self.game, self.growth = sorted(game), growth
        if data.laps:
            from .mistakes import Combined
            self.errors = Combined(self.f1, data.errors, last)

    def field(self, year):
        """whom a driver is measured against: the regular drivers of the season, or the drivers of the game in the last one"""
        return self.game if self.game and year == self.last else self.f1.regulars(year)

    def grown(self, d, skill):
        """points the game adds by the average race, beyond what it adds to the field"""
        if not self.growth:
            return 0.
        g = lambda k: self.growth.by_average_race(k, self.people.born.get(k), skill)
        return g(d) - st.mean(g(k) for k in self.field(self.last))

    def pace(self, year, weights, share=ALL_RACES):
        """sum of weight x Pace the season after `year`, in points (weights add up to 0), and its standard error: equal weights of the two
        models of team-mates, and a share for the model of all races. They use nearly the same evidence, so errors are averaged and not divided"""
        a, u = self.model.contrast(year, weights)
        b, v = self.second.combination({(k, year + 1): x for k, x in weights.items()})
        value, error = (a * RACE_FACTOR + b * self.lasting) / 2 / PACE_POINT, (u * ERROR_FACTOR * RACE_FACTOR + math.sqrt(v)) / 2 / PACE_POINT
        return (1 - share) * value + (share and share * self.all_races(year, weights)), error

    def all_races(self, year, weights):
        w = self.world
        return WORLD_POINT * sum(x * (w.level(k, year + 1) + w.value('series', k, 'f1')) for k, x in weights.items())

    def mate(self, d, year):
        met = collections.Counter()
        for a, b, _, _ in self.f1.duels[year]:
            if d in (a['driver'], b['driver']):
                met[(b if a['driver'] == d else a)['driver']] += 1
        return min(met, key=lambda k: (-met[k], k)) if met else None

    def alone(self, d, mate, year):
        """gap to the team-mate measured in that season only, + = faster; None without a common dry qualifying (or race laps)"""
        pairs = self.data.evidence.pairs[year]
        k = (d, mate) if (d, mate) in pairs else (mate, d)
        found = measured(pairs.get(k, {}), self.second.h['source'])
        if not found:
            return None
        gap, error = found[0] if k[0] == d else -found[0], found[1]
        return {'percent': round(gap, 3), 'percent_error': round(error, 3), 'points': round(gap / PACE_POINT, 1), 'points_error': round(error / PACE_POINT, 1),
                'from': 'qualifying, places and race laps' if self.data.laps else 'qualifying and places'}

    def formula_one(self, d, year):
        """a driver of Formula One in the season after `year`, against the field of `year`"""
        m, field = self.model, self.field(year)
        now, wet_points = m.after[year], RACE_FACTOR / PACE_POINT
        starts = lambda k: sum(n[k] for y, n in self.f1.field.items() if y <= year)
        average = lambda f: st.mean(f(k) for k in field)
        n, base = starts(d), {k: MEAN[k] - self.grown(d, k) for k in MEAN}
        against = collections.Counter({k: -1 / len(field) for k in field})
        against[d] += 1
        value, error = self.pace(year, against)
        out = {'Pace': cell(base['Pace'] + value, error, 'measured', self.evidence(d, year, n), season=year,
                            from_team_mates_alone=round(base['Pace'] + self.pace(year, against, 0)[0], 2), from_all_races_alone=round(base['Pace'] + self.pace(year, against, 1)[0], 2))}
        mate = self.mate(d, year)
        if mate:
            gap, gap_error = self.pace(year, {d: 1., mate: -1.})
            out['Pace']['team_mate'] = dict(name=self.people.name[mate], measured_in_season_alone=self.alone(d, mate, year), ahead_next=round(gap, 1),
                                            chance_faster_next=round(st.NormalDist().cdf(gap / gap_error), 2))
        out['Racecraft'] = cell(base['Racecraft'] + (now.craft[d] - average(now.craft.get)) / CRAFT_POINT, math.sqrt(now.craft_var[d] + CRAFT_STEP ** 2) / CRAFT_POINT,
                                'measured', 'finish against the team-mate, less what start and pace explain')
        half = max(self.f1.field[year].values()) / 2        # experience in the middle of the coming season
        if self.data.laps:
            v, e, text = self.errors.points(d, year, field, lambda k: starts(k) + half, SPREAD)
            out['Consistency'] = cell(base['Consistency'] + v, e, 'measured', text)
        else:
            ratio = lambda k: m.mistake_ratio(k, year + 1, starts(k) + half)[0]
            r, relative = m.mistake_ratio(d, year + 1, starts(d) + half)
            middle, errors = average(ratio), sum(k for y, k, _ in m.mistakes[d] if y <= year)
            out['Consistency'] = cell(base['Consistency'] + MISTAKE_POINT * (1 - r / middle), MISTAKE_POINT * r / middle * relative, 'not proven',
                                      '%d accidents, spins and collisions in %d starts, and experience' % (errors, n))
        out['WetWeather'] = cell(base['WetWeather'] + (now.wet[d] - average(now.wet.get)) * wet_points, math.sqrt(now.wet_var[d]) * wet_points, 'not proven',
                                 'wet qualifying and races against the team-mate, beyond pace')
        out['TechnicalFeedback'] = dict(NO_ESTIMATE)
        return out

    def evidence(self, d, year, n):
        weeks = collections.Counter()
        for y, pairs in self.data.evidence.pairs.items():
            for k, e in pairs.items() if y <= year else ():
                if d in k:
                    weeks.update({s: e[s][2] for s in ('qualifying', 'race') if s in e})
        return 'against team-mates: dry qualifying %d times, ' % weeks['qualifying'] + ('race laps of %d weekends, ' % weeks['race'] if self.data.laps else '') + 'finishes of %d starts' % n

    def elsewhere(self, d):
        """a driver of other championships: the pace a newcomer of that strength has shown in Formula One, mean of the two models"""
        m, field = self.model, self.field(self.last)
        strength, variance = self.strength.forecast(d, self.last + 1)
        base, by_strength = m.line.copy().solve()
        seen = sorted(s[0] for k, y in self.f1.first.items() if 2000 < y <= self.last and (s := self.strength.forecast(k, y)))
        below = max(0., seen[len(seen) // 20] - strength)       # under the weakest newcomers the line is a guess: half the slope, more doubt
        x = strength - TYPICAL + below / 2
        theirs = [m.next_pace(self.last, k) for k in field]
        first = (base + by_strength * x - st.mean(t[0] for t in theirs) + JOINT['rookie'] * x - st.mean(t[1] for t in theirs)) / 2 * RACE_FACTOR
        doubt = lambda own, slope: math.sqrt(own + slope ** 2 * variance + (slope * below / 2) ** 2)
        first_error = doubt(NEWCOMER_ERROR ** 2, (by_strength + JOINT['rookie']) / 2) * RACE_FACTOR
        p = self.second
        second, v = p.combination({**{(k, self.last + 1): -1 / len(field) for k in field}, 'level': 1., 'junior': x})
        second_error = doubt(v + p.h['newcomer'] ** 2, self.lasting * p.x[p.index['junior']])
        value = MEAN['Pace'] + (first + self.lasting * second) / 2 / PACE_POINT - self.grown(d, 'Pace')
        error, fair = (first_error + second_error) / 2 / PACE_POINT, value - (PROMOTED / PACE_POINT if d not in self.f1.first else 0.)
        out = {'Pace': cell(squeeze(fair), error, 'measured', 'the opponents beaten in every race of %d seasons of other championships' % len(self.strength.years[d]),
                            range=[round(squeeze(fair - error)), round(squeeze(fair + error))], if_promoted_drivers_were_not_special=round(squeeze(value), 1))}
        out['Pace']['certainty'] = 'Low'
        for k in ('Racecraft', 'Consistency', 'WetWeather'):
            out[k] = filled(k, 'results of other championships show one overall strength only')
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
        place = collections.defaultdict(list)
        for o in out:
            if o['basis'] != 'Formula One':
                place[o['last_series'], o['last_season']].append(o)
        for l in place.values():        # the order inside a championship is surer than the number
            for i, o in enumerate(sorted(l, key=lambda o: (-o['skills']['Pace']['value'], o['name']))):
                o['rank_in_championship'] = [i + 1, len(l)]
        return out

    def season(self):
        """the Formula One drivers of the last season"""
        return [self.person(d, 'Formula One', self.last, self.formula_one(d, self.last)) for d, n in sorted(self.f1.field[self.last].items())
                if n and d in self.model.mistakes and d in self.model.after[self.last].filter]


def write(path, content):
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(content, f, ensure_ascii=False, indent=1)
        f.write('\n')
