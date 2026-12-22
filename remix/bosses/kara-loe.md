# Jefes de Karazhan y League of Explorers (remix.9, tanda 3)

Los jefes de One Night in Karazhan (`KARA_*`) y League of Explorers (`LOEA*`) como jefes de la run. Se usa la versión
Normal de cada uno. Las cartas Heroicas (`*H`, `*heroic`, `*h`) están en los datos del motor y quedan para después.

| Archivo | Qué tiene |
|---|---|
| `engine/.../Adventures/Classic/KarazhanBosses.cs` | Los poderes de Karazhan y las cartas propias que usan sus mazos |
| `engine/.../Adventures/Classic/ExplorersBosses.cs` | Lo mismo para League of Explorers |
| `engine/.../Actions/CombatRules.cs` | `CapHeroDamage` (Platemail Armor, al lado de Animated Armor), `CapMinionDamage` (la Steel Sentinel de Rafaam), `PreventsHeroDamage` (Dark Pact) y `HeroHasTaunt` (Gallery Protection) |
| `engine/.../Model/Entities/Character.cs`, `Controller.cs` | Los objetivos de ataque cuentan un héroe con Taunt (antes solo esbirros); `TakeDamage` pregunta por Dark Pact y por el tope de la Steel Sentinel |
| `plugin/Npc/DeathValueData.cs` | Una fila nueva, la del Icky Imp (`KARA_09_03a`), regenerada con `DeathProbe`; ninguna fila existente cambió |
| `tests/engine-proof/KaraLoeBossesProof.cs` | Una comprobación por poder de héroe (grupo `kara-loe-bosses`) |
| `kara-loe-bosses.json` | Los jefes para la run, en el formato de `naxx-brm-bosses.json` |
| `remix/tools/naxx_brm_decks.py --name kara-loe` | Arma los mazos: primero el núcleo, después la curva de `deckRules` desde los paquetes |

`make_remix.py --adventure-files dalaran,naxx-brm,kara-loe` (o `--adventure-bosses`) los suma a la variante. **No van en
remix.7**: remix.7 se arma con `--adventure-files dalaran,naxx-brm`, que carga solo esos dos archivos (119 jefes; ningún
`KARA`/`LOEA`). La vida de base es la de Dalaran por ronda (20, 35 o 50) y después escala con la curva de `README.md`;
Illhoof (20) y Rafaam Unleashed (30) traen su propia vida en `health`.

## Estado (2026-12-05, segunda tanda)

- Hecho: 22 jefes (los 18 de la primera tanda, más The Crone, Terestian Illhoof, Zinaar y Rafaam Unleashed) y Flame Wreath
  en el mazo de Shade of Aran. Cada poder tiene su comprobación en el grupo `kara-loe-bosses`, que pasa.
- La variante r8 completa con `--adventure-files dalaran,naxx-brm,kara-loe` tiene 260 jefes (42 entradas KARA/LOEA) y
  `runs` pasa con ella (58.627 comprobaciones; el archivo se copió al bin de la prueba y se restauró).
- Tablas de IA: `DeathProbe` pide una sola fila nueva de esta tanda (Icky Imp), que está agregada. `TriggerProbe` no pide
  ninguna. Las otras diferencias que muestran los probes (`GILA_BOSS_26t`, `ULDA_BOSS_36p`) son de Monster Hunt/Uldum y
  quedan para esa sesión.
- Suites: `engine-proof` completa (con el grupo `kara-loe-bosses` y los chequeos de fuente de intocables y de identidad de
  reimpresiones), `ai-golden`, `ai`, `npc-world` y `runs` pasan en el árbol actual.
- Falta mirar en el juego lo de "Para mirar en el juego".
- Nada commiteado.

## Inventario

### One Night in Karazhan

