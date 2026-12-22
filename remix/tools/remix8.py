"""Opciones de remix.8 en la definición de la run (plugin/Runs/RunRemixOptions.cs). Todas apagadas por defecto: sin sus
flags de make_remix.py, la variante sale igual que la de remix.7.

- "tripleMerge": tres copias normales de un esbirro del mazo se fusionan en una dorada (doble de ataque y vida, Battlecry y
  Deathrattle dos veces). Nunca un tesoro.
- "anomalies": una regla para toda la partida, para el jugador y el jefe, sorteada con la semilla de la run (una por run, o
  una nueva cada N rondas). Las "hostiles" son las únicas en Ascension 10 (hostileAnomaly). Con "choose" (--anomaly-choose,
  remix.8.3) la run arranca eligiendo 1 de 3 o ninguna, para toda la run.
- "heroPowers": elegir 1 de 3 poderes de héroe de la clase al empezar la run ("choose"), o uno al azar ("random"). Los datos
  son remix/heropowers/heropowers.json; el básico de la clase es una opción más (elegirlo deja el del héroe).
- "challenges": al empezar la run, 1 de 3 desafíos opcionales (cartas del cliente con el texto cambiado). Cumplido, la
  ronda siguiente empieza con el regalo: 1 de 3 cartas del mazo con un afijo legendario, y 30 de oro con la tienda o una
  oferta de reliquia sin ella (remix 8.5). Necesita los afijos.
- "classShare" (remix.8.3): cada carta ofrecida (draft, elección suelta, botín en paquetes o en elecciones) es de la clase
  del héroe con esa probabilidad y neutral si no, con el mismo sorteo sembrado; si un lado no tiene cartas, sale del otro.
  Sin el flag, el sorteo de siempre (clase y neutrales mezcladas, que daba demasiadas neutrales).
- "classMix" (remix 8.17, usuario: "siempre 2 cartas de tu clase y 1 neutral"): cada oferta de 3 cartas (draft, elección
  suelta, botín en elecciones o en paquetes) trae exactamente C de la clase y N neutrales, primero las de la clase (8.19); los
  paquetes, pools y los arquetipos del mazo siguen eligiendo las cartas. Si un lado se queda sin cartas, ese lugar sale del
  otro y el log lo dice (RUN_CLASS_MIX). Manda sobre classShare en esas ofertas; la tienda y el lab siguen con classShare.
- "otherClasses" (remix 8.39, usuario: "le da un poco de sazón a las runs"; --other-classes): la carta que no es de la clase
  (el lugar neutral de classMix, o la que classShare sortea neutral: también las cartas de la tienda, no el lab) se sortea
  primero entre neutral y cada una de las otras clases, todas con la misma chance (nunca la clase propia ahí), y después
  sale de ese lado con el arquetipo del mazo: de otra clase, una que va con el arquetipo mientras la clase tenga (un Chamán
  de múrlocs al que le toca Paladín recibe un múrloc de Paladín). Solo cartas de los pools de la run que funcionan fuera de
  su clase: nunca una carta de héroe ni de Galakrond o Invocar (plugin/Runs/RunEngineOtherClasses.cs).

Ascension, reliquias y afijos de jefe los escribe make_bosses.py (--ascension, --boss-relics, --boss-affixes).
"""

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

# remix/anomalies/inventory.md: las 34 hechas, menos Battle Scars (ULDA_720) y Multiclassing (ULDA_729), cuya regla es de la
# run y la run todavía no aplica. Angelic Presence (ULDA_709) no está hecha.
ANOMALIES = ["DALA_8{}".format(n) for n in range(50, 68)] + [
    "ULDA_702", "ULDA_705", "ULDA_706", "ULDA_707", "ULDA_708", "ULDA_710", "ULDA_711", "ULDA_712", "ULDA_713", "ULDA_714",
    "ULDA_715", "ULDA_719", "ULDA_721", "ULDA_724"]

