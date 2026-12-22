"""Fase 0 del remix: variante de Dungeon Run cuyo jefe de la ronda 1 es un mazo de bot normal.

Lee data/runs/loot-v1.json y data/npc/decks-v1.json, saca a los jefes que solo pelean en la ronda 1
(Giant Rat, Wee Whelp, Bink the Burglar) y pone en su lugar un único jefe hecho con un mazo de bot:
héroe y poder de héroe estándar, mazo de 30 cartas de data/npc. El resto de la run queda igual.

Uso (desde la raíz del repo):
    python remix/tools/make_bot_round1.py                      # escribe remix/variants/loot-v1.bot-round1.json
    python remix/tools/make_bot_round1.py --deck npc-token-druid --out <archivo>

La variante no reemplaza nada por sí sola: para probarla se copia sobre data/runs/loot-v1.json, se compila y
se vuelve atrás con `git checkout -- data/runs/loot-v1.json` (ver remix/README.md).
"""
import argparse
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Héroe estándar de cada héroe de bot -> su poder de héroe básico en este cliente (37.0).
# El suite `runs` verifica que el poder sea el propio del héroe (tag HERO_POWER del motor).
HERO_POWERS = {
    "HERO_01": "CS2_102",   # Armor Up!
    "HERO_02": "CS2_049",   # Totemic Call
    "HERO_03": "CS2_083b",  # Dagger Mastery
    "HERO_04": "CS2_101",   # Reinforce
    "HERO_05": "DS1h_292",  # Steady Shot
    "HERO_06": "CS2_017",   # Shapeshift
    "HERO_07": "CS2_056",   # Life Tap
    "HERO_08": "CS2_034",   # Fireblast
    "HERO_09": "CS1h_001",  # Lesser Heal
    "HERO_10": "HERO_10bp", # Demon Claws
    "HERO_11": "HERO_11bp", # Ghoul Charge
}

# Página de la wiki del héroe: el suite `runs` exige que cada jefe nombre una fuente en hearthstone.wiki.gg.
HERO_PAGES = {
    "HERO_01": "Garrosh_Hellscream", "HERO_02": "Thrall", "HERO_03": "Valeera_Sanguinar", "HERO_04": "Uther_Lightbringer",
    "HERO_05": "Rexxar", "HERO_06": "Malfurion_Stormrage", "HERO_07": "Gul%27dan", "HERO_08": "Jaina_Proudmoore",
    "HERO_09": "Anduin_Wrynn", "HERO_10": "Illidan_Stormrage", "HERO_11": "The_Lich_King",
}


def apply_bot_round1(run, deck_id, health=10, hand=()):
    """Cambia en `run` (loot-v1 ya cargado) los jefes de ronda 1 por un jefe hecho con el mazo de bot `deck_id`.
    Devuelve (jefe nuevo, mazo de bot, ids de jefes sacados). Sale con error si el mazo no sirve."""
    with open(os.path.join(ROOT, "data", "npc", "decks-v1.json"), encoding="utf-8") as f:
        library = json.load(f)
    deck = next((d for d in library["decks"] if d["id"] == deck_id), None)
    if deck is None:
        sys.exit("no existe el mazo " + deck_id)
    if deck.get("admission") != "admitted":
        sys.exit(deck_id + " no está admitido en la biblioteca de bots")
    if deck.get("sideboards"):
        sys.exit(deck_id + " usa sideboard (Zilliax/E.T.C.); los jefes de run no lo tienen")
    hero = deck["hero"]
    if hero not in HERO_POWERS:
        sys.exit(deck_id + ": héroe sin poder conocido: " + hero)

    removed = [b["id"] for b in run["bosses"] if b["rounds"] == [1]]
    bosses = [b for b in run["bosses"] if b["rounds"] != [1]]
    still_round1 = [b["id"] for b in bosses if 1 in b["rounds"]]
    if still_round1:
        sys.exit("hay jefes que pelean en la ronda 1 y en otras: " + ", ".join(still_round1))

    boss = {
        "id": "bot-" + deck_id[len("npc-"):] if deck_id.startswith("npc-") else "bot-" + deck_id,
        "hero": hero,
        "heroPower": HERO_POWERS[hero],
        "rounds": [1],
        "source": "https://hearthstone.wiki.gg/wiki/" + HERO_PAGES[hero],
        "deck": [{"id": c["id"], "count": c["count"]} for c in deck["cards"]],
    }
    if health:
        boss["health"] = health
    if hand:
        boss["playerHand"] = list(hand)
    run["bosses"] = [boss] + bosses
    return boss, deck, removed


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--deck", default="npc-hunter-face", help="id del mazo de bot en data/npc/decks-v1.json")
    parser.add_argument("--out", default=os.path.join(ROOT, "remix", "variants", "loot-v1.bot-round1.json"))
    parser.add_argument("--health", type=int, default=10,
                        help="vida con la que arranca el jefe (los jefes de ronda 1 de K&C tienen 10); 0 = la del héroe (30)")
    parser.add_argument("--player-hand", default="",
                        help="cartas (ids separados por coma) que el jugador recibe en la mano tras el mulligan; "
                             "ej. CS2_008 (Moonfire: 0 de maná, 1 de daño) para ganarle de una a un jefe con --health 1")
    args = parser.parse_args()

    with open(os.path.join(ROOT, "data", "runs", "loot-v1.json"), encoding="utf-8") as f:
        run = json.load(f)
    hand = [c.strip() for c in args.player_hand.split(",") if c.strip()]
    boss, deck, removed = apply_bot_round1(run, args.deck, args.health, hand)

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(run, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("variante: " + args.out)
    print("  jefe de ronda 1: " + boss["id"] + " (" + deck["name"] + ", " + boss["hero"] + " / " + boss["heroPower"]
          + ", " + str(sum(c["count"] for c in boss["deck"])) + " cartas, vida " + str(args.health or "del héroe") + ")")
    if hand:
        print("  mano extra del jugador: " + ", ".join(hand))
    print("  jefes sacados: " + ", ".join(removed))


if __name__ == "__main__":
    main()