| Jefe | Héroe | Poder Normal | Rondas | Núcleo del mazo | Estado |
|---|---|---|---|---|---|
| Nazra Wildaxe | `KARA_13_01` | The Horde (2): invoca un Orc Warrior 3/2 | 2-3 | Orc Warrior ×2 | Listo |
| Julianne | `KARA_06_02` | True Love (4): si no tiene a Romulo, lo invoca; Romulo 4/2 la hace Immune | 2-3 | — | Listo |
| The Crone | `KARA_04_01h` | Twister (0): 20 de daño al héroe enemigo (100 en el original; remix 9.16); no se puede usar mientras Dorothee viva | 4-5 | Flying Monkey ×2 | Listo |
| Big Bad Wolf | `KARA_05_01h` | Trembling (pasiva): los esbirros enemigos son 1/1 y cuestan (1) | 4-5 | Big Bad Claws ×2 | Listo |
| The Curator | `KARA_07_01` | Gallery Protection (pasiva): su héroe tiene Taunt | 4-5 | las cinco piezas que se escapan | Listo |
| Netherspite | `KARA_08_01` | Nether Rage (2): +3 de ataque este turno | 4-5 | Nether Breath, Heroic Strike ×2 (en lugar de Empowerment, sin ilustración en el cliente), Terrifying Roar ×2 | Listo, sin portales |
| Terestian Illhoof | `KARA_09_01` | Dark Pact (pasiva): solo los Icky Imps le hacen daño | 4-5 | Icky Imp ×4, Many Imps! ×2, Summon Kil'rek, Shadow Volley ×2, Steal Life ×2 | Listo, vida 20 |
| Shade of Aran | `KARA_12_01` | Ley Lines (pasiva): los dos jugadores tienen Spell Damage +3 | 6-7 | Flame Wreath ×2 | Listo |
| Nightbane | `KARA_11_01` | Manastorm (pasiva): los dos tienen 10 cristales de maná | 6-7 | — | Listo |
| Medivh | `KARA_00_03` | Brilliance (2): roba 3 | 6-7 | Archmage's Insight, Astral Portal ×2, Archmage's Apprentice ×2, Mage Armor, Evocation | Listo |
| Prince Malchezaar | `KARA_13_06` | Legion (2): invoca un Abyssal 6/6 | 7 | Shadow Bolt Volley ×2, Demonic Presence | Listo |

### League of Explorers

| Jefe | Héroe | Poder Normal | Rondas | Núcleo del mazo | Estado |
|---|---|---|---|---|---|
| Sun Raider Phaerix | `LOEA01_01` | Blessings of the Sun (pasiva): quien controla la Rod of the Sun es Immune | 2-3 | Tol'vir Hoplite ×2; arranca con la Rod en mesa | Listo |
| Zinaar | `LOEA02_01` | Djinn's Intuition (0): roba una carta y le da un Deseo al rival | 2-3 | — (elementales) | Listo |
| Chieftain Scarvash | `LOEA05_01` | Trogg Hate Minions! / Spells! (pasivas): los esbirros (o hechizos) enemigos cuestan (2) más; cambia al otro al empezar su turno | 2-3 | — | Listo |
| Lord Slitherspear | `LOEA09_1` | Getting Hungry (0): invoca una Hungry Naga 1/1 | 2-3 | Slithering Archer ×2, Slithering Guard ×2 | Listo, sin Cauldron |
| Archaedas | `LOEA08_01` | Stonesculpting (1): una Earthen Statue 0/2 para cada jugador | 4-5 | Animate Earthen ×2 | Listo |
| Giantfin | `LOEA10_1` | Mrglmrgl MRGL! (0): roba hasta tener tantas cartas como el rival | 4-5 | — (mazo de murlocs) | Listo |
| Lady Naz'jar | `LOEA12_1` | Pearl of the Tides (pasiva): al final de su turno, cada esbirro se transforma en uno que cuesta (1) más | 4-5 | — | Listo |
| The Steel Sentinel | `LOEA14_1` | Platemail Armor (pasiva): su héroe recibe de a 1 de daño | 4-5 | — | Listo |
| Skelesaurus Hex | `LOEA13_1` | Ancient Power (0): cada jugador recibe una carta al azar que cuesta (0) | 6-7 | — | Listo |
| Arch-Thief Rafaam | `LOEA15_1` | Unstable Portal (2): un esbirro al azar que cuesta (3) menos | 6-7 | — | Listo |
| Rafaam Unleashed | `LOEA16_1` | Staff of Origination (pasiva): Immune mientras el bastón carga | 7 | Lantern of Power ×2, Timepiece of Horror ×2, Mirror of Doom ×2 | Listo, vida 30 |

