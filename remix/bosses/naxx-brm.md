# Jefes de Naxxramas y Blackrock (remix.9, tanda 2)

Los jefes de Curse of Naxxramas (`NAX*`) y Blackrock Mountain (`BRMA*`) como jefes de la run. Se usa la versión Normal de
cada uno. La Heroica queda como opción de dificultad para después: sus héroes y poderes (`*H`, `NAX1h_*`) están en los
datos del motor pero no se implementan todavía.

| Archivo | Qué tiene |
|---|---|
| `engine/.../Adventures/Classic/NaxxramasBosses.cs` | Los poderes de Naxxramas y las cartas propias que usan sus mazos |
| `engine/.../Adventures/Classic/BlackrockBosses.cs` | Lo mismo para Blackrock |
| `tests/engine-proof/NaxxBlackrockBossesProof.cs` | Una comprobación por poder de héroe (grupo `naxx-blackrock-bosses`) |
| `naxx-brm-bosses.json` | Los jefes para la run: ronda, paquetes, núcleo, tablero inicial y mazo de 30, en el formato de `dalaran-bosses.json` |
| `remix/tools/naxx_brm_decks.py` | Arma los mazos: primero el núcleo, después la curva de `deckRules` desde los paquetes |

`make_remix.py --adventure-bosses` los suma a la variante con los de Dalaran. Sin la opción, la variante no cambia. La
vida de base es la de Dalaran por ronda (20, 35 o 50) y después escala con la curva de `README.md`, así que no se usan
los 75 de Loatheb ni los 7 de Rivendare.

## Inventario

Normal: el héroe y el poder que se usan. Heroica: la variante que queda para después.

### Naxxramas

| Jefe | Héroe (Normal / Heroica) | Poder Normal | Heroica | Rondas | Estado |
|---|---|---|---|---|---|
| Anub'Rekhan | `NAX1_01` / `NAX1h_01` | Skitter (2): invoca un Nerubian 3/1 | Nerubian 4/4 | 2-3 | Listo |
| Grand Widow Faerlina | `NAX2_01` / `NAX2_01H` | Rain of Fire (2): un misil por carta en la mano rival | cuesta 1 | 4-5 | Listo |
| Maexxna | `NAX3_01` / `NAX3_01H` | Web Wrap (3): devuelve un esbirro rival al azar a la mano | dos esbirros, cuesta 0 | 4-5 | Listo |
| Noth the Plaguebringer | `NAX4_01` / `NAX4_01H` | Raise Dead (pasiva): cuando muere un esbirro rival, un Skeleton 1/1 | Skeleton 5/5 | 4-5 | Listo |
| Heigan the Unclean | `NAX5_01` / `NAX5_01H` | Eruption (1): 2 de daño al esbirro rival de la izquierda | 3 de daño | 2-3 | Listo |
| Loatheb | `NAX6_01` / `NAX6_01H` | Necrotic Aura (2): 3 de daño al héroe rival | igual, 99 de vida | 6-7 | Listo |
| Instructor Razuvious | `NAX7_01` / `NAX7_01H` | Unbalancing Strike (2): 3 de daño | 4 de daño | 4-5 | Listo, sin el cristal |
| Gothik the Harvester | `NAX8_01` / `NAX8_01H` | Harvest (2): roba una carta | además un cristal | 4-5 | Listo |
| The Four Horsemen (Baron Rivendare) | `NAX9_01` / `NAX9_01H` | Unholy Shadow (5): roba 2 | igual | 6-7 | Listo, arranca con los tres jinetes |
| Patchwerk | `NAX10_01` / `NAX10_01H` | Hateful Strike (4): destruye un esbirro | igual | 6-7 | Listo |
| Grobbulus | `NAX11_01` / `NAX11_01H` | Poison Cloud (2): 1 de daño a todos los esbirros; si muere alguno, un slime | 2 de daño a todos los enemigos | 2-3 | Listo |
| Gluth | `NAX12_01` / `NAX12_01H` | Decimate (2): la vida de todos los esbirros pasa a 1 | solo los rivales | 4-5 | Listo |
| Thaddius | `NAX13_01` / `NAX13_01H` | Polarity Shift (0): da vuelta ataque y vida de todos los esbirros | con Feugen y Stalagg | 6-7 | Listo |
| Sapphiron | `NAX14_01` / `NAX14_01H` | Frost Breath (0): destruye los esbirros rivales que no estén congelados | igual | — | **Salteado** |
| Kel'Thuzad | `NAX15_01` / `NAX15_01H` | Frost Blast (0): 2 de daño al héroe rival y lo congela | 3 de daño | 7 | Listo, solo la primera fase |

### Blackrock Mountain

