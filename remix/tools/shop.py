"""remix 8.5: el oro de la run y la tienda (plugin/Runs/RunShop.cs).

apply_shop agrega el bloque "shop" a la variante y "shop" al final de las recompensas de cada N rondas (nunca la última,
que termina la run). Los precios se escriben enteros, escalados por price_pct (100 = los de RunShopOptions).
"""
from prices import CARD

# Los precios de partida (RunShopOptions): se ajustan con el simulador (sim/RunSim, sección "Economy" del reporte).
# El oro por pelea ganada es win + per_round x la ronda: win era 12 hasta el 12/12; los 6 de más reemplazan el polvo de la run,
# que ya no existe (pagaba 30 cada 2 rondas, 15 de oro a 2 de polvo por 1 de oro: 45 por run; ahora 6 x 7 peleas = 42).
# remix 8.53 (el usuario: sobra oro): win 18 -> 10 y per_round 2 -> 1, de 182 a 98 de oro en las 7 peleas. Los precios quedan.
# remix 8.68 (el usuario: con las visitas sin límite el oro queda corto, +50%): win 10 -> 17, 147 de oro en las 7 peleas.
# remix 8.82 (el usuario, 18/12: los jefes son muy difíciles, "necesitamos rompernos más"): vuelve el de la primera run de oro, 18 y 2, 182.
RARITY = dict(CARD)
TIER = {"common": 3, "rare": 5, "epic": 8, "legendary": 12, "mythic": 16}
FLAT = {"golden": 4, "affix": 2, "remove": 6, "removeStep": 3, "relic": 15}


def apply_shop(run, every=1, start=0, win=17, per_round=1, challenge=30, price_pct=100, cards=6):
    if every < 1 or every > 8:
        raise SystemExit("--shop-every va de 1 a 8")
    if price_pct < 10 or price_pct > 1000:
        raise SystemExit("--shop-prices va de 10 a 1000 (por ciento)")
    if cards < 0 or cards > 12:
        raise SystemExit("--shop-cards va de 0 a 12")

    def scale(value):
        return max(0, int(round(value * price_pct / 100.0)))

    run["shop"] = {
        "gold": {"start": start, "win": win, "perRound": per_round, "challenge": challenge},
        "stock": {"cards": cards, "affixes": 3, "relics": 3, "affixCounts": [50, 35, 15], "golden": 10},
        "prices": dict({"rarity": {k: scale(v) for k, v in RARITY.items()}, "tier": {k: scale(v) for k, v in TIER.items()}},
                       **{k: scale(v) for k, v in FLAT.items()}),
    }
    rounds = []
    for r in run["rounds"]:
        if r["rewards"] and r["round"] % every == 0 and "shop" not in r["rewards"]:
            r["rewards"] = r["rewards"] + ["shop"]
            rounds.append(r["round"])
    return rounds
