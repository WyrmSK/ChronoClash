"""Jefes que escalan: curva de vida por ronda, respuestas en los mazos de las rondas 5 a 8 y (opcional) reliquias de jefe.

Datos en remix/bosses/ (bosses.json, relics.json; ver remix/bosses/README.md). make_remix.py lo llama sobre la variante
que arma (apply). Suelto, reescribe una variante ya generada:

    python remix/tools/make_bosses.py [--variant remix/variants/loot-v1.remix.json] [--boss-relics]

Qué hace con la definición de la run (un dict de data/runs/loot-v1.json):
  - drop_bosses (make_remix.py lo llama siempre, antes que todo): saca los jefes de "drop" en bosses.json (13/12: Treasure
    Vault, sin mazo y con un poder que solo termina la partida). loot-v1.json no cambia.
  - separa cada jefe de dos rondas ([2,3], [4,5], [6,7]) en una copia por ronda. La primera ronda conserva el id
    (así una run guardada no pierde a su jefe); la otra se llama <id>-r<ronda>. Las dos quedan en la misma familia,
    así que una run sigue peleando a lo sumo una forma de cada jefe, como antes.
  - pone "health" = vida del héroe en retail x multiplicador de la ronda, redondeada a 5 (solo si cambia).
  - desde la ronda answersFromRound, cambia cartas del mazo según bosses.json (misma cantidad de cartas).
  - con --boss-relics, escribe "relics" (la lista de relics.json) en cada jefe y "bossRelics" en la raíz; con
    --ascension, la tabla "ascension" de ascension.json. El motor de la run todavía no lee esos campos: spec en
    remix/bosses/ascension.md.
  - con --adventure-bosses (alias --dalaran-bosses), agrega los jefes de las otras aventuras: cada archivo
    remix/bosses/*-bosses.json (dalaran-bosses.json, naxx-brm-bosses.json, ...), antes de la curva, así que se separan y
    escalan como los demás (remix.9). --adventure-decks regenera, en esos archivos, el mazo de cada jefe que tiene "pool"
    (no toca la variante).
"""
import argparse
import copy
import json
import pathlib
import random
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
BOSSES = ROOT / "remix" / "bosses"
FACTS = ROOT / "facts" / "violet-hold-2026-09.json"
HEALTH_TAG, TYPE_TAG, COST_TAG, RARITY_TAG, RACE_TAG, HERO_POWER_TAG = 45, 202, 48, 203, 200, 380
# Un jefe conserva su poder de héroe: fuera de los mazos generados las cartas que lo cambian o reemplazan (las de héroe ya
# quedan afuera por tipo). La suite remix-variant las encuentra jugándolas en el motor (HeroPowerChange), falla si un mazo de
# jefe tiene una y comprueba que cada id de esta lista de verdad cambia un poder.
HERO_POWER_CHANGERS = {"AT_098", "AT_115", "AT_132", "BRM_027", "CFM_020", "EX1_625", "LOE_076", "OG_006", "OG_118"}


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


# remix 8.44: nombre de los pasivos que el remix define en código (remix/treasures/passives.json), para las reliquias de jefe.
DUELS_PASSIVES = {t["id"]: t["name"] for t in json.load(open(pathlib.Path(__file__).resolve().parents[2] / "remix" / "treasures" / "passives.json",
                                                              encoding="utf-8"))["passive"]}


def card_facts(overlay=False):
    """Nombre y tags de cada carta. overlay=True suma las del overlay del cliente 37.0 (las expansiones 2019-2024): los mazos
    armados a mano (archetypes.py) las usan; los mazos que se sortean de paquetes no, para no cambiar lo que ya salía."""
    facts = load_json(FACTS)
    cards = {}
    for c in facts["cards"] + (facts["overlay"]["cards"] if overlay else []):
        cards.setdefault(c["id"], {"name": c.get("name", c["id"]), "tags": dict((t[0], t[1]) for t in c.get("tags", []))})
    return cards


def scaled(health, mult, step):
    value = int(health * mult / step + 0.5) * step
    return max(1, min(1000, value))


