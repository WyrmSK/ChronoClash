# Hero powers alternativos del jugador

Objetivo (remix.8): que cada run pueda usar un hero power distinto del básico de la clase. Acá están los que existen como
cartas del cliente 37.0, cuáles implementa el motor, cuáles no y por qué, y la spec para engancharlo a la run.

- Código: `engine/SabberStoneCore/src/CardSets/Client/Adventures/DungeonRun/AdventureHeroPowers.cs` (los nuevos).
- API: `GameConfig.Player1HeroPowerCard` / `Player2HeroPowerCard` (null = el del héroe). Ver "Spec de la run".
- Datos para la run: [heropowers.json](heropowers.json) (por clase + `any`).
- Tests: grupo `adventure-hero-powers` de `engine-proof` (`tests/engine-proof/AdventureHeroPowersProof.cs`), un caso por
  poder; además pasa por los 17 que ya estaban en el motor dados desde el arranque, y por snapshot donde importa.

Textos: los del cliente 37.0 (HearthstoneJSON 254477). Donde el `facts` difiere, se dice.

## Resumen

| Origen | Existen (del jugador) | Implementados | Fuera |
| --- | ---: | ---: | --- |
| Dalaran Heist (`DALA_<Clase>_HP1/HP2`) | 18 | 18 nuevos | — |
| Tombs of Terror (`ULDA_<Héroe>_HP1..3`) | 12 | 11 nuevos | Dino Tracking |
| Monster Hunt (`GILA_x00p`) | 4 | 2 nuevos | Fire!, Temporal Loop |
| Rumble Run (`TRLA_065p`) | 1 | 1 nuevo | — |
| Caballero de la Muerte (`ICC_*p`, Prince's Ring) | 9 | 9 ya estaban | — |
| Básicos mejorados (`AT_132_*`) | 9 | 9 ya estaban | — |
| **Total** | **53** | **50** (32 nuevos + 18 que ya estaban) | 3 |

Por clase (nuevos + ya existentes, sin contar los 6 neutros de Caballero de la Muerte que sirven a todas):

| Clase | Nuevos | Ya estaban | Total |
| --- | ---: | ---: | ---: |
| Druida | 5 | 1 | 6 |
| Cazador | 5 | 1 | 6 |
| Mago | 4 | 1 | 5 |
| Paladín | 4 | 1 | 5 |
| Sacerdote | 2 | 2 (Voidform) | 4 |
| Pícaro | 4 | 2 (Death's Shadow) | 6 |
| Chamán | 3 | 1 | 4 |
| Brujo | 2 | 1 | 3 |
| Guerrero | 3 | 2 (Bladestorm) | 5 |
| Cualquiera (`any`) | — | 6 | 6 |

## Dalaran Heist (18, todos implementados)

Cada héroe jugable tenía dos alternativos además del básico. Los "Hero Power Watcher" (`DALA_<Clase>_HPe`) son de la
progresión de la aventura y no hacen falta.

| Id | Nombre | Coste | Efecto (cliente 37.0) | Estado | Dificultad |
| --- | --- | ---: | --- | --- | --- |
| DALA_Druid_HP1 | Lifebloom | 2 | Restaura un esbirro a vida completa. | nuevo | fácil |
| DALA_Druid_HP2 | Touch of Bark | 2 | +1/+1 a un esbirro (`DALA_Druid_HP2e`). | nuevo | fácil |
| DALA_Hunter_HP1 | Opportunist | 2 | +2 de ataque a un esbirro este turno (`DALA_Hunter_HP1e`). | nuevo | fácil |
| DALA_Hunter_HP2 | Pet Training | 1 | Agrega un Shifting Chameleon 1/1 a la mano; cada turno en mano se transforma en un esbirro de coste 1 al azar (como Shifter Zerus, con `DALA_Hunter_HP2e`). | nuevo | media |
| DALA_Mage_HP1 | Burning Wit | 1 | Una carta al azar de la mano cuesta (2) menos (`DALA_Mage_HP1e`). | nuevo | fácil |
| DALA_Mage_HP2 | Frostburn | 2 | Congela un personaje; si ya estaba congelado, le hace 2. | nuevo | fácil |
| DALA_Paladin_HP1 | Backup | 2 | Tres Reclutas 1/1 a la mano. | nuevo | fácil |
| DALA_Paladin_HP2 | Boon of Light | 2 | Escudo divino a un esbirro propio. | nuevo | fácil |
| DALA_Priest_HP1 | Distort | 2 | Intercambia ataque y vida de un esbirro (`DALA_Priest_HP1e`, como Crazed Alchemist). | nuevo | fácil |
| DALA_Priest_HP2 | Soothe | 1 | −2 de ataque a un esbirro hasta tu próximo turno (`DALA_Priest_HP2e`). | nuevo | media |
| DALA_Rogue_HP1 | Yoink! | 2 | Una carta al azar de otra clase a la mano (pool de la partida). | nuevo | fácil |
| DALA_Rogue_HP2 | Cut-less | 2 | 2 de daño a un esbirro sin daño. | nuevo | fácil |
| DALA_Shaman_HP1 | Evolution | 2 | Transforma un esbirro propio en uno que cuesta (1) más. | nuevo | fácil |
| DALA_Shaman_HP2 | Refresh | 1 | Roba una carta. Sobrecarga (1). | nuevo | fácil |
| DALA_Warlock_HP1 | Pain Split | 2 | Recibís 2 de daño. Hacés 2. | nuevo | fácil |
| DALA_Warlock_HP2 | The Pact | 2 | Recibís 2. Invocás un Imp 2/2 (`DALA_Warlock_HP2t`). | nuevo | fácil |
| DALA_Warrior_HP1 | Invigorating Brew | 2 | 1 de daño a un esbirro y +2 de ataque (`DALA_Warrior_HP1e`). | nuevo | fácil |
| DALA_Warrior_HP2 | Undermine | 2 | Mezcla dos Improvised Explosive en el mazo rival (se lanzan al robarse: 3 de daño a quien roba, y roba otra). | nuevo | media |

## Tombs of Terror (11 de 12)

| Id | Nombre | Clase | Coste | Efecto | Estado | Dificultad |
| --- | --- | --- | ---: | --- | --- | --- |
| ULDA_Brann_HP1 | Spread Shot | Cazador | 2 | 1 de daño, después 1 al héroe enemigo. | nuevo | fácil |
| ULDA_Brann_HP2 | Well Equipped | Guerrero | 2 | Equipa un arma al azar con durabilidad 1. | nuevo | fácil |
| ULDA_Brann_HP3 | Dino Tracking | Cazador | — | Pasivo: al inicio de tu turno, descubrís qué carta robás. | **no** | difícil: el robo del turno no espera una elección; habría que diferirlo hasta la respuesta |
| ULDA_Elise_HP1 | Elise's Might | Druida | 2 | Elegí uno: +2 de ataque este turno (reusa `AT_132_DRUIDe`), o 2 de armadura. | nuevo | fácil |
| ULDA_Elise_HP2 | Druidic Teaching | Druida | 2 | Restaura 2; si el objetivo queda a vida completa, robás. | nuevo | fácil |
| ULDA_Elise_HP3 | Starseeker | Druida | — | Pasivo: después de lanzar 2 hechizos en un turno, un Moonfire a la mano. | nuevo | fácil |
| ULDA_Finley_HP1 | New "Recruits" | Paladín | 2 | Invoca un Amalgam con todos los tipos (`ULDA_Finley_HP1t`; el texto dice 2/2, la fila de `facts` lo tiene 2/1 y manda esa). | nuevo | fácil |
| ULDA_Finley_HP2 | Bubble Blower | Chamán | 1 | Descubrí un esbirro con Grito de batalla de Chamán o Paladín. Sobrecarga (1) (la fila de `facts` no trae el tag OVERLOAD; se aplica por código). | nuevo | media |
| ULDA_Finley_HP3 | Power Up! | Paladín | 2 | Escudo divino y Viento furioso a un esbirro. | nuevo | fácil |
| ULDA_Reno_HP1 | Amateur Mage | Pícaro | 2 | 1 de daño; Combo: 2. | nuevo | fácil |
| ULDA_Reno_HP2 | "Relicologist" | Mago | 0 | Tu próximo hechizo de este turno tiene +2 de daño de hechizo (`ULDA_Reno_HP2e`). | nuevo | media |
| ULDA_Reno_HP3 | Arcane Craftiness | Mago | 2 | Dos misiles de 1 a enemigos al azar; si muere algún esbirro, se repite (tope: 16 tandas). | nuevo | media |

Fuera de esta lista: `ULDA_039` Uldum Treasure Cache (tesoro de la aventura, no un hero power de héroe).

## Monster Hunt (2 de 4)

| Id | Nombre | Héroe | Coste | Efecto | Estado | Dificultad |
| --- | --- | --- | ---: | --- | --- | --- |
| GILA_400p | Dog Whistle | Shaw (Cazador) | 2 | Invoca un Bloodhound 1/1 con Embestida (`GILA_400t`). | nuevo | fácil |
| GILA_500p2 | Scavenge | Tess (Pícaro) | 2 | Descubrí un hechizo de clase jugado esta partida (por cualquiera de los dos). No se puede usar si no hay ninguno. | nuevo | media |
| GILA_600p | Fire! | Crowley | 2 | Dispara los Cañones. | **no** | depende de los Cañones de la aventura |
| GILA_900p | Temporal Loop | Toki | — | Empezá tu turno de nuevo. | **no** | difícil: rehacer el turno no existe en el motor |

## Rumble Run (1)

| Id | Nombre | Clase | Coste | Efecto | Estado |
| --- | --- | --- | ---: | --- | --- |
| TRLA_065p | Steady Throw | Cazador | 2 | 2 de daño al héroe enemigo. | nuevo, fácil |

## Ya estaban en el motor (18)

Caballero de la Muerte (los que usa Prince's Ring) y los básicos mejorados de TGT. El test los da desde el arranque y
verifica que se puedan usar. Voidform se refresca y Death's Shadow agrega su carta, también después de un snapshot.

| Id | Nombre | Clase | Efecto |
| --- | --- | --- | --- |
| ICC_481p | Transmute Spirit | cualquiera | Transforma un esbirro propio en uno que cuesta (1) más. |
| ICC_827p | Death's Shadow | Pícaro | Pasivo: durante tu turno, una Shadow Reflection a la mano. |
| ICC_828p | Build-A-Beast | cualquiera | Armá una Zombeast. |
| ICC_829p | The Four Horsemen | cualquiera | Invoca un Jinete 2/2; con los 4, destruye al héroe enemigo. |
| ICC_830p | Voidform | Sacerdote | 2 de daño; después de jugar una carta, se refresca. |
| ICC_831p | Siphon Life | cualquiera | Robo de vida. 3 de daño. |
| ICC_832p | Plague Lord | cualquiera | Elegí uno: +3 de ataque o 3 de armadura. |
| ICC_833h | Icy Touch | cualquiera | 1 de daño; si mata, invoca un Elemental de agua. |
| ICC_834h | Bladestorm | Guerrero | 1 de daño a todos los esbirros. |
| AT_132_DRUID … AT_132_WARRIOR | básicos mejorados | cada clase | Dire Shapeshift, Ballista Shot, Fireblast Rank 2, The Silver Hand, Heal, Poisoned Daggers, Totemic Slam, Soul Tap, Tank Up!. |

Variantes de skins (`CS2_*_H*`, `AT_132_*a/b/c`, `HERO_SKINS`): son copias cosméticas de los básicos, no alternativos.
Los hero powers de jefes (K&C, Naxx, BRM, LOE, Karazhan, Tavern Brawl, Puzzle Lab) quedan para el lado de los jefes.
`BOT_238p` (Big Red Button de Dr. Boom) está en el motor pero va atado a su carta de héroe; no entra.

## Cambios fuera de los archivos nuevos (mínimos)

- `Config/GameConfig.cs`: `Player1HeroPowerCard` / `Player2HeroPowerCard`.
- `Model/Game.cs`: `AddHeroAndPower` recibe esa carta. Al arrancar, el disparador de ese poder se activa como el de un
  pasivo; si no, Voidform no se refrescaba.
- `CardSets/Client/Adventures/DungeonRunCards.cs`: una línea, `DungeonRun.AdventureHeroPowers.Apply(register);`.

## Spec de la run (para remix-card-remove, después de remix.7)

1. **Elegir (decisión del usuario: 1 de 3, como Dalaran).** Al empezar la run, antes del draft inicial, la pantalla de
   tesoros ofrece 3 hero powers de la clase:
   - Salen de `byClass[clase] ∪ any ∪ { basic[clase] }` de `heropowers.json`, sin repetir y con la semilla de la run.
   - El básico de la clase (`basic`) es una opción posible más; elegirlo deja el poder del héroe.
   - Hay que dejar un switch de configuración de la run, p. ej. `heroPowerPick: "choose" | "random"` (por defecto
     `"choose"`); `"random"` toma uno al azar del mismo pool sin mostrar la pantalla, para probar.
2. **Guardar.** El id elegido va en el estado de la run (p. ej. `heroPower: "DALA_Mage_HP2"`; vacío = el básico) y
   sobrevive a guardar y cargar.
3. **Aplicar.** En cada combate de la run: `config.Player1HeroPowerCard = Cards.FromId(heroPower)` antes de `new Game(config)`.
   - Los pasivos (Starseeker, Death's Shadow) y los que tienen disparador (Voidform) se activan solos al arrancar.
   - El jefe no se toca.
4. **Admisión.** El id tiene que estar en `heroPowers.json` y la carta, implementada (`Cards.FromId(id).Implemented`).
   Un id desconocido en un guardado viejo cae al básico.

## Para chequear en el juego

- **Arranque:** que el cliente muestre el poder dado desde el comienzo. El héroe sigue con su tag `HERO_POWER` original; el
  poder es otra entidad.
- **Interfaz de elección:** la elección de Elise's Might y el Discover de Scavenge y Bubble Blower.
- **Shifting Chameleon:** que se vea transformarse en mano.
- **Improvised Explosive:** que se lance al robarla el rival.
- **Relicologist:** que el +2 de daño de hechizo aparezca y se vaya después del hechizo.
- **Arcane Craftiness:** que las tandas se vean bien.
- **Soothe:** sobre un esbirro enemigo, que el −2 dure el turno rival y se vaya en el tuyo.
