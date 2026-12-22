"""remix 8.44: la lista de reliquias de la run (remix/treasures/relics.json; plugin/Runs/RunRelicRules.cs).

apply_relic_list deja los pools de tesoros de la variante exactamente en las reliquias de la lista (las 160: las que decidió
el usuario el 14/12 y las del 8.57), con su rareza, sus clases y las probabilidades por ronda, y marca "fightsOnly": las reliquias solo salen
de las peleas (ni la tienda, ni los eventos, ni el mercado negro). make_remix.py la llama con --relic-list, después de sumar
los pasivos extra y las reliquias del remix (cada id de la lista tiene que venir de alguna de esas fuentes).
"""
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
RELICS = ROOT / "remix" / "treasures" / "relics.json"
RARITIES = ("common", "rare", "epic", "legendary")
CLASSES = ("DEATHKNIGHT", "DEMONHUNTER", "DRUID", "HUNTER", "MAGE", "PALADIN", "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR")


def load(path=RELICS):
    data = json.load(open(path, encoding="utf-8"))
    if data.get("schemaVersion") != 1:
        sys.exit(str(path) + ": schemaVersion 1 esperado")
    relics = data["relics"]
    ids = [r["id"] for r in relics]
    if len(ids) != len(set(ids)):
        sys.exit(str(path) + ": ids repetidos")
    for r in relics:
        if r["kind"] not in ("passive", "active"):
            sys.exit(str(path) + ": " + r["id"] + ": kind passive o active")
        if r["rarity"] not in RARITIES:
            sys.exit(str(path) + ": " + r["id"] + ": rareza desconocida " + r["rarity"])
        bad = [c for c in r.get("classes", []) if c not in CLASSES]
        if bad:
            sys.exit(str(path) + ": " + r["id"] + ": clase desconocida " + ", ".join(bad))
        if r["kind"] == "active" and r.get("classes"):
            sys.exit(str(path) + ": " + r["id"] + ": las activas son todas neutrales")
    for row in data["odds"]:
        total = sum(row.get(k, 0) for k in RARITIES)
        if total != 100:
            sys.exit(str(path) + ": las probabilidades desde la ronda {} suman {}, no 100".format(row["fromRound"], total))
    return data


def picked(data):
    return data["picks"]


def suits_block(suits, passive):
    """remix 8.68: lo que premia cada pasiva, con cada {"school": n} cambiado por los hechizos de esa escuela (facts, tag 1635)."""
    facts = json.load(open(ROOT / "facts" / "violet-hold-2026-09.json", encoding="utf-8"))
    pool = {c["id"] for path in (ROOT / "remix" / "pool" / "picks").glob("*.json") for c in picked(json.load(open(path, encoding="utf-8")))}
    schools = {}
    for c in facts["cards"] + facts.get("overlay", {}).get("cards", []):
        tags = dict(map(tuple, c.get("tags", [])))
        if tags.get(202) == 5 and tags.get(1635) and c["id"] in pool:
            schools.setdefault(tags[1635], set()).add(c["id"])
    relics = {}
    for id, suit in suits["relics"].items():
        if id not in passive:
            sys.exit("relics.json: suits: no es una pasiva de la lista: " + id)
        relics[id] = dict(suit, match=[{"cards": sorted(schools[m["school"]])} if "school" in m else m for m in suit["match"]])
    return dict(suits, relics=relics)


def apply_relic_list(run, available, path=RELICS):
    """Pone los pools de la lista. available: los ids que las fuentes ya trajeron (pasivos y activos). Devuelve un resumen."""
    data = load(path)
    relics = data["relics"]
    missing = [r["id"] for r in relics if r["id"] not in available]
    if missing:
        sys.exit("--relic-list: sin tesoro en las fuentes: " + ", ".join(missing))
    treasures = run["treasures"]
    passive = [r["id"] for r in relics if r["kind"] == "passive"]
    active = [r["id"] for r in relics if r["kind"] == "active"]
    gone = [t for t in treasures["passive"] + treasures["active"] if t not in passive and t not in active]
    treasures["passive"] = passive
    treasures["active"] = active
    if "doubleStartingHealth" in treasures:
        treasures["doubleStartingHealth"] = [t for t in treasures["doubleStartingHealth"] if t in passive]
    classes = {r["id"]: r["classes"] for r in relics if r.get("classes")}
    neutral = [t for t in passive if t not in classes]
    treasures["passiveByClass"] = {c["class"]: neutral + [t for t in passive if c["class"] in classes.get(t, [])]
                                   for c in run["classes"]}
    treasures["rarity"] = {r["id"]: r["rarity"] for r in relics}
    treasures["rarityOdds"] = [dict(row) for row in data["odds"]]
    treasures["classes"] = classes
    treasures["fightsOnly"] = True
    if data.get("suits"):
        treasures["suits"] = suits_block(data["suits"], passive)
    if data.get("eliteRarity"):
        if data["eliteRarity"] not in RARITIES:
            sys.exit(str(path) + ": eliteRarity: rareza desconocida")
        if data.get("eliteSlots", 1) not in (1, 2, 3):
            sys.exit(str(path) + ": eliteSlots va de 1 a 3")
        treasures["guaranteedRarityAfterElite"] = data["eliteRarity"]
        treasures["guaranteedSlotsAfterElite"] = data.get("eliteSlots", 1)
        if data.get("eliteActiveSlots", 0) not in (0, 1, 2, 3):
            sys.exit(str(path) + ": eliteActiveSlots va de 0 a 3")
        treasures["guaranteedActiveSlotsAfterElite"] = data.get("eliteActiveSlots", 0)
    # La tienda no vende reliquias (el motor tampoco las ofrece con "fightsOnly").
    if "shop" in run:
        run["shop"]["stock"]["relics"] = 0
    return {"passive": len(passive), "active": len(active), "classes": len(classes), "gone": gone}