| Jefe | Héroe (Normal / Heroica) | Poder Normal | Heroica | Rondas | Estado |
|---|---|---|---|---|---|
| Coren Direbrew | `BRMA01_1` / `BRMA01_1H` | Pile On! (0): un esbirro de cada mazo al tablero | dos suyos y uno rival | 2-3 | Listo |
| High Justice Grimstone | `BRMA02_1` / `BRMA02_1H` | Jeering Crowd (1): un Spectator 1/1 con Taunt | cuesta 0 | 2-3 | Listo |
| Emperor Thaurissan | `BRMA03_1` / `BRMA03_1H` | Power of the Firelord (2): 30 de daño | igual | — | **Salteado** |
| Garr | `BRMA04_1` / `BRMA04_1H` | Magma Pulse (1): 1 de daño a todos los esbirros | igual, 45 de vida | 4-5 | Listo |
| Baron Geddon | `BRMA05_1` / `BRMA05_1H` | Ignite Mana (0): 5 de daño al héroe rival si dejó maná sin usar | 10 de daño | 6-7 | Listo |
| Majordomo Executus | `BRMA06_1` / `BRMA06_1H` | The Majordomo (2): un Flamewaker Acolyte 1/3 | Acolyte 3/3 | 4-5 | Listo, solo la primera fase |
| Ragnaros the Firelord | `BRMA06_3` / `BRMA06_3H` | DIE, INSECT! (`BRM_027p`, 2): 8 de daño a un enemigo al azar | dos veces | 7 | Listo, como jefe propio |
| Highlord Omokk | `BRMA07_1` / `BRMA07_1H` | ME SMASH (1): destruye un esbirro rival dañado al azar | cualquier esbirro | 2-3 | Listo |
| General Drakkisath | `BRMA08_1` / `BRMA08_1H` | Intense Gaze (pasiva): todo cuesta 1 y los dos tienen un solo cristal | él tiene dos | 6-7 | Listo |
| Rend Blackhand | `BRMA09_1` / `BRMA09_1H` | Open the Gates (2) → Old Horde (2) → Blackwing (1) → Dismount (4) | fichas más grandes | 4-5 | Listo |
| Razorgore the Untamed | `BRMA10_1` / `BRMA10_1H` | The Rookery (1): +1 de vida a los huevos y pone uno | huevos 0/3 | 4-5 | Listo |
| Vaelastrasz the Corrupt | `BRMA11_1` / `BRMA11_1H` | Essence of the Red (0): cada jugador roba 2 | roba 3 y gana un cristal | 2-3 | Listo |
| Chromaggus | `BRMA12_1` / `BRMA12_1H` | Brood Affliction (pasiva): al final de su turno, una aflicción en tu mano | aflicciones de coste 3 | 6-7 | Listo |
| Lord Victor Nefarius | `BRMA13_1` → `BRMA13_3` | True Form (1), después Wild Magic (1): un hechizo al azar de tu clase | igual | 6-7 | Listo, ya transformado (`BRMA13_3`) |
| Omnotron Defense System | `BRMA14_1` / `BRMA14_1H` | Activate Arcanotron (2) → Toxitron (4) → Electron (6) → Magmatron (8) → Activate! (4) | más baratos | 4-5 | Listo |
| Maloriak | `BRMA15_1` / `BRMA15_1H` | The Alchemist (pasiva): todo esbirro invocado da vuelta ataque y vida | además +2/+2 a los suyos | 4-5 | Listo |
| Atramedes | `BRMA16_1` / `BRMA16_1H` | Echolocate (1): se equipa Dragonteeth, que crece con cada carta rival | cuesta 0 | 4-5 | Listo |
| Nefarian (final) | `BRMA17_2` / `BRMA17_2H` | Bone Minions (2): dos Bone Constructs 2/1 | Constructs 4/2 | 7 | Listo, sin la fase de Onyxia |
| Onyxia | `BRMA17_3` / `BRMA17_3H` | Nefarian Strikes! | — | — | **Salteada** |

Son 14 de Naxxramas y 17 de Blackrock (Ragnaros cuenta como jefe propio). En total, 31.

## Lo que se salteó, y por qué

- **Sapphiron.** Frost Breath cuesta 0 y borra cada turno los esbirros rivales que no estén congelados. En retail eso se
  equilibra con el Frozen Champion y con cuándo lo usa la IA, y no pude confirmar ninguna de las dos cosas: la página de
  la wiki no se leyó. Usado todos los turnos, deja al jugador sin tablero toda la pelea.
- **Emperor Thaurissan.** El poder hace 30 de daño y solo se equilibra con Moira Bronzebeard, que lo bloquea mientras
  vive. Moira tiene reglas de ataque propias ("nunca ataca esbirros salvo Taunt") y no está claro de qué lado arranca.
  Sin ella, el jefe gana en un turno.
- **Onyxia.** Es la primera fase de la pelea final. Su poder (`BRMA17_8`, "Nefarian rains fire from above!") no tiene un
  efecto escrito en la carta. Nefarian (`BRMA17_2`) sí entra como jefe propio.
