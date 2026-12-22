"""remix 8.19: la herrería y el campamento del mapa de la run (plugin/Runs/RunSmithy.cs, RunEngineSmithy.cs).

apply_smithy agrega el bloque "smithy" a la variante: tres trabajos sobre una copia de una carta del mazo, cada uno una vez por
visita: dorar (la copia pasa a dorada y tira afijos hasta 3), innata (empieza siempre en la mano inicial) y aligerar (cuesta 1
menos). remix 8.56: un cuarto, que el poder de héroe cueste (1) menos el resto de la run, nunca por debajo de (1) (era del
campamento, que ya no sale en el mapa de las runs nuevas). apply_camp agrega el bloque "camp": una sola elección, quitar una carta del mazo, mejorar el poder de héroe básico a su
forma de Justicar (AT_132_*) o (remix 8.37) que el poder de héroe cueste (1) menos el resto de la run, en cada campamento y
nunca por debajo de (1). Los dos nodos salen solo en el mapa de la run (filas de elección, layout 3 en adelante) y solo en
las runs empezadas con la opción, así una run guardada antes no cambia su mapa.

Los precios se escriben enteros, escalados por price_pct (100 = los de RunSmithyOptions). Se miden con el simulador:
  dotnet run --project sim/RunSim -c Release -- --variant <variante.json> --map --runs 300
mirando en las decisiones que escribe (acción "bought") qué trabajos compra la política y, en la sección "Economy" del
reporte, cuánto oro gasta en cada uno.
"""

# Los precios de partida (RunSmithyOptions), todos en oro: dorar por rareza, innata, aligerar y abaratar el poder. Dorar se pagaba con el polvo de
# la run hasta el 12/12 (25/30/40/50); son esos números a la mitad (2 de polvo = 1 de oro, remix/tools/lab.py).
GOLDEN = {"COMMON": 13, "RARE": 15, "EPIC": 20, "LEGENDARY": 25}
INNATE = 10
LIGHTEN = 12
DISCOUNT = 10  # remix 8.84 (el usuario, 18/12): costaba 15


def apply_smithy(run, price_pct=100, golden_affixes=3):
    if price_pct < 10 or price_pct > 1000:
        raise SystemExit("--smithy-prices va de 10 a 1000 (por ciento)")
    if golden_affixes < 0 or golden_affixes > 10:
        raise SystemExit("--smithy-golden-affixes va de 0 a 10")
    if "shop" not in run:
        raise SystemExit("--smithy necesita --shop: sus trabajos se pagan con el oro de la run")

    def scale(value):
        return max(0, int(round(value * price_pct / 100.0)))

    run["smithy"] = {
        "golden": {"currency": "gold", "price": scale(GOLDEN["COMMON"]), "rarity": {k: scale(v) for k, v in GOLDEN.items()}},
        "innate": {"currency": "gold", "price": scale(INNATE)},
        "lighten": {"currency": "gold", "price": scale(LIGHTEN)},
        "discount": {"currency": "gold", "price": scale(DISCOUNT)},
        "goldenAffixes": golden_affixes,
    }
    return run["smithy"]


def apply_camp(run, remove=True, hero_power=True, discount=True):
    if not remove and not hero_power and not discount:
        raise SystemExit("--camp sin quitar carta, mejorar ni abaratar el poder no ofrece nada")
    run["camp"] = {"remove": remove, "heroPower": hero_power, "discount": discount}
    return run["camp"]
