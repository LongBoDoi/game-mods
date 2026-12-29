"""The Chinese tables of this collection's mods (<Mod>/lang.tsv).

The mods show English, Vietnamese, Simplified Chinese and Traditional Chinese; any other
language shows English. Each mod words its text in code as Lang.T("English", "Tiếng Việt")
(also Lang.F, Lang.Setting, Lang.Both, Lang.BothF, Lang.Part and Lang.Key, whose first argument is the
English, and Lang.En("English"), which only marks an English text kept for later). The Chinese
comes from the mod's lang.tsv: a first row naming each column's language code, then one row per English
text. Cells are in C# escape form (\\n is a line break, \\t a tab, \\\\ a backslash).

A text whose English is not a literal at the call (data tables, arrays) is listed by marking the
lines that hold it:

    // lang-keys
    ... every string literal on these lines is an English text ...
    // lang-keys end

Commands (run with Python 3, -I):
    keys  <Mod>                 every English text the mod's code uses
    sync  [<Mod>...]            add a row for each new text, drop rows no code uses any more
    check [<Mod>...]            report missing cells and parts that don't match the English
    export <Mod> <code> <file>  English<TAB>wording rows of one language, for translating
    import <Mod> <code> <file>  read such rows back into the table

Without a mod, sync and check cover every mod that has a src/Lang.cs.
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CODES = ["en", "zh-CN", "zh-TW"]
NAMES = {"zh-CN": "Simplified Chinese", "zh-TW": "Traditional Chinese"}
CALLS = ("T", "F", "Setting", "Both", "BothF", "Part", "En", "Key")


def mods():
    return sorted(d for d in os.listdir(ROOT) if os.path.isfile(os.path.join(ROOT, d, "src", "Lang.cs")) and d != "TiengViet")


# ---- C# source -----------------------------------------------------------------------------

TOKEN = re.compile(r'''
    (?P<comment>//[^\n]*|/\*.*?\*/)
  | (?P<verbatim>@"(?:[^"]|"")*")
  | (?P<string>"(?:[^"\\\n]|\\.)*")
  | (?P<char>'(?:[^'\\\n]|\\.)+')
  | (?P<word>[A-Za-z_][A-Za-z0-9_]*)
  | (?P<space>\s+)
  | (?P<other>.)
''', re.S | re.X)


def tokens(source):
    """(kind, text, line) for each token; comments are kept for the lang-keys markers."""
    line = 1
    for m in TOKEN.finditer(source):
        kind = m.lastgroup
        if kind != "space":
            yield kind, m.group(), line
        line += m.group().count("\n")


def literal(token_kind, text):
    if token_kind == "verbatim":
        return text[2:-1].replace('""', '"')
    body, out, i = text[1:-1], [], 0
    simple = {"n": "\n", "t": "\t", "r": "\r", "0": "\0", "\\": "\\", '"': '"', "'": "'", "a": "\a", "b": "\b", "f": "\f", "v": "\v"}
    while i < len(body):
        c = body[i]
        if c != "\\":
            out.append(c)
            i += 1
            continue
        n = body[i + 1]
        if n in simple:
            out.append(simple[n])
            i += 2
        elif n == "u":
            out.append(chr(int(body[i + 2:i + 6], 16)))
            i += 6
        elif n == "x":
            m = re.match(r"[0-9a-fA-F]{1,4}", body[i + 2:])
            out.append(chr(int(m.group(), 16)))
            i += 2 + len(m.group())
        else:
            out.append(n)
            i += 2
    return "".join(out)


def keys_in(path):
    """English texts in one file, with their line numbers."""
    source = open(path, encoding="utf-8-sig").read()
    toks = [t for t in tokens(source)]
    found = []
    marked = False
    i = 0
    while i < len(toks):
        kind, text, line = toks[i]
        if kind == "comment":
            words = text.strip("/* \t").strip()
            if words == "lang-keys":
                marked = True
            elif words == "lang-keys end":
                marked = False
            i += 1
            continue
        if marked and kind in ("string", "verbatim"):
            found.append((literal(kind, text), line))
            i += 1
            continue
        # Lang.<call>( literal [+ literal]* , ...
        if (kind == "word" and text == "Lang" and i + 3 < len(toks) and toks[i + 1][1] == "."
                and toks[i + 2][1] in CALLS and toks[i + 3][1] == "("):
            j = i + 4
            parts, ok = [], True
            while j < len(toks):
                k, t, _ = toks[j]
                if k == "comment":
                    j += 1
                    continue
                if k in ("string", "verbatim"):
                    parts.append(literal(k, t))
                elif t == "+":
                    pass
                elif t in (",", ")"):
                    break
                else:
                    ok = False
                    break
                j += 1
            if ok and parts:
                found.append(("".join(parts), line))
            i += 4
            continue
        i += 1
    return found


def mod_keys(mod):
    """English text → first place it is used, in source order."""
    result = {}
    base = os.path.join(ROOT, mod)
    for folder, dirs, files in os.walk(base):
        dirs[:] = sorted(d for d in dirs if d not in ("bin", "obj", "Art", "Bundles", "Previews", "Shaders", "lang"))
        for name in sorted(files):
            if not name.endswith(".cs") or name == "Lang.cs":
                continue
            path = os.path.join(folder, name)
            for text, line in keys_in(path):
                if text.strip() and re.search(r"[A-Za-z]", text):
                    result.setdefault(text, "%s:%d" % (os.path.relpath(path, base), line))
    return result


# ---- The table -----------------------------------------------------------------------------

def escape(text):
    return text.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t").replace("\r", "")


def unescape(text):
    out, i = [], 0
    while i < len(text):
        c = text[i]
        if c == "\\" and i + 1 < len(text):
            n = text[i + 1]
            out.append("\n" if n == "n" else "\t" if n == "t" else n)
            i += 2
        else:
            out.append(c)
            i += 1
    return "".join(out)


def table_path(mod):
    return os.path.join(ROOT, mod, "lang.tsv")


HEADER = [
    "# Chinese for this mod's own text. One row per English text as the code writes it",
    "# (Lang.T(\"English\", \"Vietnamese\")); the Vietnamese stays in the code. Cells are in C# escape",
    "# form: \\n is a line break. Keep {0}-style parts, <tags>, [A]-style buttons and key names as they",
    "# are. An empty cell shows the English. Overcooked2\\tools\\langtable.py sync adds new texts.",
]


def read_table(mod):
    rows = {}
    path = table_path(mod)
    if not os.path.exists(path):
        return rows
    columns = None
    for line in open(path, encoding="utf-8-sig").read().split("\n"):
        line = line.rstrip("\r")
        if not line or line.startswith("#"):
            continue
        cells = line.split("\t")
        if columns is None:
            columns = cells
            continue
        row = {}
        for code, cell in zip(columns, cells):
            if code in CODES and cell:
                row[code] = unescape(cell)
        rows[unescape(cells[0])] = row
    return rows


def write_table(mod, rows, order):
    lines = HEADER + ["\t".join(CODES)]
    for en in order:
        row = rows.get(en, {})
        lines.append("\t".join([escape(en)] + [escape(row.get(c, "")) for c in CODES[1:]]))
    with open(table_path(mod), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


# ---- Checks --------------------------------------------------------------------------------

PART = re.compile(r"\{\d+(?:[,:][^}]*)?\}|<[^>]+>|\[[A-Z]\]")


def parts(text):
    return sorted(PART.findall(text))


def problems(en, code, text):
    found = []
    if parts(en) != parts(text):
        found.append("parts %s, English has %s" % (parts(text), parts(en)))
    if text.count("\n") > en.count("\n") + 1:
        found.append("%d line breaks, English has %d" % (text.count("\n"), en.count("\n")))
    if text != text.strip() and en == en.strip():
        found.append("spaces at the ends")
    if en.startswith(" ") != text.startswith(" ") or en.endswith(" ") != text.endswith(" "):
        found.append("spaces at the ends differ from the English")
    return found


def cmd_keys(mod):
    for text, where in mod_keys(mod).items():
        print("%s\t%s" % (where, escape(text)))


def cmd_sync(names):
    for mod in names:
        keys = mod_keys(mod)
        rows = read_table(mod)
        added = [k for k in keys if k not in rows]
        dropped = [k for k in rows if k not in keys]
        write_table(mod, rows, list(keys))
        print("%s: %d texts, %d new, %d no longer used%s" % (
            mod, len(keys), len(added), len(dropped),
            "" if not dropped else ": " + "; ".join(escape(d)[:60] for d in dropped[:10])))


def cmd_check(names):
    bad = 0
    for mod in names:
        keys = mod_keys(mod)
        rows = read_table(mod)
        missing = {c: 0 for c in CODES[1:]}
        for en in keys:
            row = rows.get(en)
            if row is None:
                print("%s: no row for %s (%s)" % (mod, escape(en)[:80], keys[en]))
                bad += 1
                continue
            for code in CODES[1:]:
                text = row.get(code)
                if not text:
                    missing[code] += 1
                    continue
                for p in problems(en, code, text):
                    print("%s %s: %s: %s" % (mod, code, escape(en)[:60], p))
                    bad += 1
        stale = [k for k in rows if k not in keys]
        for en in stale:
            print("%s: row no code uses: %s" % (mod, escape(en)[:80]))
        empty = ", ".join("%s %d" % (c, n) for c, n in missing.items() if n)
        bad += sum(missing.values()) + len(stale)
        print("%s: %d texts%s" % (mod, len(keys), "; untranslated: " + empty if empty else ", all translated"))
    return 1 if bad else 0


def cmd_export(mod, code, path):
    keys = mod_keys(mod)
    rows = read_table(mod)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# %s, %s (%s). English<TAB>%s; fill the second column.\n" % (mod, NAMES[code], code, NAMES[code]))
        for en in keys:
            f.write("%s\t%s\n" % (escape(en), escape(rows.get(en, {}).get(code, ""))))


def cmd_import(mod, code, path):
    keys = mod_keys(mod)
    rows = read_table(mod)
    count, unknown = 0, 0
    for line in open(path, encoding="utf-8-sig").read().split("\n"):
        line = line.rstrip("\r")
        if not line or line.startswith("#"):
            continue
        cells = line.split("\t")
        if len(cells) < 2:
            continue
        en, text = unescape(cells[0]), unescape(cells[1])
        if en not in keys:
            unknown += 1
            print("not a text of %s: %s" % (mod, cells[0][:80]))
            continue
        if text:
            rows.setdefault(en, {})[code] = text
            count += 1
    write_table(mod, rows, list(keys))
    print("%s %s: %d imported, %d unknown" % (mod, code, count, unknown))


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    command, rest = argv[1], argv[2:]
    if command == "keys":
        cmd_keys(rest[0])
    elif command == "sync":
        cmd_sync(rest or mods())
    elif command == "check":
        return cmd_check(rest or mods())
    elif command == "export":
        cmd_export(rest[0], rest[1], rest[2])
    elif command == "import":
        cmd_import(rest[0], rest[1], rest[2])
    else:
        print(__doc__)
        return 2
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv))
