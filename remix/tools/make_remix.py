"""Variante del remix: Dungeon Run con el pool de botín curado ("juice") y elecciones de carta suelta.

Lee data/runs/loot-v1.json y las cartas curadas de remix/pool/picks/*.json (ver remix/pool/CURATION.md) y escribe una
variante donde:
  - los paquetes de botín de cada clase siguen sus arquetipos (THEMES, ver remix/pool/second-pass.md): cada paquete junta
    las cartas curadas de la clase y las neutrales curadas (Standard y Wild) con alguno de sus tags; el título de cada
    paquete es una de las 108 cartas-título del cliente (LOOTA_<Clase>_NN), elegida por nombre;
  - cada clase tiene además paquetes de apoyo (SUPPORT: legendarias y remoción) y un paquete "Unique" con todas sus
    cartas curadas;
  - las rondas indicadas ofrecen una elección de carta suelta ("cardPick": 1 entre 3, de todo el botín de la clase)
    antes del botín;
  - las rondas de --remove-rounds (por defecto 3, 5 y 7) ofrecen quitar una carta del mazo ("cardRemove": 1 entre 3
    cartas distintas del mazo, nunca un tesoro), también en la pantalla de tesoro y antes del botín.
Con --bot-round1 aplica también el jefe bot de la ronda 1 (make_bot_round1.py).

Uso (desde la raíz del repo):
    python remix/tools/make_remix.py                               # remix/variants/loot-v1.remix.json
    python remix/tools/make_remix.py --bot-round1 --health 1 --player-hand CS2_008 --pick-rounds 1,2,4,6 --out ...
"""
import argparse
import collections
import csv
import json
import os
import pathlib
import random
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_bot_round1 import apply_bot_round1  # noqa: E402
from extra_passives import apply_extra_passives, apply_remix_relics, apply_relic_faces, apply_boss_faces  # noqa: E402  (remix/treasures/passives.json)
REMIX_TREASURES = pathlib.Path(__file__).resolve().parents[2] / "remix" / "treasures" / "remix-treasures.json"

ROOT = pathlib.Path(__file__).resolve().parents[2]
POOL = ROOT / "remix" / "pool"
# The last two are only the remix's: data/runs/loot-v1.json has the nine of the original. At the end, so the neutrals each package
# of the other nine takes (USED) stay the same.
CLASSES = ["DRUID", "HUNTER", "MAGE", "PALADIN", "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR", "DEMONHUNTER", "DEATHKNIGHT"]
# The fixed ten-card decks of the two new classes (a run without --draft-start).
NEW_CLASS_DECKS = {
    "DEMONHUNTER": ["CORE_BT_351", "CORE_BT_480", "BT_175", "CORE_BT_035", "CORE_BT_491", "BT_922", "CORE_BT_801", "CORE_BT_921",
                    "BT_423", "BT_173"],
    "DEATHKNIGHT": ["RLK_038", "RLK_503", "RLK_025", "RLK_051", "RLK_061", "CORE_RLK_121", "RLK_708", "RLK_024", "CORE_RLK_062",
                    "RLK_709"],
}
SOURCE = "https://hearthstone.wiki.gg/wiki/Dungeon_Run#Card_Buckets"
MIN_CARDS = 6        # un paquete con menos cartas se repite demasiado
MIN_CLASS_CARDS = 6  # un arquetipo tiene que tener cartas de la clase; si no, es un paquete de neutrales
NEUTRAL_FLOOR = 4    # neutrales que puede llevar un paquete aunque la clase tenga menos cartas del tema
# remix 8.31: un paquete ya elegido pesa el triple en las ofertas de paquetes siguientes (RunBucket.ChosenWeight; el de siempre es 4).
CHOSEN_WEIGHT = 12
ARCHETYPES = POOL / "archetypes.json"
# Las cartas de Assemble quedan afuera de la variante hasta que el motor pida la elección como el cliente (remix/ROADMAP.md):
# el cliente muestra la segunda elección en su pantalla de Assemble, que pide 4 mitades, y el turno se traba. La misma lista
# está en plugin/Runs/RunAdmission.cs (WithheldCards); la suite runs la compara con las cartas de Assemble del motor.
WITHHELD = {"BE_004", "BE_044", "BE_045", "BE_087", "BE_114", "BE_229", "BE_257", "BE_262", "BE_553", "BE_571", "BE_702",
            "BE_740", "BE_851"}


# Una regla recibe la carta (tags, tipo, costo, rareza) y dice si entra al paquete.
def tag(*names):
    return lambda c: any(t in c["tags"] for t in names)


# Arquetipos de cada clase (segunda pasada, ver remix/pool/second-pass.md): (nombre de la carta-título, regla). Un
# paquete por arquetipo real de la clase; los títulos se pueden repetir entre clases pero no dentro de una clase.
THEMES = {
    "DRUID": [
        ("Mana Growth", tag("ramp", "jade")),
        ("Swarm", tag("token")),
        ("Wise Decisions", tag("choose-one")),
        ("Giant Army", tag("big", "bomb")),
        ("Jungle King", tag("beast")),
    ],
    "HUNTER": [
        ("Beast Training", tag("beast")),
        ("Deathrattle", tag("deathrattle")),
        ("Secrets", tag("secret")),
        ("Summoner", tag("token")),
        ("Mechanized", tag("mech")),
    ],
    "MAGE": [
        ("Arcane", tag("spell")),
        ("Frost", tag("freeze")),
        ("Elementals", tag("elemental")),
        ("Lost Secrets", tag("secret")),
        ("Fire", tag("spell-damage", "hero-power")),
        ("Big Spells", tag("big")),
    ],
    "PALADIN": [
        ("Divine Shield", tag("divine-shield")),
        ("Many Blessings", tag("buff")),
        ("Silver Hand", tag("token", "hero-power")),
        ("Mechanized", tag("mech")),
        ("Murlocs", tag("murloc")),
    ],
    "PRIEST": [
        ("Holy", tag("heal", "lifesteal")),
        ("Resurrection", tag("resurrect", "deathrattle")),
        ("Dragon Priest", tag("dragon")),
        ("Discipline", tag("buff")),
        ("Combo Caster", tag("spell")),
        ("Domination", tag("steal")),
    ],
    "ROGUE": [
        ("Thief", tag("steal")),
        ("Adrenaline Rush", tag("combo")),
        ("Bag of Tricks", tag("bounce", "battlecry", "shuffle")),
        ("Outlaws", tag("weapon", "pirate")),
        ("Death Dealer", tag("deathrattle")),
        ("Evasive", tag("stealth")),
    ],
    "SHAMAN": [
        ("Mutations", tag("evolve")),
        ("Battlecrier", tag("battlecry")),
        ("Totems", tag("totem", "hero-power")),
        ("Overload", tag("overload")),
        ("Murlocs", tag("murloc", "token")),
    ],
    "WARLOCK": [
        ("Dire Demons", tag("demon")),
        ("Discard", tag("discard")),
        ("Blood", tag("self-damage", "lifesteal", "enrage")),
        ("Sacrifice", tag("sacrifice", "deathrattle")),
        ("Swarm", tag("token", "buff", "cost-reduction", "temporary")),
        ("Destruction", tag("aoe", "removal")),
    ],
    "WARRIOR": [
        ("Armor", tag("armor", "hero-power")),
        ("Everybody Hurts", tag("self-damage", "enrage")),
        ("Weapons", lambda c: c["type"] == "WEAPON" or "weapon" in c["tags"]),
        ("Pirates", tag("pirate")),
        ("Charge!", tag("rush", "charge")),
        ("Taunt", tag("taunt")),
    ],
    "DEMONHUNTER": [
        ("Blademaster", tag("hero-attack", "weapon")),
        ("Dire Demons", tag("demon")),
        ("Evasive", tag("outcast")),
        ("Chaos", tag("fel")),
        ("Deathrattle", tag("deathrattle")),
        ("Swarm", tag("token", "rush")),
    ],
    "DEATHKNIGHT": [
        ("Last Rites", tag("corpse")),
        ("Blood", tag("lifesteal", "heal", "self-damage")),
        ("Frost", tag("freeze")),
        ("Resurrection", tag("undead")),
        ("Deathrattle", tag("deathrattle")),
        ("Swarm", tag("token")),
    ],
}

# Paquetes de apoyo de todas las clases (legendarias, robo y generación, caos y hechizos de remoción), salvo que
# un arquetipo de la clase ya use el título. "generic": puede armarse solo con neutrales.
SUPPORT = [
    ("Legendary", lambda c: c["rarity"] == "LEGENDARY", True),
    ("Greed", tag("draw", "discover", "generate"), True),
    ("Chaos", tag("chaos"), True),
    ("Destruction", lambda c: c["type"] == "SPELL" and any(t in c["tags"] for t in ("removal", "aoe")), False),
]


def read_tsv(path):
    with open(path, encoding="utf-8") as f:
        return list(csv.DictReader(f, delimiter="\t", quoting=csv.QUOTE_NONE))