def swap_deck(deck, swaps, cards, owner):
    deck = [dict(d) for d in deck]
    total = sum(d["count"] for d in deck)
    for out_id, in_id, n in swaps:
        if in_id not in cards:
            sys.exit(owner + ": carta desconocida " + in_id)
        row = next((d for d in deck if d["id"] == out_id), None)
        if row is None or row["count"] < n:
            sys.exit(owner + ": el mazo no tiene " + str(n) + "x " + out_id)
        row["count"] -= n
        into = next((d for d in deck if d["id"] == in_id), None)
        if into is None:
            # La carta nueva entra donde estaba la que sale, para que el mazo se lea en el mismo orden.
            deck.insert(deck.index(row) + 1, {"id": in_id, "count": n})
        else:
            into["count"] += n
    deck = [d for d in deck if d["count"] > 0]
    assert sum(d["count"] for d in deck) == total, owner
    return deck


def adventure_files(only=None):
    """Los archivos de jefes de otras aventuras (remix.9), en orden de nombre: remix/bosses/*-bosses.json. `only`: lista
    de nombres sin '-bosses.json' (p. ej. ["dalaran", "naxx-brm"]); None = todos."""
    files = sorted(BOSSES.glob("*-bosses.json"))
    if only is None:
        return files
    names = {f.name[:-len("-bosses.json")]: f for f in files}
    unknown = [n for n in only if n not in names]
    if unknown:
        sys.exit("--adventure-files: no hay remix/bosses/<nombre>-bosses.json para " + ", ".join(unknown))
    return [names[n] for n in sorted(set(only))]


def parse_adventure_files(text):
    return [n.strip() for n in text.split(",") if n.strip()] if text else None


def adventure_bosses(cards, only=None):
    """Los jefes de cada *-bosses.json, en el formato de la definición. "health" del jefe, o baseHealth de su primera ronda."""
    by_dbf = {c["dbf"]: c["id"] for c in load_json(FACTS)["cards"]}
    out = []
    for path in adventure_files(only):
        out += adventure_file_bosses(load_json(path), cards, by_dbf, path.name)
    ids = [b["id"] for b in out]
    if len(ids) != len(set(ids)):
        sys.exit("remix/bosses/*-bosses.json: ids repetidos " + ", ".join(sorted({i for i in ids if ids.count(i) > 1})))
    return out


def adventure_file_bosses(spec, cards, by_dbf, name):
    out = []
    for row in spec["bosses"]:
        hero = cards.get(row["hero"])
        if hero is None:
            sys.exit(row["id"] + ": héroe desconocido " + row["hero"])
        power = row.get("heroPower") or by_dbf.get(hero["tags"].get(HERO_POWER_TAG))
        if power is None:
            sys.exit(name + ": " + row["id"] + ": el héroe no tiene poder")
        if not row.get("deck"):
            sys.exit(name + ": " + row["id"] + ": sin mazo; correr make_bosses.py --adventure-decks")
        b = {"id": row["id"], "hero": row["hero"], "heroPower": power, "rounds": list(row["rounds"]),
             "health": row.get("health") or spec["baseHealth"][str(min(row["rounds"]))], "source": row["source"]}
        # "core" de estos archivos queda en el archivo: en la variante, "core" quiere decir mazo semi-aleatorio.
        for k in ("family", "weight", "board", "playerHand"):
            if k in row:
                b[k] = row[k]
        b["deck"] = [dict(d) for d in row["deck"]]
        out.append(b)
    return out


def adventure_decks(run):
    """Genera el mazo de cada jefe con "pool" en los *-bosses.json (deckRules de su archivo) y lo escribe ahí."""
    rows = []
    for path in adventure_files():
        spec = load_json(path)
        if any("pool" in row for row in spec["bosses"]):
            rows += generate_decks(run, spec)
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                json.dump(spec, f, ensure_ascii=False, indent=1)
                f.write("\n")
    return rows


