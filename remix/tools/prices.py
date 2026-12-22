"""remix 9.2 (el usuario, 19/12: "los precios están diferentes en diferentes lugares... pasémoslo todo a 30"): lo que cuesta una
legendaria en la run, el mismo número en la tienda, la biblioteca y el laboratorio (fabricar y duplicar). shop.py, places.py y
lab.py lo toman de acá para que no vuelvan a separarse.
"""
LEGENDARY = 30

# remix 9.8 (el usuario, 20/12: "las cartas de la tienda son un poco baratas"): comprar una carta en la tienda o en la biblioteca, el
# mismo número en las dos. Antes 4/6/9 en la tienda y 5/7/10 en la biblioteca. Fabricar en el laboratorio sigue aparte (lab.py).
CARD = {"COMMON": 6, "RARE": 9, "EPIC": 14, "LEGENDARY": LEGENDARY}