def load_picks():
    """Cartas curadas por clase (más NEUTRAL), con los datos del TSV de candidatas."""
    info = {}
    for cls in CLASSES + ["NEUTRAL"]:
        for r in read_tsv(POOL / "candidates" / (cls.lower() + ".tsv")):
            info[r["id"]] = r
    picks = collections.defaultdict(list)
    picks["_withheld"] = []
    files = sorted((POOL / "picks").glob("*.json"))
    if not files:
        sys.exit("no hay cartas curadas en " + str(POOL / "picks"))
    for path in files:
        data = json.load(open(path, encoding="utf-8"))
        cls = data["class"]
        for p in data["picks"]:
            if p["id"] in WITHHELD:
                picks["_withheld"].append(p["id"])
                continue
            r = info.get(p["id"])
            if r is None:
                sys.exit(path.name + ": " + p["id"] + " no es una candidata (no pasó el filtro técnico)")
            picks[cls].append({
                "id": p["id"], "name": r["name"], "type": r["type"], "rarity": r["rarity"],
                "cost": int(r["cost"] or 0), "format": r["format"], "tags": set(p.get("tags", [])),
            })
    return picks


def titles_by_name():
    """Nombre -> id de carta-título; si varias clases comparten nombre, todas quedan (se prefiere la propia)."""
    by = collections.defaultdict(list)
    for r in read_tsv(POOL / "candidates" / "titles.tsv"):
        by[r["name"]].append(r["id"])
    return by


def title_for(name, cls, titles):
    ids = titles.get(name)
    if not ids:
        sys.exit("no hay carta-título llamada " + name)
    own = [i for i in ids if i.upper().startswith("LOOTA_" + cls)]
    return (own or ids)[0]


USED = collections.Counter()  # paquetes en los que ya entró cada neutral


def buckets_for(cls, picks, titles):
    own, neutral = picks[cls], picks["NEUTRAL"]
    names = [name for name, _ in THEMES[cls]]
    if len(set(names)) != len(names):
        sys.exit(cls + ": un título de arquetipo se repite")
    themes = [(name, rule, False, True) for name, rule in THEMES[cls]]
    themes += [(name, rule, generic, False) for name, rule, generic in SUPPORT if name not in names]
    out = []
    for name, rule, generic, archetype in themes:
        mine = [c for c in own if rule(c)]
        if archetype and len(mine) < MIN_CLASS_CARDS:
            sys.exit(cls + ": el arquetipo " + name + " tiene " + str(len(mine)) + " cartas de la clase")
        if len(mine) < MIN_CLASS_CARDS and not generic:
            continue
        # Las neutrales acompañan, no tapan: como mucho tantas como cartas de la clase (mínimo NEUTRAL_FLOOR), elegidas
        # con una semilla fija por paquete para que cada clase reciba otra mezcla.
        # Entre las que sobran se prefieren las que menos paquetes tienen hasta ahora (USED cuenta todas las clases), para
        # que ninguna neutral curada quede sin ofrecerse nunca.
        theirs = [c for c in neutral if rule(c)]
        cap = max(len(mine), NEUTRAL_FLOOR)
        if len(theirs) > cap:
            rng = random.Random(cls + "/" + name)
            theirs = sorted(theirs, key=lambda c: (USED[c["id"]], rng.random()))[:cap]
        for c in theirs:
            USED[c["id"]] += 1
        cards = mine + theirs
        if len(cards) < MIN_CARDS:
            continue
        out.append(bucket(cls, name, cards, titles))
    out.append(bucket(cls, "Unique", own, titles))
    return out


def bucket(cls, name, cards, titles):
    slug = "".join(ch if ch.isalnum() else "-" for ch in name.lower()).strip("-")
    while "--" in slug:
        slug = slug.replace("--", "-")
    seen, ids = set(), []
    for c in cards:
        if c["id"] not in seen:
            seen.add(c["id"])
            ids.append(c["id"])
    return {"id": cls.lower() + "-" + slug, "class": cls, "title": title_for(name, cls, titles), "source": SOURCE, "cards": ids,
            "chosenWeight": CHOSEN_WEIGHT}


def archetypes_block(picks):
    """remix 8.31: el bloque "archetypes" de la variante (plugin/Runs/RunArchetypes.cs): los pesos y las cartas eje de
    remix/pool/archetypes.json, más los tags de cada carta curada (clase y neutrales), para que las ofertas sigan el arquetipo
    que arma el mazo."""
    data = json.load(open(ARCHETYPES, encoding="utf-8"))
    # remix 8.46: "tagRules" suma a cada carta curada los tags que su texto en inglés pide (un Lacayo, un buff en mano, una
    # Bestia que premia Bestias...), así las cartas nuevas también alimentan los arquetipos. Solo el bloque de arquetipos: los
    # paquetes y el resto de la variante siguen leyendo los tags de picks/*.json.
    rules = {tag: [re.compile(x) for x in exprs] for tag, exprs in data.get("tagRules", {}).items()}
    texts = card_texts() if rules else {}
    races = card_races() if rules else {}
    # remix 8.63 (the user: two Big cards and no more; King Krush was not Big): "tagCosts" tags a minion of that Cost or more,
    # unless it discounts itself.
    costs = data.get("tagCosts", {})
    minions = minion_costs() if costs else {}
    cards = {}
    for cls in CLASSES + ["NEUTRAL"]:
        for c in picks[cls]:
            tags = sorted(set(c["tags"]) | rule_tags(texts.get(c["id"], ""), races.get(c["id"], set()), rules)
                          | {t for t, least in costs.items() if minions.get(c["id"], 0) >= least and worth_cheating(texts.get(c["id"], ""))})
            if tags:
                cards[c["id"]] = tags
    unknown = sorted({t for tags in cards.values() for t in tags} - set(data["tagWeights"]))
    if unknown:
        sys.exit("remix/pool/archetypes.json: tags sin peso en tagWeights: " + ", ".join(unknown))
    block = {"about": data["about"], "minStrength": data["minStrength"], "tagWeights": data["tagWeights"],
             "keys": data["keys"], "cards": dict(sorted(cards.items()))}
    for key in ("tagMinStrength", "boardClear", "typeMix", "offers", "needs", "classBase"):
        if key in data:
            block[key] = data[key]
    follow = block.get("offers", {}).get("follow", {})
    if "tribes" in follow:
        only = tribe_classes(picks, texts or card_texts(), follow["tribes"])
        # remix 8.65 (the user: "Rogue plays Big?"): a tag that is mostly a cost is the class's from so many cards of its own.
        for tag, own in follow.get("own", {}).items():
            only[tag] = [cls for cls in CLASSES if sum(tag in cards.get(c["id"], ()) for c in picks[cls]) >= own]
        # remix 8.65 (the user: "is it an exception or can it happen?"): it was in every class (a Druid's three Resurrect cards, a Mage's
        # four Taunts). "min" is for any archetype; the closed sets of an expansion ("packages") are small everywhere, and "cards" are enough.
        packages = follow.get("packages", {})
        for tag in packages.get("tags", ()):
            also = follow.get("also", {}).get(tag, [])
            only[tag] = [cls for cls in CLASSES if cls in also or sum(tag in cards.get(c["id"], ()) for c in picks[cls]) >= packages["cards"]]
        block["offers"] = dict(block["offers"], follow=dict({k: v for k, v in follow.items() if k not in ("tribes", "own", "packages")}, only=only))
    if "asks" in data and "offers" in block:
        block["offers"] = dict(block["offers"], asks=asks_block(picks, texts or card_texts(), data["asks"], block["offers"].get("follow", {}).get("only", {})))
    return block


# A tribe word the card wants you to have: "the next Draenei", "another Murloc", "if you're holding a Dragon", "Pirates from your deck".
TRIBE_ASK = (r"(?:\b(?:your|friendly|other|another|next|holding|control|have|if\s+you\s+(?:play|played)|if\s+you've\s+played|draw|play)\s+(?:(?!summon|discover|random)[\w']+,?\s+){0,4}?TRIBEs?\b"
             r"|\bTRIBEs?\s+(?:in|from)\s+your\s+(?:hand|deck)\b)")


# What a card does by itself, in a sentence that asks for nothing: Siege Tank's 10 damage needs no Starship, nor Nether Breath's 2 a Dragon.
DOES_ALONE = re.compile(r"\b(?:deal|destroy|draw|summon|gain|discover|get|add|restore|silence|freeze|return|transform|resurrect|equip|start|give\s+(?:a|your|all|an)(?:\s+\w+)?\s+(?:minions?|hero))\b", re.I)


def does_alone(text, ask, word):
    return any(DOES_ALONE.search(part) and not ask.search(part) and not word.search(part) for part in re.split(r"[.()\n](?!\d)|\bRepeat\b", text.replace("\n", " ")))


