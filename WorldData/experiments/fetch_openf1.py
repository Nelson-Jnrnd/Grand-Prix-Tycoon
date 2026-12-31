"""Downloads OpenF1 race data 2023-2026 once, cached in cache/. One request every 1.6 s, one at a time, generic User-Agent.
OpenF1 data are published under CC BY-NC-SA 4.0: for this test only, never to be copied into the game or its repository."""
import json, os, sys, time, urllib.request, urllib.error
HERE = os.path.dirname(os.path.abspath(__file__))
last = 0.
def get(path, name):
    global last
    f = os.path.join(HERE, 'cache', name + '.json')
    if os.path.exists(f):
        return json.load(open(f))
    for wait in (0, 10, 30, 60, 120):
        time.sleep(wait + max(0, 1.6 - (time.time() - last)))
        last = time.time()
        try:
            r = urllib.request.Request('https://api.openf1.org/v1/' + path, headers={'User-Agent': 'python-research-script'})
            d = json.load(urllib.request.urlopen(r, timeout=60))
            break
        except urllib.error.HTTPError as e:
            if e.code == 404:
                d = []
                break
            print(name, e.code, flush=True)
        except Exception as e:
            print(name, e, flush=True)
    else:
        return None
    with open(f + '.part', 'w') as h:
        json.dump(d, h)
    os.rename(f + '.part', f)
    return d
if __name__ == '__main__':
    for y in (2026, 2025, 2024, 2023):
        for s in get('sessions?year=%d&session_name=Race' % y, 'sessions_%d' % y):
            if s.get('is_cancelled'):
                continue
            for what in ('drivers', 'laps', 'stints', 'race_control', 'overtakes'):
                d = get('%s?session_key=%d' % (what, s['session_key']), '%d_%s' % (s['session_key'], what))
                if not d:
                    print(y, s['location'], what, 'EMPTY' if d == [] else 'FAILED', flush=True)
    print('done', flush=True)
