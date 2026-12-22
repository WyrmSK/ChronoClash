"""Tesoros pasivos extra del remix: suma los de remix/treasures/passives.json a treasures.passive de una run.

Los tesoros de Kobolds & Catacombs (LOOTA_*) ya vienen en data/runs/loot-v1.json. Este archivo agrega los de las otras
aventuras que el motor implementa (Dalaran Heist, Monster Hunt, Tombs of Terror; ver remix/treasures/passives-inventory.md).
make_remix.py lo llama después de armar los paquetes. También se puede usar solo:

    python remix/tools/extra_passives.py remix/variants/loot-v1.remix.json
"""
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
PASSIVES = ROOT / "remix" / "treasures" / "passives.json"


def extra_passive_ids(path=PASSIVES):
    data = json.load(open(path, encoding="utf-8"))
    if data.get("schemaVersion") != 1:
        sys.exit(str(path) + ": schemaVersion 1 esperado")
    # remix 8.44: una entrada "textOnly" solo cambia el texto de un tesoro que ya está en el pool (Firekeeper's Idol).
    ids = [t["id"] for t in data["passive"] if not t.get("textOnly")]
    if len(ids) != len(set(ids)):
        sys.exit(str(path) + ": ids repetidos")
    return ids


def remix_relic_ids(path):
    """Las reliquias de remix 8.4 ("relics" de remix-treasures.json)."""
    data = json.load(open(path, encoding="utf-8"))
    ids = [t["id"] for t in data.get("relics", [])]
    if len(ids) != len(set(ids)):
        sys.exit(str(path) + ": ids de reliquias repetidos")
    return ids


def remix_active_ids(path):
    """remix 8.44: las reliquias activas ("active": true, Mirror Legion), que van a treasures.active."""
    data = json.load(open(path, encoding="utf-8"))
    return [t["id"] for t in data.get("relics", []) if t.get("active")]


def player_only_ids(path):
    """Las reliquias que un jefe nunca tiene ("playerOnly")."""
    data = json.load(open(path, encoding="utf-8"))
    return [t["id"] for t in data.get("passive", []) + data.get("relics", []) if t.get("playerOnly")]


def apply_remix_relics(run, path):
    """Agrega las reliquias de remix 8.4 al final de treasures.passive (sin repetir). Devuelve cuántas agregó."""
    passive, active = run["treasures"]["passive"], run["treasures"]["active"]
    actives = remix_active_ids(path)
    added = [t for t in remix_relic_ids(path) if t not in passive and t not in actives]
    passive.extend(added)
    more = [t for t in actives if t not in active]
    active.extend(more)
    return len(added) + len(more)


def apply_relic_faces(run, path):
    """Escribe "relicFaces": el nombre (solo las reliquias) y el texto del remix de cada tesoro de remix-treasures.json que
    está en el pool, para el CardDefOverride del plugin (RunRelicFaces.cs). Sin ninguno, no escribe nada. Devuelve cuántas."""
    data = json.load(open(path, encoding="utf-8"))
    pool = run["treasures"]["passive"] + run["treasures"]["active"]
    faces = []
    for t in data.get("passive", []) + data.get("relics", []):
        if t["id"] not in pool:
            continue
        face = {"id": t["id"]}
        if "title" in t:
            face["name"] = t["title"]
        face["text"] = t["text"]
        if t.get("playerOnly"):
            face["playerOnly"] = True
        if t.get("active"):
            face["keepCost"] = True
        faces.append(face)
    if faces:
        run["relicFaces"] = faces
    else:
        run.pop("relicFaces", None)
    return len(faces)


def apply_boss_faces(run, path):
    """remix 8.86: escribe "bossFaces", el texto del remix de las cartas de jefe de "bossCards" (remix-treasures.json) que algún
    jefe de la run tiene en su tablero, dormida (id + "t") o despierta, o como poder de héroe (8.95), y el encantamiento que pone ese poder (9.2, "e"), o que el jefe "hero"
    recibe en la pelea (9.16, Twister). Sin ninguna, no escribe nada. Devuelve cuántas."""
    data = json.load(open(path, encoding="utf-8"))
    boards = {c for b in run.get("bosses", []) for c in b.get("board", [])}
    boards |= {b["hero"][:-1] + kind for b in run.get("bosses", []) if b.get("hero", "").endswith("h") for kind in "pe"}
    heroes = {b["hero"] for b in run.get("bosses", []) if b.get("hero")}
    faces = [{"id": t["id"], "text": t["text"]} for t in data.get("bossCards", [])
             if t["id"] in boards or t["id"] + "t" in boards or t.get("hero") in heroes]
    if faces:
        run["bossFaces"] = faces
    else:
        run.pop("bossFaces", None)
    return len(faces)


def apply_extra_passives(run, path=PASSIVES):
    """Agrega los pasivos extra al final de treasures.passive (sin repetir). Devuelve cuántos agregó."""
    passive = run["treasures"]["passive"]
    added = [t for t in extra_passive_ids(path) if t not in passive]
    passive.extend(added)
    return len(added)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    target = pathlib.Path(sys.argv[1])
    run = json.load(open(target, encoding="utf-8"))
    n = apply_extra_passives(run)
    with open(target, "w", encoding="utf-8", newline="\n") as f:
        json.dump(run, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("{}: +{} pasivos, {} en total".format(target, n, len(run["treasures"]["passive"])))
