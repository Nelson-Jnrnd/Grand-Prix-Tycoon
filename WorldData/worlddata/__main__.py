"""python -m worlddata fetch | build | audit | export | verify   (run from the WorldData folder)"""
import argparse
import datetime
from pathlib import Path

from . import audit, build, careers, dumps, earlier, export, registry, season, verify, wiki

parser = argparse.ArgumentParser(prog="worlddata", description=__doc__)
parser.add_argument("step", choices=["fetch", "build", "audit", "export", "verify"])
parser.add_argument("--series", nargs="*", help="only these ids of series.json")
parser.add_argument("--refresh-year", type=int, nargs="*", default=[], help="read these seasons again although they are in the cache")
parser.add_argument("--careers", action="store_true", help="fetch: also read the page of every driver, which verify compares with the database")
parser.add_argument("--dump", action="store_true", help="fetch: read the pages from the monthly dump, without the speed limit of the site, and nothing else")
parser.add_argument("--cache", default="cache")
parser.add_argument("--out", default="data/worlddata.sqlite")
args = parser.parse_args()
cache = wiki.Cache(args.cache)
say = lambda line: print(line, flush=True)

if args.step == "fetch" and args.dump:
    wanted = list(registry.seasons(args.series))
    main = [c if isinstance(c, str) else c[0] for s in registry.load() if (c := s.get("champions")) and (args.series is None or s["id"] in args.series)]
    dumps.fetch(cache, [t for s, y in wanted for t in registry.titles(s, y)] + main + (careers.pages(args.out) if args.careers else []), log=say)
elif args.step == "fetch":
    wanted = list(registry.seasons(args.series))
    wiki.fetch_pages(cache, [t for s, y in wanted for t in registry.titles(s, y)], log=say)
    if args.refresh_year:
        wiki.fetch_pages(cache, [t for s, y in wanted if y in args.refresh_year for t in registry.titles(s, y)], refresh=True, log=say)
    pages = [p for s, y in wanted if (p := registry.find_page(cache, s, y))]
    wiki.expand_calls(cache, [c for p in pages for c in season.data_calls(p["text"])], log=say)
    links = build.link_titles(cache, args.series)
    wiki.fetch_redirects(cache, [t for t in links if earlier.subject(t) is None], log=say)
    wiki.fetch_subjects(cache, links, log=say)
    if args.careers:
        wiki.fetch_pages(cache, careers.pages(args.out), log=say)
elif args.step == "build":
    print(build.report(build.build(cache, args.out, args.series, this_year=datetime.date.today().year, log=say)))
elif args.step == "audit":
    text = audit.run(args.out, cache)
    Path(args.out).with_name("AUDIT.md").write_text(text, encoding="utf-8")
    print(text)
elif args.step == "export":
    print(export.run(args.out, "explorer/data"))
else:
    print(verify.formula_one(args.out))
    print(careers.report(args.out, cache))