def generate_decks(run, spec):
    rules = spec["deckRules"]
    cards = card_facts()
    tags = lambda c: cards[c]["tags"]
    done = []
    for row in spec["bosses"]:
        # Un jefe con "core" trae su mazo armado por su propia sesión (núcleo primero): no se regenera acá.
        if "pool" not in row or "core" in row:
            continue
        done.append(row)
        rng = random.Random("dalaran:" + row["id"])
        pool = pool_cards(run, row["pool"], cards, {"excludeTags": {"462": "quest"}}, row["id"])
        prefer = set(row.get("prefer", []))
        race = row.get("race")
        themed = lambda c: any(tags(c).get(t) for t in prefer) or (race is not None and tags(c).get(RACE_TAG) == race)
        spells_left = row.get("spells")
        want_themed = int(rules["size"] * rules["preferShare"]) if (prefer or race is not None) else 0
        deck = []
        slots = [min(int(cost), 10) for cost, n in rules["curve"].items() for _ in range(n)]
        assert len(slots) == rules["size"], row["id"]
        rng.shuffle(slots)
        for cost in slots:
            def fits(c):
                limit = rules["maxLegendaryCopies"] if tags(c).get(RARITY_TAG) == 5 else rules["maxCopies"]
                return deck.count(c) < limit
            def near(c, window):
                have = min(tags(c).get(COST_TAG, 0), 10)
                return abs(have - cost) <= window
            spells_now = sum(1 for c in deck if tags(c).get(TYPE_TAG) == 5)
            want_spell = None if spells_left is None else spells_now < spells_left
            themed_now = sum(1 for c in deck if themed(c))
            filters = []
            if themed_now < want_themed:
                filters.append(themed)
            if want_spell is not None:
                filters.append(lambda c: (tags(c).get(TYPE_TAG) == 5) == want_spell)
            choice = None
            # Primero todos los filtros, después se sueltan de a uno; dentro de cada paso, de coste exacto a ±2.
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
        counts = {}
        for c in deck:
            counts[c] = counts.get(c, 0) + 1
        row["deck"] = [{"id": c, "count": n} for c, n in sorted(counts.items(), key=lambda kv: (tags(kv[0]).get(COST_TAG, 0), kv[0]))]
    return done


def drop_bosses(run):
    """Saca de la variante los jefes de "drop" en bosses.json (in place). Devuelve líneas de resumen."""
    drop = {k: v for k, v in load_json(BOSSES / "bosses.json").get("drop", {}).items() if k != "about"}
    unknown = [name for name in drop if name not in {b["id"] for b in run["bosses"]}]
    if unknown:
        sys.exit("remix/bosses/bosses.json drop: jefe desconocido " + ", ".join(unknown))
    run["bosses"] = [b for b in run["bosses"] if b["id"] not in drop]
    for rnd in sorted({r for b in run["bosses"] for r in b["rounds"]} | {r["round"] for r in run["rounds"]}):
        if not any(rnd in b["rounds"] for b in run["bosses"]):
            sys.exit("bosses.json drop: la ronda " + str(rnd) + " se queda sin jefes")
    return ["fuera de la variante: " + ", ".join(sorted(drop))] if drop else []


def curve_mode(value):
    """La curva de vida pedida: True o "full" (remix.8), "medium" (remix.7), False u "off" (retail)."""
    mode = {True: "full", False: "off", None: "full"}.get(value, value)
    if mode not in ("full", "medium", "off"):
        sys.exit("curva de jefes desconocida: " + str(value))
    return mode


