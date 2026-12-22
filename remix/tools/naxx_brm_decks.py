"""Arma el mazo de cada jefe de un remix/bosses/<nombre>-bosses.json con núcleo (naxx-brm, kara-loe): su núcleo ("core", cartas propias de la aventura) y el
resto con la curva de "deckRules" desde sus paquetes ("pool"), como make_bosses.py --adventure-decks.

    python remix/tools/naxx_brm_decks.py [--name naxx-brm|kara-loe] [--variant remix/variants/loot-v1.remix.json]

Cada carta del núcleo ocupa el hueco de la curva de coste más cercano; los huecos que quedan se llenan igual que en
make_bosses.generate_decks (tema primero, de coste exacto a ±2). Determinista: la semilla es el id del jefe.
"""
import argparse
import json
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import make_bosses as mb  # noqa: E402

def build(run, spec, name="naxx-brm"):
    rules = spec["deckRules"]
    cards = mb.card_facts()
    tags = lambda c: cards[c]["tags"]
    for row in spec["bosses"]:
        rng = random.Random(name + ":" + row["id"])
        pool = mb.pool_cards(run, row["pool"], cards, {"excludeTags": {"462": "quest"}}, row["id"])
        prefer = set(row.get("prefer", []))
        race = row.get("race")
        themed = lambda c: any(tags(c).get(int(t)) for t in prefer) or (race is not None and tags(c).get(mb.RACE_TAG) == race)
        want_themed = int(rules["size"] * rules["preferShare"]) if (prefer or race is not None) else 0
        slots = [min(int(cost), 10) for cost, n in rules["curve"].items() for _ in range(n)]
        deck = []
        for d in row.get("core", []):
            if d["id"] not in cards:
                sys.exit(row["id"] + ": carta desconocida en el núcleo " + d["id"])
            for _ in range(d["count"]):
                have = min(tags(d["id"]).get(mb.COST_TAG, 0), 10)
                slots.remove(min(slots, key=lambda s: (abs(s - have), s)))
                deck.append(d["id"])
        rng.shuffle(slots)
        for cost in slots:
            def fits(c):
                limit = rules["maxLegendaryCopies"] if tags(c).get(mb.RARITY_TAG) == 5 else rules["maxCopies"]
                return deck.count(c) < limit

            def near(c, window):
                return abs(min(tags(c).get(mb.COST_TAG, 0), 10) - cost) <= window

            filters = [themed] if sum(1 for c in deck if themed(c)) < want_themed else []
            choice = None
            for k in range(len(filters), -1, -1):
                for window in (0, 1, 2, 99):
                    options = [c for c in pool if fits(c) and near(c, window) and all(f(c) for f in filters[:k])]
                    if options:
                        choice = rng.choice(options)
                        break
                if choice:
                    break
            if choice is None:
                sys.exit(row["id"] + ": el pool se quedó sin cartas")
            deck.append(choice)
        assert len(deck) == rules["size"], row["id"]
        counts = {}
        for c in deck:
            counts[c] = counts.get(c, 0) + 1
        row["deck"] = [{"id": c, "count": n} for c, n in sorted(counts.items(), key=lambda kv: (tags(kv[0]).get(mb.COST_TAG, 0), kv[0]))]
    return spec["bosses"]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--name", default="naxx-brm", help="el archivo remix/bosses/<nombre>-bosses.json")
    parser.add_argument("--variant", default=str(mb.ROOT / "remix" / "variants" / "loot-v1.remix.json"))
    args = parser.parse_args()
    path = mb.BOSSES / (args.name + "-bosses.json")
    spec = mb.load_json(path)
    rows = build(mb.load_json(args.variant), spec, args.name)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(spec, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("{}: {} mazos".format(path.name, len(rows)))


if __name__ == "__main__":
    main()
