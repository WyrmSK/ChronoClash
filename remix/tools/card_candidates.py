"""Candidatas para el pool del remix: cartas coleccionables que el motor juega completas, de Standard (con Core) y de Wild.

Filtro técnico (lo que no pasa, no entra nunca):
  - el motor la tiene implementada (`Implemented`) y sin marca `// TODO [id]` en su script;
  - el cliente 37.0 no le cambió el efecto (drift `script`/`rework`/`absent` afuera, salvo `ENGINE_37`: el motor ya las
    juega como 37.0);
  - Wild: nada de skins de héroe (de Uldum y Dragons entra lo que el motor ya juega);
  - una carta Wild con el mismo nombre que una de Standard (reimpresión en Core) se descarta: queda la de Standard.

La curación por "juice" se hace después, sobre estas listas (remix/pool/).

Entrada: el `cards.tsv` que vuelca la auditoría Wild (WildAudit, una fila por carta del motor) y, del repo, los facts
(costo/ataque/vida/raza), el drift de 37.0 y los scripts de cartas del motor.

Uso (desde la raíz del repo):
    python remix/tools/card_candidates.py [--cards <cards.tsv>] [--out remix/pool/candidates]
"""
import argparse
import collections
import csv
import json
import os
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parents[2]
DEFAULT_TSV = ROOT.parent / "SoloStone-Wild-audit" / "cards.tsv"
CLASSES = ["DEATHKNIGHT", "DEMONHUNTER", "DRUID", "HUNTER", "MAGE", "PALADIN", "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR"]
EXCLUDED_SETS = {"HERO_SKINS", "1646", "1810", "LEGACY"}
TYPES = {"MINION", "SPELL", "WEAPON", "HERO", "LOCATION"}
COST, ATK, HEALTH, RACE = 48, 47, 45, 200
# Drift `script` rows whose engine script already plays the 37.0 card: the card file keeps the 38377 row (so the drift
# allowlist keeps them), but the engine sets the 37.0 text and quest total after load (UngoroCardsGen.cs, Quest37; proofs in
# tests/engine-proof/Sets/UNGORO/UngoroQuestsProof.cs). Likewise five Rogue "Thief" cards and Shade of Naxxramas (stats, race
# and effect set after load, the text left as the card file has it; tests/engine-proof/ThiefCards37Proof.cs). Their atk/hp/race below come from the card file's
# 38377 row (OG_330 shows 2/2 with no race, FP1_005 no race), and their text from cards.tsv as WildAudit last dumped it.
ENGINE_37 = {"UNG_028", "UNG_067", "UNG_116", "UNG_940", "UNG_942", "UNG_954",
             "AT_033", "CFM_781", "FP1_005", "KAR_069", "OG_330", "UNG_061",
             # Programmed by the Remix modules from the 37.0 facts text.
             "DRG_089", "DRG_255",
             "BOT_042", "BOT_237", "BOT_299", "BOT_444", "BOT_558", "BOT_566", "BOT_568",
             "DRG_066", "DRG_073", "DRG_254", "DRG_310", "ULD_155", "ULD_167", "ULD_236", "ULD_309", "ULD_708"}
# Cards of an excluded set that the Remix modules program one by one.
ALLOWED = {"TOY_100", "TOY_101", "TOY_102", "TOY_103", "TTN_908",
           # Death Knight cards that only the old Core set holds (1810).
           "RLK_034", "RLK_039", "RLK_071", "RLK_077", "RLK_705", "RLK_752"}
