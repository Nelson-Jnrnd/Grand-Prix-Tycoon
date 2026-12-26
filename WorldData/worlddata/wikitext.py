"""Just enough wikitext to read tables: templates, links, headings, and cells that span rows or columns."""
import html
import re
from collections import Counter
from dataclasses import dataclass, field

unknown_templates = Counter()

_KEEP_FIRST = {"nowrap", "nobr", "tooltip", "abbr", "small", "smaller", "big", "center", "nobold", "sup", "sub", "resize", "longitem",
               "nowr", "abbrlink", "hover title", "bold", "strong", "color", "font color", "midsize", "no wrap", "nwr", "abbreviation"}
_DROP = {"efn", "refn", "sfn", "ref", "flagicon", "flagdeco", "flagicon image", "cite web", "cite news", "citation needed", "cn", "efn-ua",
         "efn-lr", "flagg", "failed verification", "flnote", "clear", "tire", "motorsport class", "anchor", "ref label", "note", "rp", "webarchive", "dead link", "sfnp", "#tag:ref",
         "increase", "decrease", "steady", "color box", "legend", "sfnm", "notelist", "r", "cref", "cref2", "fn", "ubl start", "flag icon",
         "refend", "refbegin", "cbignore", "hs", "hidden sort key", "ref.", "ref+", "efn-la", "dn", "disambiguation needed"}
_LAST = {"color", "font color", "resize"}
_FLAGS = {"flagicon", "flag", "flagcountry", "flagdeco", "flagathlete", "flagu", "flag icon", "flagg"}


@dataclass
class Link:
    target: str
    text: str


@dataclass
class Cell:
    raw: str = ""
    header: bool = False
    rowspan: int = 1
    colspan: int = 1
    attrs: str = ""

    @property
    def text(self):
        return plain(self.raw)

    @property
    def parts(self):
        """The cell cut at its line breaks."""
        return [Cell(p, self.header) for p in re.split(r"<br\s*/?\s*>|\n(?=\s*[*{\[])|\{\{(?:nobreak|break|br|crlf)\}\}", self.raw, flags=re.I) if plain(p)]

    @property
    def links(self):
        return links(self.raw)

    @property
    def flag(self):
        for name, args in templates(self.raw):
            if name == "flagg":                       # {{flagg|which parts to show|country}}
                args = args[1:]
            if name in _FLAGS and args:
                return args[0].strip() or None
        return None


@dataclass
class Table:
    heading: str
    rows: list = field(default_factory=list)      # rows of Cell, spans already filled in
    path: tuple = ()


def strip_notes(text):
    text = re.sub(r"<!--.*?-->", "", text, flags=re.S)
    text = re.sub(r"<ref\b[^>/]*/\s*>", "", text, flags=re.I)
    text = re.sub(r"<ref\b[^>]*?(?<!/)>.*?</ref\s*>", "", text, flags=re.S | re.I)
    return re.sub(r"</?(?:nowiki|onlyinclude|includeonly|noinclude|section)\b[^>]*>", "", text, flags=re.I)


def _close(text, start, opening, closing):
    """Index just after the mark that closes the one at `start`, or -1."""
    depth, i = 0, start
    while i < len(text):
        if text.startswith(opening, i):
            depth += 1
            i += len(opening)
        elif text.startswith(closing, i):
            depth -= 1
            i += len(closing)
            if depth == 0:
                return i
        else:
            i += 1
    return -1


def _cut(text, mark):
    """Splits at `mark`, except inside links and templates."""
    out, depth, last, i = [], 0, 0, 0
    while i < len(text):
        two = text[i:i + 2]
        if two in ("{{", "[["):
            depth += 1
            i += 2
        elif two in ("}}", "]]"):
            depth = max(0, depth - 1)
            i += 2
        elif depth == 0 and text.startswith(mark, i):
            out.append(text[last:i])
            i += len(mark)
            last = i
        else:
            i += 1
    out.append(text[last:])
    return out


def _named(arg):
    return re.match(r"\s*([\w \-]+?)\s*=(?!=)", arg)


