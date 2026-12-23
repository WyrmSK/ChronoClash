"""Balance (remix/bosses/balance.json): menos reliquias, menos cartas ofrecidas y la base de la Ascensión 6.

Los dos modos van en la misma versión: `python remix/tools/balance.py ENTRADA SALIDA` lee la variante de make_remix.py (loot-v1.json) y escribe
la otra (balance-v1.json), con su propio id: cada modo guarda su run aparte (plugin/RemixMode.cs)."""
import copy
import json
import pathlib
import sys

from boss_power import schedule

ROOT = pathlib.Path(__file__).resolve().parents[2]
SPEC = ROOT / "remix" / "bosses" / "balance.json"


def apply_balance(run):
    spec = json.load(open(SPEC, encoding="utf-8"))
    for key in ("bossPower", "bossMana", "library", "lab", "smithy"):
        if key not in run:
            sys.exit("balance.py necesita el bloque " + key)
    run["id"] = "balance"
    rounds = len(run["rounds"])

    keep = set(spec["playerRelicRounds"])
    base = spec["base"]
    drops = [(d["round"], d["reward"]) for d in base["dropRewards"]]
    for row in run["rounds"]:
        row["rewards"] = [r for r in row["rewards"] if (r != "passiveTreasure" or row["round"] in keep) and (row["round"], r) not in drops]

    # Lo de la Ascensión 6, de base (RunAscensionModifiers.BossHealth: de a 5, desde la ronda 2).
    for boss in run["bosses"]:
        if min(boss["rounds"]) >= 2 and boss.get("health"):
            boss["health"] = min(1000, max(5, int(boss["health"] * (100 + base["bossHealthPercent"]) / 100 / 5 + 0.5) * 5))
    bonus = base["bossManaBonus"]
    mana, now = [], {s["fromRound"]: s["mana"] for s in run["bossMana"]}
    value = 0
    for number in range(1, rounds + 1):
        value = now.get(number, value)
        real = value + (bonus["mana"] if number >= bonus["fromRound"] else 0)
        if not mana or mana[-1]["mana"] != real:
            mana.append({"fromRound": number, "mana": real})
    run["bossMana"] = mana
    run.pop("ascension", None)

    # Ganarle a un jefe mejorado no suma una quinta reliquia: la da solo en una ronda que ya paga una.
    if "map" in run:
        run["map"]["enhancedRelicExtra"] = False

    run["library"]["mixed"] = spec["library"]["mixed"]
    run["lab"].setdefault("stock", {})["perRarity"] = spec["lab"]["perRarity"]
    run["lab"]["stock"]["offer"] = spec["lab"]["offer"]
    run["smithy"]["offer"] = spec["smithy"]["offer"]
    run["smithy"].setdefault("discount", {"currency": "gold"})["price"] = spec["smithy"]["discountPrice"]

    fit = copy.deepcopy(spec["treasureFit"])
    fit.pop("about")
    for key in ("total", "extra", "extraLoudMax"):
        fit[key] = schedule(fit[key], "balance.json " + key, rounds, 10)
    run["bossPower"]["treasureFit"] = fit
    return ["  Balance: reliquias del jugador en las rondas {}; jefes con {} en total, a medida de su mazo; vida de jefe +{}%, maná {}; "
            "biblioteca de {}, laboratorio sin crear, herrería de a {}, poder de héroe a {}".format(
                ", ".join(map(str, sorted(keep))), spec["treasureFit"]["total"], base["bossHealthPercent"],
                ", ".join("{}:{}".format(s["fromRound"], s["mana"]) for s in mana), spec["library"]["mixed"], spec["smithy"]["offer"], spec["smithy"]["discountPrice"])]


if __name__ == "__main__":
    with open(sys.argv[1], encoding="utf-8") as f:
        variant = json.load(f)
    print("\n".join(apply_balance(variant)))
    with open(sys.argv[2], "w", encoding="utf-8", newline="\n") as f:
        json.dump(variant, f, ensure_ascii=False, indent=1)
