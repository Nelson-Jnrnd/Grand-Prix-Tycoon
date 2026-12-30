"""Driver skills from real results.

  python3 -m skills [--game people-starting-data-276] [--out .]

--game is the folder of the game repository with real-careers/DRIVERS.json and STARTING_PROFILES.json. With it the 20 drivers of the
game are the reference, values20.json is written too, and what the game itself adds during a season
(balance/i2-people/people-balance.v1.json of the same repository) is taken off: the values are levels on 1 January. Paths of the databases: data/worlddata.sqlite and data/f1extra.sqlite beside
this package's parent, or the variables WORLDDATA and F1EXTRA."""
import argparse
import json
import os

from .data import F1, Drivers, all_races
from .estimate import SKILLS, Estimate, GameGrowth, write

parser = argparse.ArgumentParser(prog='python3 -m skills', description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
parser.add_argument('--game')
parser.add_argument('--out', default='.')
args = parser.parse_args()
drivers, races, f1 = Drivers(), all_races(), F1()
game, authored, growth = {}, {}, None
if args.game:
    with open(os.path.join(args.game, 'real-careers', 'DRIVERS.json'), encoding='utf-8') as f:
        people = json.load(f)['drivers']
    with open(os.path.join(args.game, 'STARTING_PROFILES.json'), encoding='utf-8') as f:
        authored = {p['person_id']: p['capability'] for p in json.load(f)['people'] if p['person_id'] in people}
    ids = {drivers.by_wikidata[v['wikidata']]: k for k, v in people.items()}
    game = {d: (people[k]['name'], authored[k]['dimensions']) for d, k in ids.items()}
    with open(os.path.join(args.game, '..', '..', 'balance', 'i2-people', 'people-balance.v1.json'), encoding='utf-8') as f:
        growth = GameGrowth(json.load(f)['capability'], {d: authored[k]['age_curve'] for d, k in ids.items()})

now = Estimate(f1, drivers, races, f1.last, game, growth)
skills = now.all(f1_since=2015, active_since=f1.last - 2)
write(os.path.join(args.out, 'skills.json'), skills)
print(len(skills), 'drivers,', sum(s['basis'] == 'Formula One' for s in skills), 'of them from Formula One')
if game:
    values = {}
    for d, (name, old) in game.items():
        new = now.formula_one(d, f1.last)
        values[name] = {k: old[k] if new[k]['value'] is None else new[k]['value'] for k in SKILLS}
    write(os.path.join(args.out, 'values20.json'), values)
for last in range(f1.last - 3, f1.last):        # for the validation: forecasts of the season after `last`, averages of that season
    past = Estimate(f1, drivers, races, last)
    write(os.path.join(args.out, 'values_until_%d.json' % last),
          [past.person(d, 'Formula One', last, past.formula_one(d, last)) for d, n in sorted(f1.field[last].items()) if n])