def asks_block(picks, texts, spec, only):
    """remix 8.67 (the user: a Shaman's Planetary Navigator, with no other Draenei anywhere; "are you going to test it for all the classes?
    I can't give you these one by one"): for each thing a card may ask of the deck, {"cards": the ones that ask, "gives": the ones that
    answer, "classes": the classes that play it, "always": those whose Hero Power does}. The tribes come from the races and the texts,
    the others from "others"."""
    races, kinds = card_races(), card_types()
    pool = {c["id"]: cls for cls in CLASSES + ["NEUTRAL"] for c in picks[cls]}
    rows = {}
    for tribe in sorted(set(TRIBE_RACES.values())):
        word = re.compile(r"\b" + tribe + r"s?\b(?!\s+Hunter)", re.I)
        ask = re.compile(TRIBE_ASK.replace("TRIBE", tribe), re.I)
        makes = {i for i in pool if any(why_not(tribe, texts.get(i, ""), m) == "makes" for m in word.finditer(texts.get(i, "")))}
        gives = makes | {i for i in pool if any(TRIBE_RACES.get(r) == tribe for r in races.get(i, ()))}
        asking = [i for i in pool if i not in makes and any(why_not(tribe, texts.get(i, ""), m) in (None, "cost") for m in word.finditer(texts.get(i, "")))
                  and ask.search(texts.get(i, "")) and not does_alone(texts.get(i, ""), ask, word)]
        rows[tribe] = {"cards": asking, "gives": gives, "classes": only.get(tribe, [])}
    for name, row in spec["others"].items():
        ask, give = re.compile(row["ask"]), re.compile(row["gives"]) if "gives" in row else None
        gives = {i for i, cls in pool.items() if give and give.search(texts.get(i, "")) or "type" in row and kinds.get(i) == row["type"]
                 or "set" in row and i.startswith(row["set"]) and cls in row["of"]}
        rows[name] = {"cards": [i for i in pool if ask.search(texts.get(i, "")) and not does_alone(texts.get(i, ""), ask, ask)], "gives": gives,
                      # "held": only the deck answers (a Quest the class has, and the deck does not, is none).
                      "classes": [] if row.get("held") else [cls for cls in CLASSES if cls in only.get(name, ()) or sum(pool[i] == cls for i in gives) >= spec["min"]], "always": row.get("always", [])}
    return {name: {key: sorted(value) for key, value in row.items() if value} for name, row in rows.items() if row["cards"]}


def card_types():
    """Each card's CARDTYPE (facts tag 202), base and overlay."""
    facts = json.load(open(ROOT / "facts" / "violet-hold-2026-09.json", encoding="utf-8"))
    types = {}
    for c in facts["cards"] + facts.get("overlay", {}).get("cards", []):
        types.setdefault(c["id"], dict(map(tuple, c.get("tags", []))).get(202))
    return types


def tribe_classes(picks, texts, least):
    """remix 8.64 (the user: is an Undead Shaman the class's identity? Nine Undead, two that care): for each tribe, the classes with
    `least` cards of their own whose text rewards it (why_not). Nothing is listed by hand."""
    found = {}
    for tribe in sorted(set(TRIBE_RACES.values())):
        word = re.compile(r"\b" + tribe + r"s?\b(?!\s+Hunter)", re.I)
        found[tribe] = [cls for cls in CLASSES if sum(any(why_not(tribe, texts.get(c["id"], ""), m) is None
                        for m in word.finditer(texts.get(c["id"], ""))) for c in picks[cls]) >= least]
    return found


MARKUP = re.compile(r"<[^>]*>|[\[\]$#@_]")

# remix 8.48 (the user: Carefree Cookie VAC_450, a "Demon Hunter Tourist", offered under "Demon (1)"; Bad Omen GDB_124, which
# only summons two Demons, held as a key "demon-payoff"): a rule's word counts only where the card plays it, not where it merely
# names it. A tribe tag comes from the card's own race (facts tag 200 RACE) and from payoff words (archetypes.json tagRules: "your
# Demons", "a Demon you control", "after you play a Demon", "for each Demon", "draw a Demon", "a Demon in your hand"); and for every rule a match is dropped when, in its
# clause, before it:
#   - it is a class name (Demon Hunter, Death Knight; the Tourist lines name the class);
#   - the enemy's or the opponent's (an enemy Beast, enemy minions with Deathrattle, your opponent's Secrets);
#   - the card makes it without rewarding it: summons, discovers, adds, gets, transforms into, copies, a random one (not after
#     "after/whenever/if you ...", which is a payoff, nor right after "your"/"friendly": "Transform your Secrets", "a random
#     friendly Beast", nor one in or from your hand or deck), except for the tags whose cards are made that way (MAKES_ARE_THE_TAG);
#   - a cost condition ("Costs (3) less if you have Spell Damage"), unless it scales "for each" of them.
TRIBE_RACES = {2: "draenei", 11: "undead", 14: "murloc", 15: "demon", 17: "mech", 18: "elemental", 20: "beast", 21: "totem",
               23: "pirate", 24: "dragon", 92: "naga"}
CLASS_NAMES = re.compile(r"\b(?:Demon\s+Hunters?|Death\s+Knights?)\b")
CLAUSE_END = re.compile(r"[.;:\n]")
ENEMY = re.compile(r"\b(?:enem(?:y|ies)|opponent(?:'s)?)\b", re.I)
MAKES = re.compile(r"\b(?:summons?|summoned|discovers?|adds?|gets?|random|transforms?|copy|copies|equip|equips)\b", re.I)
PAYOFF_CONTEXT = re.compile(r"\b(?:after|whenever|when|if|each\s+time|for\s+each)\b[^.;:\n]*\byou(?:'re)?\b", re.I)
COST_CONDITION = re.compile(r"\bcosts?\s+\(\d+\)\s+(?:less|more)\b", re.I)
FOR_EACH = re.compile(r"\bfor\s+each\b", re.I)
OWN = re.compile(r"\b(?:your|friendly)\s*$", re.I)
# A card of your hand or deck (a random Beast in your hand, a Beast from your deck): it rewards running them.
YOURS = re.compile(r"\b(?:in|from)\s+your\s+(?:hand|deck)\b", re.I)
MAKES_ARE_THE_TAG = {"lackey", "jade", "starship", "excavate", "libram", "evolve", "handbuff", "shuffle", "hero-power", "armor", "discard", "big",
                     "void-soul", "treant", "silver-hand", "imp", "soul-fragment", "abyssal-curse", "volatile-skeleton"}
# Given to the opponent by your own cards: the opponent's is yours.
GIVEN_TO_THE_ENEMY = {"abyssal-curse"}


def why_not(tag, text, match):
    """Why a rule's match does not count (None: it counts): "class", "enemy", "makes" or "cost"."""
    if any(c.start() <= match.start() < c.end() for c in CLASS_NAMES.finditer(text)):
        return "class"
    clause = text[:match.start()]
    ends = [m.end() for m in CLAUSE_END.finditer(clause)]
    clause = clause[ends[-1] if ends else 0:]
    near = " ".join(clause.split()[-5:])
    if tag not in GIVEN_TO_THE_ENEMY and ENEMY.search(near):
        return "enemy"
    if tag not in MAKES_ARE_THE_TAG and MAKES.search(near) and not PAYOFF_CONTEXT.search(clause + match.group(0)) and not OWN.search(clause) \
            and not YOURS.search(match.group(0) + text[match.end():match.end() + 24]):
        return "makes"
    if COST_CONDITION.search(clause) and not FOR_EACH.search(clause):
        return "cost"
    return None


def rule_tags(text, races, rules, dropped=None):
    """The tags a card's race and text give it (rules: tag -> compiled tagRules). `dropped`, a list, collects (tag, why, words)."""
    tags = {TRIBE_RACES[r] for r in races if r in TRIBE_RACES and TRIBE_RACES[r] in rules}
    for tag, exprs in rules.items():
        if tag in tags:
            continue
        for x in exprs:
            for m in x.finditer(text):
                why = why_not(tag, text, m)
                if why is None:
                    tags.add(tag)
                    break
                if dropped is not None:
                    dropped.append((tag, why, " ".join(text[max(0, m.start() - 30):m.end() + 10].split())))
            if tag in tags:
                break
    return tags


# The extra race flags of a card of two types (the engine's Card.AdditionalRaceTags): flag tag -> race.
EXTRA_RACE_TAGS = {2522: 23, 2523: 24, 2525: 2, 2534: 11, 2536: 14, 2537: 15, 2539: 17, 2540: 18, 2542: 20, 2553: 92}


def card_races():
    """Each card's races (facts tag 200 RACE and the extra race flags, as the engine's Card.Races reads them), base and overlay."""
    facts = json.load(open(ROOT / "facts" / "violet-hold-2026-09.json", encoding="utf-8"))
    races = {}
    for c in facts["cards"] + facts.get("overlay", {}).get("cards", []):
        if c["id"] not in races:
            tags = c.get("tags", [])
            races[c["id"]] = {v for k, v in tags if k == 200} | {EXTRA_RACE_TAGS[k] for k, v in tags if k in EXTRA_RACE_TAGS and v == 1}
    return races


SELF_DISCOUNT = re.compile(r"\bCosts?\s+\(\d+\)\s+less\b")
# remix 8.68 (the user: "Shudderwock comes as Big?"): a minion put into play from the deck does not trigger its Battlecry, so one whose
# whole text is a Battlecry is not a big body, whatever it costs. One of these words, and the body is worth something too.
BATTLECRY_ONLY = re.compile(r"^[\sx&]*Battlecry\b(?![^:]*\band\b)")
BODY = re.compile(r"\b(?:Deathrattle|Taunt|Rush|Charge|Colossal|Titan|Lifesteal|Divine\s+Shield|Windfury|Elusive|Reborn|Stealth)\b")