def apply(run, relics=False, ascension=False, random_decks=False, boss_affixes=False, adventures=False, health_curve=True,
          adventure_only=None, answers=True):
    """Aplica los cambios de jefes a la definición `run` (in place). Devuelve líneas de resumen.

    health_curve: "full" (o True), "medium" u "off" (o False); ver healthCurve en bosses.json. answers: los cambios de mazo
    de las rondas tardías (answersFromRound); con la curva "off" no se aplican nunca."""
    mode = curve_mode(health_curve)
    spec = load_json(BOSSES / "bosses.json")
    relic_spec = load_json(BOSSES / "relics.json")
    # Reliquias que un jefe nunca tiene (War Echoes, remix 8.4).
    from extra_passives import player_only_ids
    player_only = set(player_only_ids(ROOT / "remix" / "treasures" / "remix-treasures.json"))
    deck_spec = load_json(BOSSES / "boss-decks.json")
    cards = card_facts()
    curve = spec["healthCurve"]
    mult = {int(k): float(v) for k, v in curve["multiplier" if mode == "full" else "medium"].items()} if mode != "off" else {}
    step = int(curve.get("roundTo", 5))
    keep = set(curve.get("keep", []))
    answers_from = int(spec["answersFromRound"])
    decks = spec["decks"]
    known = {b["id"] for b in run["bosses"]}
    # relics.json también nombra jefes de las otras aventuras (los curados), estén o no en esta variante.
    elsewhere = {row["id"] for path in adventure_files() for row in load_json(path)["bosses"]}
    unknown = [name for name in relic_spec["bosses"] if name not in known | elsewhere]
    if unknown:
        sys.exit("remix/bosses/relics.json: jefe desconocido " + ", ".join(unknown))
    for name in list(decks) + list(spec.get("unchanged", {})) + list(deck_spec["bosses"]) + list(deck_spec["fixed"]):
        if name not in known:
            sys.exit("remix/bosses: jefe desconocido " + name)
    if any(b["id"].endswith(tuple("-r" + str(r) for r in range(1, 9))) for b in run["bosses"]):
        sys.exit("la variante ya tiene jefes separados por ronda: make_bosses se aplica una sola vez, sobre loot-v1.json")

    out, lines = [], []
    if adventures:
        extra = adventure_bosses(cards, adventure_only)
        clash = known & {b["id"] for b in extra}
        if clash:
            sys.exit("remix/bosses/*-bosses.json: ids que ya usa loot-v1 " + ", ".join(sorted(clash)))
        run["bosses"] = run["bosses"] + extra
        lines.append("  otras aventuras ({}): {} jefes".format(", ".join(p.name for p in adventure_files(adventure_only)), len(extra)))
    for boss in run["bosses"]:
        rounds = sorted(boss["rounds"])
        hero = cards.get(boss["hero"])
        if hero is None:
            sys.exit(boss["id"] + ": héroe desconocido " + boss["hero"])
        retail = hero["tags"].get(HEALTH_TAG)
        if mode == "off":
            # --boss-curve off: sin separar por ronda, sin escalar la vida y sin respuestas. Los jefes de las otras
            # aventuras quedan con la vida de base de su primera ronda, en el rango de los de retail de esa ronda.
            out.append(copy.deepcopy(boss))
            continue
        if boss["id"] in keep and not (relics and boss["id"] in relic_spec["bosses"]):
            # Sin cambios en ninguna ronda (Treasure Vault): queda como en retail, sin separar.
            out.append(copy.deepcopy(boss))
            continue
        for i, rnd in enumerate(rounds):
            b = copy.deepcopy(boss)
            b["rounds"] = [rnd]
            if len(rounds) > 1:
                b["family"] = boss.get("family", boss["id"])
                if i > 0:
                    b["id"] = boss["id"] + "-r" + str(rnd)
            changes = []
            base_health = boss.get("health", retail)
            if boss["id"] not in keep and base_health:
                health = scaled(base_health, mult.get(rnd, 1.0), step)
                if health != base_health:
                    b["health"] = health
                    changes.append("vida " + str(base_health) + " -> " + str(health))
            if answers and rnd >= answers_from and boss["id"] in decks:
                swaps = decks[boss["id"]]["swap"]
                b["deck"] = swap_deck(boss["deck"], swaps, cards, b["id"])
                changes.append(", ".join(str(n) + "x " + cards[o]["name"] + " -> " + cards[n_id]["name"] for o, n_id, n in swaps))
            if relics and boss["id"] in relic_spec["bosses"]:
                b["relics"] = list(relic_spec["bosses"][boss["id"]])
                for p in b["relics"]:
                    # remix 8.44: los pasivos de Duelos (PVPDR_*) son cartas del motor sin fila en los facts (passives.json).
                    if p not in cards and p in DUELS_PASSIVES:
                        cards[p] = {"name": DUELS_PASSIVES[p], "tags": {}}
                    if p not in cards:
                        sys.exit(b["id"] + ": reliquia desconocida " + p)
                    if p in player_only:
                        sys.exit(b["id"] + ": " + p + " es solo del jugador (\"playerOnly\" en remix/treasures/remix-treasures.json)")
                if rnd in relic_spec["defaultRounds"]:
                    changes.append("reliquia " + cards[b["relics"][0]]["name"])
            if (random_decks and rnd >= deck_spec["fromRound"] and boss["id"] in deck_spec["bosses"]
                    and deck_spec["bosses"][boss["id"]].get("deckMode", "fixed") == "semi-random"):
                row = deck_spec["bosses"][boss["id"]]
                missing = [c for c in row["core"] if c not in {d["id"] for d in b["deck"]}]
                if missing:
                    sys.exit(b["id"] + ": el núcleo nombra cartas que su mazo no tiene: " + ", ".join(missing))
                b["core"] = [dict(d) for d in b["deck"] if d["id"] in row["core"]]
                b["poolBuckets"] = list(row["pool"])
                pool = pool_cards(run, b["poolBuckets"], cards, deck_spec["rules"], b["id"])
                changes.append("núcleo {} cartas, pool {} ({})".format(
                    sum(d["count"] for d in b["core"]), len(pool), "+".join(b["poolBuckets"])))
            # El orden de claves de los jefes de retail: health después de rounds, para que el diff se lea fácil.
            ordered = {}
            for k in ["id", "family", "hero", "heroPower", "rounds", "health", "weight", "source", "board", "playerHand", "relics", "deck", "core", "poolBuckets"]:
                if k in b:
                    ordered[k] = b[k]
            for k in b:
                ordered.setdefault(k, b[k])
            out.append(ordered)
            if changes:
                lines.append("  r{} {:28} {}".format(rnd, b["id"], "; ".join(changes)))
    run["bosses"] = out
    if relics:
        # Sin Ascension, solo el jefe final arranca con su reliquia (la primera de su lista).
        run["bossRelics"] = {"rounds": relic_spec["defaultRounds"], "count": 1}
    if ascension:
        run["ascension"] = load_json(BOSSES / "ascension.json")["levels"]
        lines.append("  ascension: {} niveles".format(len(run["ascension"])))
    if random_decks:
        run["bossDecks"] = {k: v for k, v in deck_spec["rules"].items() if not k.startswith("about")}
    if boss_affixes:
        spec_affixes = load_json(BOSSES / "boss-affixes.json")
        run["bossAffixes"] = {k: v for k, v in spec_affixes.items() if k not in ("about", "ascension")}
        for t in ("points", "budget", "weights", "legendary", "targets"):
            run["bossAffixes"][t] = {k: v for k, v in run["bossAffixes"][t].items() if k != "about"}
        affix_spec = run["bossAffixes"]
        lines.append("  afijos de jefe: presupuesto " + ", ".join("r{} {}".format(r, n) for r, n in affix_spec["budget"].items())
                     + "; puntos " + ", ".join("{} {}".format(t, n) for t, n in affix_spec["points"].items())
                     + "; pesos " + ", ".join("desde r{} {}".format(r, "/".join("{} {}".format(t, w) for t, w in band.items()))
                                              for r, band in affix_spec["weights"].items()))
    return ["jefes (remix/bosses): {} entradas por ronda".format(len(out))] + lines


