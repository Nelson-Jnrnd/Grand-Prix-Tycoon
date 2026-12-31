"""Lap times and pit stops of 2018 to 2022 from Jolpica, cached in cache/jolpica. One request every 7.4 s (500 an hour allowed),
generic User-Agent. For the test only: the free data are for non-commercial use and must not go in a repository."""
import json, os, sys, time, urllib.error, urllib.request
HERE = os.path.dirname(os.path.abspath(__file__))
last = 0.
def get(path, name):
    global last
    f = os.path.join(HERE, 'cache', 'jolpica', name + '.json')
    if os.path.exists(f):
        return json.load(open(f))
    for wait in (0, 60, 300, 900, 1800):
        time.sleep(wait + max(0, 7.4 - (time.time() - last)))
        last = time.time()
        try:
            r = urllib.request.Request('https://api.jolpi.ca/ergast/f1/' + path, headers={'User-Agent': 'python-research-script'})
            d = json.load(urllib.request.urlopen(r, timeout=60))['MRData']
            break
        except Exception as e:
            print(name, e, flush=True)
    else:
        sys.exit('gave up at ' + name)
    with open(f + '.part', 'w') as h:
        json.dump(d, h)
    os.rename(f + '.part', f)
    return d
for y in map(int, sys.argv[1:] or (2022, 2021, 2020, 2019, 2018)):
    for r in get('%d/races.json?limit=100' % y, 'races_%d' % y)['RaceTable']['Races']:
        n = int(r['round'])
        get('%d/%d/results.json?limit=100' % (y, n), 'results_%d_%02d' % (y, n))
        for what in ('pitstops', 'laps'):
            at = 0
            while True:
                d = get('%d/%d/%s.json?limit=100&offset=%d' % (y, n, what, at), '%s_%d_%02d_%04d' % (what, y, n, at))
                at += int(d['limit'])
                if at >= int(d['total']):
                    break
    print(y, 'done', flush=True)
