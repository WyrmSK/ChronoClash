# Jefes que escalan

Datos de `remix/tools/make_bosses.py`. `make_remix.py` lo aplica por defecto (`--retail-bosses` lo saltea). También se
puede correr solo sobre una variante ya generada, una única vez.

| Archivo | Qué tiene |
|---|---|
| `bosses.json` | La curva de vida y los cambios de mazo de las rondas 5 a 8, con el porqué de cada uno |
| `relics.json` | La reliquia de cada jefe. Se escribe con `--boss-relics`; el motor todavía no la lee |
| `ascension.json`, `ascension.md` | Los 6 niveles de dificultad y la spec para `plugin/Runs/` (remix-card-remove) |
| `boss-affixes.json` | Afijos en el mazo del jefe: un presupuesto de puntos por ronda. Se escribe con `--boss-affixes` (remix.8) |
| `boss-decks.json` | Mazos semi-aleatorios: núcleo y pool temático por jefe. Se escribe con `--random-boss-decks` (remix.8; el motor todavía no los lee) |
| `boss-affixes-and-decks.md` | La spec de los dos anteriores y el diseño del jefe espejo |
| `dalaran-bosses.json`, `dalaran.md` | 41 jefes de Dalaran Heist (remix.9, tanda 1). Se suman con `--adventure-bosses`, que carga todo `*-bosses.json` |
| `monster-hunt-bosses.json`, `monster-hunt.md` | 47 jefes de Monster Hunt (remix.9, tanda 2, completada en R9). No van en remix.7 |
| `tombs-of-terror-bosses.json`, `tombs-of-terror.md` | 64 jefes de Tombs of Terror (remix.9, tanda 2, completada en R9). No van en remix.7 |
| `icc-bosses.json`, `icc.md` | 5 jefes de la Ciudadela de Corona de Hielo (R9), más Marrowgar y Saurfang solo en el motor. No van en remix.7 |
| `archetypes.json` | Balanceo total: 48 arquetipos (plan, cartas clave, recarga, poderes y reliquias que le pegan), el arquetipo de cada jefe sin tema y los 12 jefes del piloto. `remix/tools/archetypes.py` escribe sus mazos fijos en los archivos de jefes (`curated`, `core`) y sus reliquias se listan en `relics.json`; `make_remix.py --pilot-bosses` arma la compilación de prueba en la que el mapa los sortea primero |
| `rastakhan-bosses.json`, `rastakhan.md` | 26 jefes del Rumble Run de Rastakhan (R9): los 9 campeones, una fila por santuario, con el santuario en la mesa. No van en remix.7 |

Todas las opciones están apagadas por defecto. Sin ellas, `make_remix.py` da exactamente la variante de remix.6.

Para remix.7 van los jefes nuevos de Dalaran y de Naxx/BRM, con la curva media y las respuestas:
`--boss-curve medium --adventure-files dalaran,naxx-brm`. Da 119 jefes (218 entradas al separarlos por ronda).
- `--adventure-files` elige qué `*-bosses.json` se cargan (los nombres van sin `-bosses.json`). Así quedan afuera los
  lotes de remix.9 y Kara/LoE.
- La línea completa está en las notas compartidas (`remix7-variant.md`).
- `--boss-curve` tiene tres valores:
  - `full` (por defecto, remix.8): `healthCurve.multiplier`, ronda 8 ≈ 160.
  - `medium` (remix.7): `healthCurve.medium`, ronda 8 = 100. Se ajusta en `bosses.json` después de jugar.
  - `off` (= `--no-boss-curve`): vida de retail, sin separar y sin respuestas.
- Los jefes de las otras aventuras parten de la vida de base de su primera ronda (10, 20, 35 o 50), y la curva los escala
  según la ronda en que aparecen.
- `--no-boss-answers` saca las respuestas con cualquier curva.

## La curva de vida

Vida del jefe = vida de su héroe en retail × multiplicador de la ronda, redondeada a 5.

| Ronda | Multiplicador | Retail | Remix | Vida del jugador |
|---|---|---|---|---|
| 1 | ×1 | 10 | 10 | 15 |
| 2 | ×1 | 20 | 20 | 20 |
| 3 | ×1,25 | 20 | 25 | 25 |
| 4 | ×1,25 | 30-40 | 40-50 | 30 |
| 5 | ×1,5 | 30-40 | 45-60 | 35 |
| 6 | ×1,75 | 20-60 | 35-105 | 40 |
| 7 | ×2 | 40-60 | 80-120 | 45 |
| 8 | ×2,25 | 70 | 160 | 50 |

