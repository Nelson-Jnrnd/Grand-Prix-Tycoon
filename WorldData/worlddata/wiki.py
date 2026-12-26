"""Reads Wikipedia and Wikidata politely, 40 pages per request, and keeps every answer on disk.

Parsing never touches the network: it reads this cache. A page is asked for again only when
`refresh` is set, and it is stored with its revision, so every fact can be traced to its source.
"""
import gzip
import hashlib
import json
import os
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

WIKIPEDIA = "https://en.wikipedia.org/w/api.php"
WIKIDATA = "https://www.wikidata.org/w/api.php"
# Wikimedia gives a higher rate to clients that say who runs them. Set WORLDDATA_USER_AGENT to do so.
USER_AGENT = os.environ.get("WORLDDATA_USER_AGENT", "worlddata-builder/1.0 (motorsport season tables)")


def ask(api, params, pause=2.0, give_up_after=900):
    """One API call. Waits as long as the server asks when it says there are too many requests."""
    params = {**params, "format": "json", "formatversion": "2", "maxlag": "5"}
    body = urllib.parse.urlencode(params).encode()
    started = time.monotonic()
    while True:
        wait = 10
        try:
            request = urllib.request.Request(api, data=body, headers={"User-Agent": USER_AGENT, "Accept-Encoding": "gzip"})
            with urllib.request.urlopen(request, timeout=90) as reply:
                raw = reply.read()
                if reply.headers.get("Content-Encoding") == "gzip":
                    raw = gzip.decompress(raw)
            answer = json.loads(raw)
            code = answer.get("error", {}).get("code")
            if code is None:
                time.sleep(pause)
                return answer
            if code not in ("maxlag", "ratelimited"):
                raise RuntimeError(f"{api}: {answer['error']}")
        except urllib.error.HTTPError as error:
            if error.code not in (429, 500, 502, 503, 504):
                raise
            wait = int(error.headers.get("Retry-After") or 10) + 1
        except (urllib.error.URLError, TimeoutError):
            pass
        if time.monotonic() - started + wait > give_up_after:
            raise RuntimeError(f"{api} still refuses requests after {give_up_after} s; run again later, the cache keeps what is done")
        time.sleep(wait)


class Cache:
    """One small compressed file per page or item."""

    def __init__(self, folder):
        self.folder = Path(folder)

    def _path(self, kind, key):
        return self.folder / kind / (hashlib.sha1(key.encode()).hexdigest()[:20] + ".json.gz")

    def get(self, kind, key):
        path = self._path(kind, key)
        return json.loads(gzip.decompress(path.read_bytes())) if path.exists() else None

    def put(self, kind, key, value):
        path = self._path(kind, key)
        path.parent.mkdir(parents=True, exist_ok=True)
        part = path.with_suffix(".part")
        part.write_bytes(gzip.compress(json.dumps(value, ensure_ascii=False).encode()))
        part.replace(path)


def batches(items, size):
    items = list(items)
    return [items[i:i + size] for i in range(0, len(items), size)]


def _where_titles_lead(query):
    """Title asked for -> title of the page it ends on."""
    steps = {s["from"]: s["to"] for name in ("normalized", "redirects") for s in query.get(name, [])}

    def follow(title):
        for _ in range(5):
            if title not in steps:
                break
            title = steps[title]
        return title
    return follow


def fetch_pages(cache, titles, refresh=False, log=print):
    """Stores the wikitext of each title. A title with no page is stored as missing."""
    todo = [t for t in dict.fromkeys(titles) if refresh or cache.get("page", t) is None]
    for number, group in enumerate(batches(todo, 40), 1):
        base = {"action": "query", "prop": "revisions", "rvprop": "ids|timestamp|content", "rvslots": "main",
                "redirects": "1", "titles": "|".join(group)}
        pages, more, follow = {}, {}, None
        while True:
            answer = ask(WIKIPEDIA, {**base, **more})
            follow = follow or _where_titles_lead(answer["query"])
            for page in answer["query"]["pages"]:
                if "revisions" in page or page.get("missing"):
                    pages[page["title"]] = page
            more = answer.get("continue")
            if not more:
                break
        for title in group:
            page = pages.get(follow(title))
            if page is None or page.get("missing"):
                cache.put("page", title, {"missing": True})
                continue
            revision = page["revisions"][0]
            cache.put("page", title, {"title": page["title"], "pageid": page["pageid"], "revid": revision["revid"],
                                      "timestamp": revision["timestamp"], "text": revision["slots"]["main"]["content"]})
        log(f"pages: {min(number * 40, len(todo))} of {len(todo)}")


