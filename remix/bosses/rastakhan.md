# Campeones del Rumble Run de Rastakhan (remix.9, R9)

Los rivales del Rumble Run (Rastakhan's Rumble, `TRLA_*`) como jefes de la run. En retail el jugador es Rikkar, elige un
santuario y enfrenta a los 8 campeones de las otras clases. Cada campeón arranca con su santuario en juego, y el santuario
mejora con el desafío: bajo en el 1-2, medio en el 3-5 y alto en el 6-8.

**Remix 8.37 (decisión del usuario, 13/12: "que arranquen ya con el altar en el tablero es un robo"):** en la run el
santuario de cada campeón arranca **dormido 3 turnos del jefe** y recién ahí despierta, así el jugador arma mesa. El
`board` de cada fila es la forma dormida (`TRLA_xxxt`): el motor la pone Dormant al entrar (`DormantRules`, 3 turnos que
cuentan hacia arriba) y al empezar el tercer turno del jefe la transforma en su santuario, el mismo camino que cuando el
santuario muere y vuelve. Vale para los 26 santuarios de campeón, también el del final Captain Hooktusk (Pirate's Mark).

| Archivo | Qué tiene |
|---|---|
| `engine/.../Adventures/DungeonRun/RumbleRunBosses.cs` | Los 9 campeones, los 28 santuarios con su forma dormida, y sus encantamientos y fichas |
| `tests/engine-proof/RumbleRunBossesProof.cs` | El ciclo de vida del santuario y una comprobación por santuario (grupo `rumble-run-bosses`) |
| `rastakhan-bosses.json` | Los jefes para la run: ronda, `board` (el santuario), `family` (el campeón), paquetes y mazo de 30 |

- **Mazos:** `python remix/tools/make_bosses.py --adventure-decks` (`generate_decks`, sin núcleo). `spells` fija cuántos
  hechizos lleva el mazo de los santuarios que viven de hechizos. El mazo se siembra con el id del jefe, así que
  regenerarlo da el mismo mazo.
- **No entra en remix.7.** Se suma con `--adventure-files ...,rastakhan` o `--adventure-bosses`.
- **Suite `runs`** (2026-12-05), con la línea de remix.8 y
  `--adventure-files dalaran,naxx-brm,monster-hunt,tombs-of-terror,icc,rastakhan`: `PASS runs (60059 checks)`,
  492/492 entradas de jefe.
- **Tablas de IA:** `DeathProbe` y `TriggerProbe` piden 28 filas de muerte (los santuarios: el despertar es un Estertor
  invisible) y 9 de disparo. Están agregadas; ningún valor existente cambió.

## En la run: 26

Una fila por santuario. El nivel bajo va en las rondas 2-3, el medio en 4-5 y el alto en 6-7. `family` es el campeón, así
que en una run no aparece dos veces. La vida es la de base de la ronda; en retail el campeón N tiene 10×N.

| Campeón | Poder | Bajo (2-3) | Medio (4-5) | Alto (6-7) |
|---|---|---|---|---|
| War Master Voone (Guerrero) | Armor Up! | Akali's Horn | Akali's War Drum | Akali's Champion |
| Zentimo (Chamán) | Totemic Call | Krag'wa's Grace | Krag'wa's Lure | — (Tribute from the Tides, afuera) |
| Captain Hooktusk (Pícaro) | Dagger Mastery | Bottled Terror | Treasure from Below | Pirate's Mark |
| High Priest Thekal (Paladín) | Reinforce | Shirvallah's Grace | Shirvallah's Vengeance | Shirvallah's Protection |
| Zul'jin (Cazador) | Steady Throw | Halazzi's Guise | Halazzi's Hunt | Halazzi's Trap |
| Wardruid Loti (Druida) | Shapeshift | Bonds of Balance | Gonk's Mark | Gonk's Armament |
| High Priestess Jeklik (Brujo) | Life Tap | Blood Pact | Dark Reliquary | Hir'eek's Hunger |
| Hex Lord Malacrass (Mago) | Fireblast | Jan'alai's Flame | Jan'alai's Mantle | Jan'alai's Progeny |
| Princess Talanji (Sacerdote) | Lesser Heal | Bwonsamdi's Tome | Bwonsamdi's Covenant | Bwonsamdi's Sanctum |

Los paquetes siguen al santuario. Por ejemplo, Horn va con Carga y Embestir, Halazzi's Trap con Secretos, Sanctum con
Estertores, y Mantle, Pirate's Mark y Tome con 12 a 14 hechizos.

## Reglas y decisiones

- **El santuario muere y vuelve.** Al morir deja su forma dormida (`TRLA_xxxt`, intocable, con contador) en el mismo
  lugar. Al empezar el tercer turno de su dueño vuelve a ser el santuario. Son las dos cartas del cliente.
  - La forma dormida es un esbirro Latente de verdad (`DormantRules`: DORMANT, DORMANT_VISUAL e intocable), como los
    demás Latentes, y despierta en la misma entidad. Su texto cuenta los turnos dormidos ("Turns until this revives:" 3,
    2, 1). Antes (8.23 a 8.33) solo llevaba DORMANT_VISUAL impreso, sin DORMANT, y en pantalla el hueco quedaba vacío.
  - Un santuario puede atacar si tiene Ataque (no tiene CANT_ATTACK; Akali's Champion y Bonds of Balance le dan Ataque).
  - El despertar es un Estertor que no se muestra (`Card.SetInvisibleDeathrattle`). Un disparador de muerte del propio
    santuario no sirve, porque el motor no dispara la muerte de una entidad marcada para destruir.
  - Un Estertor repetido (Sanctum) deja una sola forma dormida.
- **Silenciar, devolver o robar un santuario:** en retail muere en su lugar. Acá eso no está: se silencia, vuelve a la
  mano o cambia de dueño.
- **Tribute from the Tides** (los Gritos de batalla se activan tres veces) está en el motor, pero su fila queda afuera: el
  motor repite un Grito de batalla una sola vez más.
- **Akali's Horn y Halazzi's Hunt:** Overkill de los esbirros del dueño, en su turno. El gancho está en
  `Character.TakeDamage`, al lado del Overkill impreso. Para Horn, el atacante queda marcado y el santuario lo prepara
  de nuevo después del ataque.
- **Akali's War Drum:** los paquetes de Guerrero casi no tienen Dragones. El mazo lleva los que hay (7) y el santuario
  se activa poco.
- **Jan'alai's Flame:** el poder queda marcado si su daño deja un esbirro muriendo, y se recarga después de usarlo.
- **Jan'alai's Mantle:** el santuario reescribe su Daño con hechizos cada vez que la mano de su dueño puede cambiar (entra
  una carta, se juega, se descarta, empieza o termina un turno). Al jugar un hechizo, ese hechizo ya no cuenta.
  - Un `AdaptiveEffect` no sirve: un esbirro no guarda Daño con hechizos de un aura y dejaba el +1 impreso.
  - Una clase de aura nueva tampoco: el esquema de snapshots numera los tipos que aparecen en las definiciones de
    cartas, así que un tipo nuevo cambia el hash de estado de las goldens de Core.
- **Bwonsamdi's Covenant:** curar a un enemigo del dueño hace daño (`Actions.HealingRules`).
- **Hir'eek's Hunger:** en el turno del dueño, el daño a su héroe se cancela y lo recibe el héroe rival.
- **Treasure from Below:** te roba la carta de arriba del mazo al empezar su turno, 2 más barata.
- **Poder de héroe:** el de la carta de héroe de cada campeón. Voone y Malacrass lo nombran en la fila (`CS2_102` y
  `CS2_034`), porque `facts/` da dos ids al mismo dbf y el motor usa el `CS2_`.

## Afuera

- **Tribal Shrine** (`TRLA_107`): no tiene campeón. Está en el motor como santuario con su Provocar impreso.
- **Rikkar** (`TRLA_209h`): es el héroe del jugador.
- **El maná extra** de los campeones 7 y 8 de retail: la curva de vida de la run hace ese trabajo.

## Motor compartido

- `Model/Card.cs`: `SetInvisibleDeathrattle()`.
- `Model/Entities/Character.cs`: el gancho de Overkill de Horn y Hunt, en `TakeDamage`.
- `Actions/HealingRules.cs`: el gancho de Covenant.
- Dos tags privados: `33950` (Horn: atacar de nuevo) y `33951` (Flame: mató con el poder).

## Fuentes

Las URLs son las páginas `_(boss)` de cada campeón en la wiki (`sourceChecked: true`, verificadas el 2026-12-05), más
https://hearthstone.wiki.gg/wiki/Rumble_Run y https://hearthstone.wiki.gg/wiki/Shrine para las reglas del santuario.

## Para mirar en el juego

- Retrato de los 9 campeones y el santuario dormido en la mesa desde el turno 1; despierta al empezar el tercer turno del jefe.
- **Santuario dormido:** el contador de 3 turnos sobre la forma dormida, y que despierte.
- **Akali's Horn:** que el esbirro que hizo Overkill pueda atacar otra vez.
- **Bottled Terror:** el Sigilo de los otros esbirros.
- **Jan'alai's Flame:** que el poder se vea listo otra vez después de matar.
- **Jan'alai's Mantle:** el número de Daño con hechizos sobre el santuario.
- **Tablero y voces:** `TRLA_` → 68 (Rastakhan's Rumble) en `boards.json`, y la misión `TRL_DUNGEON` (2890) en
  `boss-voices.json`: elige el guion de cada campeón por su héroe (`TRL_Dungeon_Boss_200h` a `208h`). Rikkar (`TRLA_209h`)
  no tiene guion de jefe, pero tampoco es jefe acá.
