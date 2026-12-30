"""Makes data/f1extra.sqlite: qualifying times, grid, laps, time or cause of retirement and weather of every Formula One race since
2000, from the Wikipedia page of each race (CC BY-SA 4.0; the revision is kept).

  python3 -m skills.race_pages [--cache cache]        from WorldData. Reads the network only for pages not in the cache

Races are keyed by season and place in the season, drivers by Wikidata id, so the file survives a rebuild of worlddata.sqlite."""
import argparse
import collections
import os
import re
import sqlite3
import unicodedata

from worlddata import wiki
from worlddata.wikitext import plain, tables

from .data import EXTRA, STARTED, WORLD, opened

QUALIFYING = re.compile(r'^(q ?[123]|part ?[123]|q[123] time|time|lap|qualifying|qualifying \d|sunday time|best|saturday|sunday|first|second|'
                        r'friday time|1st|2nd)', re.I)
RAIN = re.compile(r'rain|\bwet|shower|drizzl|damp', re.I)
# weather lines that mislead, read by hand: the race was dry; the race was wet
DRY = {'2003 Austrian Grand Prix', '2002 San Marino Grand Prix', '2005 German Grand Prix', '2012 Monaco Grand Prix', '2011 Korean Grand Prix',
       '2004 Malaysian Grand Prix', '2002 Canadian Grand Prix', '2001 San Marino Grand Prix', '2022 Miami Grand Prix', '2008 French Grand Prix'}
WET = {'2015 United States Grand Prix', '2000 United States Grand Prix', '2026 São Paulo Grand Prix', '2002 British Grand Prix'}
OTHER_TITLES = {2020: ['70th Anniversary Grand Prix']}
SPELLINGS = {'alexanderalbon': 'alexalbon', 'zhouguanyu': 'guanyuzhou'}


def key(text):
    return re.sub('[^a-z]', '', unicodedata.normalize('NFKD', text).encode('ascii', 'ignore').decode().lower())


def seconds(text):
    m = re.search(r'(\d+):(\d+)[.:](\d+)', text)
    if m:
        return int(m[1]) * 60 + int(m[2]) + float('0.' + m[3])
    m = re.search(r'\b\d\d\.\d{3}\b', text)
    return float(m[0]) if m else None


def number(text):
    m = re.search(r'\d+', text)
    return int(m[0]) if m else None


def titles_of(cache, season_page, year):
    text = cache.get('page', season_page)['text']
    return list(dict.fromkeys(re.findall(r'\[\[(%d [^|\]#]*Grand Prix)' % year, text))) + OTHER_TITLES.get(year, [])


def heading(rows):
    """(column names in lower case, first row of data) of a table with a driver column; headings may take two rows"""
    head = last = None
    for i, row in enumerate(rows[:3]):
        names = [c.text.strip() for c in row]
        if any(n.lower().startswith('driver') for n in names):
            head, last = [a or b for a, b in zip(names, head)] if head else names, i
        elif head and len(set(names)) > 1 and all(c.header for c in row):
            head, last = [b for _, b in zip(head, names)], i
    return ([n.lower() for n in head], last + 1) if head else (None, None)


def column(head, *starts):
    return next((i for i, n in enumerate(head) if n.startswith(starts)), None)


def read_page(text, drivers):
    """driver -> what the qualifying table and the race table of the page say"""
    found = collections.defaultdict(dict)

    def driver(cell):
        return next((drivers[k] for k in [key(l.target) for l in cell.links] + [key(plain(cell.text))] if k in drivers), None)
    for table in tables(text):
        head, start = heading(table.rows)
        where = ' '.join(table.path).lower()
        name = column(head, 'driver') if head else None
        if name is None or 'sprint' in where:
            continue
        end = next((i for i, n in enumerate(head) if 'retired' in n), None)
        laps, grid = column(head, 'lap'), column(head, 'grid', 'final', 'starting grid')
        race = end is not None and laps is not None
        times = [i for i, n in enumerate(head) if QUALIFYING.match(n)]
        qualifying = (not race and times and ('qualif' in where or column(head, 'q1', 'part 1', 'grid', 'final') is not None)
                      and 'practice' not in where and 'shootout' not in where)
        kind = 'race' if race else 'qualifying'
        if not (race or qualifying) or any(kind in v for v in found.values()):      # the first table of a kind counts
            continue
        for row in table.rows[start:]:
            d = driver(row[name]) if len(row) > name else None
            if d is None or kind in found[d]:       # the fastest-lap footer names a driver again
                continue
            cell = lambda i: row[i].text.strip() if i is not None and i < len(row) else ''
            if race:
                found[d]['race'] = number(cell(laps)), cell(end), cell(grid)
            else:
                found[d]['qualifying'] = number(cell(0)), ([seconds(cell(i)) for i in times[:3]] + [None] * 3)[:3], cell(grid)
    return found


