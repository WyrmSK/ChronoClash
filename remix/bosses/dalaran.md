# Jefes de Dalaran Heist (remix.9, tanda 1)

- **Motor:** `engine/.../DungeonRun/DalaranHeistBosses.cs`, registrado en `DungeonRunCards.cs` con una línea.
- **Pruebas:** `tests/engine-proof/DalaranHeistBossesProof.cs` (grupo `--dalaran-heist-bosses-only`), con un chequeo por poder.
- **Datos:** `dalaran-bosses.json` tiene la ronda, la fuente, los paquetes de tema y el mazo de cada jefe.
- **Opción:** `make_remix.py --adventure-bosses` (alias `--dalaran-bosses`), apagada por defecto. Carga todo `remix/bosses/*-bosses.json`, así que el lote de Naxx y Blackrock entra con la misma opción. `make_bosses.py --adventure-decks` regenera los mazos que tienen `pool`.
- **Suite `runs`:** con la opción puesta, `PASS runs` (56309 chequeos, 159 jefes admitidos).

Solo se usan los poderes normales (`p`). Las variantes heroicas (`px`) no entran, porque la suite `runs` exige el poder del propio héroe. Los héroes jugables (Rakanishu, Tekahn, etc.) y los taberneros (98h, 99h) quedan afuera.

## Hechos: 41

| Ronda | Jefes |
|---|---|
| 1 | Chomper, Linzi |
| 2-3 | Mo, Awilo, Dazzik, Applebough, Noz, Tipsi, Aki, Ungan, Anarii, Hannigan, Zoie, Gold Elemental, Toomba |
| 4-5 | Albin, Rasil, Nici, Tala, Disidra, Bae Chao, Sharky, Cravitz, P.O.G.O., Erekem, Ichoron, Lavanthor, Sinclari, Deryl, Dagg, Hesutu, Kara Stamper, Lilayell |
| 6-7 | Moragg, Cyanigosa, Nozari, Millificent, Sael'orn, Biggs, Kalec, Smiggs |

- **Vida de base por ronda:** 10 / 20 / 35 / 50, multiplicada después por la curva de `bosses.json`.
- **Mazos:** 30 cartas de paquetes de botín ya admitidos, con la curva de `deckRules` y preferencia por keyword o raza.
- **Decisiones de diseño:**
  - Tipsi no incluye Party Portal (no está implementado).
  - Smiggs recarga dos turnos propios.
  - Moragg empieza con 1 de daño, según el tag del poder.

## Salteados (34) y por qué

- **Necesitan UI o elecciones propias del cliente:** 03 Akazamzarak (feats), 09 Oshi, 25 Jepetto, 34 Carousel, 43 Norroa (timer) y 60 Khadgar.
- **Reglas que el motor no tiene:** 04, 05, 07, 14, 16, 20, 21, 24, 26, 28, 29, 30, 31, 32, 36, 40, 48, 54, 56, 57, 58, 59, 62, 65, 66, 67, 72 y 75. Son poderes que cambian el tablero, la mano o el mazo de formas sin helper, o que tienen fases.
- **Próxima tanda:** quedan para cuando haya tiempo de escribir sus reglas una por una.

## Fuentes

- **16 verificadas en la wiki** (`sourceChecked: true`).
- **Las otras 25 no están verificadas:** la wiki respondió 429.
  - Llevan la URL en forma simple.
  - Dazzik apunta a la página de la aventura, porque la suya dio 404.

## Para mirar en el juego

- Retrato e intro de los 41: que el cliente los muestre como jefe de la run.
- Tipsi y Toomba: las cartas generadas en mano o en mazo.
- Moragg y Kalec: el número del texto (`@`).
- Smiggs: que el poder se vea deshabilitado mientras recarga.
- Peso: con 41 jefes más a peso 4, los de Dalaran salen más seguido que los de Kobolds. Si se quiere un reparto parejo, hace falta que la suite `runs` acepte otro peso.
