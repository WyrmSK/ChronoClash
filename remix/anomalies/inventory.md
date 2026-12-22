# Anomalías: inventario

Una anomalía es una regla global para toda la partida, que vale para los dos jugadores (el jugador y el jefe), como en
Dalaran Heist. La run sortea una por run (ver [DISENO.md](../DISENO.md), pieza "Anomalías").

Fuente de los textos: `facts/violet-hold-2026-09.json` y las páginas de hearthstone.wiki.gg de cada aventura.

## Cómo se aplican (motor)

- API: `SabberStoneCore.CardSets.Client.Adventures.RunAnomalies` (`engine/.../Adventures/RunAnomalies.cs`).
  - `RunAnomalies.Apply(GameConfig config, string anomalyId)`: se llama al armar el `GameConfig` de la pelea, antes de
    `new Game(config)`. Agrega la carta de la anomalía al loadout de los dos jugadores y conserva lo que ya tenían.
  - `RunAnomalies.All`: las 34 que `Apply` acepta (18 de Dalaran y 16 de Tumbas).
  - `RunAnomalies.RunLevel`: `ULDA_720` y `ULDA_729`. Su regla es de la run, no de la partida: el motor solo las muestra.
  - `RunAnomalies.IsAnomaly(id)`.
- Cada jugador resuelve su propia copia como Start of Game, después de los mulligans, igual que un tesoro pasivo. La
  copia le pone al jugador la "Player Enchantment" del cliente (`DALA_8xxe`, `ULDA_7xxe`), con la regla tal como le
  toca a él. Por ejemplo, "después de que un jugador lanza un hechizo" es un disparador de cada jugador sobre sus
  hechizos. Así cada efecto pasa una sola vez por evento y el dueño de lo que se crea es el que corresponde.
- Código: `DungeonRun/DalaranAnomalies.cs` y `DungeonRun/TombsOfTerrorAnomalies.cs`. Se registran con una línea en
  `DungeonRunCards.Apply`: `RunAnomalies.Register(register)`.
- Prueba: `tests/engine-proof/RunAnomaliesProof.cs`, con los grupos `run-anomalies-setup`, `run-anomalies-dalaran` y
  `run-anomalies-tombs`. Juega una partida por anomalía, tal como empieza y después de guardar y cargar el estado, y
  revisa el efecto en el jugador 1 y en el jugador 2.

## Dalaran Heist (DALA_850..867): 18, todas implementadas

| Id | Nombre | Regla | Estado | Notas |
|---|---|---|---|---|
| DALA_850 | Arcane | Todos los hechizos cuestan (2) menos | Hecha | Aura de mano de cada jugador |
| DALA_851 | Summons | Después de lanzar un hechizo, se invoca un esbirro al azar del mismo costo | Hecha | Para el que lanzó el hechizo, que es como lo lee la wiki |
| DALA_852 | Crying | Los Battlecries se activan dos veces | Hecha | Mismo tag que Battle Totem (no se suman) |
| DALA_853 | Rattling | Los Deathrattles se activan dos veces | Hecha | Mismo tag que Totem of the Dead |
| DALA_854 | Nesting | Al jugar un esbirro, gana "Deathrattle: invoca una copia 1/1" | Hecha | La copia es la carta normal y no vuelve a anidar |
| DALA_855 | Refreshing | Al final de su turno, cada jugador roba hasta tener 5 cartas | Hecha | Un robo por carta faltante: con el mazo vacío, fatiga y sin bucle |
| DALA_856 | Wild Magic | Los hechizos se lanzan una vez más, con objetivos al azar | Hecha | Como Double Time (Monster Hunt), después del original; la copia no se copia |
| DALA_857 | Glittering | Al jugar una carta de (8) o más, ese jugador suma un tesoro a la mano | Hecha | Cuenta el costo pagado. El pool son los tesoros activos de K&C (`DungeonRunCards.ActiveTreasures`): los de Dalaran no están en el motor |
| DALA_858 | Fishy | "A veces se suman murlocs a la pelea" | Hecha (aproximada) | La wiki dice "una chance chica" al empezar el turno de cada jugador. Usamos 1 en 4 (`DalaranAnomalies.FishyOdds`), un murloc al azar del lado de ese jugador |
| DALA_859 | Gorged | Los dos empiezan con 2 cartas y 2 cristales de maná extra | Hecha | Cristales como Crystal Gem |
| DALA_860 | Dragon Soul | Después de lanzar 3 hechizos en un turno, invoca un Dragón 5/5 | Hecha | `LOOT_209t`, a los 3, 6, 9… hechizos, como la carta de K&C |
| DALA_861 | Ogreish | Los esbirros tienen 50 % de chance de atacar al enemigo equivocado | Hecha | La regla Forgetful del motor, para los esbirros de cada jugador |
| DALA_862 | Reductive | Al final de su turno, las cartas de la mano de ese jugador cuestan (1) menos | Hecha | Reusa el encantamiento por carta de Alchemist's Stone (`ULDA_103e2`), que dice lo mismo |
| DALA_863 | Hallucinating | Los dos empiezan con 10 'Hallucinations' en el mazo | Hecha | `UNG_856` (hoy se llama Spore Hallucination) |
| DALA_864 | Growing | Los esbirros ganan +1/+1 al final del turno de su dueño | Hecha | |
| DALA_865 | Explosive | Al invocar un esbirro, gana "Deathrattle: 1 de daño a todos los esbirros" | Hecha | |
| DALA_866 | Rejuvenating | Al empezar su turno, cada jugador cura 2 a su héroe | Hecha | |
| DALA_867 | Infused | Al invocar un esbirro, gana Taunt, Divine Shield, Rush o Windfury al azar | Hecha | |