22 jefes, 42 entradas por ronda en la variante.

## Lo que se salteó, y por qué

| Qué | Por qué |
|---|---|
| El ajedrez (`KARA_10_*`, White/Black King) | Tablero fijo, esbirros que no se juegan desde la mano, ataque automático. Es otro juego. |
| Kindly Grandmother (`KARA_05_01b`, fase del Big Bad Wolf) | Es una primera fase con el mismo poder (Trembling) que se transforma en el lobo. Se usa directo el lobo. |
| Prince Malchezaar del Prólogo (`KARA_00_01`) | El mismo jefe que el final (Legion), con otra vida. Se usa el final (`KARA_13_06`). |
| `KARA_09_02` ("Curator" con Dark Pact) | Una carta interna de la aventura, sin pelea propia. |
| Temple Escape y Mine Shaft (`LOEA04_*`, `LOEA07_*`) | Escapes por turnos: "llegá a la salida", elegir camino, la vagoneta. No son un combate contra un héroe. |
| Netherspite: los portales | Blue y Red Portal, Wanda, Susie y Mark son esbirros con haces que apuntan a una posición: la mecánica de haz no existe. Netherspite queda con su poder y sus hechizos. |
| Sir Finley's Cauldron (Slitherspear) | El Cauldron y su Enraged! piden la fase de "salvá a Finley". El jefe queda con Getting Hungry. |
| Rare Spear (`LOEA09_4`) | El arma crece cuando el rival juega una carta Rara: el pool del jugador mezcla rarezas de forma distinta que en la aventura, así que no mide lo mismo. |
| Shattering Spree (`LOEA06_04`) | "Por cada estatua destruida" no dice si cuenta solo las suyas o también las del rival. Animate Earthen queda como la carta de Archaedas. |
| Boneraptor (`LOEA15_3`) | Robar el arma del rival en una run donde casi no hay armas del lado del jugador: no aporta. |
| Murloc Tinyfin (`LOEA10_3`) y Mrgl Mrgl Nyah Nyah (`LOEA10_5`) | El Tinyfin tiene solo una definición vacía del generador viejo; Nyah Nyah necesita "murlocs que murieron esta partida". Giantfin usa murlocs del pool. |

## Cómo quedó cada mecánica (y qué es aproximado)

- **Gallery Protection.** El efecto de Taunt del motor es para esbirros, así que el Taunt del héroe es una regla:
  `CombatRules.HeroHasTaunt` pregunta si el poder del héroe es `KARA_07_02`, y tanto `Character.ValidAttackTargets` como
  la lista de opciones de `Controller` lo suman a los objetivos con Taunt. Si el Curator tiene además un esbirro con
  Taunt, se puede atacar a cualquiera de los dos; a sus esbirros sin Taunt, no. El cliente no dibuja el escudo en el retrato.
- **Platemail Armor.** Va en `CapHeroDamage`, junto a Animated Armor: cada golpe a su héroe es de 1 como máximo (Bolf
  Ramshield sigue recibiendo el golpe entero, como con Animated Armor).
- **Trogg Hate.** `ReplaceHeroPower` no mueve el aura ni el disparador de un poder pasivo (eso lo hace una vez
  `Game.ActivatePassivePower` al empezar), así que el cambio saca los del poder viejo y pone los del nuevo. Arranca con
  Minions! y cambia al empezar cada turno suyo, así que en su primer turno ya está Spells!, como en el original.
- **Manastorm.** Al empezar cada turno, los dos jugadores quedan en 10 cristales (si tenían menos). En el original
  arrancaban con 10; el efecto en la partida es el mismo.
- **Trembling.** Aura sobre la mesa enemiga (1/1) y sobre la mano enemiga (los esbirros cuestan 1). Sus propias cartas no.
- **The Curator: las piezas que se escapan.** Un esbirro al azar de la tribu desde el pool del motor (`RandomMinionTask`),
  no la lista fija de la aventura.