Por qué:
- **Rondas 1 a 3: casi como en retail.** El mazo todavía es el inicial más uno o dos paquetes, igual que en retail. Subir
  acá solo hace más lenta la parte aburrida.
- **Rondas 4 y 5: +25 % y +50 %.** Primer tesoro pasivo, `cardPick` y `cardRemove`: el mazo ya tiene forma.
- **Rondas 6 a 8: casi el doble.** Es donde el remix rompe el juego: dos pasivas que multiplican, un activo, un mazo
  limpio de 30 y pico cartas y el pool curado. Un mazo roto pega 20 a 40 por turno. Con 160 de vida, el jefe final aguanta
  4 o 5 turnos de eso, lo justo para que sus respuestas lleguen a jugarse.
- **Por qué multiplicar y no un número fijo por ronda:** se mantiene quién es cada jefe. Ixlid y Tad siguen siendo los
  más flojos de su ronda; los de rango 2 siguen siendo los más duros.

Cada jefe de dos rondas ([2,3], [4,5], [6,7]) se separa en una copia por ronda. La primera ronda conserva el id, para que
una run guardada no pierda a su jefe; la otra se llama `<id>-r<ronda>` y queda en la misma familia. Así cada ronda tiene
su número, y un jefe que aparece en la ronda 4 llega a la 5 con el mazo de respuestas. La variante pasa de 47 a 79
entradas. Treasure Vault ya no está en la variante (13/12, `drop` de `bosses.json`): sin mazo y con un poder que solo termina
la partida, en el remix no hacía nada.

## Respuestas al "monstruo único"

Desde la ronda 5, los jefes traen respuestas de su clase y de su tema. Cada respuesta reemplaza cartas flojas o que
ayudaban al jugador, así que el mazo queda del mismo tamaño. El criterio:
- **Transformar y Silence le ganan a los afijos.** Hex, Polymorph y Keeper of the Grove borran buffs, Reborn y los
  Deathrattles de copia. Destruir no siempre alcanza.
- **Con Stealth (Cloak of Invisibility) solo sirve lo que no apunta.** Por eso hay Brawl, Deadly Shot y los efectos al
  azar.
- **Robar o copiar al monstruo da vuelta la pelea.** Faceless Manipulator, Sylvanas y Mind Control lo ponen del lado del
  jefe.

| Ronda | Jefe | Cambio |
|---|---|---|
| 5 | Battlecrier Jin'zo | Big Game Hunter ×2, Spellbreaker ×2, Faceless Manipulator (todos disparan dos veces) |
| 5 | Blackseed | Naturalize ×2, Keeper of the Grove ×2 |
| 5 | Brimstone Warden | Ironbeak Owl ×2, Freezing Trap ×2 |
| 5 | Elder Jari | Keeper of the Grove ×2, Naturalize |
| 5 | Fungalmancer Flurgl | Hex ×2, Earth Shock |
| 5 | Gutmook | Hex ×2 |
| 5 | Kraxx | Brawl |
| 5 | Lyris the Wild Mage | Polymorph ×2 |
| 5 | Mushhuckster Max | Potion of Polymorph ×2 |
| 5 | Russell the Bard | Sap ×2, Kidnapper |
| 5 | Spiritspeaker Azun | Mass Dispel ×2, Sylvanas (con Deathrattles dobles, roba dos) |
| 5 | Thaddock the Thief | Sap ×2, Kidnapper |
| 5 | Waxmancer Sturmi | Hunter's Mark ×2, Faceless Manipulator |
| 6-7 | Blackseed, Gutmook y Waxmancer (rango 2) | Lo mismo que su forma de la ronda 5 |
| 6-7 | Candlebeard (rango 2) | Sap ×2, Assassinate |
| 6-7 | Overseer Mogark (rango 2) | Crush ×2 (le cuesta 3: siempre tiene bichos dañados) |
| 6-7 | Bristlesnarl | Hunter's Mark ×2 |
| 7 | Chronomancer Inara | Polymorph ×2 |
| 6-7 | Jeeru | Naturalize ×2 |
| 6-7 | Lava-Filled Chamber | Meteor ×2 |
| 6-7 | Voodoomaster Vex | Spellbreaker ×2, Big Game Hunter (los dos disparan dos veces) |
| 8 | Azari | Siphon Soul ×2 |
| 8 | King Togwaggle | Sap, Assassinate |
| 8 | Vustrasz | Mind Control, Shadow Word: Death |

