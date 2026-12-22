# Thief Rogue en el remix

Thief es el Rogue que consigue, copia o roba cartas de otra clase o del rival (Burgle,
"de la clase de tu oponente", Tess). Este documento audita las cartas de Thief que el motor juega y dice qué entró al pool.

## La clase del rival contra un jefe

"La clase de tu oponente" se resuelve con `controller.Opponent.HeroClass`, que es el `CLASS` del héroe en juego
(`RandomCardTask`, `DiscoverTask`, `ChangeEntityTask`). En una run, `NativeMatch.Configure` pone
`Player2HeroCard = héroe del jefe` y `Player2HeroClass = su clase`. Todos los héroes de jefe tienen una clase jugable:
los 47 de `data/runs/loot-v1.json` dan DRUID 5, HUNTER 7, MAGE 3, PALADIN 3, PRIEST 5, ROGUE 8, SHAMAN 5, WARLOCK 2 y
WARRIOR 9, y ninguno NEUTRAL. No hace falta ningún arreglo. Lo prueba `tests/engine-proof/ThiefCards37Proof.cs`
(`--thief-cards-37-only`): con 6 semillas cada uno, contra Giant Rat (Hunter), Bink the Burglar (Rogue) y Whompwhisker
(Warrior), Burgle, el último aliento de Undercity Huckster y Spore Hallucination siempre dan cartas de la clase del jefe,
nunca neutrales ni nada; Swashburglar y Shaku dan una carta de otra clase que el Rogue no puede tener.

Contra un jefe Rogue (8 de 47), "la clase de tu oponente" da cartas de Rogue: funciona, pero roba menos "ajeno". Las
cartas "de otra clase" (Pilfer, Swashburglar, Shaku, Hench-Clan Burglar, Jackpot!) no dependen del jefe.

## El bloqueo real: cartas en su versión vieja

Las Thief clásicas no estaban en las candidatas porque el cliente 37.0 las cambió (drift `script`) y el motor las
jugaba como antes. Ahora el motor las juega como 37.0 (comportamiento, estadísticas y raza; el texto lo muestra el
cliente, el archivo de cartas conserva la fila 38377 y `facts/` no cambia):

| id | carta | 37.0 |
|---|---|---|
| `AT_033` | Burgle | 3 cartas de la clase del rival (eran 2) |
| `KAR_069` | Swashburglar | 1/2; una carta de otra clase (helper del reprint Core) |
| `CFM_781` | Shaku, the Collector | 2/4; al atacar, una carta de otra clase (helper del reprint Core) |
| `OG_330` | Undercity Huckster | 2/3 No-muerto; mismo efecto |
| `UNG_061` | Obsidian Shard | Cuesta (1) menos por cada carta de clase no Rogue que entró a tu mano esta partida |
| `FP1_005` | Shade of Naxxramas | gana la raza No-muerto |

