"""Afijos aleatorios del remix: el bloque "affixes" de la definición de la run (v2, remix.7).

Regla de diseño: "empezar mega-vanilla, terminar cósmico". Cada carta que ofrece un botín, una elección suelta o un tesoro
activo tiene la probabilidad de su ronda (CHANCE: 10 % en la ronda 1 hasta 75 % en la 8) de traer un afijo. Al elegirla,
el afijo pasa a la carta (a todas sus copias) por el resto de la run. El draft inicial no trae afijos. Lo aplica el motor
(engine/SabberStoneCore/src/Actions/RunAffixes.cs) y lo tira plugin/Runs/RunAffixRules.cs.

Los pesos de rango van de TIERS (rondas 1 y 2) a LATE_TIERS (rondas 7 y 8), en línea recta entre medio. Legendario y
mítico no tienen afijos todavía (remix.8): su peso pasa a épico (FOLD_INTO). La regla de lástima (un legendario ofrecido
a más tardar en la ronda 6) queda en los datos para remix.8. Como mucho 3 afijos por carta. Sin familias:
los números se apilan (cuesta 1 menos dos veces, +1 de daño de hechizos dos veces, durabilidad), las keywords no se
repiten ni se dan si la carta ya las tiene impresas. El motor decide la elegibilidad (compatible, efectivo, seguro): sin
Viento furioso en un esbirro de 0 de ataque, sin Eco en un hechizo de coste 0, sin "cuesta 2 menos" en una carta de 1.
El sesgo al mazo duplica el peso de una keyword que tienen impresa 3 o más cartas del mazo.
"""

CHANCE = [10, 15, 25, 35, 45, 55, 65, 75]
TIERS = {"common": 80, "rare": 18, "epic": 2, "legendary": 0, "mythic": 0}
LATE_TIERS = {"common": 30, "rare": 30, "epic": 25, "legendary": 12, "mythic": 3}
CURVE = {"early": 2, "late": 7}
FOLD_INTO = {"legendary": "epic", "mythic": "epic"}
PITY = {"tier": "legendary", "round": 6}

POOLS = {
    "MINION": {
        "common": ["taunt", "rush", "lifesteal", "spell-damage", "veteran", "reinforced", "sharpened", "fortified",
                   "last-gift"],
        "rare": ["divine-shield", "windfury", "poisonous", "stealth", "reborn", "elusive", "cost-1", "scholar",
                 "apprentice", "empowered", "vengeance", "parasite"],
        "epic": ["mega-windfury", "cost-2", "deathrattle-copy", "battlecry-discover", "spellforged", "bloodforged",
                 "necromancer", "recycling"],
    },
    "WEAPON": {
        "common": ["sharpened", "durability", "fortified"],
        "rare": ["lifesteal", "windfury", "repairing", "soulbound"],
        "epic": ["poisonous", "executioner", "arcane-blade", "immune-attacking"],
    },
    "SPELL": {
        "common": ["lifesteal", "fortified", "potent"],
        "rare": ["twinspell", "resourceful", "refund"],
        "epic": ["cost-1", "cost-2", "echo", "replication", "overcharged"],
    },
}

# remix.8 (--legendary-affixes, apagado por defecto): legendarios y míticos con sus propios afijos. Un mítico no cuenta
# para el tope de 3 (UNCAPPED). "Inmune al atacar" pasa de épico a legendario, como en DISENO.md. Los persistentes
# (evolution, soul-collector, soul-steal, eternal-knowledge) crecen en cada pelea ganada y la run guarda lo que ganaron.
LEGENDARY_POOLS = {
    "MINION": {
        "legendary": ["echo-infinite", "multiplier", "legacy", "evolution", "soul-collector", "domination", "immortal-soul"],
        "mythic": ["cost-0", "swarm", "boomerang", "genesis", "reincarnation"],
    },
    "WEAPON": {
        "legendary": ["eternal", "soul-steal", "devourer", "immune-attacking"],
        "mythic": ["cost-0"],
    },
    "SPELL": {
        "legendary": ["eternal-knowledge", "arcane-mastery"],
        "mythic": ["cost-0"],
    },
}
UNCAPPED = ["mythic"]

# Pendientes, con el motivo (ver remix/README.md): Restauración (+2 de curación: el motor no tiene un bono de curación por
# hechizo), Preparación (el próximo hechizo cuesta 1 menos: falta un encantamiento de un solo uso), Acelerado (efectos de
# fin de turno dos veces), Emboscada (al ser invocado), Lanzar dos veces y Reacción en cadena (relanzar un hechizo sin
# objetivo nuevo no se resuelve limpio).


def apply_affixes(run, max_per_card=3, deck_bias=True, chance=None, legendary=False):
    """chance: None = la curva por ronda (CHANCE); un número = el mismo porcentaje en todas las rondas.
    legendary: remix.8, con afijos legendarios y míticos propios (sin pasarle su peso a épico)."""
    run["affixes"] = {
        "chance": list(CHANCE) if chance is None else chance,
        "maxPerCard": max_per_card,
        "deckBias": deck_bias,
        "tiers": dict(TIERS),
        "lateTiers": dict(LATE_TIERS),
        "curve": dict(CURVE),
        "foldInto": dict(FOLD_INTO),
        "pity": dict(PITY),
        "pools": {t: {k: list(v) for k, v in tiers.items()} for t, tiers in POOLS.items()},
    }
    if legendary:
        block = run["affixes"]
        del block["foldInto"]
        block["uncapped"] = list(UNCAPPED)
        for t, tiers in LEGENDARY_POOLS.items():
            pools = block["pools"][t]
            moved = {a for v in tiers.values() for a in v}
            for k in list(pools):
                pools[k] = [a for a in pools[k] if a not in moved]
            pools.update({k: list(v) for k, v in tiers.items()})
