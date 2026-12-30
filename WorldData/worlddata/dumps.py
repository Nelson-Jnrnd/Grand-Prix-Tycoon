"""Reads pages out of the monthly dump of English Wikipedia, which has no speed limit, where the site itself slows down a reader of thousands of pages.
The dump is one file of small compressed blocks: an index gives the block of each page, and only those blocks are downloaded."""
import bz2
import html
import re
import time
import urllib.request
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

URL = "https://dumps.wikimedia.org/enwiki/latest/enwiki-latest-pages-articles-multistream"
REDIRECT = re.compile(r"\s*#\s*redirect\s*:?\s*\[\[\s*:?([^\]|#]*)", re.I)


def _open(url, start=None):
    headers = {"User-Agent": "worlddata/1.0"} | ({"Range": f"bytes={start}-{start + 4_000_000}"} if start is not None else {})
    return urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=60)


def _index(folder):
    path = Path(folder) / "dump-index.txt.bz2"
    if not path.exists():
        part = path.with_suffix(".part")
        with _open(URL + "-index.txt.bz2") as source, open(part, "wb") as target:
            while block := source.read(1 << 20):
                target.write(block)
        part.rename(path)
    return path


def _title(text):
    text = text.replace("_", " ").strip()
    return text[:1].upper() + text[1:]


def _where(index, titles):
    """Title -> start of its block. One pass over seven million lines, about a minute."""
    out = {}
    with bz2.open(index, "rt", encoding="utf-8", errors="replace") as lines:
        for line in lines:
            start, _, title = line.rstrip("\n").split(":", 2)
            title = html.unescape(title)
            if title in titles:
                out[title] = int(start)
    return out


def _block(start):
    for wait in (3, 6, 12, 24, None):
        try:
            with _open(URL + ".xml.bz2", start) as source:
                reader = bz2.BZ2Decompressor()
                text = reader.decompress(source.read()).decode("utf-8", "replace")
            if reader.eof:
                return text
        except OSError:
            if wait is None:
                raise
        time.sleep(wait or 0)
    raise OSError(f"the block at {start} is cut short")


def pages_of(block, titles):
    """Title -> page, for the pages of a block that are wanted."""
    out = {}
    for page in block.split("<page>")[1:]:
        title = html.unescape(re.search("<title>(.*?)</title>", page)[1])
        if title in titles:
            text = re.search(r"<text[^>]*?(?:/>|>(.*?)</text>)", page, re.S)
            out[title] = {"title": title, "pageid": int(re.search(r"<id>(\d+)", page)[1]), "revid": int(re.search(r"<revision>\s*<id>(\d+)", page)[1]),
                          "timestamp": re.search("<timestamp>(.*?)<", page)[1], "text": html.unescape(text and text[1] or "")}
    return out


def leads(page):
    found = REDIRECT.match(page["text"])
    return _title(found[1]) if found else None


def fetch(cache, titles, log=print):
    """Puts the pages that the cache does not have into it, redirects followed."""
    todo = [t for t in dict.fromkeys(titles) if cache.get("page", t) is None]
    if not todo:
        return
    index, got, want = _index(cache.folder), {}, {_title(t) for t in todo}
    for _ in range(4):
        blocks = defaultdict(set)
        for title, start in _where(index, want).items():
            blocks[start].add(title)
        with ThreadPoolExecutor(3) as readers:
            for block in readers.map(_block, blocks):
                got.update(pages_of(block, want))
        want = {leads(p) for p in got.values()} - {None} - set(got)
        if not want or not blocks:
            break
    for title in todo:
        page = got.get(_title(title))
        for _ in range(4):
            page = got.get(leads(page)) if page and leads(page) else page
        cache.put("page", title, page if page and not leads(page) else {"missing": True})
    log(f"dump: {len(todo)} pages asked, {sum(not cache.get('page', t).get('missing') for t in todo)} found")
