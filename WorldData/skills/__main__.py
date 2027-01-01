"""Driver skills from real results.

  python3 -m skills [--game people-starting-data-276] [--out data/skills] [--laps FOLDER [--laps-old FOLDER]] [--fast]

Without --laps: the main product, from data that may be sold. With --laps, the folder of OpenF1 answers (and --laps-old, of Jolpica
answers), kept outside the repository: the second product, for non-commercial use only; give it another --out.
--game is the folder of the game repository with real-careers/DRIVERS.json and STARTING_PROFILES.json: its 20 drivers are the
reference, values20.json and levels20.json are written, and what the game itself adds during a season
(balance/i2-people/people-balance.v1.json of the same repository) is taken off: the values are levels on 1 January.
--fast leaves out the files of earlier seasons. Databases: data/worlddata.sqlite and data/f1extra.sqlite beside this package, or the
variables WORLDDATA and F1EXTRA. Needs numpy."""
import argparse
import collections
import json
import os
from multiprocessing import Pool

from .data import F1, HERE, WORLD, Drivers, all_races, opened
from . import factors
from .estimate import SKILLS, Data, Estimate, GameGrowth, write

parser = argparse.ArgumentParser(prog='python3 -m skills', description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
parser.add_argument('--game')
parser.add_argument('--out', default=os.path.join(HERE, '..', 'data', 'skills'))
parser.add_argument('--laps')
parser.add_argument('--laps-old')
parser.add_argument('--fast', action='store_true')


LABELS = {'shown to the player': 'estimate, not measured',
          'game': {'StreetCircuits': 'direction from results, size chosen for the game', 'SlowCorners and FastCorners': 'design choice, not shown by results'},
          'measured': 'reference only: the size the results support; slow and fast corners merged into one value, given twice'}
SHORT = {'Suzuka': 16, 'Interlagos': 2, 'Monza': 14, 'Barcelona': 5, 'Imola': 3, 'Sakhir': 18, 'Monaco': 7, 'Silverstone': 4}      # other names in use


def read(args, part=None):
    """all data, or only the even (0) or odd (1) races of every championship"""
    f1, races, laps = F1(), all_races(), None
    if args.laps:
        from .laps import table
        laps, log = table(f1.rows, args.laps, args.laps_old)
        for line in log:
            print(line)
    if part is not None:
        order = {}
        for r in f1.rows:
            order.setdefault(r['race'], len(order))
        keep = lambda race: order[race] % 2 == part
        f1.rows = [r for r in f1.rows if keep(r['race'])]
        f1.duels = {y: [x for x in l if keep(x[0]['race'])] for y, l in f1.duels.items()}
        f1.field = collections.defaultdict(collections.Counter)
        for r in f1.rows:
            f1.field[r['year']][r['driver']] += r['started']
        races = [r for i, r in enumerate(races) if (keep(r[2]) if r[2] in order else i % 2 == part)]
        if laps:
            k = [keep(r) for r in laps['race'].tolist()]
            laps = {c: v[k] for c, v in laps.items()}
    return Data(f1, Drivers(), races, dict(opened(WORLD).execute('select id, circuit_id from race')), laps)


def split_pace(model, people, d, pace, common):
    """three ratings of a driver, both versions; three times Pace without Formula One qualifying. `measured`: one value for all corners"""
    found = model.profile(d) if d is not None else None
    n, x = (model.weeks(d), found[0].tolist()) if found else (0, (0., 0.))
    game = factors.for_game(n, *x, common)
    whole = lambda v: {k: round(z, 2) for k, z in v.items()}
    return {'Pace': pace, 'status': 'estimate, not measured: small and uncertain' if found else 'not measured', 'dry_qualifyings_against_team_mates': n,
            'measured': whole(factors.ratings(pace, 0., x[1])), 'error_against_Pace': whole(model.errors(d)) if found else None,
            'game': whole(factors.ratings(pace, *game))}


def write_factors(out, last, people, model, season, common):
    """the files of the evaluation, for each version: factors_until_Y.json"""
    for version in ('measured', 'game'):
        folder = os.path.join(out, 'factors', version)
        write(os.path.join(folder, 'factors_until_%d.json' % last), [
            {'wikidata': p['wikidata'], 'name': p['name'], 'Pace': p['skills']['Pace']['value'],
             'factors': split_pace(model, people, people.by_wikidata.get(p['wikidata']), p['skills']['Pace']['value'], common)[version]} for p in season])


def write_twenty(out, last, people, model, game, levels, common):
    """factors20.json: whole numbers for the game; factors20_details.json: decimals, errors, circuits and the evidence of each profile"""
    whole, details = {'common_factor': round(common, 3), 'labels': LABELS, 'measured': {}, 'game': {}}, {}
    for d, (name, _) in game.items():
        s = split_pace(model, people, d, levels[name]['Pace on 1 January %d' % (last + 1)], common)
        for v in ('measured', 'game'):
            whole[v][name] = {'Pace': round(s['Pace']), **{k: min(100, round(x)) for k, x in s[v].items()}}     # the scale of the game ends at 100
            s['Pace at each circuit, ' + v] = {c: round(x, 1) for c, x in factors.circuits(s[v]).items()}
        s['evidence'] = story(model, people, d)
        details[name] = s
    write(os.path.join(out, 'factors20.json'), whole)
    write(os.path.join(out, 'factors20_details.json'), details)


def story(model, people, d):
    """which weekends make the profile. The shares add up to the value, in points"""
    if not model.profile(d):
        return None
    out, (x, _) = {}, model.profile(d)
    for which, name in enumerate(('FastCorners less SlowCorners', 'StreetCircuits less open circuits')):
        parts = model.evidence(d, which)
        mates, places, others, own = collections.defaultdict(lambda: [0, 0.]), collections.defaultdict(lambda: [0, 0., 0.]), 0., []
        for v, (y, race, c, a, b, gap, noise, _, s) in parts:
            if d not in (a, b):
                others += v
                continue
            mate, ahead = (b, gap) if d == a else (a, -gap)
            mates[people.name[mate]][0] += 1
            mates[people.name[mate]][1] += v
            m = places[factors.CIRCUITS[c][0]]
            m[0], m[1], m[2] = m[0] + 1, m[1] + ahead, m[2] + v
            own.append((v, y, factors.CIRCUITS[c][0], people.name[mate], ahead))
        r = lambda v: round(v, 2)
        out[name] = {'value': r(float(x[which])),
                     'by team-mate [weekends, points]': {k: [n, r(v)] for k, (n, v) in sorted(mates.items(), key=lambda z: -abs(z[1][1]))},
                     'by circuit [weekends, mean gain on own season average in %, points]': {k: [n, r(g / n), r(v)] for k, (n, g, v) in sorted(places.items(), key=lambda z: -abs(z[1][2]))[:8]},
                     'strongest weekends [season, circuit, team-mate, gain on own season average in %, points]': [[y, c, m, r(g), r(v)] for v, y, c, m, g in sorted(own, key=lambda z: -abs(z[0]))[:6]],
                     'from pairs without this driver, points': r(others)}
    return out


def earlier(job):
    """forecast of the season after `last`, from data up to `last`"""
    args, last, part, common = job
    e = Estimate(read(args, part), last)
    season = e.season()
    write(os.path.join(args.out, 'values_until_%d%s.json' % (last, '' if part is None else ('_even', '_odd')[part])), season)
    if part is None and common:
        write_factors(args.out, last, e.people, factors.Factors(e.f1, e.data.circuit, last), season, common)
    if part is None and last in range(e.f1.last - 3, e.f1.last):
        write(os.path.join(args.out, 'all_until_%d.json' % last), e.all(f1_since=last, active_since=last - 2))


def main():
    args = parser.parse_args()
    for version in ('measured', 'game') if args.game else ():
        os.makedirs(os.path.join(args.out, 'factors', version), exist_ok=True)
    os.makedirs(args.out, exist_ok=True)
    data = read(args)
    last, drivers, game, growth = data.f1.last, data.people, {}, None
    if args.laps:
        print(data.evidence.used, 'of', len(data.gaps), 'race gaps used')
    if args.game:
        with open(os.path.join(args.game, 'real-careers', 'DRIVERS.json'), encoding='utf-8') as f:
            people = json.load(f)['drivers']
        with open(os.path.join(args.game, 'STARTING_PROFILES.json'), encoding='utf-8') as f:
            authored = {p['person_id']: p['capability'] for p in json.load(f)['people'] if p['person_id'] in people}
        ids = {drivers.by_wikidata[v['wikidata']]: k for k, v in people.items()}
        game = {d: (people[k]['name'], authored[k]['dimensions']) for d, k in ids.items()}
        with open(os.path.join(args.game, '..', '..', 'balance', 'i2-people', 'people-balance.v1.json'), encoding='utf-8') as f:
            growth = GameGrowth(json.load(f)['capability'], {d: authored[k]['age_curve'] for d, k in ids.items()})
    now = Estimate(data, last, game, growth, draws=24)
    skills = now.all(f1_since=2015, active_since=last - 2)
    write(os.path.join(args.out, 'skills.json'), skills)
    print(len(skills), 'drivers,', sum(s['basis'] == 'Formula One' for s in skills), 'of them from Formula One')
    common = None
    if game:
        values, levels = {}, {}
        for d, (name, old) in game.items():
            new = now.formula_one(d, last)
            values[name] = {k: old[k] if new[k]['value'] is None else round(new[k]['value']) for k in SKILLS}
            p = new['Pace']
            levels[name] = {'Pace on 1 January %d' % (last + 1): p['value'],
                            'error': p['se'], 'team-mate in %d' % last: p.get('team_mate'),
                            'other skills': {k: [new[k]['value'], new[k]['se'], new[k]['status']] for k in SKILLS[1:]}}
        write(os.path.join(args.out, 'values20.json'), values)
        write(os.path.join(args.out, 'levels20.json'), levels)
        model = factors.Factors(data.f1, data.circuit, last)
        common = factors.common_factor([(model.weeks(d), *model.profile(d)[0]) for d in game if model.profile(d)])
        write_twenty(args.out, last, drivers, model, game, levels, common)
        write(os.path.join(args.out, 'factors.json'), {'labels': LABELS, 'common_factor': round(common, 3), 'drivers': [
            {'name': s['name'], 'wikidata': s['wikidata'], 'page': s['page'], 'basis': s['basis'],
             **split_pace(model, drivers, drivers.by_wikidata.get(s['wikidata']), s['skills']['Pace']['value'], common)} for s in skills]})
        names = {factors.CIRCUITS[c][0]: c for c in factors.CIRCUITS}
        by_name = {n: factors.CIRCUITS[c][1] for n, c in names.items()} | {n: factors.CIRCUITS[c][1] for c, n in opened(WORLD).execute('select id, name from circuit') if c in factors.CIRCUITS}
        by_name |= {n: factors.CIRCUITS[c][1] for n, c in SHORT.items()}
        for version in ('measured', 'game'):
            write(os.path.join(args.out, 'factors', version, 'circuit_weights.json'), by_name)
    if not args.fast:
        jobs = [(args, y, None, common) for y in range(last, 2010, -1)] + [(args, y, k, None) for y in (last, 2023) for k in (0, 1)]
        with Pool(4, maxtasksperchild=1) as pool:
            pool.map(earlier, jobs, 1)


if __name__ == '__main__':
    main()
