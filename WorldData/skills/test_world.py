"""Tests and settings of world.py. Two questions, both on races the model has not seen:
  hidden weekends   a tenth of all weekends of all championships is left out; how likely is their real order?
  next season       everything up to a season is used; how likely are the orders of the next one, and who beats a team-mate?
Settings are chosen on seasons up to 2024.
  python3 -m skills.test_world tune order 1 4      (way to read an order, share read from the last place up, processes) -> world_settings_order.json"""
import collections
import json
import math
import os
import random
import sys
import tempfile
from multiprocessing import Pool

import numpy as np

from .data import F1, HERE, WORLD, Drivers, all_races, opened
from .world import H, World, merged_circuits
from .world import settings as load

SCALE = os.path.join(HERE, 'world_settings.json')
_d = {}


def data():
    if not _d:
        _d.update(races=all_races(), people=Drivers(), f1=F1())
    return _d


def expected(w, y, s, r, field, what='race', without=()):
    """u / scale for a race the model has not seen"""
    c, k, out = w.where.get(r), w.kind.get(r), []
    for d, t in field:
        v = w.level(d, y)
        if v is None:
            out.append(None)
            continue
        if 'series' not in without:
            v += w.value('series', d, s)
        if 'circuit' not in without and c:
            v += w.value('circuit', d, c)
        if 'kind' not in without and k:
            v += w.value('kind', d, k)
        if what == 'lap':
            v += w.value('lap', d)
        if t:
            if ('car', s, t, y) in w.index:
                v += w.value('car', s, t, y) + w.value('car at', s, t, y, c)
            else:
                v += w.h['car_kept'] * w.value('car', s, t, y - 1)
        if 'weekend' not in without:
            v += w.value('weekend', d, c if c else -r, y, s)
        out.append(v)
    return out


def order_loss(u, k):
    """minus the log of the chance of the real order, and the same for a blind guess"""
    u = k * np.array(u)
    u -= u.max()
    s = np.logaddexp.accumulate(u[::-1])[::-1]
    return float((s - u).sum()), math.lgamma(len(u) + 1)


def fitted(name, *a, **k):
    """start from the solution of the same races under the settings tried before: same answer, a third of the time"""
    w, path = World(*a, **k), WARM and os.path.join(WARM, '%s-%s.npy' % name)
    x = np.load(path) if path and os.path.exists(path) else None
    w.fit(start=x if x is not None and len(x) == w.size else None)
    if path:
        np.save(path + '.%d.npy' % os.getpid(), w.x)
        os.replace(path + '.%d.npy' % os.getpid(), path)
    return w


WARM = None


def one(job):
    """fit without some races and return rows (group, [u], year, cars)"""
    kind, arg, h, scale, without = job
    D = data()
    R = D['races']
    if kind == 'hidden':
        weeks = collections.defaultdict(list)
        for y, s, r, f in R:
            weeks[(y, s, r) if arg == 'race' else (y, s, _where()[r] or -r)].append(r)     # 'race': the other races of the weekend stay
        rng = random.Random(str(arg))
        gone = {r for k in sorted(weeks) if rng.random() < .1 and k[0] <= 2024 for r in weeks[k]}
        last = 2024
        w = fitted(job[:2], R, D['people'].born, last=last, h=h, f1=D['f1'], hidden=gone, scale=scale)
        rows = [x for x in R if x[2] in gone]
    else:
        w = fitted(job[:2], R, D['people'].born, last=arg - 1, h=h, f1=D['f1'], scale=scale)
        rows = [x for x in R if x[0] == arg]
    out = []
    for y, s, r, f in rows:
        field = [(d, t) for d, t, _ in f]
        v = expected(w, y, s, r, field, without=without)
        keep = [i for i, x in enumerate(v) if x is not None]
        if len(keep) >= 3:
            out.append(((s, 'race'), y, [v[i] for i in keep], [field[i][1] for i in keep], [field[i][0] for i in keep], r))
    return out


_w = {}


def _where():
    if not _w:
        db = opened(WORLD)
        place, _ = merged_circuits(db)
        _w.update({r: place[c][0] if c else None for r, c in db.execute('select id, circuit_id from race')})
    return _w


def pairs(results, k=None):
    """every pair of a race: table group -> (differences of u, winner first; weight so that a race counts as its number of drivers)"""
    by = collections.defaultdict(lambda: ([], []))
    for g, _, u, *_ in results:
        u = np.array(u)
        i, j = np.triu_indices(len(u), 1)
        by[g][0].append(u[i] - u[j])
        by[g][1].append(np.full(len(i), 2 / (len(u) - 1)))
    return {g: (np.concatenate(a), np.concatenate(b)) for g, (a, b) in by.items()}


