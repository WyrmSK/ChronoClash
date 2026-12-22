"""remix 8.19: los lugares del mapa de la run (plugin/Runs/RunPlaces.cs, RunEnginePlaces.cs).

apply_places agrega a la variante el bloque de cada lugar pedido: "market" (mercado negro), "library" (biblioteca prohibida),
"tavern" (taberna) y "sanctuary" (santuario). Cada uno es un nodo de las filas de elección del mapa (solo en runs nuevas) y una
visita de la tienda con pestañas propias. Los números de partida (DEFAULTS) son los mismos que usa el motor con el bloque vacío;
se cambian acá o con las opciones de make_remix.py, no en el código. Se mide con el soak: sim/RunSim (las políticas compran en
los lugares, ChoicePolicy.PlaceTaken).

remix 8.56 (el usuario): las runs nuevas solo traen tienda, biblioteca, laboratorio y herrería ("visits" de remix/tools/map.py). Los
bloques del mercado negro, la taberna y el santuario quedan para las runs guardadas antes, cuyo mapa ya los tiene.

La biblioteca (remix 8.56): cartas de otras clases de cada rareza, de común a legendaria, "perRarity" por rareza y una página por
rareza, empujadas al arquetipo del mazo (una por rareza es una sorpresa). Salen de los pools de la run de las otras clases, los
mismos de "una carta de otra clase" de las ofertas: nunca una neutral, una de la clase de la run ni una que no funcione fuera de
su clase (plugin/Runs/RunEngineOtherClasses.cs). Del 13/12 a la 8.55 vendía 6 legendarias de otras clases ("cards", "stock").
"""
import json

from prices import CARD

DEFAULTS = {
    "market": {
        "curses": ["LOE_007t"],   # Curse of Rafaam's «Cursed!»: 2 de daño al empezar tu turno mientras está en la mano
        "maxCurses": 3,           # maldiciones en el mazo como máximo para seguir pagando con ellas
        "minHealth": 10,          # la vida máxima nunca baja de acá
        "maxPacts": 1,            # pactos por run: cada uno, +1 cristal de maná a cada jefe (con 2, el soak de 8.19 perdía más runs)
        "affixes": 2, "strongAffixes": 3,
        "curseCard": 1, "curseRelic": 2,
        "healthCard": 5, "healthUpgrade": 4, "healthRelic": 8,
        "pactCard": 1, "pactUpgrade": 1,
    },
    "library": {"perRarity": 3, "affixes": 1, "rarity": dict(CARD)},
    "tavern": {
        "gambler": "EX1_095", "innkeeper": "CS2_117",
        # remix 8.39: la tercera salida de la apuesta es una carta rara o mejor de la clase o neutral que va con el arquetipo
        # del mazo (antes una carta dorada; "goldenWeight" se sigue leyendo como "cardWeight").
        "stake": 10, "doubleWeight": 45, "nothingWeight": 35, "cardWeight": 20,
        "trades": 3, "trade": 6,
        "strangerAffixes": 2, "strangerHealth": 4, "healthPrice": 10,
    },
    "sanctuary": {"fights": 3, "health": 5, "transfers": 3, "transfer": 6, "purify": 10},
}


def apply_places(run, places, overrides=None):
    """places: los lugares a prender ("market", "library", "tavern", "sanctuary"); overrides: lugar -> {clave: valor} (None no cambia)."""
    lines = []
    overrides = overrides or {}
    for place in places:
        if place not in DEFAULTS:
            raise SystemExit("places: no conozco " + place + " (hay: " + ", ".join(DEFAULTS) + ")")
        block = json.loads(json.dumps(DEFAULTS[place]))
        for key, value in (overrides.get(place) or {}).items():
            if value is None:
                continue
            if key not in block:
                raise SystemExit(place + ": no conozco " + key + " (hay: " + ", ".join(sorted(block)) + ")")
            block[key] = value
        if place == "market":
            if not block["curses"]:
                raise SystemExit("--market-curses: al menos una maldición")
            if not 0 <= block["maxCurses"] <= 10 or not 0 <= block["maxPacts"] <= 5 or not 1 <= block["minHealth"] <= 100:
                raise SystemExit("market: maxCurses 0..10, maxPacts 0..5, minHealth 1..100")
            lines.append("mercado negro: maldiciones " + ",".join(block["curses"]) + " (hasta " + str(block["maxCurses"]) + "), vida hasta "
                         + str(block["minHealth"]) + ", " + str(block["maxPacts"]) + (" pacto" if block["maxPacts"] == 1 else " pactos"))
        if place == "library":
            if not 1 <= block["perRarity"] <= 3:
                raise SystemExit("--library-stock va de 1 a 3")
            lines.append("biblioteca: " + str(block["perRarity"]) + " cartas de otras clases por rareza, a "
                         + "/".join(str(v) for v in block["rarity"].values()) + " de oro")
        if place == "tavern":
            lines.append("taberna: apuesta " + str(block["stake"]) + " y " + str(2 * block["stake"]) + " de oro (doble, nada o una carta rara o mejor), "
                         + str(block["trades"]) + " trueques")
        if place == "sanctuary":
            if not 1 <= block["fights"] <= 10:
                raise SystemExit("--sanctuary-fights va de 1 a 10")
            lines.append("santuario: bendición por " + str(block["fights"]) + " peleas, traspaso " + str(block["transfer"])
                         + " y purificar " + str(block["purify"]) + " de oro")
        run[place] = block
    return lines