Archivos: `TgtCardsGen.cs`, `KaraCardsGen.cs`, `GangsCardsGen.cs`, `OgCardsGen.cs`, `UngoroCardsGen.cs`,
`NaxxCardsGen.cs` (`Configure`, como las quests de Un'Goro) y `ENGINE_37` en `remix/tools/card_candidates.py`. Las
filas de las candidatas muestran todavía las estadísticas y el texto viejos (vienen del archivo de cartas y del volcado
de WildAudit). `KAR_069` y `CFM_781` siguen afuera de las candidatas porque sus reprints Core (`CORE_KAR_069`,
`CORE_CFM_781`) ya están en el pool.

## Las cartas de Thief en el pool

Thief son las cartas Rogue y neutrales con el tag `steal` en `picks/`: 47. El paquete `rogue-thief` ("Thief") las
toma, y la línea de sinergia de las ofertas las nombra "Thief (n)" / "Ladrón (n)": `RunRemixScreen.ThiefCards`, que
`RunRemixScreenTests` mantiene igual a los picks con `steal`. Fuente `thief`: entraron en esta pasada.

| id | carta | archivo | set | entró | por qué |
|---|---|---|---|---|---|
| `AT_033` | Burgle | rogue | TGT | thief | Tres cartas de la clase del jefe |
| `OG_330` | Undercity Huckster | rogue | OG | thief | Estertor: carta de la clase del jefe |
| `UNG_061` | Obsidian Shard | rogue | UNGORO | thief | Pago de Thief: se abarata con cada robo |
| `UNG_856` | Spore Hallucination | rogue | UNGORO | thief | Descubre una carta de la clase del jefe |
| `TIME_036` | Royal Informant | rogue | TIME_TRAVEL | thief | Copia la carta del jefe o la encarece |
| `DAL_714` | Underbelly Fence | rogue | DALARAN | thief | Pago de Thief: 3/4 con embestida por dos (volvió de los cortes) |
| `JAIL_205` | Rat Burglar | neutral-std | 1988 | thief | Roba lo que le devolvés al jefe (Sap) |
| `CORE_KAR_069` | Swashburglar | rogue | CORE_MODERN | pasada 1 | Iniciador barato y pirata |
| `CORE_CFM_781` | Shaku, the Collector | rogue | CORE_MODERN | pasada 1 | Genera cartas cada ataque |
| `EX1_182` | Pilfer | rogue | EXPERT1 | diversión | Carta al azar de otra clase |
| `GIL_696` | Pick Pocket | rogue | GILNEAS | ChatGPT | Carta de la clase del jefe, con Eco |
| `GIL_827` | Blink Fox | rogue | GILNEAS | ChatGPT | Carta de la clase del jefe |
| `DAL_416` | Hench-Clan Burglar | rogue | DALARAN | pasada 1 | Descubre un hechizo de otra clase |
| `CORE_TID_931` | Jackpot! | rogue | CORE_MODERN | pasada 1 | Dos hechizos grandes de otras clases |
| `TRL_156` | Stolen Steel | rogue | TROLL | ChatGPT | Descubre un arma de otra clase |
| `TLC_516` | Neferset Weaponsmith | rogue | THE_LOST_CITY | pasada 1 | Arma de otra clase |
| `DINO_427` | Costume Merchant | rogue | THE_LOST_CITY | diversión | Máscara de otra clase |
| `CATA_202` | Stolen Power | rogue | 1980 | diversión | Carta Shatter de otra clase |
| `BE_702` | Shadowcrafter | rogue | 1994 | diversión | Ensambla un esbirro de otra clase |
| `ICC_811` | Lilian Voss | rogue | ICECROWN | diversión | Cambia tus hechizos por los de la clase del jefe |
| `BOT_087` | Academic Espionage | rogue | BOOMSDAY | pasada 1 | Diez cartas de la clase del jefe a 1 |
| `EDR_521` | Tricky Satyr | rogue | 1946 | pasada 1 | Copia la carta más barata del jefe |
| `EDR_522` | Mimicry | rogue | 1946 | diversión | El jefe roba, vos copiás |
| `EDR_527` | Ashamane | rogue | 1946 | pasada 1 | Mano llena de cartas del mazo del jefe |
| `EDR_528` | Nightmare Fuel | rogue | 1946 | pasada 1 | Descubre un esbirro del mazo del jefe |
| `TIME_039` | Deja Vu | rogue | TIME_TRAVEL | diversión | Descubre una carta de la mano del jefe |
| `TIME_876` | Shapeshifter | rogue | TIME_TRAVEL | diversión | Se vuelve esbirros de la mano del jefe |
| `DINO_407` | Mirrex, the Crystalline | rogue | THE_LOST_CITY | diversión | Copia el último esbirro del jefe |
| `GVG_028` | Trade Prince Gallywix | rogue | GVG | diversión | Copia cada hechizo del jefe |
| `CATA_786` | Chaos Supplicant | rogue | 1980 | pasada 1 | Cada hechizo lanza uno de otra clase |
| `KAR_070` | Ethereal Peddler | rogue | KARA | pasada 1 | Pago: abarata las cartas de otra clase |
| `DAL_716` | Vendetta | rogue | DALARAN | pasada 1 | Pago: cuesta 0 con una carta de otra clase |
| `GIL_672` | Spectral Cutlass | rogue | GILNEAS | pasada 1 | Pago: gana durabilidad con cartas de otra clase |
| `CATA_154` | Sinestra | rogue | 1980 | pasada 1 | Pago: los hechizos de otra clase se lanzan dos veces |
| `GIL_598` | Tess Greymane | rogue | GILNEAS | pasada 1 | Cierre: repite todo lo de otra clase |
| `BRM_030` | Nefarian | neutral-wild | BRM | pasada 1 | Dos hechizos de la clase del jefe (ganó `steal`) |
| `TRL_527` | Drakkari Trickster | neutral-wild | TROLL | diversión | Copia del mazo rival |
| `GIL_198` | Azalina Soulthief | neutral-wild | GILNEAS | pasada 1 | Te quedás con la mano del jefe |
| `LOOT_541` | King Togwaggle | neutral-wild | LOOTAPALOOZA | diversión | Intercambia mazos con el jefe |
| `AT_098` | Sideshow Spelleater | neutral-wild | TGT | diversión | Copia el poder de héroe del jefe |
| `BOT_280` | Holomancer | neutral-wild | BOOMSDAY | diversión | Copia los esbirros del jefe |
| `CORE_SCH_717` | Keymaster Alabaster | neutral-std | CORE_MODERN | pasada 1 | Copia las cartas que roba el jefe |
| `CORE_EX1_100` | Lorewalker Cho | neutral-std | CORE_MODERN | diversión | Copia hechizos entre los dos |
| `JAIL_502` | Alarm-o-Matic | neutral-std | 1988 | diversión | Se intercambia con la mano del jefe |
| `JAIL_852` | Togwaggle, Smuggler King | neutral-std | 1988 | diversión | Mezcla tu mano con la del jefe |
| `TLC_247` | Primal Sabretooth | neutral-std | THE_LOST_CITY | diversión | Copia lo que mata |

Violet Punisher (`JAIL_101`) perdió `steal`: roba efectos adicionales, no cartas.

## Afuera, y por qué

| id | carta | motivo |
|---|---|---|
| `EDR_526` | Renferal, the Malignant | atrapa cartas de la mano del jefe: disrupción que contra la IA no rinde |
| `CATA_481` | Iso'rath | igual: se come cartas de la mano del jefe |
| `KAR_069`, `CFM_781` | Swashburglar, Shaku (Wild) | duplicados de sus reprints Core, que están en el pool |
| `ULD_326`, `ULD_327`, `ULD_328` | Bazaar Burglary, Bazaar Mugger, Clever Disguise | Uldum: el motor no las implementa |
| `DRG_028`, `DRG_082` | Dragon's Hoard, Kobold Stickyfinger | Descent of Dragons: el motor no las implementa |
| `GVG_088` | Ogre Ninja | el motor no la implementa (y no es Thief) |
| `BE_720`, `BE_722`, `BE_724` | larvas con poder de héroe de otra clase | están en el pool por `chaos`, pero no son cartas de otra clase |

## Que salga

- `rogue-thief` tiene 45 cartas (clase y neutrales) y es uno de los 11 paquetes de Rogue; los paquetes se sortean sin
  peso, así que la oferta de botín lo trae como cualquier otro.
- La línea de sinergia bajo una carta ofrecida muestra "Thief (n)" cuando el mazo ya tiene n cartas de Thief.
- Pago con reliquia ("las cartas de otra clase cuestan 1 menos"): no se hizo. Una reliquia nueva pide una cara de
  cliente sin usar, su entrada en `remix/treasures/remix-treasures.json`, el texto por `relicFaces` y los conteos de
  las suites de reliquias, que hoy toca la sesión de pasivas. Los pagos ya existen como cartas (Ethereal Peddler,
  Obsidian Shard, Underbelly Fence, Vendetta, Spectral Cutlass, Sinestra, Tess). Un tema de favor `thief` para los sets
  de reliquias sería el siguiente paso barato.
