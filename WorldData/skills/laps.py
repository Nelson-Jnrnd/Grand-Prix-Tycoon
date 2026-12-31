"""Reads lap times of races into one table. OpenF1 (2023 on) and, when present, Jolpica (2018 to 2022). Both only from a cache on
disk outside any repository: the data are for non-commercial use.
  LAPS      folder of OpenF1 answers (sessions_YEAR.json, KEY_laps.json, KEY_stints.json, KEY_drivers.json, KEY_race_control.json)
  LAPS_OLD  folder of Jolpica answers"""
import collections
import datetime
import glob
import json
import os
import re
import unicodedata

import numpy as np

from .data import WORLD, opened

COLUMNS = 'year race driver lap time start end tyre age stint into out ahead gap gap_end place green deleted lapped'.split()
TYRES = {'SOFT': 1, 'MEDIUM': 2, 'HARD': 3, 'INTERMEDIATE': 4, 'WET': 5}        # 0 = unknown, -1 = unknown in a race with rain


def plain(s):
    return re.sub('[^a-z]', '', unicodedata.normalize('NFKD', s).encode('ascii', 'ignore').decode().lower())


def seconds(text):
    out = 0.
    for part in text.split(':'):
        out = out * 60 + float(part)
    return out


class Field:
    """the F1 races of the world data: which race on a date, who drove"""
    def __init__(self, rows):
        db = opened(WORLD)
        self.date = {r: d for r, d in db.execute("select a.id, a.date from race a join season s on s.id = a.season_id where s.series_id = 'f1'")}
        self.name = dict(db.execute('select id, name from driver'))
        self.drivers = collections.defaultdict(dict)
        self.races = collections.defaultdict(set)
        self.wet = {r['race'] for r in rows if r['wet']}
        for r in rows:
            self.drivers[r['race']][plain(self.name[r['driver']])] = r['driver']
            self.races[r['year']].add(r['race'])

    def race(self, year, date):
        """the race of that day, or of the day before or after (time zones)"""
        day = datetime.date.fromisoformat(date[:10])
        near = [(abs((datetime.date.fromisoformat(self.date[r]) - day).days), r) for r in self.races[year]]
        n, r = min(near)
        return r if n <= 1 else None

    def driver(self, race, first, last):
        names = self.drivers[race]
        full, last = plain(first + last), plain(last)
        if full in names:
            return names[full]
        found = [d for n, d in names.items() if n.endswith(last) or last in n]
        found = [d for n, d in names.items() if d in found and n[:1] == full[:1]] if len(found) > 1 else found
        return found[0] if len(found) == 1 else None


def openf1(folder, field, log):
    load = lambda name: json.load(open(os.path.join(folder, name + '.json')))
    for f in sorted(glob.glob(os.path.join(folder, 'sessions_2*.json'))):
        for s in sorted(json.load(open(f)), key=lambda s: s['date_start']):
            key, year = s['session_key'], s['year']
            if s.get('is_cancelled') or not os.path.exists(os.path.join(folder, '%d_laps.json' % key)):
                continue
            race = field.race(year, s['date_start'])
            who = {d['driver_number']: field.driver(race, d['first_name'] or '', d['last_name'] or d['full_name'] or '') for d in load('%d_drivers' % key)} if race else {}
            for n, d in who.items():
                if d is None:
                    log.append('no driver %s in race %s' % (n, race))
            stints, laps = collections.defaultdict(list), {}
            for t in load('%d_stints' % key):
                if t['lap_start'] is not None and t['lap_end'] is not None:
                    stints[t['driver_number']].append(t)
            gone = set()
            for m in load('%d_race_control' % key):
                car, lap = re.match(r'CAR (\d+) ', m['message']), re.search(r'LAP (\d+)', m['message'])
                if car and lap and re.search('DELETED - TRACK LIMITS', m['message']):
                    gone.add((int(car[1]), int(lap[1])))
            for l in load('%d_laps' % key):
                d = who.get(l['driver_number'])
                if d is None:
                    continue
                begin = datetime.datetime.fromisoformat(l['date_start']).timestamp() if l['date_start'] else None
                mine = [t for t in stints[l['driver_number']] if t['lap_start'] <= l['lap_number'] <= t['lap_end']]
                t = max(mine, key=lambda t: t['stint_number']) if mine else None
                laps[d, l['lap_number']] = dict(
                    time=l['lap_duration'], start=begin, tyre=TYRES.get(t['compound'] or '', 0) if t else 0,
                    age=(t['tyre_age_at_start'] or 0) + l['lap_number'] - t['lap_start'] if t else None, stint=t['stint_number'] if t else 0,
                    out=bool(l['is_pit_out_lap']), deleted=(l['driver_number'], l['lap_number']) in gone)
            if race and laps:
                yield year, race, laps


