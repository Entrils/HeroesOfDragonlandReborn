"""Collect English source strings and preserve existing translations."""
import argparse
import json
import re
import string
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "Assets/Art/UI/Resources/Dragonland/Localization.txt"
HEADER = "en\tru\tde\tfr\tzh-Hans\tit\tko"
ENTRY = re.compile(r'\bL\.(?:Tr|Source|Format|Label)\(\s*("(?:[^"\\]|\\.)*")')


def placeholders(value):
    return {field for _, field, _, _ in string.Formatter().parse(value) if field is not None}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="check for missing rows without writing")
    parser.add_argument("--pending", action="store_true", help="print English strings with at least one empty translation")
    args = parser.parse_args()
    original = TABLE.read_text(encoding="utf-8") if TABLE.exists() else HEADER + "\n"
    lines = original.splitlines()
    if lines[0] != HEADER:
        raise SystemExit("Unexpected localization column order.")
    rows = {}
    for number, line in enumerate(lines[1:], 2):
        fields = line.split("\t")
        if len(fields) != 7 or not fields[0] or fields[0] in rows:
            raise SystemExit(f"Invalid or duplicate localization entry at line {number}.")
        if any(placeholders(value) != placeholders(fields[0]) for value in fields[1:] if value):
            raise SystemExit(f"Placeholders do not match at line {number}: {fields[0]}")
        rows[fields[0]] = fields
    for path in (ROOT / "Assets/Game").rglob("*.cs"):
        if path.stem.endswith("Probe") or "Editor" in path.relative_to(ROOT).parts:
            continue
        for match in ENTRY.finditer(path.read_text(encoding="utf-8-sig")):
            key = json.loads(match[1]).replace("\n", r"\n")
            if "\t" in key or "\r" in key:
                raise SystemExit(f"Unsupported catalog separator in {path}: {key!r}")
            rows.setdefault(key, [key] + [""] * 6)
    result = HEADER + "\n" + "".join("\t".join(rows[key]) + "\n" for key in sorted(rows))
    if args.pending:
        print("\n".join(key for key in sorted(rows) if not all(rows[key])))
    if args.check and original != result:
        raise SystemExit("Localization catalog is out of sync. Run python Tools/sync_localization.py.")
    if not args.check and original != result:
        TABLE.write_text(result, encoding="utf-8")


if __name__ == "__main__":
    main()