def pool_cards(run, bucket_ids, cards, rules, owner):
    """Las cartas que pueden llenar el mazo de un jefe: las de sus paquetes, sin quests ni tipos que no van en un mazo."""
    buckets = {b["id"]: b for b in run["buckets"]}
    excluded = {int(t) for t in rules.get("excludeTags", {})}
    ids = []
    for bid in bucket_ids:
        if bid not in buckets:
            sys.exit(owner + ": paquete desconocido " + bid)
        for c in buckets[bid]["cards"]:
            card = cards.get(c)
            if card is None or c in ids or card["tags"].get(TYPE_TAG) not in (4, 5, 7):
                continue
            if any(card["tags"].get(t) for t in excluded) or c in HERO_POWER_CHANGERS:
                continue
            ids.append(c)
    if len(ids) < 20:
        sys.exit(owner + ": el pool tiene solo {} cartas".format(len(ids)))
    return ids


def draw_deck(boss, run, cards, rules, rng):
    """Un mazo de 30 para el jefe: su núcleo y huecos con la curva de su mazo fijo, llenados del pool (bossDecks.aboutFill)."""
    core = {d["id"]: d["count"] for d in boss["core"]}
    deck = [d["id"] for d in boss["core"] for _ in range(d["count"])]
    tags = lambda c: cards[c]["tags"]
    holes = sorted((tags(d["id"]).get(COST_TAG, 0), tags(d["id"]).get(TYPE_TAG)) for d in boss["deck"] if d["id"] not in core for _ in range(d["count"]))
    holes = holes[:rules["size"] - len(deck)]
    while len(deck) + len(holes) < rules["size"]:
        holes.append(holes[-1] if holes else (3, 4))
    pool = pool_cards(run, boss["poolBuckets"], cards, rules, boss["id"])
    for cost, ctype in holes:
        def fits(c):
            limit = rules["maxLegendaryCopies"] if tags(c).get(RARITY_TAG) == 5 else rules["maxCopies"]
            return deck.count(c) < limit
        choice = None
        # Primero el mismo tipo (hechizo, esbirro, arma) que la carta que dejó el hueco, después cualquiera.
        tries = [(w, True) for w in rules["costWindow"]] + [(w, False) for w in rules["costWindow"]] + [(99, False)]
        for window, same_type in tries:
            options = [c for c in pool if fits(c) and abs(tags(c).get(COST_TAG, 0) - cost) <= window
                       and (not same_type or tags(c).get(TYPE_TAG) == ctype)]
            if options:
                choice = rng.choice(options)
                break
        if choice is None:
            sys.exit(boss["id"] + ": el pool se quedó sin cartas")
        deck.append(choice)
    return deck