def jolpica(folder, field, log):
    pages = lambda what, y, n: [json.load(open(f))['RaceTable']['Races'] for f in sorted(glob.glob(os.path.join(folder, '%s_%d_%02d_*.json' % (what, y, n))))]
    for f in sorted(glob.glob(os.path.join(folder, 'races_*.json'))):
        for r in json.load(open(f))['RaceTable']['Races']:
            year, n = int(r['season']), int(r['round'])
            race = field.race(year, r['date'])
            result = os.path.join(folder, 'results_%d_%02d.json' % (year, n))
            if not race or not os.path.exists(result):
                continue
            who = {x['Driver']['driverId']: field.driver(race, x['Driver']['givenName'], x['Driver']['familyName'])
                   for x in json.load(open(result))['RaceTable']['Races'][0]['Results']}
            stops = collections.defaultdict(set)
            for page in pages('pitstops', year, n):
                for x in page:
                    for p in x['PitStops']:
                        stops[who.get(p['driverId'])].add(int(p['lap']))
            times = collections.defaultdict(dict)
            for page in pages('laps', year, n):
                for x in page:
                    for l in x['Laps']:
                        for t in l['Timings']:
                            times[who.get(t['driverId'])][int(l['number'])] = seconds(t['time'])
            laps = {}
            for d, by_lap in sorted((k, v) for k, v in times.items() if k is not None):
                clock, stint, fresh = 0., 1, 1
                for k in range(1, max(by_lap) + 1):
                    if k not in by_lap:
                        break
                    if k - 1 in stops[d]:
                        stint, fresh = stint + 1, k
                    laps[d, k] = dict(time=by_lap[k], start=clock, tyre=-1 if race in field.wet else 0, age=k - fresh, stint=stint, out=k - 1 in stops[d], deleted=False)
                    clock += by_lap[k]
            if laps:
                yield year, race, laps


def finish(year, race, laps):
    """adds what follows from the whole field: who is ahead, green laps"""
    line = collections.defaultdict(list)        # everyone who crosses the line, in time order
    for (d, n), l in laps.items():
        nxt = laps.get((d, n + 1))
        l['end'] = nxt['start'] if nxt and nxt['start'] else l['start'] + l['time'] if l['start'] is not None and l['time'] else None
        l['into'] = bool(nxt and nxt['out'] or nxt and nxt['stint'] != l['stint'])
        l['out'] = l['out'] or (d, n - 1) in laps and laps[d, n - 1]['stint'] != l['stint']
        if l['time'] is None and l['start'] and l['end']:
            l['time'] = l['end'] - l['start']
    crossings = sorted((l['start'], d, n) for (d, n), l in laps.items() if n > 1 and l['start'] is not None)
    times = np.array([c[0] for c in crossings])
    def ahead(t, d):
        """gap to the last other car over the line before time t"""
        i = int(np.searchsorted(times, t, 'left')) - 1
        while i >= 0 and crossings[i][1] == d:
            i -= 1
        return (t - times[i], crossings[i][1], crossings[i][2]) if i >= 0 and t - times[i] < 60 else (60., None, None)
    by_lap = collections.defaultdict(list)
    for (d, n), l in laps.items():
        if n > 1 and l['start'] is not None:
            by_lap[n].append((l['start'], d))
        if l['time'] and not l['into'] and not l['out'] and n > 1:
            line[n].append(l['time'])
    order = {(d, n): (i, l[i - 1][1] if i else None, t - l[i - 1][0] if i else 60.) for n, l in ((n, sorted(l)) for n, l in by_lap.items()) for i, (t, d) in enumerate(l)}
    usual = {n: float(np.median(l)) for n, l in line.items() if len(l) >= 4}
    base = {n: float(np.percentile([usual[k] for k in usual if abs(k - n) <= 7], 25)) for n in usual}
    green = {n for n in usual if usual[n] < 1.03 * base[n]}
    starts = collections.defaultdict(list)
    for x, d, n in crossings:
        starts[d].append((x, n))
    def lapped(d, n, l):
        """a car at least a lap in front went by: over the line twice while this car went once"""
        if not l['start'] or not l['end']:
            return False
        return any(sum(l['start'] < x <= l['end'] + .1 and m > n for x, m in s) >= 2 for o, s in starts.items() if o != d)
    out = []
    for (d, n), l in sorted(laps.items()):
        if not l['time'] or l['start'] is None and n > 1:
            continue
        place, front, gap = order.get((d, n), (-1, None, 60.))
        near = ahead(l['start'], d)[0] if n > 1 else 0.
        near_end = ahead(l['end'], d)[0] if l['end'] else 60.
        out.append((year, race, d, n, l['time'], l['start'] or 0., l['end'] or 0., l['tyre'], -1 if l['age'] is None else l['age'], l['stint'], l['into'], l['out'],
                    front if gap == near and front is not None else -1, near, near_end, place, n in green, l['deleted'], lapped(d, n, l)))
    return out


def table(rows, new, old=None):
    """dict of columns; `ahead` is the driver directly ahead over the line at the start of the lap on the same lap, or -1"""
    field, log, out = Field(rows), [], []
    for source, folder in ((openf1, new), (jolpica, old)):
        if folder:
            for year, race, laps in source(folder, field, log):
                out += finish(year, race, laps)
    out.sort(key=lambda r: (r[0], str(r[1]), str(r[2]), r[3]))
    return {c: np.array([r[i] for r in out]) for i, c in enumerate(COLUMNS)}, log