Sin cambios, porque ya responden o porque su gracia es otra (el porqué está en `bosses.json`, `unchanged`):
- A. F. Kay y Whompwhisker.
- Pathmaker Hamm (rango 2), George and Karl, Gnosh, Ixlid, Tad, Mothergloop y Trapped Room.
- The Darkness y Xol.

En la ronda 4 los jefes juegan su mazo de retail; solo cambia la vida.

Todas las cartas nuevas son cartas que el motor implementa y el cliente conoce. La admisión de la suite `runs` lo
verifica: "loot remix: ready, nothing blocked".

## Reliquias y Ascension

Están diseñadas, pero el motor de la run todavía no las aplica. Spec y tabla en `ascension.md`. En Ascension 0, solo el
jefe final arranca con su reliquia; los niveles 3 y 8 la extienden a las rondas 6-7 y 5.

## Afijos de jefe (remix.8)

El jefe también recibe afijos, del mismo sistema que el jugador. No hay una lista fija por ronda: cada jefe tiene un
presupuesto de puntos y lo gasta al azar (`boss-affixes.json`). Nada sale del mazo del jugador ni de sus afijos.

Cada rango cuesta puntos:

| Rango | Puntos |
|---|---|
| Común | 1 |
| Raro | 2 |
| Épico | 4 |
| Legendario (solo jefes: una carta propia con épico + raro + raro) | 8 |

Puntos por ronda (`budget`):

| Ronda | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Puntos | 2 | 4 | 6 | 9 | 12 | 16 | 20 | 25 |

Cómo se gastan:
1. Se sortea un rango entre los que el resto del presupuesto puede pagar, con los pesos de la franja de la ronda
   (`weights`). La clave de la franja es la ronda en la que empieza, y vale hasta la siguiente.
2. El rango va a una carta que lo puede tomar (el mismo `CanTake` que los afijos del jugador). Si ninguna puede, ese
   rango queda afuera por el resto del sorteo.
3. Se repite hasta que no queda ningún rango que alcance y entre.

| Franja | Común | Raro | Épico | Legendario |
|---|---|---|---|---|
| Rondas 1-2 | 4 | 1 | - | - |
| Rondas 3-4 | 3 | 3 | 1 | - |
| Rondas 5-6 | 2 | 3 | 2 | 1 |
| Ronda 7 en adelante | 1 | 2 | 3 | 2 |

Con el mismo poder total, un jefe sale con muchos afijos chicos y otro con pocos grandes. Ejemplos de la ronda 5 (12
puntos): A. F. Kay con 1 épico y 4 raros; Jin'zo con el legendario, 1 raro y 2 comunes.

- Los épicos y el legendario caen en el núcleo del jefe (sus cartas propias; sin núcleo, sus esbirros de mayor a menor
  coste). Así la carta peligrosa es la que define al jefe. Los raros y comunes van a cualquier carta del mazo.
- Nunca hay dos entradas en la misma carta, salvo la legendaria (una entrada con tres afijos). El legendario cuesta sus
  8 puntos solo si la carta toma los tres.
- Ascension suma puntos (`bossAffixes: {fromRound, points}` en `ascension.json`): el nivel 1, +2 desde la ronda 4 (antes
  era un raro más); el nivel 10, mientras no existan las anomalías, +4 desde la ronda 6 (antes, un épico más).
- Para la run de 16 peleas se agregan las rondas 9 a 16 a `budget` (y, si hace falta, una franja nueva a `weights`), sin
  tocar código. El parser exige todas las rondas de la run, sin huecos, y rechaza un rango desconocido o puntos negativos.
- La tirada va sembrada por run y por jefe: una pelea repetida tiene los mismos afijos. Nada se guarda.

## Mazos semi-aleatorios (remix.8)

Desde la ronda 5, cada jefe conserva su héroe, su poder y un núcleo de 9 a 12 cartas propias, que incluyen las
respuestas de arriba. El resto (18 a 21 cartas) se sortea en cada run de 2 o 3 paquetes de botín de su tema. Ejemplos:
- Jeeru: `druid-wise-decisions` y `druid-greed`.
- Trapped Room: `hunter-secrets` y `mage-lost-secrets`.
- Azari: `warlock-dire-demons` y `warlock-blood`.

