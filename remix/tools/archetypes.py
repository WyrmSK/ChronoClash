"""Jefes con plan propio: remix/bosses/archetypes.json (balanceo total).

    python remix/tools/archetypes.py            # valida el catálogo y escribe los mazos del piloto en los archivos de jefes
    python remix/tools/archetypes.py --check    # solo valida, y falla si un mazo escrito no coincide con el catálogo

Cada fila de "pilot" se escribe en su archivo: remix/bosses/<file>-bosses.json, o finals.json si es un final. La fila queda
con "curated": true, "archetype", "core" (su núcleo) y "deck" (30 cartas fijas). Con "core", ni make_bosses.py
--adventure-decks ni finals.py --decks la regeneran. Sus reliquias van en relics.json (un final las lleva en su fila).

En la variante, el mazo de un jefe curado ya cumple la curva y las limpiezas que pide boss-power.json para su ronda; desde
remix 8.37 la mejora del mazo le cambia, desde la ronda 4, unas pocas cartas que no son núcleo por otras más fuertes de su
plan (finals.py, "planned" y "plannedSwaps"; un final queda en "keep"), así que la pelea juega estas cartas (hasta la ronda 6, bossDeckMatch puede
dejar menos). make_remix.py le pone a cada fila su núcleo ("core": ids, attach_core): las doradas, los afijos épicos y el recorte de
bossDeckMatch respetan primero el núcleo.

--pilot-bosses de make_remix.py llama a pilot_draw (compilación de prueba): el mapa sortea primero a los jefes del piloto.
Las filas con "extra": true son jefes curados fuera del piloto: se escriben y llevan su núcleo igual, pero pilot_draw no las favorece.
"""
import argparse
import json
import pathlib
import re
import sys
import zlib

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import make_bosses as mb  # noqa: E402

SPEC = mb.BOSSES / "archetypes.json"
DECK = 30
# Familia común de los jefes de siempre con --pilot-bosses (ver pilot_draw).
USUAL = "usual-bosses"


def path_of(pilot):
    return mb.BOSSES / ("finals.json" if pilot["file"] == "finals" else pilot["file"] + "-bosses.json")


def curated_ids():
    return {p["id"] for p in mb.load_json(SPEC)["pilot"]}


def attach_core(run):
    """Pone el núcleo de cada jefe curado en su fila de la variante ("core": ids), también en sus filas de otra ronda
    (manhunter-ivan-r3). Así el recorte de bossDeckMatch, las doradas y los afijos épicos respetan primero su plan."""
    cores = {p["id"]: [d["id"] for d in p["core"]] for p in mb.load_json(SPEC)["pilot"]}
    n = 0
    for b in run["bosses"]:
        core = cores.get(re.sub(r"-r\d$", "", b["id"]))
        if core is None:
            continue
        deck = {d["id"] if isinstance(d, dict) else d for d in b["deck"]}
        missing = [c for c in core if c not in deck]
        if missing:
            sys.exit(b["id"] + ": el núcleo nombra cartas que su mazo no tiene: " + ", ".join(missing))
        b["core"] = core
        n += 1
    return ["  jefes con plan propio: núcleo en {} filas".format(n)]


def deck_of(pilot, cards):
    rows = [dict(d) for d in pilot["core"] + pilot["rest"]]
    return sorted(rows, key=lambda d: (cards[d["id"]]["tags"].get(mb.COST_TAG, 0), d["id"]))


def validate(spec, cards):
    """Los errores del catálogo (lista vacía: todo bien). Que el motor juegue cada carta lo mira la suite remix-variant."""
    errors = []
    by_id = {a["id"]: a for a in spec["archetypes"]}
    for a in spec["archetypes"]:
        for c in a["key"] + a["refill"] + a["heroPowers"] + a["relics"]:
            if c not in cards:
                errors.append(a["id"] + ": carta desconocida " + c)
        errors += [a["id"] + ": cambia el poder de héroe " + c for c in a["key"] + a["refill"] if c in mb.HERO_POWER_CHANGERS]
    errors += [b + ": arquetipo desconocido " + a for b, a in spec["assign"].items() if a not in by_id]
    for p in spec["pilot"]:
        rows = p["core"] + p["rest"]
        ids = [d["id"] for d in rows]
        unknown = [c for c in ids + p["relics"] if c not in cards]
        if unknown:
            errors.append(p["id"] + ": cartas desconocidas " + ", ".join(unknown))
            continue
        if sum(d["count"] for d in rows) != DECK or len(set(ids)) != len(ids):
            errors.append("{}: son {} cartas, {} repetidas en dos filas".format(p["id"], sum(d["count"] for d in rows), len(ids) - len(set(ids))))
        for d in rows:
            if d["count"] > (1 if cards[d["id"]]["tags"].get(mb.RARITY_TAG) == 5 else 2):
                errors.append("{}: {}x {}".format(p["id"], d["count"], d["id"]))
        arch = by_id[p["archetype"]]
        if spec["assign"].get(p["id"]) != p["archetype"]:
            errors.append(p["id"] + ": su arquetipo no es el de assign")
        if not set(ids) & set(arch["refill"]):
            errors.append(p["id"] + ": sin recarga de su arquetipo")
        if not set(p["relics"]) <= set(arch["relics"] + ["GILA_805"]):
            errors.append(p["id"] + ": reliquia ajena a su arquetipo")
    return errors