def sample_decks(run, seeds, out_path):
    """Mazos de ejemplo de cada jefe con núcleo (uno por semilla) y su mazo fijo, para simular (formato sim-decks.json)."""
    cards = card_facts(overlay=True)
    rules = run["bossDecks"]
    rows = []
    for boss in run["bosses"]:
        if "core" not in boss:
            continue
        base = {"id": boss["id"], "hero": boss["hero"], "heroPower": boss["heroPower"]}
        if "health" in boss:
            base["health"] = boss["health"]
        rows.append(dict(base, variant="retail", deck=[d["id"] for d in boss["deck"] for _ in range(d["count"])]))
        for seed in seeds:
            rng = random.Random("{}:{}".format(seed, boss["id"]))
            rows.append(dict(base, variant="random", seed=seed, deck=draw_deck(boss, run, cards, rules, rng)))
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--variant", default=str(ROOT / "remix" / "variants" / "loot-v1.remix.json"))
    parser.add_argument("--boss-relics", action="store_true", help="escribir las reliquias de jefe (el motor todavía no las lee)")
    parser.add_argument("--ascension", action="store_true", help="escribir la tabla de Ascension (el motor todavía no la lee)")
    parser.add_argument("--random-boss-decks", action="store_true", help="núcleo y pool de los mazos semi-aleatorios (el motor todavía no los lee)")
    parser.add_argument("--boss-affixes", action="store_true", help="presupuesto de puntos de afijos de jefe por ronda (boss-affixes.json)")
    parser.add_argument("--sample-decks", default="", help="escribir mazos de ejemplo para simular en este archivo (implica --random-boss-decks; no reescribe la variante)")
    parser.add_argument("--boss-curve", choices=["full", "medium", "off"], default="full",
                        help="curva de vida de bosses.json: full (remix.8), medium (remix.7) u off (retail, sin respuestas)")
    parser.add_argument("--no-boss-curve", dest="boss_curve", action="store_const", const="off", help="igual a --boss-curve off")
    parser.add_argument("--no-boss-answers", dest="boss_answers", action="store_false",
                        help="sin los cambios de mazo de las rondas tardías (las respuestas), con cualquier curva")
    parser.add_argument("--adventure-files", default="", metavar="NOMBRES",
                        help="solo estos archivos de jefes, separados por coma (dalaran,naxx-brm); implica --adventure-bosses")
    parser.add_argument("--adventure-bosses", "--dalaran-bosses", dest="adventure_bosses", action="store_true",
                        help="agregar los jefes de las otras aventuras (remix.9, remix/bosses/*-bosses.json)")
    parser.add_argument("--adventure-decks", "--dalaran-decks", dest="adventure_decks", action="store_true",
                        help="regenerar los mazos con 'pool' de remix/bosses/*-bosses.json (no reescribe la variante)")
    parser.add_argument("--sample-seeds", default="1,2,3", help="semillas de los mazos de ejemplo")
    args = parser.parse_args()
    path = pathlib.Path(args.variant)
    if args.adventure_decks:
        rows = adventure_decks(load_json(path))
        print("remix/bosses/*-bosses.json: {} mazos".format(len(rows)))
        return
    run = load_json(ROOT / "data" / "runs" / "loot-v1.json") if args.sample_decks else load_json(path)
    if args.sample_decks:
        # Los mazos de ejemplo salen de una variante nueva en memoria: la del remix tiene los paquetes curados.
        run["buckets"] = load_json(path)["buckets"]
    for line in apply(run, relics=args.boss_relics, ascension=args.ascension,
                      random_decks=args.random_boss_decks or bool(args.sample_decks), boss_affixes=args.boss_affixes,
                      adventures=args.adventure_bosses or bool(args.adventure_files), health_curve=args.boss_curve,
                      adventure_only=parse_adventure_files(args.adventure_files), answers=args.boss_answers):
        print(line)
    if args.sample_decks:
        rows = sample_decks(run, [int(s) for s in args.sample_seeds.split(",") if s.strip()], args.sample_decks)
        print("mazos de ejemplo: {} en {}".format(len(rows), args.sample_decks))
        return
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(run, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("variante: " + str(path))


if __name__ == "__main__":
    main()
