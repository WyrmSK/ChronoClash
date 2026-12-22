"""Finales de mitad de curva (remix 8.10): remix/bosses/finals.json.

make_remix.py --midrange-finals llama a apply_finals sobre la variante, después de make_bosses y de boss_power:
  - saca de la run a los finales de Kobolds ("drop");
  - deja a los seis jefes de "bosses" solo en la ronda 8 (borra sus copias por ronda), con la vida de "health", su mazo
    de finals.json, sus reliquias (si la variante tiene reliquias de jefe) y fuera de la mejora del mazo (bossDeckUpgrade.keep).

Suelto, regenera los mazos de finals.json (semilla fija por jefe, pools de la variante del remix):

    python remix/tools/finals.py --decks [--variant remix/variants/loot-v1.remix.json]
"""
import argparse
import json
import pathlib
import random
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
SPEC = ROOT / "remix" / "bosses" / "finals.json"
FACTS = ROOT / "facts" / "violet-hold-2026-09.json"
TYPE_TAG, COST_TAG, RARITY_TAG, RACE_TAG, QUEST_TAG = 202, 48, 203, 200, 462
MINION, SPELL, WEAPON = 4, 5, 7


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def card_facts():
    cards = {}
    for c in load_json(FACTS)["cards"]:
        text = re.sub(r"<[^>]+>|\[x\]|[$#@]", "", c.get("text", "")).replace("_", " ").replace("\n", " ").lower()
        cards[c["id"]] = {"name": c.get("name", c["id"]), "tags": dict((t[0], t[1]) for t in c.get("tags", [])), "text": text}
    return cards


def denied(card, rules):
    return any(t in card["text"] for t in rules["denyText"])


def generate_decks(run, spec):
    """Escribe "deck" en cada jefe de spec (in place). Devuelve líneas de resumen."""
    from make_bosses import HERO_POWER_CHANGERS
    rules = spec["deckRules"]
    cards = card_facts()
    tags = lambda c: cards[c]["tags"]
    cost = lambda c: min(tags(c).get(COST_TAG, 0), rules["maxCost"])
    buckets = {b["id"]: b for b in run["buckets"]}
    lines = []
    for row in spec["bosses"]:
        # Un final con "core" trae su mazo armado (archetypes.py): no se regenera acá.
        if "core" in row:
            continue
        rng = random.Random("finals:" + row["id"])
        pool = []
        for bid in row["pool"]:
            if bid not in buckets:
                sys.exit(row["id"] + ": paquete desconocido " + bid)
            for c in buckets[bid]["cards"]:
                card = cards.get(c)
                if (card is None or c in pool or card["tags"].get(TYPE_TAG) not in (MINION, SPELL, WEAPON)
                        or card["tags"].get(QUEST_TAG) or c in HERO_POWER_CHANGERS
                        or card["tags"].get(COST_TAG, 0) > rules["maxCost"] or denied(card, rules)):
                    continue
                pool.append(c)
        keep = [d["id"] for d in row.get("keep", []) for _ in range(d["count"])]
        for c in keep:
            if c not in cards:
                sys.exit(row["id"] + ": carta desconocida " + c)
        prefer = set(row.get("prefer", []))
        race = row.get("race")
        themed = lambda c: any(tags(c).get(int(t)) for t in prefer) or (race is not None and tags(c).get(RACE_TAG) == race)
        burn = lambda c: any(t in cards[c]["text"] for t in rules["burnText"]) and not any(t in cards[c]["text"] for t in rules.get("burnDeny", []))
        slots = [int(k) for k, n in rules["curve"].items() for _ in range(n)]
        assert len(slots) == rules["size"], row["id"]
        for c in keep:
            slots.remove(min(slots, key=lambda s: (abs(s - cost(c)), s)))
        rng.shuffle(slots)
        n_spells = max(0, row.get("spells", rules["spells"]) - sum(1 for c in keep if tags(c).get(TYPE_TAG) == SPELL))
        n_weapons = rules["weapons"] if any(tags(c).get(TYPE_TAG) == WEAPON for c in pool) else 0
        kinds = [SPELL] * n_spells + [WEAPON] * n_weapons
        kinds += [MINION] * (len(slots) - len(kinds))
        want_themed = int(rules["size"] * rules["preferShare"]) if (prefer or race is not None) else 0
        deck = list(keep)
        for slot, kind in zip(slots, kinds):
            def fits(c):
                limit = rules["maxLegendaryCopies"] if tags(c).get(RARITY_TAG) == 5 else rules["maxCopies"]
                return deck.count(c) < limit
            filters = [lambda c, kind=kind: tags(c).get(TYPE_TAG) == kind]
            if kind == SPELL:
                filters.append(burn)
            elif kind == MINION and sum(1 for c in deck if themed(c)) < want_themed:
                filters.append(themed)
            choice = None
            # Todos los filtros primero, después se sueltan de atrás para adelante; en cada paso, coste exacto a ±2.
            for k in range(len(filters), -1, -1):
                for window in (0, 1, 2, 99):
                    options = [c for c in pool if fits(c) and abs(cost(c) - slot) <= window and all(f(c) for f in filters[:k])]
                    if options:
                        choice = rng.choice(options)
                        break
                if choice:
                    break
            if choice is None:
                sys.exit(row["id"] + ": el pool se quedó sin cartas")
            deck.append(choice)
        counts = {}
        for c in deck:
            counts[c] = counts.get(c, 0) + 1
        row["deck"] = [{"id": c, "count": n} for c, n in sorted(counts.items(), key=lambda kv: (tags(kv[0]).get(COST_TAG, 0), kv[0]))]
        kinds_count = {k: sum(1 for c in deck if tags(c).get(TYPE_TAG) == k) for k in (MINION, SPELL, WEAPON)}
        lines.append("  {:32} {} esbirros, {} hechizos, {} armas, coste medio {:.1f}, pool {}".format(
            row["id"], kinds_count[MINION], kinds_count[SPELL], kinds_count[WEAPON],
            sum(tags(c).get(COST_TAG, 0) for c in deck) / len(deck), len(pool)))
    return lines