def write(spec, cards, check=False):
    """Escribe cada piloto en su archivo. Devuelve los ids que cambiaron (con check, sin escribir)."""
    changed = []
    files = {}
    for p in spec["pilot"]:
        path = path_of(p)
        data = files.setdefault(path, mb.load_json(path))
        row = next((r for r in data["bosses"] if r["id"] == p["id"]), None)
        if row is None:
            sys.exit(p["id"] + ": no está en " + path.name)
        new = dict(row, curated=True, archetype=p["archetype"], why=p["plan"], core=p["core"], deck=deck_of(p, cards))
        if p["file"] == "finals":
            new["relics"] = p["relics"]
        if new != row:
            changed.append(p["id"])
            row.clear()
            row.update(new)
        # Un jefe con fila de ronda 6-7 y final de ronda 8 (el mismo id) juega un solo mazo curado en las dos: la variante pone
        # el mismo "core" en las dos filas, y un final con "core" no se regenera ni se mejora.
        if p["file"] != "finals":
            fpath = mb.BOSSES / "finals.json"
            fdata = files.setdefault(fpath, mb.load_json(fpath))
            frow = next((r for r in fdata["bosses"] if r["id"] == p["id"]), None)
            if frow is not None:
                fnew = dict(frow, curated=True, archetype=p["archetype"], why=p["plan"], core=p["core"],
                            deck=deck_of(p, cards), relics=p["relics"])
                if fnew != frow:
                    changed.append(p["id"] + " (final)")
                    frow.clear()
                    frow.update(fnew)
    relics = mb.load_json(mb.BOSSES / "relics.json")["bosses"]
    for p in spec["pilot"]:
        if p["file"] != "finals" and relics.get(p["id"]) != p["relics"]:
            sys.exit(p["id"] + ": relics.json dice " + str(relics.get(p["id"])) + " y archetypes.json " + str(p["relics"]))
    if changed and not check:
        for path, data in files.items():
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                json.dump(data, f, ensure_ascii=False, indent=1)
                f.write("\n")
    return changed


def pilot_draw(run):
    """--pilot-bosses: el mapa sortea primero a los jefes del piloto y completa con los de siempre. Solo toca "family" y
    "weight" de las filas: todos los jefes siguen definidos, así que una run guardada encuentra al suyo.

    El sorteo (RunMapPlan, RunEngine.PickBoss) prefiere siempre a un jefe de una familia que todavía no salió. Acá todos los
    jefes de siempre comparten una familia, que los de la ronda 1 ya gastan: desde la ronda 2 solo los del piloto son
    "nuevos", y cuando no quedan se sortea entre todos. Cada jefe del piloto sale en las "rounds" de su fila de
    archetypes.json, una por ronda de sus dos, para que el piloto alcance para todas las rondas. La ronda 1 no cambia: sus
    jefes conservan su peso, y el sorteo de dos jefes distintos da los mismos.
    En el sorteo de relleno pesan 1 los jefes del piloto ya usados y la mitad de las filas de los demás, así casi nunca se
    repite un jefe de siempre en sus dos rondas. En la ronda 8 el piloto sale en la pelea opcional (se sortea antes que el
    jefe final) o como élite de la 7, y el jefe final se sortea parejo entre los otros cinco."""
    spec = mb.load_json(SPEC)
    rounds = {p["id"]: set(p["rounds"]) for p in spec["pilot"] if not p.get("extra")}
    seen, lines = set(), []
    for b in run["bosses"]:
        base = re.sub(r"-r\d$", "", b["id"])
        if base in rounds and set(b["rounds"]) & rounds[base]:
            b["family"] = base
            b["weight"] = 1
            seen.add(base)
            lines.append("r{} {}".format(b["rounds"][0], b["id"]))
            continue
        family = b.get("family", b["id"])
        b["family"] = USUAL
        if b["rounds"] in ([1], [8]):
            continue
        # Un jefe con fila en dos rondas pesa en una sola de las dos, siempre la misma.
        turn = zlib.crc32(family.encode("utf-8")) % 2 == b["rounds"][0] % 2
        b["weight"] = 1 if base in rounds or not turn else min(100, 25 * b.get("weight", 4))
    missing = set(rounds) - seen
    if missing:
        sys.exit("--pilot-bosses: faltan jefes del piloto en la variante: " + ", ".join(sorted(missing)))
    return ["  COMPILACIÓN DE PRUEBA (--pilot-bosses): el mapa sortea primero a " + ", ".join(sorted(lines))]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="valida sin escribir")
    args = parser.parse_args()
    spec, cards = mb.load_json(SPEC), mb.card_facts(overlay=True)
    errors = validate(spec, cards)
    if errors:
        sys.exit("\n".join(errors))
    changed = write(spec, cards, args.check)
    if args.check and changed:
        sys.exit("mazos que no coinciden con archetypes.json (correr archetypes.py): " + ", ".join(changed))
    print("{} arquetipos, {} jefes asignados, {} del piloto; cambiados: {}".format(
        len(spec["archetypes"]), len(spec["assign"]), len(spec["pilot"]), ", ".join(changed) or "ninguno"))


if __name__ == "__main__":
    main()
