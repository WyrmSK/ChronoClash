"""remix 8.6: el laboratorio de la run (plugin/Runs/RunLab.cs), pagado con el oro de la run.

apply_lab agrega el bloque "lab" a la variante y "lab" al final de las recompensas de cada N rondas (nunca la última, que
termina la run). Con la tienda en la misma ronda, las dos van en una sola visita: las pestañas de la tienda y las del
laboratorio. Los precios se escriben enteros, escalados por price_pct (100 = los de RunLabOptions).

Desde el 12/12 la run no tiene polvo ("sacar el dust, todo se mueve con oro"): fabricar y duplicar se pagan con oro y
desencantar paga oro, a la mitad de los números que tenía el polvo (2 de polvo = 1 de oro). Las peleas ya no pagan polvo; lo
que pagaban (30 cada 2 rondas, 15 de oro) se sumó al oro por pelea (remix/tools/shop.py). Por eso el laboratorio necesita la
tienda: su oro es el de la tienda.
"""
from prices import CARD, LEGENDARY

# Los precios de partida (RunLabOptions), en oro: fabricar por rareza, desencantar por rareza (+ AFFIX por afijo que tenía la
# carta); duplicar cuesta lo que fabricar (remix 8.15). TIER (afijo por nivel) ya no lo usa ningún precio. Son los del polvo a
# la mitad, redondeados para arriba; se ajustan con el simulador (sim/RunSim, sección "Economy" del reporte).
CRAFT = {"COMMON": 5, "RARE": 10, "EPIC": 20, "LEGENDARY": LEGENDARY}
# remix 9.15 (el usuario, 20/12: "desencantar da muy poco oro"): paga dos tercios de lo que cuesta comprar la carta (4/6/9/20; antes
# 2/3/6/13), así nunca conviene comprar para desencantar.
DISENCHANT = {k: round(v * 2 / 3) for k, v in CARD.items()}
TIER = {"common": 3, "rare": 4, "epic": 6, "legendary": 10, "mythic": 15}
AFFIX = 1


def apply_lab(run, every=1, price_pct=100, per_rarity=3):
    if "shop" not in run:
        raise SystemExit("--lab necesita --shop: el laboratorio se paga con el oro de la run")
    if every < 1 or every > 8:
        raise SystemExit("--lab-every va de 1 a 8")
    if price_pct < 10 or price_pct > 1000:
        raise SystemExit("--lab-prices va de 10 a 1000 (por ciento)")
    if per_rarity < 0 or per_rarity > 6:
        raise SystemExit("--lab-cards va de 0 a 6")

    def scale(value):
        return max(0, int(round(value * price_pct / 100.0)))

    run["lab"] = {
        # remix 8.43 (el usuario, 14/12): todo ilimitado mientras haya oro, salvo desencantar (una vez por visita). -1 = sin tope.
        "stock": {"perRarity": per_rarity, "crafts": -1, "disenchants": 1},
        # Desencantar paga: no se escala con los precios.
        "prices": {"craft": {k: scale(v) for k, v in CRAFT.items()}, "disenchant": dict(DISENCHANT),
                   "tier": {k: scale(v) for k, v in TIER.items()}, "affix": AFFIX},
    }
    rounds = []
    for r in run["rounds"]:
        if r["rewards"] and r["round"] % every == 0 and "lab" not in r["rewards"]:
            r["rewards"] = r["rewards"] + ["lab"]
            rounds.append(r["round"])
    return rounds
