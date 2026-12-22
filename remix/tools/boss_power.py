"""Jefes más fuertes por regla (remix 8.9 y 8.19), de remix/bosses/boss-power.json.

make_remix.py lo llama con --boss-affix-floor (bossAffixes.floor; necesita --boss-affixes) y --boss-deck-upgrade
(bossDeckUpgrade en la raíz), y desde remix 8.19 con --boss-hand, --boss-comeback, --boss-treasures y --boss-curve-fix
(el bloque "bossPower" en la raíz; plugin/Runs/RunBossPower.cs). Sin los flags no escribe nada."""
import json
import pathlib
import sys

SPEC = pathlib.Path(__file__).resolve().parents[1] / "bosses" / "boss-power.json"
# Etiquetas de las cartas curadas (remix/pool/picks) que lee bossPower: limpiezas, remoción, daño directo y Cargar.
TAGS = ("aoe", "removal", "burn", "charge")


def _plain(block):
    return {k: v for k, v in block.items() if k not in ("about", "reasons")}


def schedule(text, flag, rounds, top, key="cards", bottom=0):
    """'4:1,6:2' -> [{"fromRound": 4, key: 1}, ...]: rondas de 1 a `rounds` en orden creciente, valores de `bottom` a `top`.
    Los tramos de --boss-mana (desde 8.37 admite -1 a -3: el jefe juega con ese maná de menos), --boss-golden y los de
    bossPower (plugin/Runs/RunBossPower.cs, RunSchedule)."""
    steps = []
    for step in text.split(","):
        try:
            start, value = (int(x) for x in step.split(":"))
        except ValueError:
            sys.exit("{}: cada tramo es RONDA:{}, por ejemplo 3:1,6:2".format(flag, "MANÁ" if key == "mana" else "CARTAS"))
        if not 1 <= start <= rounds or not bottom <= value <= top or (steps and start <= steps[-1]["fromRound"]):
            sys.exit("{}: rondas de 1 a {} en orden creciente, {} de {} a {}".format(flag, rounds, "maná" if key == "mana" else "cartas", bottom, top))
        steps.append({"fromRound": start, key: value})
    return steps


def _steps(steps):
    return ", ".join("{} desde la ronda {}".format(s["cards"], s["fromRound"]) for s in steps)