RACES = {11: "Undead", 14: "Murloc", 15: "Demon", 17: "Mech", 18: "Elemental", 20: "Beast", 21: "Totem", 23: "Pirate",
         24: "Dragon", 26: "All", 43: "Quilboar", 88: "Naga", 92: "Naga"}


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--cards", default=str(DEFAULT_TSV))
    parser.add_argument("--out", default=str(ROOT / "remix" / "pool" / "candidates"))
    parser.add_argument("--only", default="", help="write only these classes (comma-separated), leaving the other files as they are")
    args = parser.parse_args()

    rows = list(csv.DictReader(open(args.cards, encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE))

    todo = set()
    for f in (ROOT / "engine/SabberStoneCore/src/CardSets").rglob("*.cs"):
        todo |= set(re.findall(r"// TODO \[([A-Za-z0-9_]+)\]", f.read_text(encoding="utf-8", errors="replace")))
    client_ids = set()
    for f in (ROOT / "engine/SabberStoneCore/src/CardSets/Client").rglob("*.cs"):
        client_ids |= set(re.findall(r'"([A-Z][A-Za-z0-9_]+)"', f.read_text(encoding="utf-8", errors="replace")))
    todo -= client_ids
    drift = json.load(open(ROOT / "facts/drift/violet-hold-2026-09.json", encoding="utf-8"))
    drifted = {a["id"] for a in drift["allowlist"] if a["class"] in ("script", "rework", "absent")}
    drifted -= ENGINE_37

    facts = json.load(open(ROOT / "facts/violet-hold-2026-09.json", encoding="utf-8"))
    tags = {}
    for row in facts["cards"] + facts["overlay"]["cards"]:
        tags.setdefault(row["id"], dict((t, v) for t, v in row.get("tags", [])))

    def ok(r):
        return (r["collectible"] == "1" and r["implemented"] == "1" and r["type"] in TYPES
                and r["id"] not in todo and r["id"] not in drifted)

    std = [r for r in rows if r["projectStd"] == "1" and ok(r)]
    std_names = {r["name"] for r in std}
    wild = [r for r in rows if r["projectStd"] == "0" and ok(r) and (r["set"] not in EXCLUDED_SETS or r["id"] in ALLOWED) and r["name"] not in std_names]

    out = pathlib.Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    groups = collections.defaultdict(list)
    for fmt, cards in (("std", std), ("wild", wild)):
        for r in cards:
            cls = r["class"] if r["class"] in CLASSES else "NEUTRAL"
            if cls == "NEUTRAL" and r["class"] != "NEUTRAL":
                continue
            groups[cls].append((fmt, r))
    only = {c for c in args.only.split(",") if c}
    for cls, cards in sorted(groups.items()):
        if only and cls not in only:
            continue
        cards.sort(key=lambda fr: (fr[0], tags.get(fr[1]["id"], {}).get(COST, 0), fr[1]["name"]))
        with open(out / (cls.lower() + ".tsv"), "w", encoding="utf-8", newline="\n") as f:
            f.write("id\tformat\tset\ttype\trarity\tcost\tatk\thp\trace\tname\ttext\n")
            for fmt, r in cards:
                t = tags.get(r["id"], {})
                stats = ("", "") if r["type"] == "SPELL" else (t.get(ATK, 0), t.get(HEALTH, 0))
                text = re.sub(r"<[^>]+>|\[x\]", "", r["text"]).replace("$", "").replace("#", "").strip()
                f.write("\t".join(str(x) for x in (r["id"], fmt, r["set"], r["type"], r["rarity"], t.get(COST, 0),
                                                   stats[0], stats[1], RACES.get(t.get(RACE, 0), ""), r["name"], text)) + "\n")
    # The loot screen's title cards (LOOTA_<Class>_NN): a bundle's name. Any of them can title any bundle.
    titles = sorted((r["id"], r["name"]) for r in rows if re.match(r"LOOTA_[A-Z][a-z]+_\d+$", r["id"]))
    with open(out / "titles.tsv", "w", encoding="utf-8", newline="\n") as f:
        f.write("id\tname\n" + "".join(i + "\t" + n + "\n" for i, n in titles))
    print("standard " + str(len(std)) + ", wild " + str(len(wild)) + " -> " + str(out))
    for cls, cards in sorted(groups.items()):
        c = collections.Counter(fmt for fmt, _ in cards)
        print("  " + cls + ": std " + str(c["std"]) + ", wild " + str(c["wild"]))
    print("  titles: " + str(len(titles)))


if __name__ == "__main__":
    main()