# Propuesta: las que castigan a un mazo armado (lo diluyen, lo mezclan con el del jefe o le sacan el control) más de lo que
# lo ayudan. Ogreish, Hallucinating, Dizzying Blows, No-Face, Holograms, In the Face, Aleatory, Loot-Filled, Booms Away.
HOSTILE = ["DALA_861", "DALA_863", "ULDA_708", "ULDA_706", "ULDA_712", "ULDA_714", "ULDA_721", "ULDA_702", "ULDA_705"]


def hero_powers(pick="choose"):
    data = json.load(open(ROOT / "remix" / "heropowers" / "heropowers.json", encoding="utf-8"))
    return {"pick": pick, "byClass": data["byClass"], "basic": data["basic"], "any": data["any"]}


def _affix_info(run):
    affixes = run.get("affixes")
    if not affixes:
        return False, False, False
    legendary = any("legendary" in tiers for tiers in affixes.get("pools", {}).values())
    return True, legendary, affixes.get("deckBias", True)


def hoarder_goal(run):
    """Lo que pide affix-hoarder. Con la curva de chance de siempre (10 a 35 % hasta la ronda 4) pide 4 cartas con afijo.
    Con la chance al 100 % toda carta ofrecida trae uno y "4 cartas con afijo" se cumple solo (el draft da 10): ahí cuentan
    solo las cartas con un afijo raro o mejor. Hasta la victoria 5 se eligen unas 25 cartas (draft, botín y cardPick) con el
    20 a 40 % de rango raro o mejor por carta: eligiendo al azar salen unas 6, eligiendo el mejor rango de cada oferta unas
    13 (con draft) u 8 (sin draft). La meta (remix 8.5, más fácil: antes 6, y 10 o 6), 7 con draft y 4 sin él, se cumple
    eligiendo por rango a veces."""
    affixes = run.get("affixes") or {}
    chances = affixes.get("chance", 0)
    maxed = all(c >= 100 for c in (chances if isinstance(chances, list) else [chances]))
    if not maxed:
        return {"affixedAtLeast": 4}
    return {"affixedAtLeast": 7 if affixes.get("draft") else 4, "affixTier": "rare"}


# Las cartas que muestran los desafíos: los 4 contratos de Unidentified Contract (hechizos sin colección). El plugin les
# cambia el texto mientras la oferta está en pantalla (remix-client-spike). remix 8.5: metas más fáciles (mazo de 20, hasta 2
# tesoros pasivos: el tesoro de cada ronda de --relic-every-round hacía imposible "ninguno", 1 dorado) y un premio mayor: el
# afijo y, con la tienda, su oro (shop.gold.challenge, 30); sin tienda, una oferta de reliquia después del afijo ("relic").
def challenges(run, triple_merge):
    affixes, legendary, _ = _affix_info(run)
    if not affixes:
        raise SystemExit("--challenges necesita los afijos (--affixes o --legendary-affixes): el premio es un afijo")
    rounds = len(run["rounds"])
    items = [
        {"id": "lean-deck", "card": "DAL_366t1", "atWin": min(5, rounds - 1), "deckAtMost": 20},
        {"id": "no-treasure", "card": "DAL_366t2", "atWin": min(4, rounds - 1), "passivesAtMost": 2},
        {"id": "affix-hoarder", "card": "DAL_366t4", "byWin": min(5, rounds - 1), **hoarder_goal(run)},
    ]
    if triple_merge:
        items.insert(2, {"id": "golden-pair", "card": "DAL_366t3", "byWin": min(6, rounds - 1), "goldenAtLeast": 1})
    return {"offer": 3, "gift": "legendary" if legendary else "epic", "relic": True, "list": items}