def apply_boss_power(run, affix_floor=False, deck_upgrade=False, hand="", comeback="", treasures="", curve_fix=0, picks=None,
                     mana_cap=-1, no_hand_discount=False, refill=""):
    """Escribe los bloques pedidos en la definición `run` (in place). Devuelve líneas de resumen.

    hand, comeback, treasures: tramos RONDA:CARTAS (vacío: no); curve_fix: la ronda desde la que se arregla la curva (0: no);
    picks: las cartas curadas por clase (make_remix.load_picks), para las etiquetas que lee bossPower.
    remix 8.23: mana_cap (0 a 10; -1: no) reparte el maná extra del jefe (empieza con ese tope, el resto llega después);
    no_hand_discount: la mano extra no lleva afijos que bajan el coste; refill "RONDA:MANO:CARTAS": relleno de mano."""
    if not (affix_floor or deck_upgrade or hand or comeback or treasures or curve_fix or mana_cap >= 0 or no_hand_discount or refill):
        return []
    with open(SPEC, encoding="utf-8") as f:
        spec = json.load(f)
    lines = []
    if affix_floor:
        if "bossAffixes" not in run:
            sys.exit("--boss-affix-floor necesita --boss-affixes")
        run["bossAffixes"]["floor"] = _plain(spec["affixFloor"])
        floor = run["bossAffixes"]["floor"]
        lines.append("  piso de afijos de jefe: un {} en cada carta sin afijo, desde la ronda {}".format(floor["tier"], floor.get("fromRound", 1)))
    if deck_upgrade:
        run["bossDeckUpgrade"] = _plain(spec["deckUpgrade"])
        up = run["bossDeckUpgrade"]
        lines.append("  mazos de jefe que crecen: cambios por ronda {}; hasta +{} de maná; {} paquetes de tema{}".format(
            "/".join(str(n) for n in up["swaps"]), "/".join(str(n) for n in up["costGain"]), up["themeBuckets"],
            "; jefes curados: " + "/".join(str(n) for n in up["plannedSwaps"]) if up.get("plannedSwaps") else ""))
    rounds = len(run["rounds"])
    power = {}
    if curve_fix:
        if not 1 <= curve_fix <= rounds:
            sys.exit("--boss-curve-fix: una ronda de 1 a {}".format(rounds))
        power["curveFix"] = dict({"fromRound": curve_fix}, **_plain(spec["curveFix"]))
        fix = power["curveFix"]
        lines.append("  curva del jefe desde la ronda {}: como mucho {} cartas de 7+ y {} de 6+ (el resto, esbirros de {} a {}); "
                     "al menos {} esbirros de {} o menos".format(curve_fix, fix["maxCost7"], fix["maxCost6"], fix["fillMin"], fix["fillMax"],
                                                                fix["earlyMinions"], fix["earlyCost"]))
    if comeback:
        power["comeback"] = schedule(comeback, "--boss-comeback", rounds, 10)
        lines.append("  limpiezas de mesa del jefe: " + _steps(power["comeback"]))
    if hand:
        power["hand"] = schedule(hand, "--boss-hand", rounds, 10)
        lines.append("  cartas de más en la mano del jefe (en curva, sin daño directo ni Cargar): " + _steps(power["hand"]))
    if treasures:
        power["treasures"] = schedule(treasures, "--boss-treasures", rounds, 10)
        power["treasureWithheld"] = list(spec["treasures"]["withheld"])
        # remix 8.37: primero los de mesa y recursos; el jefe final (su ronda, no una élite de ese escalón) suma "final" más.
        power["treasurePrefer"] = list(spec["treasures"].get("prefer", []))
        power["finalTreasures"] = int(spec["treasures"].get("final", 0))
        # remix 8.39: como mucho uno que sobre todo cura, suma vida o armadura o solo defiende, nunca de "prefer".
        power["treasureSustain"] = list(spec["treasures"].get("sustain", []))
        # remix 8.44: un jefe de mesa ancha (tótems, fichas) sin Band of Bees, con otro tesoro fuerte primero.
        # remix 8.49: la primera ronda en que un jefe puede tener cada tesoro (Bronze Signet desde la 7).
        if spec["treasures"].get("minRound"):
            power["treasureMinRound"] = dict(spec["treasures"]["minRound"])
        if spec["treasures"].get("swarm"):
            power["treasureSwarm"] = dict(spec["treasures"]["swarm"])
        lines.append("  tesoros del jugador para el jefe: {}; el jefe final, {} más; primero {}; como mucho uno de {}; nunca {}".format(
            _steps(power["treasures"]), power["finalTreasures"], ", ".join(power["treasurePrefer"]) or "ninguno",
            ", ".join(power["treasureSustain"]) or "ninguno", ", ".join(power["treasureWithheld"])))
    if mana_cap >= 0:
        if mana_cap > 10:
            sys.exit("--boss-mana-cap: de 0 a 10")
        power["manaSpread"] = {"cap": mana_cap}
        lines.append("  maná del jefe repartido: empieza con como mucho +{} y el resto llega de a un cristal al inicio de su 3.er, 4.o, 5.o... turno "
                     "(los pactos van encima, sin tope)".format(mana_cap))
    if no_hand_discount:
        power["noHandDiscount"] = list(spec["noHandDiscount"]["affixes"])
        lines.append("  la mano extra del jefe no lleva afijos que bajan el coste ({}): se cambian por otro afijo de la carta".format(
            ", ".join(power["noHandDiscount"])))
    if refill:
        try:
            start, held, cards = (int(x) for x in refill.split(":"))
        except ValueError:
            sys.exit("--boss-refill: RONDA:MANO:CARTAS, por ejemplo 3:2:1")
        if not 1 <= start <= rounds or not 0 <= held <= 9 or not 1 <= cards <= 5:
            sys.exit("--boss-refill: ronda de 1 a {}, mano de 0 a 9, cartas de 1 a 5".format(rounds))
        power["refill"] = {"fromRound": start, "hand": held, "cards": cards}
        lines.append("  relleno de mano del jefe: desde la ronda {}, tras su robo normal, si tiene {} cartas o menos y su mazo no está vacío, "
                     "roba {} más (nunca fatiga)".format(start, held, cards))
    if power and "plan" in spec:
        # remix 8.37 (RunBossPlan): qué carta toma un cambio del mazo del jefe: de su plan y la más fuerte.
        power["plan"] = _plain(spec["plan"])
        lines.append("  plan de los mazos de jefe: los cambios toman cartas de su plan, las más fuertes primero ({})".format(
            ", ".join("{} {:+d}".format(t, w) for t, w in sorted(power["plan"]["power"].items(), key=lambda kv: -kv[1]))))
    if power:
        if picks is None:
            sys.exit("bossPower necesita las cartas curadas (sus etiquetas)")
        cards = [c for cls, group in sorted(picks.items()) if not cls.startswith("_") for c in group]
        power["tags"] = {t: sorted({c["id"] for c in cards if t in c["tags"]}) for t in TAGS}
        run["bossPower"] = power
    return lines