def _open_template(inside):
    name, *args = _cut(inside, "|")
    positional, numbered = [], {}
    for arg in args:
        named = _named(arg)
        if not named:
            positional.append(arg)
        elif named.group(1).isdigit():
            numbered[int(named.group(1))] = arg[named.end():]
    for place in sorted(numbered):                    # {{tooltip|2=why|1}} names its second argument first
        if place <= len(positional):
            positional[place - 1] = numbered[place]
        else:
            positional.append(numbered[place])
    return re.sub(r"[_\s]+", " ", name).strip().lower(), positional


def templates(text):
    """(name, positional arguments) of every template, inner ones too."""
    found, i = [], 0
    while (i := text.find("{{", i)) >= 0:
        end = _close(text, i, "{{", "}}")
        if end < 0:
            break
        found.append(_open_template(text[i + 2:end - 2]))
        i += 2
    return found


def expand(text):
    """Replaces templates by what a reader would see."""
    while (i := text.find("{{")) >= 0:
        end = _close(text, i, "{{", "}}")
        if end < 0:
            text = text[:i] + text[i + 2:]
            continue
        name, args = _open_template(text[i + 2:end - 2])
        shown = ""
        if name in ("sortname",) and len(args) >= 2:
            full = f"{args[0].strip()} {args[1].strip()}"
            shown = f"[[{args[2].strip() if len(args) > 2 and args[2].strip() else full}|{full}]]"
        elif name in ("ill", "interlanguage link", "interlanguage link multi", "link-interwiki") and args:
            shown = f"[[{args[0]}]]"
        elif name in ("f1 race position", "f1 race position2") and args:
            shown = args[0]
        elif name in ("dagger", "†"):
            shown = "†"
        elif name in ("sort", "sorttext") and args:
            shown = args[-1]
        elif name in ("dts", "start date", "date table sorting"):
            shown = " ".join(a.strip() for a in args)
        elif name in ("ubl", "unbulleted list", "plainlist", "plain list", "hlist"):
            shown = "<br>".join(args)
        elif name in _KEEP_FIRST and args:
            shown = args[-1] if name in _LAST else args[0]
        elif name in ("flag", "flagcountry", "flagu", "ndash", "snd", "spaced ndash", "–"):
            shown = "–" if "–" in name or "nd" in name else ""
        elif name in ("ref label", "sup") or name in _DROP or name.startswith(("cite", "efn", "sfn", "#tag", "defaultsort")):
            shown = ""
        elif name == "n/a":
            shown = ""
        elif name.endswith("legend") or " legend " in name:
            shown = ""
        elif name == "!":
            shown = "|"
        elif re.fullmatch(r"\d{4} .*|f1 gp|grand prix.*", name):
            shown = ""
        else:
            unknown_templates[name] += 1
        text = text[:i] + shown + text[end:]
    return text


def links(text):
    out = []
    for m in re.finditer(r"\[\[([^\[\]|]+)(?:\|([^\[\]]*))?\]\]", expand(text)):
        target = m.group(1).split("#")[0].replace("_", " ").strip().lstrip(":")
        if target and not re.match(r"(?:file|image|category|media)\s*:", target, re.I):
            out.append(Link(target[0].upper() + target[1:], plain((m.group(2) or m.group(1)))))
    return out


def plain(text):
    text = expand(strip_notes(text))
    text = re.sub(r"\[\[(?:file|image)\s*:[^\]]*\]\]", "", text, flags=re.I)
    text = re.sub(r"\[\[(?:[^\[\]|]+\|)?([^\[\]]*)\]\]", r"\1", text)
    text = re.sub(r"\[https?:\S+\s*([^\]]*)\]", r"\1", text)
    text = re.sub(r"<br\s*/?\s*>", " ", text, flags=re.I)
    text = re.sub(r"<[^>]+>", "", text).replace("'''", "").replace("''", "")
    return re.sub(r"\s+", " ", html.unescape(text).replace("\u200b", "")).strip()


def _span(attrs, name):
    m = re.search(name + r"\s*=\s*[\"']?\s*(\d+)", attrs, re.I)
    return max(1, min(200, int(m.group(1)))) if m else 1