def apply_remix8(run, triple_merge=False, anomalies=False, anomaly_every=0, hero_power_pick=None,
                 challenges_on=False, class_share=None, boss_deck_size=None, anomaly_choose=False, class_mix=None,
                 other_classes=False):
    """Escribe en la variante las opciones pedidas y devuelve las líneas del resumen."""
    lines = []
    if boss_deck_size:
        # Remix 8.90 (usuario, 18/12): un mínimo por ronda; si tu mazo tiene más cartas, las mismas (remix 8.92). De la 8.74 a la 8.89 eran las mismas cartas
        # que vos (saltear no costaba nada); hasta la 8.73 estos números eran un mínimo, y un mazo tuyo más grande lo subía.
        if any(n < 1 for n in boss_deck_size):
            raise SystemExit("--boss-deck-size: al menos 1 carta por ronda")
        run["bossDeckSize"] = list(boss_deck_size)
    lines.append("  mazo del jefe: " + ("al menos {} cartas por ronda (las tuyas si tenés más), entero después".format("/".join(map(str, boss_deck_size)))
                                        if boss_deck_size else "el suyo entero"))
    if class_share is not None:
        if not 0 <= class_share <= 1:
            raise SystemExit("--class-share va de 0 a 1")
        run["classShare"] = class_share
        lines.append("  cartas ofrecidas: {:g} % de la clase, el resto neutrales".format(class_share * 100))
    else:
        lines.append("  cartas ofrecidas: clase y neutrales mezcladas (sin --class-share)")
    if class_mix is not None:
        try:
            cls, neutral = (int(x) for x in class_mix.split(":"))
        except ValueError:
            raise SystemExit("--class-mix va como C:N, por ejemplo 2:1")
        if cls < 0 or neutral < 0 or cls + neutral != 3:
            raise SystemExit("--class-mix: C y N van de 0 a 3 y suman 3 (las cartas de una oferta)")
        run["classMix"] = {"class": cls, "neutral": neutral}
        lines.append("  ofertas de 3 cartas: siempre {} de la clase y {} neutral{}".format(cls, neutral, "" if neutral == 1 else "es"))
    if other_classes:
        if class_mix is None and class_share is None:
            raise SystemExit("--other-classes necesita --class-mix o --class-share (el lugar que no es de la clase)")
        run["otherClasses"] = True
        lines.append("  la carta que no es de la clase: neutral o de otra clase, cada una con la misma chance (remix 8.39)")
    if triple_merge:
        run["tripleMerge"] = True
    lines.append("  fusión por triple: " + ("sí (3 copias de un esbirro, hechizo o arma -> 1 dorada)" if triple_merge else "no"))
    if anomalies:
        if anomaly_every < 0 or anomaly_every > len(run["rounds"]):
            raise SystemExit("--anomaly-every va de 0 a la cantidad de rondas")
        if anomaly_choose and anomaly_every != 0:
            raise SystemExit("--anomaly-choose deja una anomalía para toda la run: no va con --anomaly-every")
        run["anomalies"] = {"pool": list(ANOMALIES), "hostile": list(HOSTILE), "every": anomaly_every}
        if anomaly_choose:
            run["anomalies"]["choose"] = True
        lines.append("  anomalías: {} ({} hostiles), {}".format(
            len(ANOMALIES), len(HOSTILE), "elegir 1 de 3 o ninguna al empezar, para toda la run" if anomaly_choose
            else "una por run" if anomaly_every == 0 else "una nueva cada {} rondas".format(anomaly_every)))
    else:
        if anomaly_choose:
            raise SystemExit("--anomaly-choose necesita --anomalies")
        lines.append("  anomalías: no")
    if hero_power_pick:
        run["heroPowers"] = hero_powers(hero_power_pick)
        lines.append("  poder de héroe: " + ("elegir 1 de 3 al empezar" if hero_power_pick == "choose" else "uno al azar por run"))
    else:
        lines.append("  poder de héroe: el de la clase")
    if challenges_on:
        run["challenges"] = challenges(run, triple_merge)
        lines.append("  desafíos: {} (premio: afijo {}, y 30 de oro con --shop o una reliquia sin ella)".format(
            ", ".join(c["id"] for c in run["challenges"]["list"]), run["challenges"]["gift"]))
    else:
        lines.append("  desafíos: no")
    return lines