Cada hueco se llena con una carta del mismo tipo (esbirro, hechizo o arma) y de coste parecido a la que reemplaza. Así
el mazo conserva la curva y la mezcla del de retail, que es lo que la IA ya juega bien.

- **Mazos fijos:** A. F. Kay, Lyris, Pathmaker Hamm (rango 2) y Tad. Su mazo es el chiste.
- **Por qué desde la ronda 5:** las rondas 2 a 4 quedan fijas. Es la parte de aprender la run, y una carta del pool
  curado en un jefe de 20 de vida pega demasiado fuerte para esa altura.
- **Detalle por jefe:** en `boss-decks.json`. El algoritmo de referencia es `draw_deck` en `make_bosses.py`.
- **Fijo o semi-aleatorio (regla del usuario):** si la IA juega mal el mazo sorteado de un jefe, ese jefe tiene mazo fijo.
  Cada jefe tiene `deckMode` en `boss-decks.json`, y por defecto es `fixed`. Pasa a `semi-random` solo si la
  simulación muestra que con el mazo sorteado gana y juega casi igual que con el fijo (`deckModeRule`).
  `--random-boss-decks` solo escribe núcleo y pool de los semi-aleatorios.

Mazos de ejemplo, sin tocar la variante:

```powershell
python remix/tools/make_bosses.py --sample-decks <archivo.json> --sample-seeds 1,2,3
```

### Simulación

Arnés: `BossSim` (fuera del repo, en el scratchpad de la sesión de jefes). Juega el mazo fijo y los sorteados de cada jefe
contra un mazo de referencia de la ronda, IA contra IA. Primera tanda: 20 partidas por variante, 2026-12-05. Resultado
parcial: solo 5 jefes tienen las dos variantes.

| Jefe | Gana con fijo | Gana con sorteado | Juega lo que roba (fijo / sorteado) | Decisión |
|---|---|---|---|---|
| Brimstone Warden (r5) | 10 % | 15 % | 63 % / 68 % | semi-aleatorio |
| Russell the Bard (r5) | 5 % | 10 % | 70 % / 73 % | semi-aleatorio |
| Overseer Mogark rango 2 (r7) | 25 % | 20 % | 87 % / 87 % | semi-aleatorio |
| Jeeru (r7) | 30 % | 10 % | 53 % / 51 % | fijo |
| The Mothergloop | 35 % | 15 % | 69 % / 69 % | fijo |

- **Sin errores ni cuelgues** en ninguna partida.
- **Mala jugada vista:** la IA usa los poderes que transforman o dañan sobre sus propios bichos. Greater Evolution de
  Blackseed rango 2 lo hace 152 veces en 20 partidas; Mogark, 164. Es del mazo de retail, no del sorteo, y es tema de la
  IA, no de los datos.
- **Cartas que la IA casi no juega:** Doppelgangster, Rattling Rascal y Spreading Plague en Blackseed.
- **Segunda tanda (2026-12-05):** los 43 jefes del archivo, con 12 partidas por variante.
  - **Cómo se jugó:** con el piloto real del jefe (`RunBossPilot`, difícil) contra `npc-chef-druid`. Son 1224 partidas,
    sin errores y con un solo fallback.
  - **Resultado global:** el mazo de retail gana 35,8 % y el sorteado 27,1 %. Los dos juegan cerca del 70 % de lo que
    roban.
  - **Cumplen la regla en todas sus filas (14):** brimstone-warden, bristlesnarl, elder-jari, gutmook, gutmook-rank2,
    kraxx, mushhuckster-max, russell-the-bard, the-darkness, vustrasz-the-ancient, waxmancer-sturmi,
    waxmancer-sturmi-rank2, whompwhisker y xol-the-unscathed.
  - **Mixtos (cumplen en una ronda y en otra no):** lava-filled-chamber, overseer-mogark-rank2, trapped-room y
    voodoomaster-vex. Mogark está en `semi-random` por la primera tanda, pero acá pierde 17 puntos en la ronda 5.
  - **Pierden mucho con el sorteo:** candlebeard-rank2 (92 % → 8 %), jeeru (50 → 0), ixlid (58 → 17) y king-togwaggle
    (75 → 33).
  - **`deckMode` no cambió:** la regla pide 20 partidas o más por variante y esta tanda tiene 12. Los 14 de arriba son los
    candidatos para una tanda de 20 con solo ellos.
  - **Cartas del sorteo que la IA casi nunca juega aunque le alcance el maná:** Mindgames, Nourish, Silver Vanguard,
    Jan'alai, Stampeding Roar y Master Oakheart. Serían las primeras a sacar de los pools.
  - **Datos crudos:** `aisim/summary.txt` y `results.json`, en el scratchpad de la sesión de jefes (fuera del repo).