def _cells(line, header):
    pieces = [(header, p) for p in _cut(line, "||")]
    if header:
        pieces = [(True, q) for _, p in pieces for q in _cut(p, "!!")]
    for is_header, piece in pieces:
        halves = _cut(piece, "|")
        attrs = halves[0] if len(halves) > 1 and "[[" not in halves[0] else ""
        body = "|".join(halves[1:]) if attrs or (len(halves) > 1 and not halves[0].strip()) else piece
        yield Cell(body.strip(), is_header, _span(attrs, "rowspan"), _span(attrs, "colspan"), attrs)


def _fill(rows):
    """Copies spanning cells into every place they cover."""
    grid, hanging = [], {}
    for row in rows:
        line, column, waiting = [], 0, iter(row)
        cell = next(waiting, None)
        while cell is not None or any(c >= column for c in hanging):
            if column in hanging:
                left, held = hanging.pop(column)
                line.append(held)
                if left > 1:
                    hanging[column] = (left - 1, held)
                column += 1
            elif cell is not None:
                for _ in range(cell.colspan):
                    if column in hanging:
                        break
                    line.append(cell)
                    if cell.rowspan > 1:
                        hanging[column] = (cell.rowspan - 1, cell)
                    column += 1
                cell = next(waiting, None)
            else:
                line.append(Cell())
                column += 1
        grid.append(line)
    return grid


def _table(body):
    rows, row, depth_text = [], [], []

    def flush():
        if depth_text:
            line = "\n".join(depth_text)
            row.extend(_cells(line[1:], line[0] == "!"))
            depth_text.clear()
    # Lines inside an open template or link belong to the cell that opened it.
    depth, first = 0, True
    for line in body.split("\n"):
        if first:
            first = False           # the attributes of the table itself
            continue
        bare = line.strip()
        if depth == 0 and bare.startswith(("|-", "|+", "|}")):
            flush()
            if row:
                rows.append(row)
                row = []
            if bare.startswith("|+"):
                depth_text.clear()
        elif depth == 0 and bare[:1] in ("|", "!"):
            flush()
            depth_text.append(bare)
        elif depth_text:
            depth_text.append(line)
        depth = max(0, depth + len(re.findall(r"\{\{|\[\[", line)) - len(re.findall(r"\}\}|\]\]", line)))
    flush()
    if row:
        rows.append(row)
    return _fill(rows)


def tables(text):
    """Every table with the heading above it. A table inside a table comes out on its own."""
    text = strip_notes(text)
    heads = [(m.start(), len(m.group(1)), plain(m.group(2))) for m in re.finditer(r"^(={2,6})\s*(.*?)\s*\1\s*$", text, re.M)]

    def path_at(position):
        path = {}
        for start, level, title in heads:
            if start > position:
                break
            path = {k: v for k, v in path.items() if k < level}
            path[level] = title
        return tuple(path.values())

    out = []
    stack = []
    for m in re.finditer(r"^[ \t:*]*(\{\|)|^[ \t]*(\|\})(?!\})|^={2,6}[^=].*=\s*$", text, re.M):
        if not m.group(1) and not m.group(2):      # a heading ends a table that nobody closed
            for start, _ in stack[-1:]:
                path = path_at(start)
                out.append((start, Table(path[-1] if path else "", _table(text[start:m.start()]), path)))
            stack.clear()
        elif m.group(1):
            stack.append([m.start(1), []])
        elif stack:
            start, inner = stack.pop()
            end = m.end(2)
            body = text[start:end]
            for a, b, shown in reversed(inner):
                body = body[:a - start] + shown + body[b - start:]
            rows, path = _table(body), path_at(start)
            if stack:
                # A tiny table is how some editors set a flag beside a team name: its words belong to the cell around it.
                tiny = len(rows) <= 2 and all(len(r) <= 3 for r in rows)
                stack[-1][1].append((start, end, " ".join(c.raw.replace("\n", " ") for r in rows for c in r) if tiny else ""))
            out.append((start, Table(path[-1] if path else "", rows, path)))
    return [t for _, t in sorted(out, key=lambda pair: pair[0])]