- **Ancient Power.** Una carta al azar del pool de la partida (cualquier tipo, cualquier clase) para cada uno, a coste 0.
- **Unstable Portal.** El mismo efecto que la carta de Goblins vs Gnomes.
- **Rod of the Sun.** Un esbirro 0/5 con aura de Immune sobre el héroe de quien lo controla y un Deathrattle que lo invoca
  del otro lado. Phaerix arranca con ella en la mesa (`board`). El poder Blessings of the Sun solo marca la pasiva.
- **The Crone y Dorothee.** Twister tiene un disparador de Inicio de partida (`BossRules.MarkStandingTrigger`) que invoca a
  Dorothee 0/10 del lado del rival. Su aura mira la posición en cada actualización (`Restless`): los esbirros a su
  izquierda tienen Charge y los de su derecha Taunt. Twister (20 de daño al héroe rival) solo se puede usar cuando no
  queda ninguna Dorothee viva. Si el jugador la pierde, pierde la pelea en ese turno.
- **Dark Pact.** `CombatRules.PreventsHeroDamage`: el daño al héroe de Illhoof se anula si la fuente no es un Icky Imp. La
  fatiga (el héroe como su propia fuente) sí le hace daño, así una pelea sin Imps termina igual. El "pierde 2 de vida" del
  Icky Imp es daño de 2 con el Imp como fuente: si Illhoof tuviera Armor, la Armor lo absorbe. Vida 20 (10 Imps).
- **Flame Wreath.** Secreto: cuando ataca un enemigo, 5 de daño de hechizo a todos los otros enemigos (con Ley Lines son 8).
- **Zinaar.** Djinn's Intuition roba y le da al jugador uno de los cinco Deseos de Normal, al azar. Power, Valor y Glory
  son Descubrir del motor (hechizo, carta de coste 4, esbirro). Companionship ofrece Huffer, Leokk y Misha. More Wishes
  da 2 Deseos al azar, que pueden ser otro More Wishes; la mano llena corta la cadena.
- **Rafaam Unleashed.** El Bastón guarda su carga en el poder. Carga en sus tres primeros turnos: es Immune mientras
  tanto, con un aura `Restless` sobre su héroe. Al empezar el cuarto, invoca uno de los nueve jefes de LoE como esbirro
  5/5, al azar, y deja de ser Immune hasta el comienzo de su turno siguiente; ahí el ciclo empieza de nuevo. Al
  comenzar el primer turno, el poder del jugador pasa a ser Rummage (a su aura o disparador se los saca primero). Rummage
  ofrece 3 de los 10 artefactos que el jugador todavía no tuvo (en la mano o en el cementerio). Cuando ya tuvo los 10,
  da un Boom Bot. Los esbirros jefe hacen lo de su texto; la Steel Sentinel recibe de a 1 de daño
  (`CombatRules.CapMinionDamage`). Lantern of Power, Timepiece of Horror y Mirror of Doom ya estaban en el motor
  (`LoeCardsGen`).
- **Medivh.** En el Prólogo es el héroe del jugador (contra Malchezaar). Acá es jefe, con Brilliance y los hechizos de
  su mazo del Prólogo. Con Brilliance roba mucho: si la partida se alarga, puede llegar a la fatiga.

## Para mirar en el juego

- The Curator: que el cliente deje arrastrar un ataque al héroe y no a sus esbirros sin Taunt (la regla es del motor; el
  cliente no sabe que el héroe tiene Taunt). Si el cliente predice el ataque a un esbirro y el motor lo rechaza, hay que
  marcar el Taunt en el héroe también para el cliente.
- The Steel Sentinel: en rondas 4-5 con 35 o más de vida, de a 1 por golpe puede hacerse muy largo. Ver si conviene
  pasarlo a 2-3 o darle menos vida.
- Big Bad Wolf: con todos sus esbirros a 1/1 y a coste 1, el jugador puede llenar la mesa. Ver si queda fácil.
- Nightbane: los dos con 10 de maná desde el primer turno; ver que la IA del jefe no se trabe y que el mazo del jugador
  (armado para curva) no quede en desventaja.
