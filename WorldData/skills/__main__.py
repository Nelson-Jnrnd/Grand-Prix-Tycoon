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
from .estimate import SKILLS, Data, Estimate, GameGrowth, write

parser = argparse.ArgumentParser(prog='python3 -m skills', description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
parser.add_argument('--game')
parser.add_argument('--out', default=os.path.join(HERE, '..', 'data', 'skills'))
parser.add_argument('--laps')
parser.add_argument('--laps-old')
parser.add_argument('--fast', action='store_true')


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


def earlier(job):
    """forecast of the season after `last`, from data up to `last`"""
    args, last, part = job
    e = Estimate(read(args, part), last)
    write(os.path.join(args.out, 'values_until_%d%s.json' % (last, '' if part is None else ('_even', '_odd')[part])), e.season())
    if part is None and last in range(e.f1.last - 3, e.f1.last):
        write(os.path.join(args.out, 'all_until_%d.json' % last), e.all(f1_since=last, active_since=last - 2))


def main():
    args = parser.parse_args()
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
    now = Estimate(data, last, game, growth)
    skills = now.all(f1_since=2015, active_since=last - 2)
    write(os.path.join(args.out, 'skills.json'), skills)
    print(len(skills), 'drivers,', sum(s['basis'] == 'Formula One' for s in skills), 'of them from Formula One')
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
    if not args.fast:
        jobs = [(args, y, None) for y in range(last, 2010, -1)] + [(args, y, k) for y in (last, 2023) for k in (0, 1)]
        with Pool(4, maxtasksperchild=1) as pool:
            pool.map(earlier, jobs, 1)


if __name__ == '__main__':
    main()
