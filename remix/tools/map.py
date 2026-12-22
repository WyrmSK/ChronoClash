"""remix 8.12: los números del mapa de la run (plugin/Runs/RunMapRules.cs).

apply_map agrega el bloque "map" a la variante: cada cuánto una fila de peleas ofrece una élite, qué paga la élite y qué paga la
pelea opcional de una fila de elección. Los valores de partida (DEFAULTS) son los mismos que usa el motor sin bloque; se
cambian acá o con las opciones de make_remix.py, no en el código. Se mide con el soak: sim/RunSim (reporte "mapa").

remix 8.19: con enhanced=True (make_remix.py --map-enhanced) agrega también el jefe mejorado (ENHANCED): un jefe de la ronda más
fuerte en todo, en lugar de uno de los dos jefes de una fila de peleas sin élite, que paga una reliquia de jefe. Solo en el mapa
nuevo (versión 6 del layout); sin la opción el motor no arma ninguno.

remix 8.39 (el usuario: las peleas opcionales nunca se eligen): "optionalFights": False saca la pelea opcional de las filas de
elección, que quedan con sus dos visitas. Es el único valor de DEFAULTS distinto del motor (que sin bloque las deja): el remix
las apaga. Vale para las runs nuevas (versión 7 del layout); una run guardada antes conserva las suyas. --map-optional-fights
(make_remix.py) las vuelve a poner.

remix 8.53 (el usuario: la élite y el jefe mejorado se parecen demasiado): "elites": False saca las élites del mapa, y el mapa trae
de enhancedMin a enhancedMax jefes mejorados en lugar de una tirada por fila. Vale para las runs nuevas (versión 8 del layout): una
run guardada antes conserva su mapa, que se rearma con eliteChance y enhancedChance, así que esos dos números no se tocan. El jefe
mejorado paga lo que pagaba la élite, tres reliquias de "enhancedRarity" a elegir.

remix 8.56 (el usuario: el campamento, la taberna y el mercado negro salen del mapa): "visits" nombra las visitas entre las que sortean
las filas de elección. Vale para las runs nuevas (versión 9 del layout): una run guardada antes conserva su mapa y sus nodos viejos se
abren igual, así que los bloques "market", "tavern", "sanctuary" y "camp" siguen en la variante.

remix 9.2 (el usuario: "hay jefes que se repiten los poderes de héroe"): "samePower" agrupa los poderes de héroe que hacen lo mismo. Un
mapa trae como mucho un jefe de cada grupo, como ya pasaba con las versiones de un mismo jefe. Vale para las runs nuevas (versión 10
del layout); no cambia ningún poder.

remix 9.3 (el usuario: un nodo de entrenamiento entre la batalla 1 y la 2): apply_training (make_remix.py --training) agrega el
bloque "training" con los tres poderes de héroe especiales de cada clase (remix/heropowers/training.json). Vale para las runs
nuevas (versión 11 del layout).
"""

import json
from pathlib import Path

TRAINING = Path(__file__).resolve().parents[1] / "heropowers" / "training.json"

DEFAULTS = {
    "eliteChance": 33,        # % de filas de peleas (de la ronda eliteFirstRound a la anterior al jefe final) con una élite
    "eliteFirstRound": 2,     # nunca en la ronda 1
    "eliteTierBonus": 1,      # la élite es un jefe del nivel de la ronda siguiente
    "eliteGoldPercent": 150,  # % del oro de la ronda
    "eliteRelic": True,       # además, una reliquia a elegir
    "optionalGoldPercent": 60,
    "optionalHealth": 0,      # vida máxima por pelea opcional ganada: solo si el soak dice que queda equilibrado
    "optionalRewards": ["LootPick"],
    "optionalFights": False,  # remix 8.39: sin pelea opcional en las filas de elección (el motor, sin bloque, la pone)
    "visits": ["shop", "library", "lab", "smithy"],  # remix 8.56: las únicas visitas de una run nueva (el motor, sin lista, todas)
    "samePower": [            # remix 9.2: poderes que hacen lo mismo, uno de cada grupo por mapa
        ["LOOTA_BOSS_41p", "BRMA01_2", "ULDA_BOSS_48p", "LOOTA_BOSS_22p"],  # invocan del mazo: Whompwhisker, Coren Direbrew, Ilza Grimdrum, Tad
        ["LOOTA_BOSS_17p", "GILA_BOSS_47p"],   # gritos de batalla x2: Battlecrier Jin'zo, Shudderwock
        ["LOOTA_BOSS_46p", "ULDA_BOSS_07p"],   # +1/+1 a sus esbirros: Fungalmancer Flurgl, Squeamlish
        ["LOOTA_BOSS_06p", "LOOTA_BOSS_29p", "GILA_BOSS_56p"],  # transforman en uno más caro: Blackseed, Face Collector
    ],
}

ENHANCED = {
    "elites": False,              # remix 8.53: sin élites en las runs nuevas
    "enhancedMin": 1,             # remix 8.53: cuántos jefes mejorados trae el mapa de una run nueva (desde enhancedFirstRound)
    "enhancedMax": 2,
    "enhancedRarity": "legendary",  # remix 8.53: las tres reliquias a elegir son de esta rareza (las que pagaba la élite)
    "enhancedChance": 30,         # solo runs guardadas (layouts 6 y 7): % de filas sin élite con uno
    "enhancedFirstRound": 3,
    "enhancedTierBonus": 1,       # pelea con los afijos, las doradas, el maná y la mejora de mazo de la ronda siguiente
    "enhancedHealthPercent": 50,  # % más de vida
    "enhancedMana": 1,            # maná inicial de más
    "enhancedAffixPoints": 4,     # puntos de afijos de jefe de más: más afijos y de rangos más altos
    "enhancedRelics": 1,          # arranca con sus propias reliquias (remix/bosses/relics.json)
    "enhancedGoldPercent": 150,   # % del oro de la ronda
    "enhancedRelic": True,        # paga una reliquia a elegir (enhancedRarity; sin ella, las de los jefes, la suya primero)
}


def apply_training(run):
    run["training"] = json.loads(TRAINING.read_text(encoding="utf-8"))["byClass"]
    return run["training"]


def apply_map(run, enhanced=False, **overrides):
    block = dict(DEFAULTS)
    if enhanced:
        block.update(ENHANCED)
    for key, value in overrides.items():
        if value is None:
            continue
        if key not in block:
            raise SystemExit("map: no conozco " + key + " (hay: " + ", ".join(sorted(block)) + ")")
        block[key] = value
    if not 0 <= block["eliteChance"] <= 100:
        raise SystemExit("--map-elite-chance va de 0 a 100")
    if enhanced and not 0 <= block["enhancedChance"] <= 100:
        raise SystemExit("--map-enhanced-chance va de 0 a 100")
    if enhanced and not 0 <= block["enhancedMin"] <= block["enhancedMax"]:
        raise SystemExit("map: enhancedMin va de 0 a enhancedMax")
    run["map"] = block
    return block