- **Las fases.** La segunda fase de Kel'Thuzad (Chains y los Guardian of Icecrown), el paso de Majordomo a Ragnaros y la
  transformación de Victor Nefarius en Nefarian necesitan cambiar de héroe en medio de la pelea. Cada una entra como
  jefe de una sola fase: Kel'Thuzad con Frost Blast, Majordomo con sus acólitos, Ragnaros por separado y Nefarian ya
  transformado. Las cartas que Ragnaros le da al jugador contra Nefarian también quedan afuera.
- **El cristal de Razuvious.** En retail el jugador controla a los Understudies con el Mind Control Crystal. Acá
  Razuvious lleva dos Understudies 0/7 con Taunt en el mazo y el jugador no recibe el cristal.
- **Cartas propias sin implementar, fuera de los mazos:** Worshipper (Faerlina), Massive Runeblade (Razuvious), Runeblade
  (Rivendare), Frozen Champion y Pure Cold (Sapphiron), Dark Iron Bouncer (Coren, "siempre gana Brawls"), Chromatic
  Mutation (Chromaggus) y las cartas de Ragnaros para el jugador (`BRMA13_5` a `BRMA13_8`).

## Cómo quedó cada mecánica (y qué es aproximado)

- **Pile On!** usa la misma regla que Join the Fray de Whompwhisker: primero recluta él y después el jugador.
- **Rain of Fire** dispara los misiles uno por uno con `SplitHits`, igual que Arcane Missiles.
- **Eruption** busca el esbirro de más a la izquierda con `BoardZone.FirstInteractable`, así que saltea los
  Untouchable.
- **Poison Cloud** invoca un solo slime si muere al menos un esbirro, como dice la carta.
- **Firesworn** cuenta los Firesworn propios que murieron en el turno, incluido él mismo. Si mueren tres juntos, cada
  uno pega 3: 9 en total.
- **Living Bomb** explota al principio del siguiente turno de Geddon: 5 de daño al héroe rival y a todos sus esbirros.
- **Ignite Mana** mira el maná que el rival dejó sin usar en su turno. La IA no lo usa si el rival gastó todo.
- **Intense Gaze** pone el tope de cristales en 1 al principio de cada turno, en los dos lados. El poder del jugador
  cuesta 2, así que no se puede usar durante esta pelea; en retail pasaba lo mismo.
- **Rend** encadena los cuatro poderes y después de Dismount vuelve a Open the Gates. La wiki no dice qué viene después
  de Dismount.
- **The Rookery** hace nacer los huevos con 4 o más de vida cuando se usa. Un huevo que llega a 4 por otra vía (un
  buff) nace recién en el próximo uso.
- **Brood Affliction:** Red y Green pegan y curan al principio del turno de quien la tiene. Black copia cada carta que
  roba Chromaggus. Blue y Bronze bajan en 1 el costo de los hechizos o esbirros de Chromaggus mientras el rival tenga al
  menos una. Dos iguales no se suman; en retail sí.
- **Omnotron.** Los Tron se invocan, no se "despiertan". Arcanotron da Spell Damage +2 a los dos jugadores. Magmatron le
  pega 2 a quien juega una carta. Activate! invoca un Tron al azar. En retail los poderes de Tron se usaban solos al
  principio del turno; acá la IA los usa cuando le alcanza el maná.
- **The Alchemist** usa el registro de `NAX13_02e` (Polarity) para el intercambio, porque la versión Normal no tiene
  un enchant propio.

## Para mirar en el juego

- Que los héroes y poderes de Naxx y Blackrock se vean bien en el tablero de la Dungeon Run: retrato, marco y texto. Son
  cartas de aventura que el cliente conoce pero que nunca se mostraron fuera de su aventura.
- **Rivendare y los tres jinetes.** El tablero inicial y la inmunidad del héroe: que se lea que hay que matar a los
  jinetes primero.
- **Drakkisath.** Que el cliente muestre bien el tope de 1 cristal y que todas las cartas cuesten 1.
- **Chromaggus.** Que las aflicciones lleguen a la mano con su texto, que se puedan jugar para sacárselas de encima y que
  se lea el daño o la curación al principio del turno.
- **Rend y Omnotron.** Que el cambio de poder se vea en el momento, sin animaciones raras.
- **Maloriak.** Que el intercambio de ataque y vida al invocar se vea en el esbirro.
- **Geddon.** Que la Living Bomb se vea en el esbirro marcado y explote al principio de su turno.
- **La IA.** Que Thaddius no use Polarity Shift en contra suyo (cuesta 0, así que puede usarlo todos los turnos) y que
  Gluth no use Decimate cuando lo perjudica.

## Fuentes

Cada jefe tiene su página de la wiki en `source`, y todas se abrieron (`sourceChecked`, 2026-12-05). Majordomo no tiene
página propia: su pelea es la primera fase de la de Ragnaros. Coren y Grimstone redirigen a la página de su encuentro
(Grim Guzzler y Dark Iron Arena). Las mecánicas se leyeron en detalle solo para Kel'Thuzad, Chromaggus, Omnotron, Rend y
Victor Nefarius. Del resto, los nombres, la vida y el texto salen de `facts/violet-hold-2026-09.json`.