def worth_cheating(text):
    return not SELF_DISCOUNT.search(text) and (not BATTLECRY_ONLY.search(text) or bool(BODY.search(text)))



def minion_costs():
    """Each minion's Cost (facts tags 202 CARDTYPE 4 and 48 COST), base and overlay."""
    facts = json.load(open(ROOT / "facts" / "violet-hold-2026-09.json", encoding="utf-8"))
    costs = {}
    for c in facts["cards"] + facts.get("overlay", {}).get("cards", []):
        tags = dict(map(tuple, c.get("tags", [])))
        if tags.get(202) == 4:
            costs.setdefault(c["id"], tags.get(48, 0))
    return costs


def card_texts():
    """El texto en inglés de cada carta de facts (base y overlay), sin marcas, como lo lee RunCardRule (plugin/Runs/RunArchetypes.cs)."""
    facts = json.load(open(ROOT / "facts" / "violet-hold-2026-09.json", encoding="utf-8"))
    texts = {}
    for c in facts["cards"] + facts.get("overlay", {}).get("cards", []):
        texts.setdefault(c["id"], MARKUP.sub(" ", c.get("text") or ""))
    return texts


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", default=str(ROOT / "remix" / "variants" / "loot-v1.remix.json"))
    parser.add_argument("--pick-rounds", default="2,4,6", help="rondas cuya recompensa empieza con una elección de carta suelta (none: ninguna)")
    parser.add_argument("--remove-rounds", default="3,5,7", help="rondas cuya recompensa incluye quitar una carta del mazo (no la 1)")
    parser.add_argument("--draft-start", type=int, nargs="?", const=10, default=0, metavar="N",
                        help="la run empieza sin mazo y arma N cartas (1 entre 3 del botín de la clase; sin número, 10); 0 = mazo fijo")
    parser.add_argument("--loot-picks", type=int, default=0, metavar="N",
                        help="botín como N elecciones seguidas de 1 carta entre 3 (cada una se puede saltear y volver a sortear), "
                             "en vez de 1 paquete entre 3 (0 = paquetes; remix.7.2 usa 3)")
    parser.add_argument("--rerolls", type=int, default=3, help="veces por run que se puede volver a sortear una oferta (0 = sin botón)")
    parser.add_argument("--boss-mana", default="", metavar="R:M,...",
                        help="cristales de maná con los que empieza el jefe desde la ronda R (M + 1 en su primer turno), por "
                             "tramos: 3:1,6:2 = 1 extra en las rondas 3 a 5 y 2 desde la 6 (remix.8). El jugador no cambia. "
                             "Si la ronda ya trae más (la 8 de la base trae 2), queda la de la ronda. Un M negativo (-1 a -3, remix "
                             "8.37) deja al jefe ese maná por detrás toda la pelea: 1:-1,2:0 = 1 menos solo en la ronda 1")
    parser.add_argument("--boss-mana-even", action="store_true",
                        help="fuera los 2 cristales de más de la última ronda de la base y el del jefe mejorado (remix 8.76): el maná "
                             "de más de los jefes es solo el de --boss-mana (remix 8.81: 1 desde la ronda 7; la 8.80 lo daba desde la 6). Quedan la Ascensión y los pactos del mercado, que el jugador elige")
    parser.add_argument("--boss-golden", default="", metavar="R:N,...",
                        help="cartas doradas del jefe desde la ronda R, por tramos: 3:1,5:2 = 1 dorada en las rondas 3 y 4 y 2 "
                             "desde la 5 (remix 8.16). Mismas reglas que las del jugador: esbirro y arma x2, hechizo dos veces, "
                             "sus afijos en «+». Una élite usa el valor de la ronda siguiente")
    parser.add_argument("--rerolls-per-offer", type=int, default=0, metavar="N",
                        help="veces que cada oferta se puede volver a sortear por su cuenta, antes de gastar las de la run; "
                             "vuelven con cada oferta nueva (0 = ninguna; remix.8.5 a 8.7 usaron 1 con --rerolls 0)")
    parser.add_argument("--rerolls-per-win", type=int, default=0, metavar="N",
                        help="volver a sortear que se suman a los de la run por cada jefe vencido (0 = ninguno; "
                             "remix.8.8 usa 1 con --rerolls 3)")
    parser.add_argument("--cosmetics", choices=["random", "player"], default="random",
                        help="random (remix.7): skin de héroe, dorso y Moneda al azar por run, tablero según el jefe y jefes que hablan; "
                             "player: los cosméticos del jugador, como antes (RunCosmeticOptions)")
    parser.add_argument("--remix-treasures", action="store_true", help="suma los tesoros multiplicadores del remix (remix/treasures/remix-treasures.json)")
    parser.add_argument("--remix-relics", action="store_true",
                        help="remix 8.4: suma las 12 reliquias del remix (\"relics\" de remix/treasures/remix-treasures.json, RemixRelics.cs)")
    parser.add_argument("--affixes", action="store_true", help="afijos aleatorios en las cartas ofrecidas (affixes.py; remix.7 los usa)")
    parser.add_argument("--affix-cap", type=int, default=3, help="afijos como máximo por carta")
    parser.add_argument("--legendary-affixes", action="store_true",
                        help="remix.8: afijos legendarios, míticos y persistentes (implica --affixes; apagado en remix.7)")
    parser.add_argument("--affix-chance", type=float, default=None,
                        help="porcentaje fijo de cartas ofrecidas que traen afijo (por defecto, la curva por ronda: 10 %% a 75 %%)")
    parser.add_argument("--draft-affixes", action="store_true",
                        help="el draft inicial también trae afijos, con las rarezas de la ronda 1 (necesita --affixes y --draft-start)")
    parser.add_argument("--no-affix-deck-bias", dest="affix_deck_bias", action="store_false",
                        help="sin sesgo: las keywords que el mazo ya tiene impresas no salen más")
    parser.add_argument("--bot-round1", action="store_true", help="jefe de ronda 1 hecho con un mazo de bot (make_bot_round1.py)")
    parser.add_argument("--deck", default="npc-hunter-face")
    parser.add_argument("--health", type=int, default=10)
    parser.add_argument("--player-hand", default="")
    parser.add_argument("--retail-bosses", action="store_true", help="jefes como en retail (sin remix/bosses, make_bosses.py)")
    parser.add_argument("--boss-relics", action="store_true", help="reliquias de jefe de remix/bosses/relics.json (el motor todavía no las lee)")
    parser.add_argument("--ascension", action="store_true", help="tabla de Ascension de remix/bosses/ascension.json (el motor todavía no la lee)")
    parser.add_argument("--random-boss-decks", action="store_true", help="mazos de jefe semi-aleatorios de remix/bosses/boss-decks.json (el motor todavía no los lee)")
    parser.add_argument("--boss-affixes", action="store_true", help="afijos de jefe: presupuesto de puntos por ronda de remix/bosses/boss-affixes.json")
    parser.add_argument("--boss-curve", choices=["full", "medium", "off"], default="full",
                        help="curva de vida de remix/bosses/bosses.json: full (remix.8), medium (remix.7) u off (retail, sin respuestas)")
    parser.add_argument("--no-boss-curve", dest="boss_curve", action="store_const", const="off", help="igual a --boss-curve off")
    parser.add_argument("--no-boss-answers", dest="boss_answers", action="store_false",
                        help="sin los cambios de mazo de las rondas tardías (las respuestas de remix/bosses), con cualquier curva")
    parser.add_argument("--adventure-files", default="", metavar="NOMBRES",
                        help="solo estos remix/bosses/<nombre>-bosses.json, separados por coma (remix.7: dalaran,naxx-brm); implica --adventure-bosses")
    parser.add_argument("--adventure-bosses", "--dalaran-bosses", dest="adventure_bosses", action="store_true",
                        help="sumar los jefes de las otras aventuras (remix/bosses/*-bosses.json: Dalaran Heist, Naxx/BRM...) a las rondas (remix.9)")
    # remix.8 (remix/tools/remix8.py), apagado por defecto.
    parser.add_argument("--triple-merge", action="store_true", help="tres copias de un esbirro, hechizo o arma se fusionan en una dorada con la suma de sus afijos en «+» (remix.8; 8.15)")
    parser.add_argument("--anomalies", action="store_true", help="una anomalía por run para el jugador y el jefe (remix.8)")
    parser.add_argument("--anomaly-every", type=int, default=0, metavar="N", help="con --anomalies, una nueva cada N rondas (0 = una por run)")
    parser.add_argument("--anomaly-choose", action="store_true",
                        help="con --anomalies, elegir 1 de 3 anomalías (o ninguna) al empezar la run, para toda la run (remix.8.3)")
    parser.add_argument("--hero-powers", choices=["choose", "random"], default=None,
                        help="poder de héroe de remix/heropowers: elegir 1 de 3 al empezar o uno al azar (remix.8)")
    parser.add_argument("--relic-every-round", action="store_true",
                        help="un tesoro pasivo (1 entre 3) después de cada pelea, no solo en las rondas 1 y 5")
    parser.add_argument("--drop-passives", default="", help="ids de tesoros pasivos a sacar del pool, separados por coma")
    parser.add_argument("--relic-list", action="store_true",
                        help="remix 8.44: los pools de tesoros son exactamente las reliquias de remix/treasures/relics.json (rareza, "
                             "clases, probabilidades por ronda), y las reliquias solo salen de las peleas (relic_list.py)")
    parser.add_argument("--challenges", action="store_true", help="desafíos opcionales al empezar la run; premio: un afijo legendario (remix.8)")
    parser.add_argument("--class-share", type=float, default=None, metavar="P",
                        help="cada carta ofrecida (draft, elección suelta, botín) es de la clase con probabilidad P y neutral si no, "
                             "de 0 a 1 (remix.8.3 usa 0.66; sin el flag, el sorteo de siempre)")
    parser.add_argument("--class-mix", default=None, metavar="C:N",
                        help="cada oferta de 3 cartas (draft, elección suelta, botín) trae exactamente C de la clase y N neutrales, "
                             "C+N=3 (remix 8.17 usa 2:1); manda sobre --class-share en esas ofertas, que sigue para la tienda y el lab")
    parser.add_argument("--other-classes", action="store_true",
                        help="la carta que no es de la clase (el lugar neutral de --class-mix, o la que --class-share sortea neutral, "
                             "no en la tienda desde remix 8.56) sale de neutral o de otra clase, cada una con la misma chance, con el "
                             "arquetipo del mazo (remix 8.39)")
    parser.add_argument("--boss-deck-size", default="", metavar="N,N,...",
                        help="mínimo de cartas con las que pelea el jefe en cada ronda; si tu mazo tiene más, las mismas que vos "
                             "(remix 8.92; nunca más que las suyas; después de la lista, el mazo entero): primero su núcleo y sus limpiezas, y el resto en la proporción de su curva (remix 8.90)")
    # remix 8.9 (remix/tools/boss_power.py, remix/bosses/boss-power.json): jefes más fuertes por regla.
    parser.add_argument("--boss-affix-floor", action="store_true",
                        help="cada carta del jefe sin afijo del presupuesto recibe uno común (necesita --boss-affixes; remix 8.9)")
    parser.add_argument("--boss-deck-upgrade", action="store_true",
                        help="desde la ronda 2 el jefe cambia su relleno más barato por cartas más caras de su tema (remix 8.9)")
    # remix 8.19 (remix/tools/boss_power.py, "bossPower"; plugin/Runs/RunBossPower.cs): jefes con mesa, respuestas y tempo.
    # Una élite o un jefe mejorado usan la ronda de su escalón, como el resto de su fuerza.
    parser.add_argument("--boss-hand", default="", metavar="R:N,...",
                        help="cartas de más en la mano del jefe después del mulligan desde la ronda R, sacadas de su mazo y en curva "
                             "con su maná (una para su turno 1, otra para el 2...): esbirros primero, después remoción o limpiezas; "
                             "nunca daño directo, armas ni Cargar (remix 8.19)")
    parser.add_argument("--boss-comeback", default="", metavar="R:N,...",
                        help="desde la ronda R el mazo del jefe tiene al menos N limpiezas de mesa (etiqueta aoe) de su clase o "
                             "neutrales, en lugar de sus cartas más baratas que no son núcleo (remix 8.19)")
    parser.add_argument("--boss-treasures", default="", metavar="R:N,...",
                        help="desde la ronda R el jefe empieza con N tesoros pasivos del pool del jugador encima de sus reliquias "
                             "(sin los de remix/bosses/boss-power.json 'treasures.withheld' ni los que tiene la run; remix 8.19)")
    # remix 8.23 (bossPower manaSpread, noHandDiscount, refill): jefes que no matan en los turnos 1 a 3 ni se quedan sin cartas.
    parser.add_argument("--boss-mana-cap", type=int, default=-1, metavar="N",
                        help="el jefe empieza con como mucho N cristales de maná extra (de --boss-mana, ascensión y jefe mejorado); lo que "
                             "tenía de más llega de a un cristal al inicio de su 3.er, 4.o, 5.o... turno propio. Los pactos del mercado "
                             "van encima, sin tope (remix 8.23)")
    parser.add_argument("--boss-no-hand-discount", action="store_true",
                        help="las cartas de la mano extra del jefe (--boss-hand) no llevan afijos que bajan el coste (cost-1, cost-2...): "
                             "se cambian por otro afijo de la carta (remix 8.23)")
    parser.add_argument("--boss-refill", default="", metavar="R:MANO:CARTAS",
                        help="desde la ronda R, tras su robo normal, si el jefe tiene MANO cartas o menos en la mano y su mazo no está "
                             "vacío, roba CARTAS más (un robo común; nunca causa fatiga; remix 8.23)")
    parser.add_argument("--boss-curve-fix", type=int, default=0, metavar="R",
                        help="desde la ronda R el mazo del jefe tiene curva: como mucho 4 cartas de 7+ y 7 de 6+, al menos 10 "
                             "esbirros de 3 o menos (números en remix/bosses/boss-power.json 'curveFix'; remix 8.19)")
    parser.add_argument("--chronos", default="", metavar="R:N",
                        help="desde la ronda R, el lado que queda muy atrás en una pelea recibe un crono (uno por pelea), y como mucho "
                             "N por lado en toda la run (remix 9.13, RunChronoRules)")
    parser.add_argument("--companions", default="", metavar="A,B,C:D,E,F",
                        help="el compañero tuyo y el del jefe: la ronda desde la que está cada forma (remix 9.14, RunCompanionOptions), "
                             "por ejemplo 2,5,7:2,5,7")
    parser.add_argument("--reinforcements", default="", metavar="R:R",
                        help="el refuerzo tuyo y el del jefe, uno por pelea: la ronda desde la que está cada uno (remix 9.17, "
                             "RunReinforcementOptions), por ejemplo 3:3; 0, nunca")
    parser.add_argument("--midrange-finals", action="store_true",
                        help="saca a los 5 finales de Kobolds y deja en la ronda 8 a los finales de remix/bosses/finals.json, con "
                             "mazos de mitad de curva (remix 8.10; necesita sus --adventure-files)")
    parser.add_argument("--pilot-bosses", action="store_true", help="compilación de prueba: el mapa sortea primero a los jefes del piloto (archetypes.json)")
    # remix 8.5 (remix/tools/shop.py): el oro de la run y la tienda, apagados por defecto.
    parser.add_argument("--shop", action="store_true", help="oro de la run y tienda después de cada pelea (remix 8.5)")
    parser.add_argument("--shop-every", type=int, default=1, metavar="N", help="con --shop, la tienda cada N rondas (1 = después de cada pelea)")
    parser.add_argument("--shop-gold", default="18,2", metavar="BASE,POR_RONDA",
                        help="con --shop, oro por pelea ganada: BASE + POR_RONDA x la ronda (18,2 = 20 en la ronda 1, 32 en la 7)")
    parser.add_argument("--shop-start-gold", type=int, default=0, metavar="N", help="con --shop, oro con el que empieza la run")
    parser.add_argument("--shop-prices", type=int, default=100, metavar="PCT", help="con --shop, todos los precios por este porcentaje (100 = los de partida)")
    parser.add_argument("--shop-cards", type=int, default=6, metavar="N", help="con --shop, cartas a la venta por visita")
    # remix 8.6 (remix/tools/lab.py): el polvo de la run y el laboratorio, apagados por defecto.
    parser.add_argument("--lab", action="store_true", help="laboratorio después de cada pelea, pagado con el oro de la run (remix 8.6; va con --shop)")
    parser.add_argument("--lab-every", type=int, default=1, metavar="N", help="con --lab, el laboratorio cada N rondas (1 = después de cada pelea)")
    parser.add_argument("--lab-prices", type=int, default=100, metavar="PCT", help="con --lab, fabricar y duplicar por este porcentaje (100 = los de partida)")
    parser.add_argument("--lab-cards", type=int, default=3, metavar="N", help="con --lab, cartas para fabricar por rareza y visita")
    # remix 8.7 (remix/tools/events.py): eventos aleatorios entre peleas, apagados por defecto.
    parser.add_argument("--events", action="store_true", help="eventos aleatorios entre peleas (remix 8.7)")
    parser.add_argument("--events-chance", type=int, default=33, metavar="PCT", help="con --events, chance de evento después de cada pelea ganada")
    parser.add_argument("--events-list", default=None, metavar="IDS", help="con --events, solo estos eventos (innkeeper,boss,devil,...)")
    parser.add_argument("--events-retired", action="store_true",
                        help="con --events (remix 8.17): las runs nuevas no tienen eventos (el mapa no arma nodos de evento); una run "
                             "guardada con eventos los sigue teniendo, por eso el bloque de eventos queda en la variante")
    # remix 8.12 (remix/tools/map.py): los números del mapa de la run (élites, pelea opcional).
    parser.add_argument("--map-rules", action="store_true", help="bloque \"map\": élites y pelea opcional del mapa de la run (remix 8.12)")
    parser.add_argument("--map-elite-chance", type=int, default=None, metavar="PCT", help="con --map-rules, % de filas de peleas con una élite")
    parser.add_argument("--map-optional-health", type=int, default=None, metavar="N", help="con --map-rules, vida máxima por pelea opcional ganada")
    parser.add_argument("--map-optional-fights", action="store_true",
                        help="con --map-rules, deja la pelea opcional en las filas de elección (remix 8.39: sin la opción no hay)")
    # remix 8.19 (remix/tools/map.py, ENHANCED): el jefe mejorado del mapa, apagado por defecto.
    parser.add_argument("--map-enhanced", action="store_true",
                        help="con --map-rules, jefes mejorados en el mapa (remix 8.19): más vida, maná y afijos, mejor mazo; pagan una reliquia de jefe")
    parser.add_argument("--map-enhanced-chance", type=int, default=None, metavar="PCT", help="con --map-enhanced, % de filas de peleas sin élite con uno")
    parser.add_argument("--training", action="store_true",
                        help="nodo de entrenamiento entre las dos primeras peleas (remix 9.3): 3 poderes de héroe especiales por clase")
    # remix 8.19 (remix/tools/smithy.py): la herrería y el campamento, nodos del mapa de la run, apagados por defecto.
    parser.add_argument("--smithy", action="store_true",
                        help="herrería en el mapa: dorar, innata y aligerar una carta (remix 8.19; necesita --shop y --lab)")
    parser.add_argument("--smithy-prices", type=int, default=100, metavar="PCT", help="con --smithy, los precios por este porcentaje (100 = los de partida)")
    parser.add_argument("--smithy-golden-affixes", type=int, default=3, metavar="N", help="con --smithy, afijos hasta los que llega una copia dorada")
    parser.add_argument("--camp", action="store_true", help="campamento en el mapa: quitar una carta, mejorar el poder de héroe (remix 8.19) o abaratarlo en (1), nunca por debajo de (1) (remix 8.37)")
    parser.add_argument("--camp-no-power", action="store_true", help="con --camp, sin mejorar el poder de héroe (quedan quitar una carta y abaratar el poder)")
    # remix 8.19 (remix/tools/places.py): los lugares del mapa, nodos de las filas de elección (solo en runs nuevas en el mapa).
    parser.add_argument("--black-market", action="store_true",
                        help="mercado negro: cartas de otras clases, cartas fuertes, mejoras y reliquias a cambio de maldiciones, vida máxima o pactos")
    parser.add_argument("--library", action="store_true", help="biblioteca prohibida: cartas de otras clases, de común a legendaria, por oro")
    parser.add_argument("--tavern", action="store_true", help="taberna: apuestas con el oro de la run, trueques de cartas y un forastero con ofertas")
    parser.add_argument("--sanctuary", action="store_true", help="santuario: una bendición para las próximas peleas, traspaso de afijos y purificar maldiciones")
    parser.add_argument("--places", action="store_true", help="los cuatro lugares (igual a --black-market --library --tavern --sanctuary)")
    parser.add_argument("--market-curses", default=None, metavar="IDS", help="con --black-market, las maldiciones (por defecto LOE_007t)")
    parser.add_argument("--market-max-curses", type=int, default=None, metavar="N", help="con --black-market, maldiciones en el mazo como máximo (3)")
    parser.add_argument("--market-min-health", type=int, default=None, metavar="N", help="con --black-market, la vida máxima nunca baja de N (10)")
    parser.add_argument("--market-max-pacts", type=int, default=None, metavar="N", help="con --black-market, pactos por run (1; cada uno +1 maná a los jefes)")
    parser.add_argument("--library-stock", type=int, default=None, metavar="N", help="con --library, cartas por rareza en cada visita (3)")
    parser.add_argument("--library-price", type=int, default=None, metavar="N", help="con --library, oro por legendaria antes de sus afijos (20)")
    parser.add_argument("--tavern-stake", type=int, default=None, metavar="N", help="con --tavern, la apuesta chica en oro (10; la grande es el doble)")
    parser.add_argument("--sanctuary-fights", type=int, default=None, metavar="N", help="con --sanctuary, peleas ganadas que dura la bendición (3)")
    args = parser.parse_args()

    run = json.load(open(ROOT / "data" / "runs" / "loot-v1.json", encoding="utf-8"))
    picks = load_picks()
    missing = [c for c in CLASSES + ["NEUTRAL"] if not picks.get(c)]
    if missing:
        sys.exit("faltan cartas curadas de: " + ", ".join(missing))
    titles = titles_by_name()

    run["classes"] += [{"class": cls, "deck": deck} for cls, deck in NEW_CLASS_DECKS.items()]
    run["buckets"] = [b for cls in CLASSES for b in buckets_for(cls, picks, titles)]
    # remix 8.31 (el usuario: "que te ofrezca para el arquetipo que estás armando"): las ofertas siguen al mazo.
    run["archetypes"] = archetypes_block(picks)

    # "none": ninguna ronda (remix 8.8, decisión del usuario: solo las 3 elecciones del botín).
    pick_rounds = set() if args.pick_rounds.strip() == "none" else {int(x) for x in args.pick_rounds.split(",") if x.strip()}
    for r in run["rounds"]:
        if r["round"] in pick_rounds:
            if not r["rewards"]:
                sys.exit("la ronda " + str(r["round"]) + " no ofrece recompensas (es la última)")
            # Después de los tesoros y antes del botín, como en el orden del cliente.
            rest = [k for k in r["rewards"] if k != "loot"]
            r["rewards"] = rest + ["cardPick"] + [k for k in r["rewards"] if k == "loot"]

    # Quitar una carta ("cardRemove": 1 entre 3 cartas del mazo, nunca un tesoro): en la pantalla de tesoro, antes del botín.
    # La ronda 1 no sirve: el mazo todavía tiene su tamaño inicial, que es el mínimo (la admisión lo rechaza).
    remove_rounds = {int(x) for x in args.remove_rounds.split(",") if x.strip()}
    for r in run["rounds"]:
        if r["round"] in remove_rounds:
            if not r["rewards"]:
                sys.exit("la ronda " + str(r["round"]) + " no ofrece recompensas (es la última)")
            rest = [k for k in r["rewards"] if k != "loot"]
            r["rewards"] = rest + ["cardRemove"] + [k for k in r["rewards"] if k == "loot"]

    # Botín en elecciones sueltas ("lootPick"): cada ronda, en vez de 1 paquete entre 3, N elecciones de 1 carta entre 3 de los
    # paquetes de la clase (una carta de cada uno de 3 paquetes distintos). Orden de la ronda: tesoro, las N elecciones, y
    # después la elección suelta o quitar carta.
    if args.loot_picks < 0 or args.loot_picks > 5:
        sys.exit("--loot-picks va de 0 a 5")
    if args.loot_picks:
        treasures = ("passiveTreasure", "activeTreasure")
        for r in run["rounds"]:
            if "loot" in r["rewards"]:
                r["rewards"] = ([k for k in r["rewards"] if k in treasures] + ["lootPick"] * args.loot_picks
                                + [k for k in r["rewards"] if k not in treasures and k != "loot"])

    extra_passives = apply_extra_passives(run)
    # Tesoros multiplicadores propios del remix (remix/treasures/remix-treasures.json, RemixTreasures.cs): apagados por defecto.
    remix_treasures = apply_extra_passives(run, REMIX_TREASURES) if args.remix_treasures else 0
    # Reliquias de remix 8.4 (RemixRelics.cs): apagadas por defecto.
    remix_relics = apply_remix_relics(run, REMIX_TREASURES) if args.remix_relics else 0

    # Tesoros pasivos que el usuario sacó del pool (2026-12-05: repetidos o que no le gustan).
    dropped = [x.strip() for x in args.drop_passives.split(",") if x.strip()]
    if dropped:
        passive = run["treasures"]["passive"]
        unknown = [x for x in dropped if x not in passive]
        if unknown:
            sys.exit("--drop-passives: no están en el pool: " + ", ".join(unknown))
        run["treasures"]["passive"] = [x for x in passive if x not in dropped]

    # remix 8.44: la lista de reliquias decidida (remix/treasures/relics.json): pools exactos, rareza, clases, solo en peleas.
    relic_list = None
    if args.relic_list:
        from relic_list import apply_relic_list
        if not args.remix_relics:
            sys.exit("--relic-list necesita --remix-relics (las reliquias nuevas de la lista están en remix-treasures.json)")
        available = set(run["treasures"]["passive"]) | set(run["treasures"]["active"]) | set(dropped)
        relic_list = apply_relic_list(run, available)

    # Upstream 0.6.0 (#372) deja repetir algunos pasivos en su Dungeon Run ("repeatablePassives"). El remix sigue sin
    # repetir ninguno, como hasta la 8.23 (y un pasivo sacado del pool no puede quedar en esa lista: el parser lo rechaza).
    run["treasures"].pop("repeatablePassives", None)

    # Una reliquia (tesoro pasivo, 1 entre 3) después de cada pelea: la rotura viene de apilarlas. Va primero en la ronda.
    if args.relic_every_round:
        for r in run["rounds"]:
            if r["rewards"] and "passiveTreasure" not in r["rewards"]:
                r["rewards"] = ["passiveTreasure"] + r["rewards"]

    # Nombre y texto del remix para los tesoros propios que quedaron en el pool (CardDefOverride en el plugin).
    relic_faces = apply_relic_faces(run, REMIX_TREASURES)

    # Draft inicial: en vez del mazo fijo de la clase, N elecciones de 1 entre 3 antes de la primera pelea.
    if args.draft_start < 0 or args.draft_start > 30:
        sys.exit("--draft-start va de 0 a 30")
    if args.draft_start:
        run["draftStart"] = args.draft_start

    # Volver a sortear: un límite por run, que el botón del cliente muestra; 0 lo oculta.
    if args.rerolls < 0 or args.rerolls > 100:
        sys.exit("--rerolls va de 0 a 100")
    if args.rerolls:
        run["rerolls"] = args.rerolls
    # Volver a sortear por oferta (remix 8.6): se gastan primero; las de la run quedan de extra.
    if args.rerolls_per_offer < 0 or args.rerolls_per_offer > 10:
        sys.exit("--rerolls-per-offer va de 0 a 10")
    if args.rerolls_per_offer:
        run["rerollsPerOffer"] = args.rerolls_per_offer
    # Volver a sortear por jefe vencido (remix 8.8): se suman a los de la run.
    if args.rerolls_per_win < 0 or args.rerolls_per_win > 10:
        sys.exit("--rerolls-per-win va de 0 a 10")
    if args.rerolls_per_win:
        run["rerollsPerWin"] = args.rerolls_per_win

    from boss_power import apply_boss_power, schedule
    # Maná inicial del jefe por tramos (remix 8.6; plugin/Runs/RunDefinition.cs, "bossMana"): vale para cualquier cantidad de rondas.
    boss_mana = []
    if args.boss_mana:
        boss_mana = run["bossMana"] = schedule(args.boss_mana, "--boss-mana", len(run["rounds"]), 9, key="mana", bottom=-3)

    if args.boss_mana_even:
        for row in run["rounds"]:
            row.pop("bossStartingMana", None)

    # Cartas doradas del jefe por tramos (remix 8.16; plugin/Runs/RunRemixOptions.cs, "bossGolden"; cuáles: RunEngine.BossGolden).
    boss_golden = []
    if args.boss_golden:
        boss_golden = run["bossGolden"] = schedule(args.boss_golden, "--boss-golden", len(run["rounds"]), 30)

    # Cosméticos de la run (plugin/Runs/RunCosmeticOptions.cs): una sola vez por run, de lo que el cliente conoce; el tablero
    # sale de la aventura del jefe (remix/bosses/boards.json) y la misión de su script de voz (remix/bosses/boss-voices.json).
    if args.cosmetics == "random":
        run["cosmetics"] = {"heroSkin": "random", "cardBack": "random", "coin": "random", "board": "themed", "bossVoices": True}

    # Afijos aleatorios (remix/tools/affixes.py): algunas cartas ofrecidas traen un afijo, que queda en la carta.
    if args.affixes or args.legendary_affixes:
        from affixes import apply_affixes
        chance = args.affix_chance
        if chance is not None and not 0 < chance <= 100:
            sys.exit("--affix-chance va de 0 a 100")
        apply_affixes(run, args.affix_cap, args.affix_deck_bias, int(chance) if chance is not None and chance == int(chance) else chance,
                      legendary=args.legendary_affixes)
    if args.draft_affixes:
        if "affixes" not in run or not args.draft_start:
            sys.exit("--draft-affixes necesita --affixes (o --legendary-affixes) y --draft-start")
        run["affixes"]["draft"] = True

    from remix8 import apply_remix8
    remix8_lines = apply_remix8(run, args.triple_merge, args.anomalies, args.anomaly_every, args.hero_powers,
                                args.challenges, args.class_share, [int(n) for n in args.boss_deck_size.split(",") if n.strip()],
                                anomaly_choose=args.anomaly_choose, class_mix=args.class_mix, other_classes=args.other_classes)

    shop_rounds = []
    if args.shop:
        from shop import apply_shop
        try:
            gold_win, gold_round = (int(x) for x in args.shop_gold.split(","))
        except ValueError:
            sys.exit("--shop-gold va como BASE,POR_RONDA (por ejemplo 10,1)")
        shop_rounds = apply_shop(run, args.shop_every, args.shop_start_gold, gold_win, gold_round, 30, args.shop_prices, args.shop_cards)
        if relic_list is not None:
            run["shop"]["stock"]["relics"] = 0  # remix 8.44: las reliquias solo salen de las peleas

    lab_rounds = []
    if args.lab:
        from lab import apply_lab
        lab_rounds = apply_lab(run, args.lab_every, args.lab_prices, args.lab_cards)

    event_ids = []
    if args.events_retired and not args.events:
        sys.exit("--events-retired va con --events: el bloque de eventos queda para las runs guardadas con eventos")
    if args.events:
        from events import apply_events
        event_ids = apply_events(run, args.events_chance, args.events_list, args.events_retired)

    if (args.map_enhanced or args.map_enhanced_chance is not None) and not args.map_rules:
        sys.exit("--map-enhanced va con --map-rules: es parte del bloque \"map\"")
    if args.map_optional_fights and not args.map_rules:
        sys.exit("--map-optional-fights va con --map-rules: es parte del bloque \"map\"")
    if args.map_enhanced_chance is not None and not args.map_enhanced:
        sys.exit("--map-enhanced-chance va con --map-enhanced")
    if args.map_enhanced and not args.boss_relics:
        sys.exit("--map-enhanced necesita --boss-relics: el jefe mejorado pelea con sus reliquias y paga una de ellas")
    map_block = None
    if args.map_rules:
        from map import apply_map
        map_block = apply_map(run, enhanced=args.map_enhanced, eliteChance=args.map_elite_chance, optionalHealth=args.map_optional_health,
                              enhancedChance=args.map_enhanced_chance, optionalFights=True if args.map_optional_fights else None)
        if args.boss_mana_even and "enhancedChance" in map_block:
            map_block["enhancedMana"] = 0

    training = None
    if args.training:
        from map import apply_training
        training = apply_training(run)

    smithy = camp = None
    if args.smithy:
        from smithy import apply_smithy
        smithy = apply_smithy(run, args.smithy_prices, args.smithy_golden_affixes)
    if args.camp:
        from smithy import apply_camp
        camp = apply_camp(run, hero_power=not args.camp_no_power)

    places = [p for p, on in (("market", args.black_market), ("library", args.library), ("tavern", args.tavern), ("sanctuary", args.sanctuary))
              if on or args.places]
    place_lines = []
    if places:
        if not args.shop:
            sys.exit("--black-market, --library, --tavern y --sanctuary van con --shop: se pagan con el oro de la run y abren su visita")
        from places import apply_places, DEFAULTS as PLACE_DEFAULTS
        if args.library_price is not None and not 0 <= args.library_price <= 1000:
            sys.exit("--library-price va de 0 a 1000")
        curses = None if args.market_curses is None else [x.strip() for x in args.market_curses.split(",") if x.strip()]
        place_lines = apply_places(run, places, {
            "market": {"curses": curses, "maxCurses": args.market_max_curses, "minHealth": args.market_min_health, "maxPacts": args.market_max_pacts},
            "library": {"perRarity": args.library_stock, "rarity": None if args.library_price is None
                        else dict(PLACE_DEFAULTS["library"]["rarity"], LEGENDARY=args.library_price)},
            "tavern": {"stake": args.tavern_stake},
            "sanctuary": {"fights": args.sanctuary_fights},
        })

    if args.bot_round1:
        hand = [c.strip() for c in args.player_hand.split(",") if c.strip()]
        apply_bot_round1(run, args.deck, args.health, hand)

    # Jefes que la variante no tiene (bosses.json "drop", 13/12: Treasure Vault), con o sin los jefes del remix.
    from make_bosses import drop_bosses
    boss_lines = drop_bosses(run)
    # Jefes que escalan (remix/bosses/, make_bosses.py): curva de vida y respuestas en los mazos de las rondas 5 a 8.
    if not args.retail_bosses:
        from make_bosses import apply as apply_bosses
        boss_lines += apply_bosses(run, relics=args.boss_relics, ascension=args.ascension,
                                  random_decks=args.random_boss_decks, boss_affixes=args.boss_affixes,
                                  adventures=args.adventure_bosses or bool(args.adventure_files), health_curve=args.boss_curve, answers=args.boss_answers,
                                  adventure_only=None if not args.adventure_files else
                                  [n.strip() for n in args.adventure_files.split(",") if n.strip()])
    boss_lines += apply_boss_power(run, args.boss_affix_floor, args.boss_deck_upgrade, hand=args.boss_hand, comeback=args.boss_comeback,
                                   treasures=args.boss_treasures, curve_fix=args.boss_curve_fix, picks=picks,
                                   mana_cap=args.boss_mana_cap, no_hand_discount=args.boss_no_hand_discount, refill=args.boss_refill)
    if args.chronos:
        try:
            start, uses = (int(x) for x in args.chronos.split(":"))
        except ValueError:
            sys.exit("--chronos: RONDA:USOS, por ejemplo 5:2")
        if not 1 <= start <= len(run["rounds"]) or uses < 1:
            sys.exit("--chronos: la ronda va de 1 a {} y los usos desde 1".format(len(run["rounds"])))
        run["chronos"] = {"fromRound": start, "perRun": uses}
        boss_lines.append("  cronos: desde la ronda {}, hasta {} por lado en la run".format(start, uses))
    if args.companions:
        try:
            mine, theirs = ([int(x) for x in side.split(",") if x] for side in args.companions.split(":"))
        except ValueError:
            sys.exit("--companions: RONDAS:RONDAS, por ejemplo 2,5,7:2,5,7")
        for side in (mine, theirs):
            if len(side) > 3 or side != sorted(set(side)) or any(not 1 <= r <= len(run["rounds"]) for r in side):
                sys.exit("--companions: hasta 3 rondas por lado, de 1 a {} y en orden".format(len(run["rounds"])))
        run["companions"] = {"player": mine, "boss": theirs}
        boss_lines.append("  compañeros: el tuyo desde las rondas {}, el del jefe desde {}".format(mine, theirs))
    if args.reinforcements:
        try:
            mine, theirs = (int(x) for x in args.reinforcements.split(":"))
        except ValueError:
            sys.exit("--reinforcements: RONDA:RONDA, por ejemplo 3:3")
        if any(not 0 <= r <= len(run["rounds"]) for r in (mine, theirs)):
            sys.exit("--reinforcements: rondas de 0 a {}".format(len(run["rounds"])))
        run["reinforcements"] = {"player": mine, "boss": theirs}
        boss_lines.append("  refuerzos: el tuyo desde la ronda {}, el del jefe desde la {}".format(mine, theirs))
    if args.midrange_finals:
        if args.retail_bosses:
            sys.exit("--midrange-finals necesita los jefes del remix (sin --retail-bosses)")
        from finals import apply_finals
        boss_lines += apply_finals(run, args.boss_curve)
    from archetypes import attach_core
    boss_lines += attach_core(run)
    if args.pilot_bosses:
        from archetypes import pilot_draw
        boss_lines += pilot_draw(run)


    out = pathlib.Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    # remix 8.86: el texto del remix de las cartas de jefe que cambió, con los jefes ya puestos.
    apply_boss_faces(run, REMIX_TREASURES)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(run, f, ensure_ascii=False, indent=1)
        f.write("\n")

    print("variante: " + str(out))
    print("  tesoros pasivos: {} (+{} de remix/treasures/passives.json)".format(len(run["treasures"]["passive"]), extra_passives))
    for cls in CLASSES:
        bs = [b for b in run["buckets"] if b["class"] == cls]
        own = picks[cls]
        print("  {:11} {:3} curadas ({} std / {} wild), {:2} paquetes: {}".format(
            cls, len(own), sum(c["format"] == "std" for c in own), sum(c["format"] == "wild" for c in own), len(bs),
            ", ".join(b["id"].split("-", 1)[1] + "(" + str(len(b["cards"])) + ")" for b in bs)))
    print("  neutrales curadas: " + str(len(picks["NEUTRAL"])))
    print("  afuera hasta arreglar Assemble: " + (", ".join(sorted(picks["_withheld"])) or "ninguna"))
    print("  arquetipos: {} cartas con tags, {} cartas eje; un paquete elegido pesa {}".format(
        len(run["archetypes"]["cards"]), len(run["archetypes"]["keys"]), CHOSEN_WEIGHT))
    print("  botín: " + ("{} elecciones de 1 carta entre 3 por ronda".format(args.loot_picks) if args.loot_picks else "1 paquete entre 3 por ronda"))
    print("  elección suelta en las rondas: " + ", ".join(str(r) for r in sorted(pick_rounds)))
    print("  quitar carta en las rondas: " + ", ".join(str(r) for r in sorted(remove_rounds)))
    print("  mazo inicial: " + ("draft de " + str(args.draft_start) + " cartas" if args.draft_start else "el fijo de la clase"))
    rerolls = ([str(args.rerolls_per_offer) + " por oferta"] if args.rerolls_per_offer else []) + ([str(args.rerolls) + " por run"] if args.rerolls else []) \
        + ([str(args.rerolls_per_win) + " por jefe vencido"] if args.rerolls_per_win else [])
    print("  volver a sortear: " + (" + ".join(rerolls) if rerolls else "no"))
    print("  maná inicial del jefe: " + ("no (solo lo que trae cada ronda)" if not boss_mana else ", ".join(
        "{:+d} desde la ronda {}".format(s["mana"], s["fromRound"]) for s in boss_mana)))
    print("  cartas doradas del jefe: " + ("no" if not boss_golden else ", ".join(
        "{} desde la ronda {}".format(s["cards"], s["fromRound"]) for s in boss_golden)))
    print("  cosméticos: " + ("skin, dorso y Moneda al azar por run; tablero según el jefe; jefes que hablan"
                              if args.cosmetics == "random" else "los del jugador"))
    print("  tesoros del remix: " + ("+{} (remix/treasures/remix-treasures.json)".format(remix_treasures) if args.remix_treasures else "no"))
    print("  reliquias del remix 8.4: " + ("+{}".format(remix_relics) if args.remix_relics else "no")
          + ("; {} con nombre y texto del remix".format(relic_faces) if relic_faces else ""))
    if relic_list is not None:
        print("  lista de reliquias 8.44: {} pasivas, {} activas, {} de clase; solo en peleas; fuera del pool: {}".format(
            relic_list["passive"], relic_list["active"], relic_list["classes"], ", ".join(relic_list["gone"]) or "ninguna"))
    print("  tienda: " + ("no" if not args.shop else "después de las rondas {}; oro {} + {} x ronda; precios al {} %".format(
        ", ".join(str(r) for r in shop_rounds), *args.shop_gold.split(","), args.shop_prices)))
    print("  eventos: " + ("no" if not args.events else "solo en runs guardadas con eventos (las nuevas no tienen)" if args.events_retired
                           else "{} % después de cada pelea ganada; {}".format(args.events_chance, ", ".join(event_ids))))
    print("  mapa: " + ("los números del motor" if map_block is None else "{}; jefes mejorados: {}".format(
        "élites en el {} % de las filas de peleas".format(map_block["eliteChance"]) if map_block.get("elites", True) else "sin élites",
        "de {} a {} por run, desde la ronda {}; +{} % de vida, +{} de maná, +{} puntos de afijos; pagan una reliquia {} a elegir".format(
            map_block["enhancedMin"], map_block["enhancedMax"], map_block["enhancedFirstRound"], map_block["enhancedHealthPercent"], map_block["enhancedMana"],
            map_block["enhancedAffixPoints"], map_block["enhancedRarity"]) if "enhancedChance" in map_block else "no")
        + ("; pelea opcional en las filas de elección" if map_block["optionalFights"] else "; sin pelea opcional (las filas de elección son sus dos visitas)")
        + "; visitas: " + ", ".join(map_block["visits"])))
    print("  entrenamiento: " + ("no" if not training else "antes de la pelea 2, 3 poderes de héroe fijos en {} clases".format(len(training))))
    print("  laboratorio: " + ("no" if not args.lab else "después de las rondas {}; con el oro de la run; precios al {} %".format(
        ", ".join(str(r) for r in lab_rounds), args.lab_prices)))
    print("  herrería: " + ("no" if not smithy else "en el mapa; dorar {} de oro ({}), innata {} de oro, aligerar {} de oro, abaratar el poder {} de oro; dorada hasta {} afijos".format(
        smithy["golden"]["price"], "/".join(str(v) for v in smithy["golden"]["rarity"].values()), smithy["innate"]["price"],
        smithy["lighten"]["price"], smithy["discount"]["price"], smithy["goldenAffixes"])))
    print("  campamento: " + ("no" if not camp else "en el mapa; quitar una carta" + (", mejorar el poder de héroe básico" if camp["heroPower"] else "")
                              + (" o que el poder de héroe cueste (1) menos (nunca menos de 1)" if camp["discount"] else "")))
    print("  afijos: " + ("no" if not (args.affixes or args.legendary_affixes) else "sí, {} de las cartas ofrecidas, hasta {} por carta{}".format(
        "10 % a 75 % según la ronda" if args.affix_chance is None else "{:g} %".format(args.affix_chance), args.affix_cap, ", con sesgo al mazo" if args.affix_deck_bias else "")
        + (", también en el draft (rarezas de la ronda 1)" if args.draft_affixes else "")))
    print("  lugares del mapa: " + ("no" if not places else "; ".join(place_lines)))
    for line in remix8_lines:
        print(line)
    for line in boss_lines:
        print("  " + line)


if __name__ == "__main__":
    main()