## Jefe espejo (solo diseño)

Una pelea opcional de la ronda 7 contra "tu sombra":
- **Héroe:** el de tu clase, con el poder mejorado.
- **Mazo:** 30 cartas de los paquetes de tu clase. La variante "reflejo" mete la mitad de tu propio mazo, con tus afijos.
- **Reliquia:** tu última pasiva.
- **Vida:** el doble de la tuya.

Detalle en `boss-affixes-and-decks.md`, sección 3.

## Comprobación

- `python remix/tools/make_remix.py` regenera `remix/variants/loot-v1.remix.json`. La salida lista cada jefe que cambió.
  Sin opciones, el archivo es idéntico al de remix.6.
- La suite `runs` se compila aparte, con la variante en `data/runs/loot-v1.json`. Pasa entera (`PASS runs`, 55403
  chequeos; 2026-12-05) con la variante por defecto, y también con `--boss-relics --ascension --random-boss-decks
  --boss-affixes`: el parser de hoy ignora los campos nuevos.
- Con `--adventure-bosses` (los 41 de Dalaran), la suite `runs` también pasa: `PASS runs`, 56309 chequeos,
  159 jefes admitidos.
- Con `--adventure-files dalaran,naxx-brm` (2026-12-05):
  - con `--boss-curve off`: `PASS runs`, 56881 chequeos, 119 jefes;
  - sumando `monster-hunt,tombs-of-terror`: `PASS runs`, 57133 chequeos, 203 jefes;
  - con la línea de remix.7 (`--boss-curve medium`): `PASS runs`, 57178 chequeos, 218 entradas.
- Falta probarlo en el juego: si la IA usa bien las respuestas (Naturalize, Sap, Faceless) y si 160 de vida en la
  ronda 8 se siente bien con un mazo roto.

## Estado (2026-12-05)

- **Hecho:**
  - Curva, respuestas, reliquias, Ascension, afijos de jefe, mazos semi-aleatorios con la regla de fijos y diseño del
    espejo.
  - 41 jefes de Dalaran: motor, pruebas de motor y datos.
  - 40 jefes de Monster Hunt y 44 de Tombs of Terror: motor, pruebas de motor y datos. Fuera de remix.7.
  - Todo detrás de opciones apagadas.
- **A medias:**
  - 25 URLs de la wiki sin verificar (`sourceChecked: false`).
  - Los salteados: 34 de Dalaran, 8 de Monster Hunt y 34 de Uldum (cada `.md` dice por qué).
  - Las URLs de Monster Hunt y Uldum, sin verificar.
- **Pausado (2026-12-05), lote de Monster Hunt y Uldum (remix.9):**
  - **Hecho:** motor, pruebas de motor (`--monster-hunt-bosses-only`, `--tombs-of-terror-bosses-only`), datos con mazos
    fijos y documentación (`monster-hunt.md`, `tombs-of-terror.md`). Pasa la suite `runs`.
  - **El árbol compila** para engine-proof. La suite `runs` no recompila ahora por una edición a medias de otra sesión
    en `plugin/Runs/RunRemixOptions.cs`.
  - **Falta:** verificar las URLs, mirar en el juego retratos e intros, y simular la IA con estos jefes.
  - **Boards y voces:** los jefes GILA_ y ULDA_ tienen tablero por prefijo en `boards.json`. No tienen misión de voz en
    `boss-voices.json` (los tiene la sesión de cliente).
  - **Simulación:** la segunda tanda terminó (ver "Simulación"). `deckMode` no cambió, porque tuvo 12 partidas y no 20.
- **Próximo paso:**
  - Con la tanda completa, pasar a `semi-random` los jefes que cumplan `deckModeRule`.
  - Verificar las URLs.
  - Mirar en el juego el retrato y la intro de los jefes de Dalaran.