def score(results, scale=None):
    """saving against a coin, per driver and race, when every championship has its best scale: does not favour a way to read an order"""
    total = weight = 0.
    for m, w in pairs(results).values():
        total += max((w * (math.log(2) - np.logaddexp(0, -k * m))).sum() for k in np.exp(np.linspace(-2, 1, 13)))
        weight += w.sum()
    return float(total / weight)


def mates(results, k=1.):
    """accuracy and log loss between team-mates"""
    won = loss = n = 0
    for g, _, u, cars, *_ in results:
        for i in range(len(u)):
            for j in range(i + 1, len(u)):
                if cars[i] and cars[i] == cars[j]:
                    m = k * (u[i] - u[j])
                    won += (m > 0) + .5 * (m == 0); loss += math.log1p(math.exp(-m)); n += 1
    return won / n, loss / n, n


def best_scale(results, old):
    """how far each championship stretches the gaps of drivers, on races not seen; drawn to the common value"""
    grid = np.linspace(-2., 1., 61)
    tables = {g: np.array([-(w * np.logaddexp(0, -math.exp(x) * m)).sum() for x in grid]) for g, (m, w) in pairs(results).items()}
    common = grid[sum(tables.values()).argmax()]
    return {**old, **{g: old.get(g, 0.) + .7 * float(grid[(t - .5 * ((grid - common) / .3) ** 2).argmax()] - common) for g, t in tables.items()}}, float(common)


JOBS = [('next', 2024), ('hidden', 'race'), ('hidden', 'weekend'), ('next', 2020), ('next', 2017), ('next', 2014), ('next', 2011), ('next', 2007)]


def evaluate(pool, h, scale, jobs=JOBS, without=()):
    res = pool.map(one, [(*j, h, scale, without if j[0] == 'hidden' else (*without, 'weekend')) for j in jobs], 1)
    hid = [x for j, l in zip(jobs, res) if j[0] == 'hidden' for x in l]
    nxt = [x for j, l in zip(jobs, res) if j[0] == 'next' for x in l]
    return hid, nxt


def save(h, scale, name):
    with open(SCALE.replace('.json', '_%s.json' % name), 'w') as f:
        json.dump({'variances': h, 'scale': {'%s/%s' % g: round(v, 3) for g, v in sorted(scale.items())}}, f, indent=1)
        f.write('\n')


def tune(link, back, workers):
    global WARM
    WARM = tempfile.mkdtemp()
    data(), _where()
    h, scale = {**H, **(load()[0] if os.path.exists(SCALE) else {}), 'link': link, 'back': back, 'step': .14, 'start': .7}, {}
    with Pool(workers) as pool:
        def total(h, scale):
            hid, nxt = evaluate(pool, h, scale)
            a, b, m = score(hid, scale), score(nxt, scale), mates(nxt)
            k = min((mates(nxt, k) for k in (.5, .7, 1.)), key=lambda m: m[1])
            return a + b + math.log(2) - k[1], a, b, k, hid, nxt
        for _ in range(link == 'order'):
            best = total(h, scale)
            print('start', [round(x, 5) for x in best[:3]], [round(x, 4) for x in best[3]], flush=True)
            scale, common = best_scale(best[4] + best[5], scale)
            print('scale', round(common, 2), {g[0]: round(math.exp(v), 2) for g, v in scale.items()}, flush=True)
        best = total(h, scale)
        factor = 2.
        for turn in range(2):
            for key in list(h):
                if key in ('grow', 'level', 'lap', 'link', 'noise', 'back'):
                    continue
                for f in (factor, 1 / factor):
                    while True:
                        new = dict(h, **{key: 1 - (1 - h[key]) * f if key == 'car_kept' else h[key] * f})
                        if not 0 < new['car_kept'] < 1:
                            break
                        t = total(new, scale)
                        if t[0] <= best[0] + 4e-5:
                            break
                        h, best = new, t
                        print(turn, key, round(h[key], 4), [round(x, 5) for x in best[:3]], [round(x, 4) for x in best[3]], flush=True)
            save(h, scale, link)
            print('turn', turn, h, [round(x, 5) for x in best[:3]], [round(x, 4) for x in best[3]], flush=True)
            factor = factor ** .5


if __name__ == '__main__':
    tune(sys.argv[2], float(sys.argv[3]), int(sys.argv[4]))