## Tombs of Terror (ULDA_702..729): 17, implementadas 16

| Id | Nombre | Regla | Estado | Notas |
|---|---|---|---|---|
| ULDA_702 | Loot-Filled | Al jugar un esbirro, el rival recibe una Moneda | Hecha | |
| ULDA_705 | Booms Away | Cuando muere un esbirro, se baraja una bomba en el mazo de su dueño (5 de daño al robarla) | Hecha | `BOT_511t` |
| ULDA_706 | No-Face | Los héroes son Immune mientras tienen esbirros | Hecha | Aura sobre el héroe que se reevalúa |
| ULDA_707 | Eternal Army | Cuando muere un esbirro, se baraja una copia en el mazo de su dueño | Hecha | La copia es la carta normal, sin afijos |
| ULDA_708 | Dizzying Blows | Cuando un héroe recibe daño, se sortea el costo de la mano de ese jugador | Hecha | 0 a 10, como Togwaggle's Dice; cada tirada reemplaza la anterior |
| ULDA_709 | Angelic Presence | El ataque de los esbirros es SIEMPRE igual a su vida | **No** | El aura de Lightspawn (`AdaptiveEffect`) necesita al esbirro como dueño; dársela con un encantamiento necesita un cambio en el núcleo del motor |
| ULDA_710 | CHARGE! | Todos los esbirros tienen Charge | Hecha | |
| ULDA_711 | Relentless | Todos los esbirros tienen Windfury | Hecha | |
| ULDA_712 | Holograms | Al jugar un esbirro, se invoca una copia 1/1 del lado rival | Hecha | Usa el encantamiento 1/1 de Nesting (`DALA_854e3`) |
| ULDA_713 | Whirling Winds | Al empezar cada turno, 1 de daño a todos los esbirros | Hecha | |
| ULDA_714 | In the Face | Los héroes reciben el doble de daño | Hecha | Se duplica el daño justo antes de que llegue |
| ULDA_715 | Bountiful | Los dos empiezan con 9 cartas en la mano | Hecha | Roban hasta 9 después de los mulligans |
| ULDA_719 | Marin's Return | Los dos empiezan con un cofre del tesoro | Hecha | El Master Chest de Marin (`LOOT_357l`) de cada lado: el que rompe el cofre rival se lleva el tesoro |
| ULDA_720 | Battle Scars | Empezás con 100 de vida y no te curás entre peleas | **Run** | El motor solo la muestra. La run tiene que poner la vida y no curar |
| ULDA_721 | Aleatory | Al empezar, se mezclan los dos mazos y cada uno recibe la mitad | Hecha | Una sola vez (desde la copia del jugador 1). La carta que sobra va al que empieza |
| ULDA_724 | Spellshields | Después de lanzar un hechizo, ese jugador gana 2 de armadura | Hecha | |
| ULDA_729 | Multiclassing | El botín puede ser de cualquier clase | **Run** | El motor solo la muestra. La run tiene que abrir el pool de botín |

