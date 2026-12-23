#!/usr/bin/env python3
"""The media folder of a ChronoClash setup: launcher/, loading/ and chronoclash.ico, for installer/build.ps1 -Media.

    python remix/tools/beta_media.py --from <an installation's folder> --out <new folder> [--hashes <file>]
    python remix/tools/beta_media.py --from ... --out ... --since <file> --update <new folder>

The first release writes its --hashes, which are kept: an update only replaces the app folder and may start from any version, so every later
release carries in --update (build.ps1 -MediaUpdate) what changed --since then: the launcher folder whole, and each changed file of loading.

Pictures, sounds and Microsoft's WebView2 libraries are not in the repository; they are read from an installation that has them. Only the
files named here go in, and a missing one stops the build. The page comes from this checkout. The pictures cut from Hearthstone
(juego-*.webp) are never in the repository; those the ChronoClash cards show go into the package (the user's decision, 22/12), and
launcher/ART-NOTICE.txt says whose they are. The others stay out, with the project's own art in their place.
"""
import argparse
import hashlib
import json
import re
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
LAUNCHER = ["Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt",
            "arte-2.webp", "arte-3.webp", "arte-5.webp", "solo-1.webp", "solo-2.webp", "solo-3.webp", "logo-2.webp", "gigante-6.mp4"]
# A picture from the game in the page's table, and the own one that takes its place.
OWN = {"taller": "heroes", "muneco": "knight", "cristal": "goblin", "mapa": "demon", "patron": "fish", "murozond": "demon", "boom": "goblin",
       "tinkmaster": "rat", "cho": "hearth", "biblioteca": "table", "bebidas": "stone"}


ART_NOTICE = """The files juego-*.webp in this folder are card art from Hearthstone, (c) Blizzard Entertainment, Inc.
ChronoClash is an unofficial, free fan project, not affiliated with or endorsed by Blizzard Entertainment.
These pictures are not covered by this project's licences.
"""


def shown_pictures(page):
    """The game pictures the cards of both modes and their backgrounds show, as file names."""
    cards = [card for match in re.finditer(r"cards:(\[\{.*?\}\])\}", page) for card in json.loads(match.group(1))]
    table = json.loads(re.search(r"const PIC=(\{.*?\]\});", page).group(1))
    names = [str(table[card["p"]][1]) for card in cards] + list(json.loads(re.search(r"const ART=(\{.*?\]\});", page).group(1)))
    return sorted({name for name in names if name.startswith("juego-")})


def own_pictures(page, shown):
    """The launcher page with every picture from the game that no ChronoClash card shows replaced by one of the project's."""
    match = re.search(r"const PIC=(\{.*?\]\});", page)
    if not match:
        sys.exit("The page's picture table was not found")
    table = json.loads(match.group(1))
    for key, row in table.items():
        if str(row[1]).startswith("juego-") and row[1] not in shown:
            table[key] = table[OWN[key]]
    page = page[:match.start(1)] + json.dumps(table) + page[match.end(1):]
    if set(re.findall(r'"(juego-[a-z]+)"', page)) != set(shown):
        sys.exit("The page names a picture from the game that is not in the package")
    return page


def hashes(folder):
    return {path.relative_to(folder).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest() for path in sorted(folder.rglob("*")) if path.is_file()}


def changed(before, now):
    """What an update carries: the launcher folder whole if anything in it changed, and the new or different files of loading."""
    launcher = {name: value for name, value in now.items() if name.startswith("launcher/")}
    names = [name for name in now if name.startswith("loading/") and now[name] != before.get(name)]
    if launcher != {name: value for name, value in before.items() if name.startswith("launcher/")}:
        names += launcher
    return sorted(names)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--from", dest="source", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--hashes", type=Path)
    parser.add_argument("--since", type=Path)
    parser.add_argument("--update", type=Path)
    args = parser.parse_args()
    if bool(args.since) != bool(args.update):
        sys.exit("--since and --update go together")
    if args.update and args.update.exists():
        sys.exit("The update folder already exists: " + str(args.update))
    if args.out.exists():
        sys.exit("The media folder already exists: " + str(args.out))
    loading = args.source / "loading"
    page = (REPO / "remix" / "launcher" / "index.html").read_text(encoding="utf-8")
    shown = shown_pictures(page)
    files = ["chronoclash.ico"] + ["launcher/" + name for name in LAUNCHER + [name + ".webp" for name in shown]] + ["loading/" + name for name in ("background.jpg", "logo.png", "bug.tga", "music.wav")]
    for folder, pattern, count in (("chronos", "*.tga", 12), ("companions", "*.tga", 30), ("companions", "*.wav", 30), ("reinforcements", "*.tga", 3)):
        found = sorted(path.name for path in (loading / folder).glob(pattern))
        if len(found) != count:
            sys.exit("loading/%s holds %d %s, expected %d" % (folder, len(found), pattern, count))
        files += ["loading/%s/%s" % (folder, name) for name in found]
    missing = [name for name in files if not (args.source / name).is_file()]
    if missing:
        sys.exit("Missing: " + ", ".join(missing))
    for name in files:
        target = args.out / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(args.source / name, target)
    (args.out / "launcher" / "ART-NOTICE.txt").write_text(ART_NOTICE, encoding="ascii", newline="\r\n")
    (args.out / "launcher" / "index.html").write_text(own_pictures(page, shown), encoding="utf-8", newline="\n")
    (args.out / "launcher" / "install.html").write_text((REPO / "remix" / "launcher" / "install.html").read_text(encoding="utf-8"), encoding="utf-8", newline="\n")
    print("%d files, %.1f MB" % (len(files) + 3, sum(path.stat().st_size for path in args.out.rglob("*") if path.is_file()) / 1e6))
    now = hashes(args.out)
    if args.hashes:
        args.hashes.write_text(json.dumps(now, indent=1) + "\n", encoding="ascii", newline="\n")
    if args.update:
        names = changed(json.loads(args.since.read_text(encoding="ascii")), now)
        args.update.mkdir(parents=True)
        for name in names:
            target = args.update / name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(args.out / name, target)
        print("Update: %d files, %.1f MB" % (len(names), sum((args.out / name).stat().st_size for name in names) / 1e6))


if __name__ == "__main__":
    main()