- Lady Naz'jar: la transformación de fin de turno cambia también los esbirros del jugador; ver la animación.
- Scarvash: el aumento de coste en la mano del jugador cambia de esbirros a hechizos cada turno del jefe.
- Netherspite y Medivh: hechizos del jefe que el cliente nunca mostró en un mazo jugable (Nether Breath, Evocation).
- The Crone: que Dorothee aparezca del lado del jugador al empezar y que el cliente muestre Charge/Taunt según dónde se
  suelta el esbirro. Es una pelea dura: perder a Dorothee es perder la run. Ver si 4-5 es la ronda justa.
- Terestian Illhoof: que el cliente no muestre el golpe como daño cuando la regla lo anula. Las tablas de IA no saben que
  matar un Imp le cuesta vida a Illhoof (el probe no tiene a Illhoof en la mesa); ver si la IA tira sus Imps de más.
- Zinaar: el Descubrir de los Deseos del lado del jugador, y que la IA use Djinn's Intuition aunque le regale cartas.
- Rafaam Unleashed: el cambio de poder del jugador a Rummage en el primer turno (el cliente tiene que mostrar el poder
  nuevo), el Descubrir de artefactos, y si el ciclo (expuesto 1 turno de cada 4) con vida 40 en la variante se hace largo.

## Fuentes

Todas verificadas en hearthstone.wiki.gg:

- [One Night in Karazhan](https://hearthstone.wiki.gg/wiki/One_Night_in_Karazhan), [League of Explorers](https://hearthstone.wiki.gg/wiki/League_of_Explorers)
- Karazhan: [Free Medivh! (Nazra Wildaxe)](https://hearthstone.wiki.gg/wiki/Free_Medivh!), [Prince Malchezaar](https://hearthstone.wiki.gg/wiki/Free_Medivh!/Prince_Malchezaar),
  [Julianne](https://hearthstone.wiki.gg/wiki/Julianne), [Big Bad Wolf](https://hearthstone.wiki.gg/wiki/Big_Bad_Wolf_(boss)),
  [Curator](https://hearthstone.wiki.gg/wiki/Curator), [Netherspite](https://hearthstone.wiki.gg/wiki/Netherspite),
  [Shade of Aran](https://hearthstone.wiki.gg/wiki/Shade_of_Aran), [Nightbane](https://hearthstone.wiki.gg/wiki/Nightbane),
  [An Uninvited Guest (el Prólogo, con Medivh y su mazo)](https://hearthstone.wiki.gg/wiki/An_Uninvited_Guest)
- Karazhan, segunda tanda: [The Crone](https://hearthstone.wiki.gg/wiki/The_Crone), [Terestian Illhoof](https://hearthstone.wiki.gg/wiki/Terestian_Illhoof)
- League of Explorers, segunda tanda: [Zinaar](https://hearthstone.wiki.gg/wiki/Zinaar), [Rafaam Unleashed](https://hearthstone.wiki.gg/wiki/Rafaam_Unleashed)
- League of Explorers: [Sun Raider Phaerix](https://hearthstone.wiki.gg/wiki/Sun_Raider_Phaerix),
  [Chieftain Scarvash](https://hearthstone.wiki.gg/wiki/Chieftain_Scarvash), [Lord Slitherspear](https://hearthstone.wiki.gg/wiki/Lord_Slitherspear),
  [Archaedas](https://hearthstone.wiki.gg/wiki/Archaedas_(boss)), [Giantfin](https://hearthstone.wiki.gg/wiki/Giantfin),
  [Lady Naz'jar](https://hearthstone.wiki.gg/wiki/Lady_Naz%27jar_(boss)), [The Steel Sentinel](https://hearthstone.wiki.gg/wiki/The_Steel_Sentinel),
  [Skelesaurus Hex](https://hearthstone.wiki.gg/wiki/Skelesaurus_Hex), [Arch-Thief Rafaam](https://hearthstone.wiki.gg/wiki/Arch-Thief_Rafaam_(boss))

Los nombres, la vida, los costes y los textos salen de `facts/` (id, dbf y tags); nada sale del cliente.