## Otras aventuras

Ninguna otra aventura tiene anomalías. Book of Heroes, Book of Mercenaries y Galakrond's Awakening no tienen ninguna. Las
anomalías de Battlegrounds son de ese modo y no están en `facts/`. Las cartas "Anomaly" de Time Travel (`FB_Toki_*`)
son jefes de una Tavern Brawl, no reglas globales.

## Totales

- Inventario: 35 (18 de Dalaran y 17 de Tumbas).
- En el motor: 34. Son 32 reglas de partida más las 2 de run, que el motor solo muestra.
- Sin hacer: 1 (Angelic Presence, que necesita un cambio en el núcleo).

## Propuestas propias del remix

En el espíritu de [DISENO.md](../DISENO.md): multiplicar en lugar de sumar, caos que se elige y una respuesta igual para
el jefe.

Todas necesitan una carta que muestre la regla en la partida (principio 3: nada de overlays). Hay dos caminos: reusar
una cara de anomalía con el texto cambiado (con el sistema de cartas modificadas de remix-client-spike) o una carta
propia del cliente. Hasta que eso exista, quedan como diseño.

| Nombre | Regla (para los dos) | Fantasía o motivo | Cómo se haría en el motor |
|---|---|---|---|
| Eco Arcano | El primer hechizo de cada turno se lanza dos veces (objetivos al azar) | "Un hechizo que limpia la mesa tres veces" | Wild Magic con el tope por turno de Double Time |
| Gemelos | La primera vez por turno que un jugador invoca un esbirro, invoca una copia | "El murloc de 1 maná que llena la mesa" | Disparador AFTER_SUMMON con tope por turno; la copia nace sin afijos de replicación |
| Gigantismo | Los esbirros de (1) maná tienen +2/+2 | Fantasía del murloc | Aura de tablero con condición de costo (como Band of Bees) |
| Pacto de Sangre | Los hechizos cuestan vida en lugar de maná | Mazos de 12 cartas que roban todo | Aura de Elixir of Vile (`SPELLS_COST_HEALTH`) en los dos jugadores |
| Segunda Vida | Al invocar un esbirro, gana Reborn | Tableros que no mueren; el jefe también vuelve | Como Infused, con un solo keyword |
| Muerte Súbita | Desde el turno 10, al empezar su turno cada jugador recibe daño de fatiga | Que el jefe responda a los mazos que se estancan | TURN_START con condición de turno y el contador de fatiga del jugador |
| Ruleta | Al empezar su turno, una carta al azar de la mano cuesta (0) | Caos que rompe la curva | TURN_START: RandomTask sobre la mano y SetCost(0) |
| Tormenta Arcana | Los dos jugadores tienen Spell Damage +1 por cada 3 turnos (máximo +5) | Spell Damage que se apila | Encantamiento con Spell Damage por script data, como Scroll of Nonsense pero subiendo |

Hay que tener cuidado con las que multiplican copias, como Gemelos y Eco Arcano. Siguen las reglas de seguridad de los
afijos: tope por turno y copias sin efectos de replicación.

## Estado (2026-12-05)

- Hecho: 34 anomalías en el motor, la API `RunAnomalies` y 3 grupos de prueba (`run-anomalies-*`), que pasan. La API ya
  se le pasó a remix-card-remove.
- No-Face cuenta los esbirros con `BoardZone.CountExceptUntouchables` (el helper compartido): un esbirro Dormant no
  vuelve Immune al héroe. Los archivos de anomalías pasan `UntouchableBoardSourceCheck` y `ReprintIdentitySourceCheck`.
- `engine-proof` completo pasa en el árbol real (1 de 1 suite, 0 saltadas, 800 s), con los arreglos de las otras
  sesiones en `DalaranHeistBosses.cs`, `Classic/` y `RemixTreasures.cs`.
- Pendiente: Angelic Presence (`ULDA_709`), que necesita un cambio en el núcleo del motor.