def classified(text, drivers):
    """{(place, driver)} of the race tables of a page, to see which race it is about"""
    out = set()
    for table in tables(text):
        if table.rows and any('retired' in c.text.lower() for c in table.rows[0]):
            for row in table.rows:
                if row and re.fullmatch(r'\d+', row[0].text.strip()):
                    d = next((drivers[key(l.target)] for c in row for l in c.links if key(l.target) in drivers), None)
                    if d:
                        out.add((int(row[0].text), d))
    return out


def main():
    parser = argparse.ArgumentParser(prog='python3 -m skills.race_pages', description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--cache', default='cache')
    cache = wiki.Cache(parser.parse_args().cache)
    db = opened(WORLD)
    seasons = db.execute("select id, year, page from season where series_id = 'f1' order by year").fetchall()
    wiki.fetch_pages(cache, [page for _, _, page in seasons])
    titles = {year: titles_of(cache, page, year) for _, year, page in seasons}
    wiki.fetch_pages(cache, [t for l in titles.values() for t in l])
    starts, races, doubts = [], [], []
    for season, year, _ in seasons:
        drivers = {}
        for name, page, wikidata in db.execute('select distinct d.name, d.page, d.wikidata from result r join race a on a.id = r.race_id '
                                               'join driver d on d.id = r.driver_id where a.season_id = ? order by d.id', (season,)):
            for n in (name, page or '', re.sub(r'\(.*', '', page or '')):
                drivers[key(n)] = wikidata
        for other, usual in SPELLINGS.items():
            if usual in drivers:
                drivers.setdefault(other, drivers[usual])
        drivers.pop('', None)
        pages = {t: p for t in titles[year] if 'text' in (p := cache.get('page', t))}
        places = {t: classified(p['text'], drivers) for t, p in pages.items()}
        for race, sequence, code in db.execute('select id, sequence, code from race where season_id = ? and not cancelled order by sequence', (season,)).fetchall():
            results = db.execute('select r.position, d.wikidata, r.status from result r join driver d on d.id = r.driver_id where race_id = ?', (race,)).fetchall()
            real = {(p, d) for p, d, _ in results if p is not None}
            title = max(sorted(places), key=lambda t: len(real & places[t]))
            if len(real & places[title]) <= .7 * len(real):
                doubts.append('%d %s: no page with this result' % (year, code))
                continue
            text = pages[title]['text']
            m = re.search(r'\|\s*[Ww]eather\s*=\s*(.*)', text)
            weather = plain(re.sub('<ref.*', '', m[1])) if m else ''
            races.append((year, sequence, title, pages[title]['revid'], weather, int(title in WET or title not in DRY and bool(RAIN.search(weather)))))
            found = read_page(text, drivers)
            started = [d for _, d, status in results if status in STARTED]
            for kind in ('race', 'qualifying'):
                missing = sum(kind not in found.get(d, ()) for d in started)
                if missing > 1:
                    doubts.append('%s: %d drivers without a line in the %s table' % (title, missing, kind))
            for d, v in found.items():
                if v:
                    laps, end, race_grid = v.get('race', (None, None, ''))
                    qpos, times, final_grid = v.get('qualifying', (None, [None] * 3, ''))
                    grid = race_grid or final_grid
                    starts.append((year, sequence, d, qpos, *times, number(grid), grid, laps, end))
    os.makedirs(os.path.dirname(os.path.abspath(EXTRA)), exist_ok=True)
    if os.path.exists(EXTRA):
        os.remove(EXTRA)
    out = sqlite3.connect(EXTRA)
    out.execute('create table race(year int, sequence int, page text, revision int, weather text, wet int, primary key(year, sequence))')
    out.execute('create table start(year int, sequence int, wikidata text, qpos int, q1 real, q2 real, q3 real, grid int, grid_text text, '
                'laps int, end text, primary key(year, sequence, wikidata))')
    out.executemany('insert into race values(?,?,?,?,?,?)', races)
    out.executemany('insert into start values(?,?,?,?,?,?,?,?,?,?,?)', starts)
    out.commit()
    print('%d races, %d starts' % (len(races), len(starts)))
    print(*doubts, sep='\n')


if __name__ == '__main__':
    main()