def apply_finals(run, curve="full"):
    """Aplica los finales a la definición `run` (in place), ya pasada por make_bosses. Devuelve líneas de resumen."""
    from make_bosses import BOSSES, curve_mode
    spec = load_json(SPEC)
    mult = load_json(BOSSES / "bosses.json")["healthCurve"]
    mode = curve_mode(curve)
    health = spec["health"]
    if mode != "full":
        scale = float(mult["medium"]["8"]) if mode == "medium" else 1.0
        health = int(health * scale / float(mult["multiplier"]["8"]) / 5 + 0.5) * 5
    finals = [row["id"] for row in spec["bosses"]]
    by_id = {b["id"]: b for b in run["bosses"]}
    missing = [f for f in finals if f not in by_id]
    if missing:
        sys.exit("--midrange-finals necesita los jefes de sus aventuras (--adventure-files): faltan " + ", ".join(missing))
    unknown = [d for d in spec["drop"] if d not in by_id]
    if unknown:
        sys.exit("remix/bosses/finals.json: drop nombra jefes que la run no tiene: " + ", ".join(unknown))
    copies = re.compile("^(" + "|".join(re.escape(f) for f in finals) + r")(-r\d+)?$")
    relics = "bossRelics" in run
    if relics:
        from extra_passives import player_only_ids
        player_only = set(player_only_ids(ROOT / "remix" / "treasures" / "remix-treasures.json"))
    out = [b for b in run["bosses"] if b["id"] not in spec["drop"] and not copies.match(b["id"])]
    for row in spec["bosses"]:
        base = by_id[row["id"]]
        if not row.get("deck"):
            sys.exit(row["id"] + ": sin mazo; correr remix/tools/finals.py --decks")
        b = {"id": row["id"]}
        # La familia propia del archivo de la aventura (Hooktusk tiene tres formas); la que puso la separación por ronda, no.
        if base.get("family") and base["family"] != row["id"]:
            b["family"] = base["family"]
        b.update({"hero": base["hero"], "heroPower": base["heroPower"], "rounds": [8], "health": health, "source": base["source"]})
        for k in ("board", "playerHand"):
            if k in base:
                b[k] = base[k]
        if relics:
            bad = [p for p in row["relics"] if p in player_only]
            if bad:
                sys.exit(row["id"] + ": " + ", ".join(bad) + " es solo del jugador")
            b["relics"] = list(row["relics"])
        b["deck"] = [dict(d) for d in row["deck"]]
        out.append(b)
    others = [b["id"] for b in out if 8 in b["rounds"] and b["id"] not in finals]
    if others:
        sys.exit("--midrange-finals: la ronda 8 tiene otros jefes: " + ", ".join(others))
    run["bosses"] = out
    if spec.get("deckUpgrade") == "keep" and "bossDeckUpgrade" in run:
        # Los finales quedan con su mazo. Los jefes curados (archetypes.py) ya no quedan quietos (remix 8.37): con
        # "plannedSwaps" cambian sus cartas más flojas que no son núcleo por otras más fuertes de su plan (RunBossPlan).
        from archetypes import curated_ids
        curated = curated_ids()
        others = [b["id"] for b in out if b["id"] not in finals and re.sub(r"-r\d$", "", b["id"]) in curated]
        if run["bossDeckUpgrade"].get("plannedSwaps"):
            run["bossDeckUpgrade"]["keep"] = list(finals)
            run["bossDeckUpgrade"]["planned"] = others
        else:
            run["bossDeckUpgrade"]["keep"] = list(finals) + others
    return ["  finales de mitad de curva (ronda 8): {}; vida {}; fuera: {}".format(", ".join(finals), health, ", ".join(spec["drop"]))]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--decks", action="store_true", help="regenerar los mazos de remix/bosses/finals.json")
    parser.add_argument("--variant", default=str(ROOT / "remix" / "variants" / "loot-v1.remix.json"))
    args = parser.parse_args()
    if not args.decks:
        parser.error("nada que hacer: --decks (make_remix.py --midrange-finals aplica los finales)")
    sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
    spec = load_json(SPEC)
    for line in generate_decks(load_json(args.variant), spec):
        print(line)
    with open(SPEC, "w", encoding="utf-8", newline="\n") as f:
        json.dump(spec, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("mazos: " + str(SPEC))


if __name__ == "__main__":
    main()