CLAIMS = {"P31", "P569", "P27", "P1532", "P21", "P17", "P625"}


def _slim(entity):
    claims = entity.get("claims", {})
    out = {}
    for prop in sorted(CLAIMS & claims.keys()):
        best = [c for c in claims[prop] if c["rank"] == "preferred"] or [c for c in claims[prop] if c["rank"] == "normal"]
        out[prop] = [c["mainsnak"]["datavalue"]["value"] for c in best if "datavalue" in c["mainsnak"]]
    return out


def _follow_redirects(titles):
    """Page title that each link ends on, or None when there is no page or only a list of namesakes."""
    query = ask(WIKIPEDIA, {"action": "query", "prop": "pageprops", "ppprop": "disambiguation", "redirects": "1",
                            "titles": "|".join(titles)})["query"]
    follow = _where_titles_lead(query)
    good = {p["title"] for p in query["pages"] if not p.get("missing") and "disambiguation" not in p.get("pageprops", {})}
    # A redirect to a section is a list of drivers or teams, not a page about this one.
    sections = {r["from"] for r in query.get("redirects", []) if r.get("tofragment")}
    return {t: follow(t) if follow(t) in good and t not in sections else None for t in titles}


def _entities(titles):
    found = ask(WIKIDATA, {"action": "wbgetentities", "sites": "enwiki", "titles": "|".join(titles), "props": "claims|sitelinks",
                           "sitefilter": "enwiki"})["entities"]
    return {e["sitelinks"]["enwiki"]["title"]: {"item": e["id"], "page": e["sitelinks"]["enwiki"]["title"], "claims": _slim(e)}
            for e in found.values() if "enwiki" in e.get("sitelinks", {})}


def fetch_redirects(cache, titles, log=print):
    """Stores where each link leads. One light request for 50 links, enough to join a driver's two names before Wikidata is read."""
    todo = [t for t in dict.fromkeys(titles) if cache.get("subject", t) is None and cache.get("leads", t) is None]
    for number, group in enumerate(batches(todo, 50), 1):
        for title, end in _follow_redirects(group).items():
            cache.put("leads", title, {"page": end})
        log(f"redirects: {min(number * 50, len(todo))} of {len(todo)}")


def fetch_subjects(cache, titles, refresh=False, log=print):
    """Stores, for each link title, its page, its Wikidata item and the facts the builder uses."""
    todo = [t for t in dict.fromkeys(titles) if refresh or cache.get("subject", t) is None]
    log(f"subjects: {len(todo)} to read")
    unknown = []

    def resolve(group):
        ends = _follow_redirects(group)
        found = _entities(sorted({e for e in ends.values() if e})) if any(ends.values()) else {}
        for title, end in ends.items():
            cache.put("subject", title, found.get(end) or {"item": None, "page": end, "claims": {}})

    for number, group in enumerate(batches(todo, 50), 1):
        found = _entities(group)
        for title in group:
            if title in found:
                cache.put("subject", title, found[title])
            else:
                unknown.append(title)
        while len(unknown) >= 50:
            resolve(unknown[:50])
            del unknown[:50]
        log(f"subjects: {min(number * 50, len(todo))} of {len(todo)}")
    if unknown:
        resolve(unknown)


def expand_calls(cache, calls, log=print):
    """Asks Wikipedia what each template call shows. Returns {call: text}."""
    todo = [c for c in dict.fromkeys(calls) if cache.get("call", c) is None]
    for number, group in enumerate(batches(todo, 450), 1):
        answer = ask(WIKIPEDIA, {"action": "expandtemplates", "prop": "wikitext", "text": "\n@@@\n".join(group)})
        for call, shown in zip(group, answer["expandtemplates"]["wikitext"].split("\n@@@\n"), strict=True):
            cache.put("call", call, shown)
        log(f"template calls: {min(number * 450, len(todo))} of {len(todo)}")
    return {c: cache.get("call", c) for c in dict.fromkeys(calls)}
