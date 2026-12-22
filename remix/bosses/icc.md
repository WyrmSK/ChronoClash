# Jefes de la Ciudadela de Corona de Hielo (remix.9, R9)

Las misiones de Knights of the Frozen Throne (`ICCA*`) como jefes de la run. En retail el jugador lleva su propio mazo y no
hay modo Heroico. Se usa solo la primera forma de cada jefe.

| Archivo | Qué tiene |
|---|---|
| `engine/.../Adventures/Classic/FrozenThroneBosses.cs` | Los poderes y las cartas propias que usan los mazos |
| `tests/engine-proof/FrozenThroneBossesProof.cs` | Una comprobación por poder y por carta con efecto (grupo `icc-bosses`) |
| `icc-bosses.json` | Los jefes para la run: ronda, paquetes, núcleo y mazo de 30, en el formato de `naxx-brm-bosses.json` |

- **Mazos:** `python remix/tools/naxx_brm_decks.py --name icc`. Primero el núcleo, después la curva de `deckRules`.
- **No entra en remix.7.** Se suma con `--adventure-files ...,icc` o `--adventure-bosses`.
- **Suite `runs`** (2026-12-05), con la línea de remix.8 y `--adventure-files dalaran,naxx-brm,monster-hunt,tombs-of-terror,icc`:
  `PASS runs (59738 checks)`, 440/440 entradas de jefe.
- **Tablero:** `RunBoards` ya tiene `ICCA` → 54.
- **Voces:** cada jefe se juega en su misión (`boss-voices.json`): Lich King `ICC_08_FINALE` (2265), Putricide 2264,
  Deathwhisper 2495, Lana'thel 2262 y Sindragosa 2212.
- **Tablas de IA:** `DeathProbe` y `TriggerProbe` no piden filas nuevas.

## En la run: 5

| Jefe | Héroe | Poder | Rondas | Núcleo | Paquetes |
|---|---|---|---|---|---|
| The Lich King | `ICCA08_001` | The Scourge (2): un Ghoul 2/2 | 2-3 | Val'kyr Shadowguard | `priest-resurrection`, `warlock-sacrifice` (Estertor) |
| Professor Putricide | `ICCA07_001` | Mad Science (pasiva): los Secretos cuestan 0, en las dos manos | 2-3 | 2 Growing Ooze | `mage-lost-secrets`, `mage-unique` (Secretos) |
| Lady Deathwhisper | `ICCA10_009` | Whisper of Death (0): tus esbirros quedan con 1 de vida | 4-5 | — | `priest-domination`, `priest-discipline` |
| Blood-Queen Lana'thel | `ICCA05_001` | Vampiric Leech (2): 3 de daño con Robo de vida | 4-5 | 2 Sleeping Acolyte (0/10) | `warlock-blood`, `priest-holy` (Robo de vida) |
| Sindragosa | `ICCA04_001` | Frost Breath a 20 y a 10 de vida, después Ice Claw (2): 2 de daño | 6-7 | Unchained Magic | `mage-frost`, `mage-unique` (Congelar) |

La ronda sale de la fuerza del poder, como en Tumbas. Los datos dan 30 de vida a todos (20 a Saurfang); en la run vale la
vida de base de la ronda.

## Reglas y decisiones

- **The Lich King:** solo The Scourge. Quedan afuera Frostmourne (a 7 de maná, con almas atrapadas, Harvest of Souls y
  Remorseless Winter) y los hechizos de desafío por clase del turno 1. La wiki no dice cuántas almas salen ni de qué lado.
  Con solo The Scourge, el poder vale como el de Anub'Rekhan: por eso va en las rondas 2-3.
- **Val'kyr Shadowguard:** al empezar el turno de su dueño destruye un esbirro enemigo al azar y se destruye.
- **Putricide:** solo Mad Science. Las fases de 15 de armadura (Madder y Maddest Science, Festergut y Rotface) no están.
- **Lady Deathwhisper:** el poder cuesta 0 y no se puede usar si ningún esbirro enemigo tiene más de 1 de vida. Sin los
  90 de armadura ni Valithria.
- **Lana'thel:** su poder es Vampiric Leech. Vampiric Bite es el poder que le queda al jugador mordido (Bite of the
  Blood-Queen), y esa mordida no está.
- **Sindragosa:** los Bloques de Hielo son 0/7 intocables y ocupan lugar en tu mesa. Un golpe que la baja de más de 20 a
  10 o menos va directo a Ice Claw, con una sola transformación. Los umbrales son fijos (20 y 10), aunque en la run tenga
  65 de vida.
  - El motor no prende solo el disparador de un poder reemplazado: `FrostBreath` apaga el viejo y prende el nuevo.
- **Unchained Magic (1):** 3 de daño al héroe rival por cada hechizo en su mano.

## Solo en el motor (con prueba)

- **Lord Marrowgar:** Skeletal Reconstruction (0) lo cura entero. Bone Spike pega 15 al héroe rival al empezar el turno,
  Bone Storm hace 1 a todos los enemigos y roba, y Bryn'troll es un arma 3/6 con Viento furioso. Hay que matarlo en un
  turno, y con mazos de botín no se puede.
- **Deathbringer Saurfang:** Blood Rune solo deja que lo dañen armas: un arma o su héroe atacando con un arma. La fatiga
  también cuenta, para que la pelea pueda terminar. La regla está en `Actions.CombatRules.PreventsHeroDamage` (motor
  compartido, al lado de la de Illhoof). Blood Beast cura 3 al empezar el turno. Sin armas no se le gana, y muchas clases
  no las tienen en sus paquetes.

## Afuera

- **Valithria Dreamwalker:** no es un jefe. Es un esbirro del jugador que hay que curar.
- **El prólogo** (A Fateful Encounter): una pelea guionada, hecha para perder.
- **Las fases** de Putricide y del Rey Exánime.

## Fuentes

Las URLs son las páginas `_(boss)` de la wiki (`sourceChecked: true`, verificadas el 2026-12-05). Fandom no respondió.
Los dos datos que vienen de guías y no de la wiki (que Marrowgar se cura siempre que está dañado, y los 90 de armadura de
Deathwhisper) solo deciden qué queda afuera.

## Para mirar en el juego

- Retrato e intro de los 5.
- **Sindragosa:** la transformación en Bloques de Hielo y el cambio de poder, dos veces.
- **Deathwhisper:** que el daño de Whisper of Death se vea en cada esbirro.
- **Putricide:** el costo 0 de los Secretos en tu mano.
- **Lana'thel:** la curación de Robo de vida en su héroe.
