"""python -m worlddata fetch | build | verify   (run from the WorldData folder)"""
import argparse
import datetime

from . import build, earlier, registry, season, verify, wiki

parser = argparse.ArgumentParser(prog="worlddata", description=__doc__)
parser.add_argument("step", choices=["fetch", "build", "verify"])
parser.add_argument("--series", nargs="*", help="only these ids of series.json")
parser.add_argument("--refresh-year", type=int, nargs="*", default=[], help="read these seasons again although they are in the cache")
parser.add_argument("--cache", default="cache")
parser.add_argument("--out", default="data/worlddata.sqlite")
args = parser.parse_args()
cache = wiki.Cache(args.cache)
say = lambda line: print(line, flush=True)

if args.step == "fetch":
    wanted = list(registry.seasons(args.series))
    wiki.fetch_pages(cache, [t for s, y in wanted for t in registry.titles(s, y)], log=say)
    if args.refresh_year:
        wiki.fetch_pages(cache, [t for s, y in wanted if y in args.refresh_year for t in registry.titles(s, y)], refresh=True, log=say)
    pages = [p for s, y in wanted if (p := registry.find_page(cache, s, y))]
    wiki.expand_calls(cache, [c for p in pages for c in season.data_calls(p["text"])], log=say)
    links = build.link_titles(cache, args.series)
    wiki.fetch_redirects(cache, [t for t in links if earlier.subject(t) is None], log=say)
    wiki.fetch_subjects(cache, links, log=say)
elif args.step == "build":
    print(build.report(build.build(cache, args.out, args.series, this_year=datetime.date.today().year, log=say)))
else:
    print(verify.formula_one(args.out))
