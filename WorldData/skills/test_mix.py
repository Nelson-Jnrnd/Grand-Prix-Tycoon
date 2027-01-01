"""How much should the model of all races weigh in the Pace of a Formula One driver? Forecasts of the two models of team-mates (values_until_Y.json) and levels of
world.py, both from results up to Y only, against who beat the team-mate in Y + 1. One minute and a half on four cores.
  python3 -m skills.test_mix"""
import json
import math
import os
from multiprocessing import Pool

from .data import F1, Drivers, all_races
from .everywhere import OUT
from .estimate import WORLD_POINT
from .test_forecast import clustered
from .test_world import load
from .world import World

F, D, R = F1(), Drivers(), all_races()


def season(year):
    h, scale = load()
    w = World(R, D.born, year - 1, h, F, scale=scale).fit()
    with open(os.path.join(OUT, 'values_until_%d.json' % (year - 1)), encoding='utf-8') as f:
        old = {D.by_wikidata[p['wikidata']]: p['skills']['Pace']['from_team_mates_alone'] for p in json.load(f) if p['wikidata']}
    new = {d: WORLD_POINT * (w.level(d, year) + w.value('series', d, 'f1')) for d in old}
    out = []
    for a, b, *_ in F.duels[year]:
        if a['driver'] in old and b['driver'] in old:
            gaps = old[a['driver']] - old[b['driver']], new[a['driver']] - new[b['driver']]
            out += [(which, (year, a['driver'], b['driver']), *gaps, a[which] < b[which]) for which in ('qpos', 'place') if a[which] and b[which]]
    return out


def main():
    with Pool(4) as pool:
        rows = [r for l in pool.map(season, range(2026, 2011, -1), 1) for r in l]
    for which in ('qpos', 'place', None):
        use, base = [r for r in rows if which in (None, r[0])], None
        for share in (0, .15, .3, .4, .5, .6, .7, .85, 1):
            loss = lambda k: [(r[1], math.log1p(math.exp(-k * ((1 - share) * r[2] + share * r[3]) * (1 if r[4] else -1)))) for r in use]
            k, l = min(((k, loss(k)) for k in (.02, .03, .04, .05, .06, .07, .08, .1)), key=lambda e: sum(v for _, v in e[1]))
            base = base or l
            print(which or 'both', 'share of all races %.2f' % share, 'log loss %.4f' % (sum(v for _, v in l) / len(l)), 'gain', clustered([(a[0], b[1] - a[1]) for a, b in zip(l, base)]), 'k', k, len(l))


if __name__ == '__main__':
    main()
