"""Lossless Lexis FREE CSV exchange for Ashen Crypt's German-keyed offline tables.

No translation API, Unity dependency or network access. The Core's canonical German
text is not modified. Reviewed English rows can be imported without discarding existing
entries or comments. Lexis remains an optional editor authoring tool.
"""
import argparse
import csv
import hashlib
import json
import os
import re
import tempfile
from pathlib import Path

FIELDS = ["Key", "en", "de", "Comment"]
PLACEHOLDER = re.compile(r"\{\d+(?:,-?\d+)?(?::[^{}]+)?\}")
RICH = re.compile(r"</?(?:b|size|color|i)\b[^>]*>")


def key(german):
    return "ashen.text." + hashlib.sha256(german.encode("utf-8")).hexdigest()[:20]


def decode(value):
    return value.replace(r"\n", "\n")


def encode(value):
    if "\t" in value or "\r" in value:
        raise ValueError("Tab or carriage return cannot be represented in UiText")
    if r"\n" in value:
        raise ValueError("Literal backslash-n is ambiguous in UiText")
    return value.replace("\n", r"\n")


def read_table(text):
    known = {}
    for number, raw in enumerate(text.split("\n"), 1):
        line = raw.rstrip("\r")
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 2 or not all(parts):
            raise ValueError("Invalid UiText line " + str(number))
        german, english = map(decode, parts)
        if german in known:
            raise ValueError("Duplicate UiText key: " + german)
        known[german] = english
    return known


def export_rows(table, candidates=()):
    rows = {g: {"Key": key(g), "en": e, "de": g, "Comment": "Current UiText entry"} for g, e in table.items()}
    for item in candidates:
        german = item["de"]
        validate_german(german)
        row = rows.setdefault(german, {"Key": key(german), "en": "", "de": german, "Comment": ""})
        if item.get("sources"):
            row["Comment"] = "; ".join(f"{p}:{n}" for p, n in item["sources"])
        elif item.get("field"):
            row["Comment"] = f'{item["field"]} {item["index"]}'
    return list(rows.values())


def format_references(text):
    """Match actual composite-format fields and skip escaped literal braces."""
    refs = []
    i = 0
    while i < len(text):
        if text[i:i+2] in ("{{", "}}"):
            i += 2
            continue
        if text[i] == "{":
            match = PLACEHOLDER.match(text, i)
            if match is None:
                raise ValueError("Malformed format field: " + text[i:])
            refs.append(match.group())
            i = match.end()
            continue
        if text[i] == "}":
            raise ValueError("Unescaped closing format brace: " + text)
        i += 1
    return sorted(refs)


def validate_german(german):
    if not german.strip() or german.startswith("#"):
        raise ValueError("Empty German key or comment prefix")
    encode(german)


def verify_pair(german, english):
    validate_german(german)
    if not english.strip():
        raise ValueError("Empty translation pair")
    encode(german)
    encode(english)
    if format_references(german) != format_references(english):
        raise ValueError("Format placeholders changed: " + german)
    if RICH.findall(german) != RICH.findall(english):
        raise ValueError("Rich text tags changed: " + german)
    breaks = lambda text: text.count("\n") - text.count("-\n")
    if breaks(german) != breaks(english):
        raise ValueError("Line break count changed: " + german)


def merge_csv(original, rows):
    known = read_table(original)
    checked = {}
    for row in rows:
        german, english, stable = row["de"], row["en"], row["Key"]
        validate_german(german)
        if stable != key(german):
            raise ValueError("German key changed or wrong stable ID: " + stable)
        if german in checked:
            raise ValueError("Duplicate stable CSV key: " + stable)
        checked[german] = english
        if english:
            verify_pair(german, english)
    # Blank means not translated yet, never erase a working value.
    result = []
    written = set()
    for raw in original.removesuffix("\n").split("\n") if original else []:
        line = raw.rstrip("\r")
        if line.startswith("#") or not line:
            result.append(line)
            continue
        old_de, old_en = map(decode, line.split("\t", 1))
        value = checked.get(old_de) or old_en
        result.append(encode(old_de) + "\t" + encode(value))
        written.add(old_de)
    additions = [(g, e) for g, e in checked.items() if e and g not in written]
    if additions:
        result += ["", "# Reviewed translations imported from Lexis CSV"]
        result += [encode(g) + "\t" + encode(e) for g, e in additions]
    return "\n".join(result) + "\n"


def publish_text(path, write, newline):
    """Publish only a complete file, exclusively, without replacing an existing target."""
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", newline=newline,
                                     dir=path.parent, delete=False) as stream:
        temporary = Path(stream.name)
        try:
            write(stream)
            stream.flush()
            os.fsync(stream.fileno())
            stream.close()
            os.link(temporary, path)
        finally:
            temporary.unlink(missing_ok=True)


def read_csv_rows(stream):
    reader = csv.DictReader(stream)
    names = reader.fieldnames or []
    if len(names) != len(FIELDS) or set(names) != set(FIELDS):
        raise ValueError("Expected unique Lexis Key,en,de,Comment columns")
    rows = list(reader)
    if any(None in row or any(value is None for value in row.values()) for row in rows):
        raise ValueError("CSV row has the wrong number of columns")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    exp = sub.add_parser("export")
    exp.add_argument("table", type=Path)
    exp.add_argument("csv", type=Path)
    exp.add_argument("--inventory", type=Path)
    imp = sub.add_parser("import")
    imp.add_argument("table", type=Path)
    imp.add_argument("csv", type=Path)
    imp.add_argument("output", type=Path, help="Reviewed candidate output, not the original table")
    args = parser.parse_args()
    original = args.table.read_text(encoding="utf-8")
    if args.action == "export":
        candidates = json.loads(args.inventory.read_text(encoding="utf-8")) if args.inventory else []
        rows = export_rows(read_table(original), candidates)
        def write_csv(stream):
            writer = csv.DictWriter(stream, fieldnames=FIELDS)
            writer.writeheader()
            writer.writerows(rows)
        publish_text(args.csv, write_csv, "")
    else:
        with args.csv.open(encoding="utf-8-sig", newline="") as stream:
            result = merge_csv(original, read_csv_rows(stream))
        read_table(result)
        publish_text(args.output, lambda stream: stream.write(result), "\n")


if __name__ == "__main__":
    main()
