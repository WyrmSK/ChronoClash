# Segunda pasada de curación: arquetipos

Criterio: [CURATION.md](CURATION.md#segunda-pasada-potencial-combinatorio). Las cartas recuperadas llevan `"pass": 2` en `picks/<clase>.json`. Los paquetes de botín se arman con `THEMES` en [make_remix.py](../tools/make_remix.py): un paquete por arquetipo, más Legendary, Greed, Destruction (hechizos de remoción) y Unique en todas las clases.

> **Criterio del usuario (manda sobre todo):** juice es **diversión**, que las cartas hagan locuras, no rendimiento competitivo. Una carta divertida, rara, caótica o de build-around entra aunque sea débil o situacional. Afuera queda lo desactualizado por el power creep y el relleno puro. Las quests entran todas. Ver [CURATION.md](CURATION.md).

**Resultado:** 799 → 1968 cartas en el pool (1174 recuperadas, 8 sacadas). La segunda pasada tuvo cuatro etapas:

1. **Arquetipos** (241 cartas, sin `source`): auditoría por clase como ecosistemas (iniciador, habilitador, recompensa, motor, cierre), todas las quests de las candidatas y las piezas que las hacen cumplibles.
2. **Diversión** (623, `"source": "diversion"`): barrida de las ~1.740 candidatas que quedaban afuera con el criterio del usuario; cartas caóticas (tag `chaos`, con paquete Chaos en cada clase), que cambian las reglas y build-arounds raros. También sacó del pool relleno pasado (lista abajo).
3. **Cotejo con ChatGPT** (294, `"source": "chatgpt"`): las AGREGAR de ChatGPT que seguían afuera entran salvo power creep o relleno; detalle y desacuerdos en [chatgpt-cotejo.md](chatgpt-cotejo.md).
4. **Quests de Un'Goro** (16, `"source": "quests"`): las 6 quests de Un'Goro ya se juegan con su texto de 37.0 y entraron a las candidatas; entran todas, con las piezas que les faltaban (ver cada clase).

| archivo | antes | después | recuperadas | re-etiquetadas |
|---|---|---|---|---|
| druid | 69 | 155 | 86 | 32 |
| hunter | 64 | 165 | 101 | 27 |
| mage | 73 | 163 | 90 | 31 |
| paladin | 64 | 152 | 88 | 17 |
| priest | 73 | 164 | 91 | 38 |
| rogue | 65 | 155 | 90 | 33 |
| shaman | 65 | 147 | 82 | 13 |
| warlock | 65 | 155 | 90 | 21 |
| warrior | 68 | 168 | 101 | 24 |
| neutral-std | 105 | 175 | 72 | 80 |
| neutral-wild | 88 | 369 | 283 | 38 |

Tags nuevos: `enrage`, `self-damage`, `spell-damage`, `choose-one`, `bounce`, `steal`, `cost-reduction`, `scaling`, `resurrect`, `evolve`, `end-of-turn`, `hero-power`, `chaos` (paquete Chaos), y para dos quests `shuffle` (Rogue) y `temporary` (Warlock). En Priest, `steal` incluye también tomar el control de esbirros del jefe (Mind Control, Cabal Shadow Priest): el paquete Domination junta copiar y robar.

## Curva de maná (cartas de la clase, antes → después)

| clase | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7+ | total |
|---|---|---|---|---|---|---|---|---|---|
| druid | 1→2 | 6→19 | 5→22 | 11→26 | 8→20 | 13→24 | 6→13 | 19→29 | 69→155 |
| hunter | 0→2 | 0→22 | 10→34 | 9→29 | 16→29 | 5→17 | 8→11 | 16→21 | 64→165 |
| mage | 0→3 | 5→21 | 10→29 | 17→37 | 8→23 | 10→17 | 5→10 | 18→23 | 73→163 |
| paladin | 0→2 | 3→21 | 8→27 | 11→29 | 8→20 | 13→26 | 7→9 | 14→18 | 64→152 |
| priest | 0→6 | 6→24 | 5→25 | 8→29 | 12→21 | 12→13 | 12→16 | 18→30 | 73→164 |
| rogue | 3→6 | 7→27 | 9→33 | 13→26 | 15→28 | 6→15 | 6→11 | 6→9 | 65→155 |
| shaman | 0→4 | 5→19 | 8→32 | 12→22 | 8→17 | 12→19 | 7→16 | 13→18 | 65→147 |
| warlock | 0→2 | 8→22 | 7→24 | 8→29 | 12→24 | 7→14 | 6→15 | 17→25 | 65→155 |
| warrior | 0→1 | 7→26 | 7→36 | 12→28 | 8→19 | 7→16 | 4→9 | 23→33 | 68→168 |
| neutral-std | 0 | 5→16 | 17→32 | 16→37 | 16→23 | 9→15 | 7→8 | 35→44 | 105→175 |
| neutral-wild | 0→1 | 3→24 | 6→39 | 10→59 | 11→69 | 18→62 | 13→44 | 27→71 | 88→369 |

Hunter no tenía ninguna carta propia de coste 0-1; ahora tiene 24. Cartas de coste 0-1 por clase: druid 21, hunter 24, mage 24, paladin 23, priest 30, rogue 33, shaman 23, warlock 24, warrior 27.

## Paquetes por clase

Cantidad de cartas de cada paquete en la variante (clase + neutrales; las neutrales se limitan a tantas como las de la clase, mínimo 4):

- **Druid**: mana-growth (30), swarm (88), wise-decisions (36), giant-army (70), jungle-king (42), legendary (52), greed (82), chaos (50), destruction (12), unique (155)
- **Hunter**: beast-training (123), deathrattle (74), secrets (20), summoner (66), mechanized (36), legendary (62), greed (64), chaos (94), destruction (23), unique (165)
- **Mage**: arcane (113), frost (19), elementals (42), lost-secrets (27), fire (42), big-spells (26), legendary (56), greed (122), chaos (80), destruction (37), unique (163)
- **Paladin**: divine-shield (55), many-blessings (88), silver-hand (52), mechanized (24), murlocs (24), legendary (58), greed (52), chaos (34), destruction (12), unique (152)
- **Priest**: holy (56), resurrection (60), dragon-priest (24), discipline (52), combo-caster (83), domination (33), legendary (60), greed (70), chaos (56), destruction (32), unique (164)
- **Rogue**: thief (39), adrenaline-rush (63), bag-of-tricks (86), outlaws (48), death-dealer (44), evasive (19), legendary (58), greed (84), chaos (64), destruction (24), unique (155)
- **Shaman**: mutations (16), battlecrier (56), totems (28), overload (31), murlocs (58), legendary (58), greed (62), chaos (68), destruction (24), unique (147)
- **Warlock**: dire-demons (58), discard (23), blood (54), sacrifice (72), swarm (96), destruction (86), legendary (48), greed (52), chaos (52), unique (155)
- **Warrior**: armor (56), everybody-hurts (70), weapons (41), pirates (23), charge (38), taunt (40), legendary (66), greed (66), chaos (56), destruction (25), unique (168)

## Druid

### Ramp — paquete "Mana Growth" (`ramp`, `jade`)

- Iniciador: Innervate, Darnassus Aspirant, Wild Growth, Jade Blossom, Crystal Merchant
- Habilitador: Nourish, Mire Keeper, Wizened Wildspeaker, Crystal Cluster, Jade Idol
- Recompensa: Jade Behemoth, Kun the Forgotten King, Mossbinding, Aya Blackpaw
- Motor: Amirdrassil, Crystal Merchant, Jade Spirit
- Cierre: Ultimate Infestation, Aviana, Jade Idol
- Estado: Completo; Jade queda dentro de Ramp porque la clase solo trae tres cartas Jade

### Token — paquete "Swarm" (`token`)

- Iniciador: Living Roots, Ravenous Flock, Deathblossom, Skyscreamer Eggs, Vibrant Squirrel
- Habilitador: Wildwood Circle, Soul of the Forest, TREEEES!!!, Drum Circle, Living Mana
- Recompensa: Power of the Wild, Forest's Gift, Treespeaker, Savage Roar, Cenarius
- Motor: Bashana Runetotem, Knife Juggler, Violet Teacher
- Cierre: The Forest's Aid, Scale of Onyxia, Forest Lord Cenarius
- Estado: Muy completo; Treants con fuente, motor y payoff propio

### Choose One — paquete "Wise Decisions" (`choose-one`)

- Iniciador: Symbiosis, Living Roots, Raven Idol, Wrath, Power of the Wild
- Habilitador: Fandral Staghelm, Keeper Stalladris
- Recompensa: Starfall, Nourish, Keeper of the Grove, Drum Circle, Wisps of the Old Gods
- Motor: Reforestation, Raven Idol, Keeper Stalladris
- Cierre: Cenarius, Forest Lord Cenarius, Malfurion the Pestilent, Kun the Forgotten King
- Estado: Completo; Fandral y Stalladris dan el salto combinatorio

### Big — paquete "Giant Army" (`big`, `bomb`)

- Iniciador: Azshara's Triumph, Highborne Mentor
- Habilitador: Dreampetal Florist, Aviana, Mossbinding
- Recompensa: Lifebloom, Colaque, Merithra of the Dream, Lady Azshara, Ixlid, Fungal Lord
- Motor: Juicy Psychmelon, Ultimate Infestation, Emperor Thaurissan
- Cierre: Survival of the Fittest, Forest Lord Cenarius, Seismopod
- Estado: Completo; depende de Ramp para llegar, robo de bombas ahora presente

### Beast — paquete "Jungle King" (`beast`)

- Iniciador: Vibrant Squirrel, Crystalspine Cub, Titan Sized
- Habilitador: Freya, Emerald Architect, Ulfar, Menagerie Warden
- Recompensa: Curious Grimlynx, Evergreen Stag, Seismopod
- Motor: Foraging Slyvern, Titan Sized
- Cierre: Colaque, Oondasta, Survival of the Fittest
- Estado: Jugable con once bestias; Freya y Titan Sized escalan la mano

### Quests

**Restore the Wild** (llenar el tablero 3 turnos) cae en Swarm, que tiene 28 cartas de fichas de clase. **Jungle Giants** (Un'Goro, 37.0: invocar 4 esbirros de 5+ de ataque; premio Barnabus) cae en Giant Army: 21 esbirros de clase de 5+ de ataque (6 de coste 5 o menos) y muchos neutrales. Entran Elder Longneck (5/1 por 3) y Fatespinner.

### Recuperadas

- `CORE_ULD_133` Crystal Merchant (2, std): Convierte maná sobrante en robo.
- `OG_202` Mire Keeper (4, wild): Rampa o cuerpo, puente con Fandral.
- `BOT_423` Dreampetal Florist (7, wild): Abarata bombas grandes cada turno.
- `BOT_404` Juicy Psychmelon (4, wild): Roba cuatro bombas del mazo.
- `CORE_EX1_160` Power of the Wild (2, std): Buff de tablero barato y flexible.
- `TLC_232` Ravenous Flock (2, std): Tres cuerpos por dos de maná.
- `CATA_134` Wildwood Circle (4, std): Motor de Treants en cada muerte.
- `TRL_341` Treespeaker (5, wild): Payoff: Treants se vuelven 5/5.
- `CATA_138` Forest's Gift (3, std): Escala con el ancho del tablero.
- `DAL_732` Keeper Stalladris (2, wild): Duplica cada hechizo de Elige uno.
- `EDR_273` Symbiosis (1, std): Iniciador barato de Elige uno.
- `EDR_843` Reforestation (2, std): Robo elegido; con Fandral roba dos.
- `OG_195` Wisps of the Old Gods (7, wild): Siete fuegos o buff masivo.
- `CORE_SW_439` Vibrant Squirrel (1, std): Bestia barata que siembra cuerpos.
- `CATA_130` Crystalspine Cub (1, std): Uno que crece al gastar todo.
- `BE_208` Titan Sized (2, std): Robo que agranda bestias en mano.
- `BE_859` Foraging Slyvern (4, std): Roba más con buffs y afijos.
- `KAR_065` Menagerie Warden (5, wild): Copia tu mejor bestia potenciada.
- `TLC_239` Restore the Wild (1, std): Quest de llenar el tablero: build de fichas.
- `JAIL_201` Secret Ingredient (0, std) [diversión]: Elige uno gratis con carta aleatoria.
- `MEND_040` Ash Worm (1, std) [diversión]: 6/6 por uno si llenás tablero.
- `TIME_707` Alternate Reality (2, std) [diversión]: Mano y mazo reemplazados: caos total.
- `BE_801` Efflorescence (2, std) [diversión]: Hechizo natural que se lanza dos veces.
- `TIME_730` Kaldorei Cultivator (2, std) [diversión]: Bestias +5/+5 al fondo del mazo chico.
- `JAIL_861` Noxious Bribe (2, std) [diversión]: Elige uno doble; el rival recibe copia.
- `BE_851` Steward of the Vale (2, std) [diversión]: Ensamblá tu propia bestia a medida.
- `CATA_EVENT_400` Commissary Crook (3, std) [diversión]: Todo el maná en esbirro aleatorio.
- `JAIL_507` Spiteful Chef (3, std) [diversión]: Provocar aleatorio, seis-coste con diez maná.
- `TLC_234` Eternal Bloodpetal (4, std) [diversión]: Flor eterna que vuelve a brotar.
- `END_009` Splintered Reality (4, std) [diversión]: Treants que crecen con cada muerte.
- `TIME_703` Endangered Dodo (5, std) [diversión]: Dodo desesperado que se duplica.
- `EDR_271` Grove Shaper (5, std) [diversión]: Cada hechizo natural brota un Treant.
- `JAIL_200` Infest the Scullery (5, std) [diversión]: Dos esbirros aleatorios que escalan.
- `EDR_060` Ward of Earth (5, std) [diversión]: Cinco-coste aleatorio con provocar.
- `TIME_705` Krona, Keeper of Eons (6, std) [diversión]: Fondo del mazo a uno: mazo chico.
- `CATA_139` Wickerfang (6, std) [diversión]: Colosal raro cuyas patas lo alimentan.
- `BE_852` Ammunae (8, std) [diversión]: Duplica cada estertor el resto partida.
- `TLC_257` Loh, the Living Legend (9, std) [diversión]: Todo cuesta cinco: gigantes baratos.
- `OG_051` Forbidden Ancient (1, wild) [diversión]: Gasta todo y crece igual.
- `UNG_078` Tortollan Forager (2, wild) [diversión]: Esbirro grande aleatorio a la mano.
- `UNG_100` Verdant Longneck (5, wild) [diversión]: Adaptar: elegí la mutación.
- `DAL_355` Lifeweaver (3, wild) [diversión]: Curar genera hechizos druida aleatorios.
- `LOE_050` Mounted Raptor (3, wild) [diversión]: Deja un uno-coste aleatorio.
- `CFM_616` Pilfered Power (3, wild) [diversión]: Tablero ancho se vuelve rampa enorme.
- `GIL_571` Witching Hour (3, wild) [diversión]: Revive una bestia al azar.
- `LOOT_054` Branching Paths (4, wild) [diversión]: Elige dos veces, flexible y raro.
- `BOT_434` Flobbidinous Floop (4, wild) [diversión]: Copia el último esbirro jugado.
- `GIL_553` Wispering Woods (4, wild) [diversión]: Un fuego por carta en mano.
- `AT_043` Astral Communion (5, wild) [diversión]: Diez cristales y adiós mano: locura.
- `GVG_041` Dark Wispers (6, wild) [diversión]: Cinco fuegos o +5/+5.
- `GVG_034` Mech-Bear-Cat (6, wild) [diversión]: Repuestos aleatorios al recibir daño.
- `KAR_075` Moonglade Portal (6, wild) [diversión]: Seis-coste aleatorio más cura.
- `TRL_255` Stampeding Roar (6, wild) [diversión]: Bestia gigante de la mano con embestida.
- `BOT_507` Gloop Sprayer (7, wild) [diversión]: Copia los vecinos: combos absurdos.
- `GIL_658` Splintergraft (8, wild) [diversión]: Copia 10/10 de tu mejor esbirro.
- `ICC_835` Hadronox (9, wild) [diversión]: Revive todos tus provocar muertos.
- `BOT_523` Mulchmuncher (9, wild) [diversión]: Payoff de Treants: 8/8 casi gratis.
- `TIME_701` Waveshaping (1, std) [ChatGPT]: Pieza de descubrir (cotejo ChatGPT).
- `CORE_OG_047` Feral Rage (3, std) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `DAL_354` Acornbearer (1, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `BOT_054` Biology Project (1, wild) [ChatGPT]: Pieza de rampa (cotejo ChatGPT).
- `DAL_350` Crystal Power (1, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `LOOT_051` Lesser Jasper Spellstone (1, wild) [ChatGPT]: Pieza de armadura (cotejo ChatGPT).
- `CFM_614` Mark of the Lotus (1, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `BOT_419` Dendrologist (2, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `DAL_733` Dreamway Guardians (2, wild) [ChatGPT]: Pieza de robo de vida (cotejo ChatGPT).
- `ICC_051` Druid of the Swarm (2, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `UNG_108` Earthen Scales (2, wild) [ChatGPT]: Pieza de armadura (cotejo ChatGPT).
- `OG_048` Mark of Y'Shaarj (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `DAL_351` Blessing of the Ancients (3, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `GIL_188` Druid of the Scythe (3, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `GIL_637` Ferocious Howl (3, wild) [ChatGPT]: Pieza de armadura (cotejo ChatGPT).
- `LOOT_351` Greedy Sprite (3, wild) [ChatGPT]: Pieza de rampa (cotejo ChatGPT).
- `GVG_032` Grove Tender (3, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `BOT_420` Landscaping (3, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `LOOT_056` Astral Tiger (4, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `TRL_244` Predatory Instincts (4, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `UNG_101` Shellshifter (4, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `EX1_571` Force of Nature (5, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `CFM_811` Lunar Visions (5, wild) [ChatGPT]: Pieza de reducir costes (cotejo ChatGPT).
- `BOT_422` Tending Tauren (6, wild) [ChatGPT]: Pieza de Elige uno (cotejo ChatGPT).
- `LOOT_314` Grizzled Guardian (8, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `BRM_009` Volcanic Lumberer (9, wild) [ChatGPT]: Pieza de revivir (cotejo ChatGPT).
- `UNG_116` Jungle Giants (1, wild) [Un'Goro]: Quest: cuatro esbirros de 5+ de ataque.
- `UNG_109` Elder Longneck (3, wild) [Un'Goro]: 5 de ataque por 3: pieza de Jungle Giants.
- `ICC_047` Fatespinner (5, wild) [Un'Goro]: 5 de ataque y estertor secreto elegible.

### Neutrales que pide la clase

- Entraron: Jade Spirit, Aya Blackpaw.

## Hunter

### Beast — paquete "Beast Training" (`beast`)

- Iniciador: Webspinner, Smuggler's Crate, Crackling Razormaw, Animal Companion, Clockwork Boars
- Habilitador: Call Pet, Cower in Fear, Dire Frenzy, Supreme Dinomancy, Smuggler's Crate
- Recompensa: Starving Buzzard, Scavenging Hyena, Kill Command, Talya Earthstrider, Broll Bearmantle, Goldrinn
- Motor: Stampede, Starving Buzzard, Arrow Retriever, Beast Tripwire, Wormhole
- Cierre: Call of the Wild, King Krush, Goldrinn, Swamp King Dred, Hydralodon, Magmaw
- Estado: El más completo: curva 0-9, robo, generación, reducción y cierres

### Deathrattle — paquete "Deathrattle" (`deathrattle`)

- Iniciador: Webspinner, Kindly Grandmother, Ticking Timebomb, Rat Pack
- Habilitador: Play Dead, Feign Death, Fireworks Tech
- Recompensa: Savannah Highmane, Ankylodon, Exploding Bloatbat, Mountain Bear, Spider Bomb
- Motor: Necromechanic, Kathrena Winterwisp, Webspinner
- Cierre: Feign Death, Savannah Highmane, Tank Regiment, Kathrena Winterwisp
- Estado: Completo; los disparadores baratos (Play Dead, Feign Death) eran lo que faltaba

### Secret — paquete "Secrets" (`secret`)

- Iniciador: Secret Plan, Freezing Trap, Explosive Trap
- Habilitador: Cloaked Huntress, Snake Trap, Dart Trap
- Recompensa: Lesser Emerald Spellstone, Professor Putricide
- Motor: Secret Plan, Professor Putricide, Cloaked Huntress
- Cierre: Lesser Emerald Spellstone, Dart Trap
- Estado: Justo en 8 cartas; Mad Scientist neutral lo redondearía

### Token — paquete "Summoner" (`token`)

- Iniciador: Wound Prey, Snake Trap, Kindly Grandmother, Clockwork Boars, Story of Carnassa
- Habilitador: Niri of the Crater, Talya Earthstrider, Broll Bearmantle
- Recompensa: Starving Buzzard, Scavenging Hyena, Unleash the Hounds, Knife Juggler
- Motor: Story of Carnassa, Halazzi, the Lynx, Starving Buzzard, Rat Pack
- Cierre: Call of the Wild, Unleash the Hounds, Boommaster Flark, Grace of the Greatwolf
- Estado: Bien poblado; Hyena y Buzzard convierten los tokens bestia en valor

### Mech — paquete "Mechanized" (`mech`)

- Iniciador: Ticking Timebomb, Clockwork Boars, Spider Bomb
- Habilitador: Fireworks Tech, Necromechanic
- Recompensa: Bombardment, Dragonbane, Boommaster Flark
- Motor: Mechacycle, Tank Regiment
- Cierre: Tank Regiment, Bombardment, Boommaster Flark
- Estado: Chico (10 con retags); se apoya en mecánicos neutrales del pool

### Quests

**The Food Chain** (bestias de 1, 3, 5 y 7 de ataque) cae en Beast Training, con más de 40 bestias. **The Marsh Queen** (siete esbirros de 1 de coste) va a Summoner y Beast Training: entran Alleycat y Jeweled Macaw de 1 de coste, además de Webspinner y los 1-drops neutrales (Mecharoo, Gnawing Greenfin, Southsea Deckhand, Murloc Tidecaller, Fire Fly y otros); Niri of the Crater y Magic Carpet la premian.

### Recuperadas

- `CFM_334` Smuggler's Crate (0, wild): Gratis: bestia en mano crece dos-dos.
- `UNG_916` Stampede (0, wild): Cada bestia jugada trae otra bestia.
- `CORE_FP1_011` Webspinner (1, std): Uno de coste que deja otra bestia.
- `CORE_BAR_801` Wound Prey (1, std): Ping más hiena con embestida por uno.
- `CORE_DS1_184` Tracking (1, std): Busca la pieza clave del combo.
- `ICC_052` Play Dead (1, wild): Dispara un estertor por uno.
- `BOT_402` Secret Plan (1, wild): Iniciador barato del paquete de secretos.
- `CS2_237` Starving Buzzard (2, wild): Motor de robo con cada bestia.
- `EX1_531` Scavenging Hyena (2, wild): Crece con cada bestia que muere.
- `GVG_026` Feign Death (2, wild): Dispara todos tus estertores juntos.
- `EX1_554` Snake Trap (2, wild): Tres serpientes: alimenta hiena y buitre.
- `KAR_005` Kindly Grandmother (2, wild): Estertor barato ideal para duplicar.
- `GVG_017` Call Pet (2, wild): Roba y abarata bestias grandes.
- `BE_730` Clockwork Boars (2, std): Puente mecánico-bestia con carga.
- `BOT_038` Fireworks Tech (2, wild): Dispara estertores de tus mecánicos.
- `BE_900` Mechacycle (4, std): Provocar que deja más mecánicos.
- `CFM_316` Rat Pack (3, wild): Ratas según ataque: premia los buffs.
- `KAR_006` Cloaked Huntress (3, wild): Secretos gratis: vuelca la mano.
- `TLC_836` Niri of the Crater (3, std): Duplica unos de coste y hechizos.
- `MEND_304` Talya Earthstrider (5, std): Cada compañero invoca uno más.
- `TLC_830` The Food Chain (1, std): Quest de bestias con recompensa Shokk.
- `UNG_920` The Marsh Queen (1, wild): Quest de esbirros de uno: Carnassa.
- `CFM_315` Alleycat (1, wild): Dos bestias de uno para Marsh Queen.
- `CORE_UNG_912` Jeweled Macaw (1, std): Bestia de uno que trae otra.
- `BE_588` Mimiron (1, std) [diversión]: Descubre la carta tech perfecta.
- `TLC_824` Odd Map (1, std) [diversión]: Mapa raro: dos bestias de una.
- `DINO_434` Raptor-Nest Nurse (1, std) [diversión]: Uno-coste y hechizo aleatorios.
- `MEND_300` Tame Pet (1, std) [diversión]: Compañeros reemplazados por bestias aleatorias.
- `JAIL_878` Guard Dog (2, std) [diversión]: Estertor aleatorio de uno.
- `MEND_303` Migrating Elekk (2, std) [diversión]: Compañeros aleatorios más grandes.
- `CORE_ULD_152` Pressure Plate (2, std) [diversión]: Destruye un esbirro al azar.
- `CORE_GIL_577` Rat Trap (2, std) [diversión]: Rata 6/6 si la IA vuelca mano.
- `BE_553` Tinker (2, std) [diversión]: Ensamblá un mecánico a medida.
- `TIME_620` Untimely Death (2, std) [diversión]: Revive al esbirro recién caído.
- `EDR_261` Amphibian's Spirit (3, std) [diversión]: Buff que salta de esbirro en esbirro.
- `CORE_BT_201` Augmented Porcupine (3, std) [diversión]: Daño aleatorio que escala con buffs.
- `CORE_AT_062` Ball of Spiders (3, std) [diversión]: Arañas que dejan bestias aleatorias.
- `TLC_827` Grazing Stegodon (3, std) [diversión]: Crece en mano, mazo y mesa.
- `BE_731` Primal Rockfang (3, std) [diversión]: Roba estertores de sus vecinos.
- `JAIL_882` R4T-C4TCH3R (3, std) [diversión]: Copia todos los hechizos del mazo.
- `EDR_416` Shepherd's Crook (3, std) [diversión]: Cada golpe deja una oveja dormida.
- `CATA_560` Confront the Tol'vir (4, std) [diversión]: Revive todos tus uno-coste jugados.
- `JAIL_876` Dig for Freedom (4, std) [diversión]: Dos cuatro-coste aleatorios al morir.
- `TIME_042` King Maluk (4, std) [diversión]: Tira la mano por banana infinita.
- `EDR_481` Mythical Runebear (4, std) [diversión]: Se duplica si lo buffeás.
- `TLC_825` Ravasaur Matriarch (4, std) [diversión]: Pega según su ataque.
- `JAIL_395` Sewer Swimmer (4, std) [diversión]: Dispara un estertor aliado.
- `FIR_960` Tending Dragonkin (5, std) [diversión]: Copia tu bestia barata.
- `END_015` Triennium Rex (5, std) [diversión]: Estertor aleatorio rebajado.
- `EDR_014` Verdant Dreamsaber (5, std) [diversión]: Ataca dos esbirros al azar.
- `MEND_307` Roam Free (7, std) [diversión]: Compañeros aleatorios mucho más grandes.
- `OG_179` Fiery Bat (1, wild) [diversión]: Murciélago que pica al azar.
- `DAL_587` Shimmerfly (1, wild) [diversión]: Deja un hechizo de cazador aleatorio.
- `TRL_348` Springpaw (1, wild) [diversión]: Dos linces con embestida por uno.
- `TRL_119` The Beast Within (1, wild) [diversión]: Tu bestia ataca un objetivo aleatorio.
- `DS1_175` Timber Wolf (1, wild) [diversión]: Lobo líder clásico de bestias.
- `KAR_004` Cat Trick (2, wild) [diversión]: Pantera sigilosa por cada hechizo.
- `BOT_438` Cybertech Chip (2, wild) [diversión]: Mecánicos aleatorios de cada muerte.
- `BOT_437` Goblin Prank (2, wild) [diversión]: Buff suicida que dispara estertores.
- `EX1_533` Misdirection (2, wild) [diversión]: Redirige el golpe a cualquiera.
- `TRL_566` Revenge of the Wild (2, wild) [diversión]: Revive las bestias del turno.
- `UNG_800` Terrorscale Stalker (2, wild) [diversión]: Dispara un estertor aliado.
- `BOT_035` Venomizer (2, wild) [diversión]: Magnético venenoso: arma mecánicos.
- `ICC_200` Venomstrike Trap (2, wild) [diversión]: Cobra venenosa al defender.
- `LOOT_079` Wandering Monster (2, wild) [diversión]: Tres-coste aleatorio como escudo.
- `LOE_020` Desert Camel (3, wild) [diversión]: Saca un uno-coste de cada mazo.
- `OG_292` Forlorn Stalker (3, wild) [diversión]: Buffea los estertores en mano.
- `OG_045` Infest (3, wild) [diversión]: Todo tu tablero deja bestias aleatorias.
- `TRL_901` Spirit of the Lynx (3, wild) [diversión]: Cada bestia invocada crece.
- `DAL_604` Ursatron (3, wild) [diversión]: Roba otro mecánico al morir.
- `DAL_372` Arcane Fletcher (4, wild) [diversión]: Uno-coste que roba hechizos.
- `CFM_335` Dispatch Kodo (4, wild) [diversión]: Remoción que escala con buffs.
- `UNG_913` Tol'vir Warden (4, wild) [diversión]: Roba dos uno-coste del mazo.
- `GIL_607` Toxmonger (4, wild) [diversión]: Unos-coste venenosos.
- `TRL_347` Baited Arrow (5, wild) [diversión]: Overkill: devilsaurio de premio.
- `ICC_243` Corpse Widow (5, wild) [diversión]: Abarata todos los estertores.
- `DAL_589` Hunting Party (5, wild) [diversión]: Copia todas las bestias en mano.
- `CFM_333` Knuckles (5, wild) [diversión]: Cada ataque también pega al héroe.
- `CFM_337` Piranha Launcher (5, wild) [diversión]: Cada golpe suelta una piraña.
- `OG_309` Princess Huhuran (5, wild) [diversión]: Dispara un estertor aliado.
- `AT_010` Ram Wrangler (5, wild) [diversión]: Bestia aleatoria gratis.
- `DS1_178` Tundra Rhino (5, wild) [diversión]: Todas tus bestias con carga.
- `DAL_376` Oblivitron (6, wild) [diversión]: Invoca y dispara un mecánico.
- `LOOT_520` Seeping Oozeling (6, wild) [diversión]: Copia un estertor aleatorio.
- `LOOT_217` To My Side! (6, wild) [diversión]: Mazo de hechizos: dos compañeros.
- `ICC_825` Abominable Bowman (7, wild) [diversión]: Revive una bestia al azar.
- `GVG_049` Gahz'rilla (7, wild) [diversión]: Ataque que se dobla al recibir daño.
- `LOOT_085` Rhok'delar (7, wild) [diversión]: Sin esbirros: mano llena de hechizos.
- `OG_308` Giant Sand Worm (8, wild) [diversión]: Gusano que ataca hasta vaciar.
- `LOOT_078` Cave Hydra (3, wild) [diversión]: Hidra que pega en barrido.
- `EX1_549` Bestial Wrath (1, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `LOOT_222` Candleshot (1, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `CS2_084` Hunter's Mark (1, wild) [ChatGPT]: Pieza de combo (cotejo ChatGPT).
- `OG_061` On the Hunt (1, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `BOT_033` Bomb Toss (2, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `TRL_349` Bloodscalp Strategist (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `EX1_536` Eaglehorn Bow (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `GVG_048` Metaltooth Leaper (3, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `ICC_415` Stitched Tracker (3, wild) [ChatGPT]: Pieza de descubrir (cotejo ChatGPT).
- `DS1_070` Houndmaster (4, wild) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `OG_216` Infested Wolf (4, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).

### Propuestas de la revisión que no entraron

- Tundra Rhino (`DS1_178`): Casi todas las bestias del pool ya traen embestida; cuerpo 2/5 por 5 flojo.

### Neutrales que pide la clase

- Entraron: Mad Scientist, Herbivore Assistant, Loot Hoarder, Nerubian Egg, Mecharoo, Galvanizer.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Helpless Hatchling.

## Mage

### Spell spam — paquete "Arcane" (`spell`)

- Iniciador: Arcane Missiles, Ray of Frost, Elemental Evocation, First Flame, Runed Orb, Primordial Glyph
- Habilitador: Mana Wyrm, Magic Dart Frog, Flamewaker, Violet Teacher, Wild Pyromancer
- Recompensa: Mana Cyclone, Archmage Antonidas, Jailhouse Manastorm, Code Violet, Archmage Vargoth
- Motor: Arcane Intellect, Stargazer Luna, Contraband Wands, Babbling Book, Conjuration Specialist, Gadgetzan Auctioneer, Kalecgos
- Cierre: Archmage Antonidas, Flamewaker, Isiset
- Estado: Ecosistema completo: muchos hechizos baratos, tres pagos y robo.

### Freeze — paquete "Frost" (`freeze`)

- Iniciador: Ray of Frost, Cold Snap, Frostbolt, Water Elemental
- Habilitador: Demented Frostcaller, Blizzard, Foreboding Freeze, Deep Freeze
- Recompensa: Ice Lance, Coldwraith, Ray of Frost
- Motor: Coldwraith, Icebelt Magi, Cold Snap
- Cierre: Deep Freeze, Frost Lich Jaina, Ice Lance
- Estado: Ahora tiene pagos de congelar; once cartas, curva baja buena.

### Elemental — paquete "Elementals" (`elemental`)

- Iniciador: Flame Geyser, Violet Spellwing, Elemental Evocation, Mana Cyclone
- Habilitador: Inferno Herald, Water Elemental, Unstable Spellcaster, Volatile Elemental
- Recompensa: Windswept Pageturner, Frost Lich Jaina, Temporal Construct
- Motor: Inferno Herald, Flame Geyser, Mana Cyclone
- Cierre: Vulcanos, Frost Lich Jaina, Anomalus
- Estado: Trece de clase; faltan elementales neutrales de uno y dos.

### Secret — paquete "Lost Secrets" (`secret`)

- Iniciador: Arcane Keysmith, Explosive Runes, Mirror Entity, Oasis Ally
- Habilitador: Tricksy Improviser, Arcane Keysmith
- Recompensa: Ethereal Arcanist
- Motor: Arcane Keysmith, Tricksy Improviser
- Cierre: Flames of Infinity, Ice Block, Ethereal Arcanist
- Estado: Secretos de sobra; pago único, Mad Scientist ayudaría mucho.

### Spell damage — paquete "Fire" (`spell-damage`)

- Iniciador: Arcane Missiles, Cosmic Anomaly, Unstable Spellcaster, Bloodmage Thalnos
- Habilitador: Archmage Kalec, Algeth'ar Instructor, Azure Drake
- Recompensa: Astral Rain, Arcane Barrage, Greater Arcane Missiles, Flamestrike, Contraband Wands
- Motor: Azure Drake, Bloodmage Thalnos, Contraband Wands
- Cierre: Malygos, Pyroblast, Greater Arcane Missiles
- Estado: Diez de clase; pagos multi-impacto, falta daño barato neutral.

### Big spells — paquete "Big Spells" (`big`)

- Iniciador: Relic of Kings, Breakout Architect, Arcane Dynamo
- Habilitador: Astromancer, Luna's Pocket Galaxy
- Recompensa: Isiset, Code Violet, Power of Creation
- Motor: Toki, Time-Tinker, Titanographer Osk
- Cierre: Rhonin, Sindragosa, Anomalus
- Estado: Heredado de la primera pasada, completo; sin cambios.

### Quests

**The Forbidden Sequence** (descubrir 8 cartas) cae en Arcane; Mage descubre hechizos y elementales seguido, y los neutrales de descubrir (Sands of Time, Shadowed Informant, Netherspite Historian) suman. **Open the Waygate** (Un'Goro, 37.0: 8 hechizos que no empezaron en el mazo; premio Time Warp) cae en Arcane y Greed: Mage tiene unas 27 cartas propias que generan o descubren hechizos (Babbling Book, Primordial Glyph, Cold Snap, Deck of Wonders, Mana Cyclone y otras).

### Recuperadas

- `DAL_603` Mana Cyclone (2, wild): Convierte turnos de hechizos en más hechizos.
- `DAL_182` Magic Dart Frog (2, wild): Cada hechizo pincha un esbirro rival.
- `BOT_103` Stargazer Luna (3, wild): Motor de robo con hechizos baratos.
- `CORE_CS2_023` Arcane Intellect (3, std): Robo barato que alimenta hechizos.
- `EX1_277` Arcane Missiles (1, wild): Hechizo de uno que escala con daño.
- `DAL_577` Ray of Frost (1, wild): Congela y remata, dos usos baratos.
- `CS2_031` Ice Lance (1, wild): Recompensa barata de congelar primero.
- `CS2_033` Water Elemental (4, wild): Congelador clásico, puente con elementales.
- `ICC_252` Coldwraith (3, wild): Roba si hay un enemigo congelado.
- `OG_085` Demented Frostcaller (4, wild): Cada hechizo congela a un enemigo.
- `JAIL_125` Cold Snap (1, std): Congela y genera otro hechizo helado.
- `TRL_310` Elemental Evocation (0, wild): Abarata elementales, hechizo de cero.
- `UNG_018` Flame Geyser (1, wild): Remoción que alimenta la cadena elemental.
- `FIR_913` Inferno Herald (4, std): Hechizos de fuego generan elementales baratos.
- `TLC_220` Windswept Pageturner (4, std): Cada elemental invocado dispara tres.
- `BOT_604` Cosmic Anomaly (4, wild): Daño con hechizos +2 en cuerpo.
- `CATA_483` Unstable Spellcaster (4, std): Daño con hechizos que se duplica.
- `EX1_274` Ethereal Arcanist (4, wild): Crece cada turno con secreto activo.
- `TLC_460` The Forbidden Sequence (1, std): Quest de descubrir: premia el valor.
- `OG_303` Cult Sorcerer (2, wild): Daño de hechizo que alimenta C'Thun.
- `TLC_461` Scrappy Scavenger (1, std) [diversión]: Descubre según el maná que sobra.
- `JAIL_319` The Skeleton Key (1, std) [diversión]: Refrescar opciones con ruleta de daño.
- `BE_252` Constellar's Calling (2, std) [diversión]: Convierte un esbirro en otro al azar.
- `BE_250` Discs of Norgannon (2, std) [diversión]: Elegís robar de arriba o abajo.
- `TIME_860` Faceless Enigma (2, std) [diversión]: Secreto para vos y otro al jefe.
- `FIR_911` Smoldering Grove (2, std) [diversión]: Robo que crece pero se quema.
- `TLC_462` Unearthed Artifacts (2, std) [diversión]: Esbirro aleatorio, mejor tras descubrir.
- `MEND_500` Bursting Leyline (4, std) [diversión]: Leyline que escala y pega al azar.
- `MEND_501` Ley Walker (3, std) [diversión]: Abarata Leylines y regala otra.
- `MEND_503` Surge Needle (4, std) [diversión]: Leylines disparan una vez más.
- `MEND_502` Crystallized Leyline (5, std) [diversión]: Leyline que invoca esbirros al azar.
- `MEND_505` The Arcanomicon (6, std) [diversión]: Las tres Leylines y su mejora.
- `EDR_519` Wisprider (5, std) [diversión]: Mejora el poder y lo dispara.
- `JAIL_313` Bootleg Alchemist (5, std) [diversión]: Transforma una carta en hechizo gordo.
- `BE_EVENT_101` Arrival of the Titans (6, std) [diversión]: Turno de hechizos con maná extra.
- `TIME_859` Anomalize (7, std) [diversión]: Dos esbirros al azar con stats mezclados.
- `LOOT_104` Shifting Scroll (0, wild) [diversión]: Pergamino que cambia cada turno.
- `GIL_691` Archmage Arugal (2, wild) [diversión]: Duplica cada esbirro que robás.
- `BOT_101` Astral Rift (2, wild) [diversión]: Dos esbirros aleatorios a la mano.
- `LOOT_103` Lesser Ruby Spellstone (2, wild) [diversión]: Hechizos aleatorios que mejoran con elementales.
- `GIL_147` Cinderstorm (3, wild) [diversión]: Cinco de daño repartido al azar.
- `FP1_018` Duplicate (3, wild) [diversión]: Dos copias del esbirro que muere.
- `AT_002` Effigy (3, wild) [diversión]: Reemplaza al caído por uno aleatorio.
- `ICC_082` Frozen Clone (3, wild) [diversión]: Copiás los esbirros del jefe.
- `UNG_024` Mana Bind (3, wild) [diversión]: Robás los hechizos del jefe gratis.
- `AT_005` Polymorph: Boar (3, wild) [diversión]: Convierte en jabalí con carga.
- `TRL_400` Splitting Image (3, wild) [diversión]: Copia al esbirro atacado.
- `BOT_254` Unexpected Results (3, wild) [diversión]: Esbirros aleatorios que escalan con daño.
- `GVG_005` Echo of Medivh (4, wild) [diversión]: Copia todo tu tablero a la mano.
- `DAL_576` Kirin Tor Tricaster (4, wild) [diversión]: Más tres de daño, hechizos más caros.
- `GIL_664` Vex Crow (4, wild) [diversión]: Cada hechizo invoca un esbirro aleatorio.
- `LOOT_172` Dragon's Fury (5, wild) [diversión]: Limpieza según el hechizo revelado.
- `BOT_601` Meteorologist (6, wild) [diversión]: Lluvia de daño según tu mano.
- `ICC_086` Glacial Mysteries (8, wild) [diversión]: Todos tus secretos de golpe.
- `LOOT_535` Dragoncaller Alanna (9, wild) [diversión]: Dragones 5/5 por hechizos grandes.
- `CORE_EX1_287` Counterspell (3, std) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `CORE_EX1_289` Ice Barrier (3, std) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `CFM_021` Freezing Potion (0, wild) [ChatGPT]: Pieza de congelar (cotejo ChatGPT).
- `LOOT_231` Arcane Artificer (1, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `AT_004` Arcane Blast (1, wild) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `ICC_836` Breath of Sindragosa (1, wild) [ChatGPT]: Pieza de congelar (cotejo ChatGPT).
- `TRL_390` Daring Fire-Eater (1, wild) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `DAL_608` Magic Trick (1, wild) [ChatGPT]: Pieza de descubrir (cotejo ChatGPT).
- `BOT_453` Shooting Star (1, wild) [ChatGPT]: Pieza de remoción (cotejo ChatGPT).
- `EX1_180` Tome of Intellect (1, wild) [ChatGPT]: Pieza de caos (cotejo ChatGPT).
- `GIL_548` Book of Specters (2, wild) [ChatGPT]: Pieza de descarte (cotejo ChatGPT).
- `BOT_531` Celestial Emissary (2, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `AT_003` Fallen Hero (2, wild) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `ICC_068` Ice Walker (2, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `EX1_179` Icicle (2, wild) [ChatGPT]: Pieza de congelar (cotejo ChatGPT).
- `KAR_092` Medivh's Valet (2, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `BOT_600` Research Project (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `GVG_002` Snowchugger (2, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `CS2_026` Frost Nova (3, wild) [ChatGPT]: Pieza de congelar (cotejo ChatGPT).
- `EX1_612` Kirin Tor Mage (3, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `CFM_660` Manic Soulcaster (3, wild) [ChatGPT]: Pieza de barajar (cotejo ChatGPT).
- `DAL_163` Messenger Raven (3, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `TRL_315` Pyromaniac (3, wild) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `ICC_823` Simulacrum (3, wild) [ChatGPT]: Pieza de generar cartas (cotejo ChatGPT).
- `LOOT_537` Leyline Manipulator (4, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `UNG_948` Molten Reflection (4, wild) [ChatGPT]: Pieza de generar cartas (cotejo ChatGPT).
- `UNG_021` Steam Surger (4, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `TRL_317` Blast Wave (5, wild) [ChatGPT]: Pieza de caos (cotejo ChatGPT).
- `GIL_645` Bonfire Elemental (5, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `GIL_640` Curio Collector (5, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `TRL_311` Arcanosaur (6, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `CFM_760` Kabal Crystal Runner (6, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `CFM_687` Inkmaster Solia (7, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `TRL_316` Jan'alai, the Dragonhawk (7, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `UNG_028` Open the Waygate (1, wild) [Un'Goro]: Quest: hechizos generados, premio turno extra.

### Neutrales que pide la clase

- Entraron: Kobold Geomancer, Tunneling Geomancer, Fire Fly, Servant of Kalimos, Mad Scientist, Mana Addict, Arcane Giant, Animated Moonwell.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Glacial Shard.

## Paladin

### Divine Shield — paquete "Divine Shield" (`divine-shield`)

- Iniciador: Righteous Protector, March to War, Hardlight Protector, Convalescence, Lightmender
- Habilitador: Ido of the Threshfleet, Flight Maneuvers, Steward of Darkshire, Toreth the Unbreaking
- Recompensa: Highlord Fordragon, Nozdormu, Bronze Aspect, Dalaran Champion, Bubblebot
- Motor: Battle Vicar, Searing Reflection, Ido of the Threshfleet
- Cierre: Tirion Fordring, Chromatus, The Leviathan
- Estado: Completo: curva de 1 a 8, payoffs claros y escudos repetibles

### Buff — paquete "Many Blessings" (`buff`)

- Iniciador: Hand of A'dal, Sound the Bells!, Story of Galvadon, Mark of Ursol
- Habilitador: Sundancer, Ido of the Threshfleet, Blessing of Kings, Spikeridged Steed
- Recompensa: Dalaran Champion, Primalfin Champion, Highlord Fordragon, Glowstone Technician
- Motor: Hand of A'dal, Sundancer, Battle Vicar
- Cierre: Runi, Temporal Guardian, Silver Sword, Val'anyr, Sunkeeper Tarim
- Estado: El más grande; Dalaran y Primalfin Champion le dan combo

### Silver Hand — paquete "Silver Hand" (`token`)

- Iniciador: Convalescence, Muster for Battle, Drygulch Jailor
- Habilitador: Brash Battlemaster, Steward of Darkshire, Sword of Justice, Reinforcement Aura
- Recompensa: Arator the Redeemer, Quartermaster, Level Up!, Crystal Lion
- Motor: Call to Arms, Crystal Lion, Muster for Battle
- Cierre: Arator the Redeemer, Silver Sword, Level Up!
- Estado: Usa el poder de héroe; std y wild tienen iniciador y payoff

### Mech — paquete "Mechanized" (`mech`)

- Iniciador: Hardlight Protector, Tankgineer, Neon Innovation
- Habilitador: Bubblebot, Mechano-Egg, Annoy-o-Tron
- Recompensa: Bubblebot, Zilliax, Kangor's Endless Army
- Motor: Neon Innovation, OC91 Chariot, Mechwarper
- Cierre: The Leviathan, Kangor's Endless Army, Mechano-Egg
- Estado: Siete mechs de clase; necesita mechs neutrales para llenar

### Murloc — paquete "Murlocs" (`murloc`)

- Iniciador: Submerged Map, Firegill, Hot Spring Glider
- Habilitador: Hot Spring Glider, Murloc Knight, Murloc Warleader
- Recompensa: Primalfin Champion, Tyrannogill, Coldlight Seer
- Motor: Submerged Map, Murloc Knight, Hot Spring Glider
- Cierre: Anyfin Can Happen, Tyrannogill
- Estado: Siete de clase; depende de murlocs neutrales del pool

### Quests

**Dive the Golakka Depths** (invocar 6 múrlocs, repetible) cae en Murlocs: entran Grimscale Chum, Vilefin Inquisitor (poder de héroe que invoca múrlocs) y los múrlocs neutrales nuevos. **The Last Kaleidosaur** (Un'Goro, 37.0: 5 hechizos sobre esbirros propios; premio Galvadon) cae en Many Blessings: más de 20 hechizos de clase que apuntan a un esbirro (Blessing of Kings, Hand of A'dal, Seal of Champions, Adaptation y otros).

### Recuperadas

- `CORE_ICC_038` Righteous Protector (1, std): Escudo barato de un maná para la curva.
- `TIME_015` Hardlight Protector (2, std): Mech con escudo que también escuda al héroe.
- `OG_310` Steward of Darkshire (3, wild): Reclutas con escudo: puente entre arquetipos.
- `GIL_145` Sound the Bells! (2, wild): Buff con eco, multiplica disparos de buffs.
- `JAIL_330` Dalaran Champion (4, std): Duplica cada buff que recibe.
- `MEND_802` Convalescence (2, std): Dos reclutas escudados por dos.
- `MEND_800` Brash Battlemaster (2, std): Reclutas ganan ataque toda la partida.
- `MEND_804` Arator the Redeemer (5, std): Payoff: duplica stats de todos los reclutas.
- `LOOT_313` Crystal Lion (6, wild): Se abarata con cada recluta en mesa.
- `TSC_059` Bubblebot (4, std): Payoff mech: escudo y taunt a todos.
- `BOT_537` Mechano-Egg (5, wild): Huevo que deja un 8/8 al morir.
- `BOT_912` Kangor's Endless Army (7, wild): Cierre: revive tres mechs con magnéticos.
- `DINO_404` Firegill (2, std): Kindred da rush a toda tu mesa.
- `TLC_428` Hot Spring Glider (3, std): Abarata murlocs y los escuda.
- `TLC_442` Submerged Map (1, std): Uno-drop que descubre murlocs, a veces dos.
- `AT_076` Murloc Knight (4, wild): Poder de héroe invoca murlocs aleatorios.
- `UNG_953` Primalfin Champion (2, wild): Devuelve los buffs lanzados sobre él.
- `LOE_026` Anyfin Can Happen (10, wild): Cierre: siete murlocs muertos de vuelta.
- `TLC_426` Dive the Golakka Depths (1, std): Quest repetible que potencia múrlocs.
- `CFM_650` Grimscale Chum (1, wild): Múrloc de uno que potencia otro.
- `OG_006` Vilefin Inquisitor (1, wild): Poder que invoca múrlocs cada turno.
- `GVG_058` Shielded Minibot (2, wild): Mech barato con escudo divino.
- `FIR_914` Smoldering Strength (1, std) [diversión]: Buff que crece pero se quema.
- `EDR_264` Aegis of Light (2, std) [diversión]: Esbirro aleatorio con taunt e Imbue.
- `CORE_CFM_753` Grimestreet Outfitter (2, std) [diversión]: Buff a toda la mano.
- `CATA_472` Inspiring Maul (2, std) [diversión]: Dispara un fin de turno al azar.
- `TIME_706` The Fins Beyond Time (2, std) [diversión]: Volvés a tu mano inicial un turno.
- `TLC_438` Violet Treasuregill (2, std) [diversión]: Lanza un hechizo aleatorio del mazo.
- `MEND_805` Charity (3, std) [diversión]: Recuperás los caídos con +3/+3.
- `TIME_018` Mend the Timeline (3, std) [diversión]: Hechizos sagrados aleatorios con rebobinado.
- `BE_146` Oathbinder's Aura (3, std) [diversión]: Soldados escudados por cada hechizo.
- `MEND_801` Resilient Savior (3, std) [diversión]: Reclutas más duros toda la partida.
- `CATA_480` Sandfury Aura (3, std) [diversión]: Fines de turno se disparan dos veces.
- `CORE_KAR_077` Silvermoon Portal (3, std) [diversión]: Buff y esbirro aleatorio de dos.
- `TLC_430` Creature of the Sacred Cave (4, std) [diversión]: Repite un hechizo sagrado al azar.
- `MEND_900` Teamwork (4, std) [diversión]: Cuatro reclutas en mesa y mano.
- `MEND_803` Emboldening Blade (5, std) [diversión]: Reclutas +1/+1 toda la partida.
- `TLC_477` Threshrider's Blessing (5, std) [diversión]: Buff que deja esbirro aleatorio.
- `TIME_009` Gelbin of Tomorrow (8, std) [diversión]: Pone todas tus auras en juego.
- `DAL_141` Desperate Measures (1, wild) [diversión]: Dos secretos aleatorios por uno.
- `BOT_236` Crystalsmith Kangor (2, wild) [diversión]: Duplica toda tu curación.
- `TRL_308` High Priest Thekal (3, wild) [diversión]: Toda tu vida pasa a armadura.
- `UNG_962` Lightfused Stegodon (3, wild) [diversión]: Adapta a todos tus reclutas.
- `LOOT_286` Unidentified Maul (3, wild) [diversión]: Arma con efecto sorpresa en mano.
- `BOT_911` Annoy-o-Module (4, wild) [diversión]: Magnético con escudo y taunt.
- `TRL_309` Spirit of the Tiger (4, wild) [diversión]: Tigres por cada hechizo lanzado.
- `EX1_355` Blessed Champion (5, wild) [diversión]: Duplica el ataque, combos clásicos.
- `GVG_063` Bolvar Fordragon (5, wild) [diversión]: Crece en la mano con cada muerte.
- `ICC_858` Bolvar, Fireblood (5, wild) [diversión]: Crece con cada escudo roto.
- `GVG_062` Cobalt Guardian (5, wild) [diversión]: Se escuda con cada mech.
- `EX1_184` Righteousness (5, wild) [diversión]: Escudo divino a todo el tablero.
- `CFM_639` Grimestreet Enforcer (4, wild) [diversión]: Engorda tu mano cada turno.
- `ICC_245` Blackguard (6, wild) [diversión]: Cada curación pega a un enemigo.
- `CORE_EX1_362` Argent Protector (2, std) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `YOD_010` Shotbot (2, std) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `UNG_961` Adaptation (0, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `OG_198` Forbidden Healing (0, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `BOT_908` Autodefense Matrix (1, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `FP1_020` Avenge (1, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `EX1_363` Blessing of Wisdom (1, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `BOT_909` Crystology (1, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `CFM_800` Getaway Kodo (1, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `BOT_906` Glow-Tron (1, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `EX1_130` Noble Sacrifice (1, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `EX1_136` Redemption (1, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `OG_221` Selfless Hero (1, wild) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `CFM_305` Smuggler's Run (1, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `GIL_635` Cathedral Gargoyle (2, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `LOOT_091` Lesser Pearl Spellstone (2, wild) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `DAL_568` Lightforged Blessing (2, wild) [ChatGPT]: Pieza de robo de vida (cotejo ChatGPT).
- `LOOT_088` Potion of Heroism (2, wild) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `DAL_727` Call to Adventure (3, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `ICC_801` Howling Commander (3, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `KAR_010` Nightbane Templar (3, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `GIL_685` Paragon of Light (3, wild) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `OG_222` Rallying Blade (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `AT_074` Seal of Champions (3, wild) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `CFM_905` Small-Time Recruits (3, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `GIL_634` Bellringer Sentry (4, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `ICC_820` Chillblade Champion (4, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `ICC_071` Light's Sorrow (4, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `GIL_817` The Glass Knight (4, wild) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `BRM_018` Dragon Consort (5, wild) [ChatGPT]: Pieza de dragon (cotejo ChatGPT).
- `DAL_147` Dragon Speaker (5, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `AT_079` Mysterious Challenger (5, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `BRM_001` Solemn Vigil (5, wild) [ChatGPT]: Pieza de revivir (cotejo ChatGPT).
- `TRL_300` Shirvallah, the Tiger (25, wild) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `UNG_954` The Last Kaleidosaur (1, wild) [Un'Goro]: Quest: hechizos sobre esbirros, premio Galvadon.

### Propuestas de la revisión que no entraron

- Crystology (`BOT_909`): Pocos esbirros de 1 de ataque en el pool; suele robar nada.

### Neutrales que pide la clase

- Entraron: Murloc Warleader, Coldlight Seer, Murloc Tidecaller, Gnawing Greenfin, Murloc Tidehunter, Steamfin Thief, Primalfin Lookout, Mechwarper, Galvanizer, Annoy-o-Tron, Blood Knight, Hourglass Attendant.

## Priest

### Heal — paquete "Holy" (`heal`, `lifesteal`)

- Iniciador: Northshire Cleric, Mend, Holy Nova, Spirit of the Kaldorei
- Habilitador: Injured Attendant, Circle of Healing, Auchenai Soulpriest, Prophet Velen
- Recompensa: Priest of An'she, Nightscale Matriarch, The Black Blood, Lightshower Elemental
- Motor: Northshire Cleric, Mend, Holy Fire
- Cierre: Alexstrasza, Guardian of Life, The Black Blood, Blackwater Behemoth
- Estado: Completo: motor Northshire+Circle, variante Auchenai como remoción y payoffs grandes.

### Resurrect — paquete "Resurrection" (`resurrect`, `deathrattle`)

- Iniciador: Twilight Mender, Karov the Broken, Convincing Infiltrator
- Habilitador: Specter Specialist, Undeath Sentence, Soothsayer
- Recompensa: Calia Menethil, Eternal Servitude, Resurrect
- Motor: Twilight Mender, Karov the Broken, Lesser Diamond Spellstone
- Cierre: Mass Resurrection, Atlasaurus, Obsidian Statue
- Estado: Sólido: muchos estertores grandes y ahora revividores baratos (Resurrect, Undeath Sentence).

### Dragon — paquete "Dragon Priest" (`dragon`)

- Iniciador: Twilight Whelp (no está en el pool), Wings of Eternity, Carrier Whelp
- Habilitador: Selenic Drake, Netherspite Historian
- Recompensa: Duskbreaker, Dragonfire Potion, Incensed Matriarch, Eternus
- Motor: Selenic Drake, Past Conflux, Tormented Dreadwing
- Cierre: Alexstrasza, Guardian of Life, Nightscale Matriarch, Past Conflux
- Estado: 10 cartas de clase; ahora con dragón de 1 maná y puentes a curación y buff.

### Buff — paquete "Discipline" (`buff`)

- Iniciador: Divine Spirit, Inner Fire, Light of the New Moon
- Habilitador: Injured Attendant, Lightspawn, Incensed Matriarch, Shadow Ascendant
- Recompensa: Schism, Vivid Nightmare, Specter Specialist
- Motor: Light of the New Moon, Shadow Ascendant
- Cierre: Inner Fire, Herald Volazj, Schism
- Estado: Nuevo: Divine Spirit/Inner Fire sobre Attendant 3/8 o Lightspawn; copias valen más con afijos.

### Spell combo — paquete "Combo Caster" (`spell`)

- Iniciador: Entropic Rift, Shadow Visions, Spirit Lash, Holy Smite
- Habilitador: Elder Word: Foresight, Elder Word: Manifest, Tyrande
- Recompensa: Dark Deacon, Lyra the Sunshard, Wish of the New Moon, Ritual of the New Moon
- Motor: Lyra the Sunshard, Entropic Rift, Elder Word: Foresight, Thoughtsteal
- Cierre: Tyrande, Ritual of the New Moon, Lesser Diamond Spellstone
- Estado: Muy completo; Foresight y Shadow Visions dan motor y tutor baratos.

### Steal — paquete "Domination" (`steal`)

- Iniciador: Psychic Conjurer, Chameleos, Thoughtsteal
- Habilitador: Entomb, Initiation, Befuddled Summoner
- Recompensa: Mind Sweeper, Unshackle Soul, Eternus
- Motor: Thoughtsteal, Psychic Conjurer, Mindgames
- Cierre: Mind Control, Cabal Shadow Priest, Embrace Darkness
- Estado: Copiar/robar del jefe; Mind Sweeper y Unshackle Soul premian las copias.

### Quests

**Reach Equilibrium** (4 hechizos Sagrados o 4 de Sombra) cae en Combo Caster y Holy; Priest tiene más de 20 hechizos de cada escuela en el pool. **Awaken the Makers** (Un'Goro, 37.0: invocar 6 esbirros con Deathrattle propios; premio Amara) cae en Resurrection: 15 esbirros de clase con Deathrattle y más de 100 neutrales. Entran Glade Ecologist (de 1), Tortollan Shellraiser y Lingering Spirit (Reborn: cuenta dos veces).

### Recuperadas

- `CATA_302` Mend (1, std): Cura, roba y prende Injured Attendant.
- `EX1_621` Circle of Healing (0, wild): Cero maná: Northshire o Auchenai explotan.
- `GIL_190` Nightscale Matriarch (7, wild): Cada curación suma un dragón.
- `JAIL_940` Undeath Sentence (1, std): Repite Karov, Soothsayer o Atlasaurus.
- `BRM_017` Resurrect (2, wild): Revive barato tus mejores esbirros.
- `CAP_804` Specter Specialist (3, std): Reencarnar o duplica tu mejor esbirro.
- `GIL_813` Vivid Nightmare (3, wild): Copia un esbirro ya mejorado.
- `CATA_305` Incensed Matriarch (4, std): Dragón que crece cada turno.
- `CS2_236` Divine Spirit (2, wild): Duplica vida; con Inner Fire explota.
- `CS1_129` Inner Fire (1, wild): Convierte vida alta en ataque.
- `EX1_335` Lightspawn (4, wild): Cada buff de vida es ataque.
- `FIR_918` Light of the New Moon (3, std): +3/+3 que vuelve con hechizos.
- `UNG_029` Shadow Visions (2, wild): Busca el hechizo clave del mazo.
- `ICC_802` Spirit Lash (2, wild): Barre unos y cura, barato.
- `BE_221` Elder Word: Foresight (3, std): Roba y abarata, se repite.
- `BE_012` Dark Deacon (3, std): Premia hechizos de Sombra con C'Thun.
- `JAIL_432` Mind Sweeper (2, std): Limpieza si jugaste cartas copiadas.
- `TLC_817` Reach Equilibrium (1, std): Quest de hechizos Sagrados o de Sombra.
- `BE_223` Elder Word: Flay (1, std) [diversión]: Daño aleatorio que se repite solo.
- `CATA_301` Ruby Sanctum (1, std) [diversión]: La curación pasa a hacer daño.
- `FIR_916` Smoldering Ascent (2, std) [diversión]: Barrido que crece hasta descartarse.
- `TLC_811` Archaios (3, std) [diversión]: Copia su vida a quien ataca.
- `BE_227` Blade of The Black Empire (3, std) [diversión]: Arma de fatiga: el jefe o vos.
- `TIME_432` Intertwined Fate (3, std) [diversión]: Copia una carta tuya y del jefe.
- `CAP_800` Sinful Steed (3, std) [diversión]: Reencarna conservando todos los buffs.
- `TIME_429` Divine Augur (4, std) [diversión]: Iguala stats al mayor en mano.
- `TLC_815` Gravedawn Voidbulb (4, std) [diversión]: Uno o dos esbirros al azar.
- `TLC_818` Resuscitate (6, std) [diversión]: Revive tres esbirros con Reencarnación.
- `DINO_428` Behemoth Mask (7, std) [diversión]: Un 8/10 que obliga a atacarlo.
- `CAP_806` Raith Van Geist (7, std) [diversión]: Revive reencarnados que atacan al azar.
- `BE_790` Zer'Ontu (8, std) [diversión]: Saca tres esbirros y suma stats.
- `TLC_835` Story of Amara (10, std) [diversión]: Vida a 40 en una run corta.
- `OG_101` Forbidden Shaping (0, wild) [diversión]: Esbirro al azar del maná gastado.
- `DAL_723` Forbidden Words (0, wild) [diversión]: Gasta todo tu maná para destruir.
- `BOT_517` Topsy Turvy (0, wild) [diversión]: Intercambia ataque y vida.
- `BOT_435` Cloning Device (1, wild) [diversión]: Descubre esbirros del mazo del jefe.
- `UNG_032` Crystalline Oracle (1, wild) [diversión]: Al morir copia cartas del jefe.
- `CS2_003` Mind Vision (1, wild) [diversión]: Copia una carta de la mano jefe.
- `TRL_502` Spirit of the Dead (1, wild) [diversión]: Recicla muertos a coste uno.
- `TRL_501` Auchenai Phantasm (2, wild) [diversión]: Curar daña durante este turno.
- `AT_016` Confuse (2, wild) [diversión]: Da vuelta todo el tablero.
- `EX1_341` Lightwell (2, wild) [diversión]: Motor clásico de curación con Clérigo.
- `TRL_097` Seance (2, wild) [diversión]: Copia cualquier esbirro, incluso del jefe.
- `GVG_072` Shadowboxer (2, wild) [diversión]: Cada curación dispara daño al azar.
- `AT_014` Shadowfiend (2, wild) [diversión]: Todo lo que robás cuesta menos.
- `DAL_030` Shadowy Figure (2, wild) [diversión]: Se transforma en tu Estertor favorito.
- `UNG_035` Curious Glimmerroot (3, wild) [diversión]: Juego de adivinar cartas del jefe.
- `LOOT_209` Dragon Soul (3, wild) [diversión]: Tres hechizos invocan un dragón.
- `TRL_131` Sand Drudge (3, wild) [diversión]: Cada hechizo invoca un zombi.
- `TRL_500` Surrender to Madness (3, wild) [diversión]: Apuesta: maná por mazo gigante.
- `LOOT_528` Twilight Acolyte (3, wild) [diversión]: Roba el ataque de otro esbirro.
- `BOT_529` Power Word: Replicate (5, wild) [diversión]: Copia 5/5 de cualquier esbirro.
- `GIL_840` Lady in White (6, wild) [diversión]: Fuego Interior a todo el mazo.
- `BOT_258` Zerek, Master Cloner (6, wild) [diversión]: Vuelve si le lanzaste hechizos.
- `ICC_215` Archbishop Benedictus (7, wild) [diversión]: Tu mazo se llena de cartas jefe.
- `ICC_235` Shadow Essence (7, wild) [diversión]: Copia 5/5 de esbirro al azar.
- `LOOT_538` Temporus (7, wild) [diversión]: Dos turnos para cada uno.
- `TRL_259` Princess Talanji (8, wild) [diversión]: Invoca todo lo robado de golpe.
- `BOT_567` Zerek's Cloning Gallery (9, wild) [diversión]: Un 1/1 por cada esbirro del mazo.
- `CORE_AT_055` Flash Heal (1, std) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `CORE_CS2_004` Power Word: Shield (1, std) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `CORE_CFM_604` Greater Healing Potion (4, std) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `TRL_128` Regenerate (0, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `EX1_332` Silence (0, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `UNG_030` Binding Heal (1, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `GVG_012` Light of the Naaru (1, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `CFM_661` Pint-Size Potion (1, wild) [ChatGPT]: Pieza de limpieza (cotejo ChatGPT).
- `CFM_603` Potion of Madness (1, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `BOT_509` Dead Ringer (2, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `GIL_661` Divine Hymn (2, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `DAL_413` EVIL Conscripter (2, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `OG_104` Embrace the Shadow (2, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `KAR_013` Purify (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `GIL_835` Squashling (2, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `AT_116` Wyrmrest Agent (2, wild) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `BOT_219` Extra Arms (3, wild) [ChatGPT]: Pieza de generar cartas (cotejo ChatGPT).
- `LOOT_534` Gilded Gargoyle (3, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `CFM_626` Kabal Talonpriest (3, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `LOOT_187` Twilight's Call (3, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `LOOT_278` Unidentified Elixir (3, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `GVG_010` Velen's Chosen (3, wild) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `KAR_035` Priest of the Feast (4, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `OG_335` Shifting Shade (4, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `DAL_065` Unsleeping Soul (4, wild) [ChatGPT]: Pieza de generar cartas (cotejo ChatGPT).
- `GIL_805` Coffin Crasher (6, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `TRL_260` Bwonsamdi, the Dead (7, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `TRL_408` Grave Horror (12, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `UNG_940` Awaken the Makers (1, wild) [Un'Goro]: Quest: seis estertores, premio Amara.
- `TLC_820` Glade Ecologist (1, std) [Un'Goro]: Estertor de 1 coste para Awaken the Makers.
- `UNG_037` Tortollan Shellraiser (3, wild) [Un'Goro]: Provocar con estertor que potencia.
- `CAP_803` Lingering Spirit (4, std) [Un'Goro]: Reborn: cuenta dos veces para la quest.

### Propuestas de la revisión que no entraron

- Twilight Darkmender (`OG_096`): Pide C'Thun de 10 ataque; demasiado lejano.
- Raith Van Geist (`CAP_806`): Pocos Reborn en clase; Specter Specialist cubre.
- Lady in White (`GIL_840`): Inner Fire suelto cubre el rol sin riesgo.
- Enthralled Shade (`JAIL_434`): Payoff débil; Mind Sweeper alcanza.
- Shadowboxer (`GVG_072`): Ruido aleatorio; Nightscale es mejor payoff.

### Neutrales que pide la clase

- Entraron: Lightwarden, Murmy.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Critter Caretaker, Spawn of C'Thun, Petal Peddler.

## Rogue

### Thief — paquete "Thief" (`steal`)

- Iniciador: Swashburglar, Jackpot!, Hench-Clan Burglar, Nightmare Fuel, Tricky Satyr
- Habilitador: Shaku, the Collector, Academic Espionage, Neferset Weaponsmith
- Recompensa: Underbelly Fence (no está en el pool), Vendetta, Spectral Cutlass, Sinestra, Tess Greymane
- Motor: Ethereal Peddler, Chaos Supplicant
- Cierre: Tess Greymane, Ashamane, Sinestra
- Estado: Completo: iniciadores de 1-3, pagos a todo coste y reducción de coste

### Combo / Miracle — paquete "Adrenaline Rush" (`combo`)

- Iniciador: Backstab, Shadow Dance, Preparation, Cold Blood, Eviscerate
- Habilitador: Foxy Fraud, Shadow of Demise, SI:7 Agent, EVIL Miscreant
- Recompensa: Edwin VanCleef, Wandering Seeker, Questing Adventurer, Spirit of the Shark
- Motor: Preparation, Elven Minstrel, Gadgetzan Auctioneer, Fan of Knives, Sprint
- Cierre: Slice and Dice, Edwin VanCleef, Dethrone, Opu the Unseen
- Estado: El más denso de la clase; Preparation y Foxy Fraud cierran la curva barata

### Bounce / Battlecry — paquete "Bag of Tricks" (`bounce`, `battlecry`)

- Iniciador: Shadowstep, Gadgetzan Ferryman, Web of Deception, Youthful Brewmaster
- Habilitador: Lab Recruiter, Togwaggle's Scheme, Sonya Shadowdancer, Brann Bronzebeard
- Recompensa: Harbinger of the Blighted, Vilespine Slayer, SI:7 Agent, Dark Iron Skulker, Face Collector
- Motor: Spirit of the Shark, Shadowstep
- Cierre: Heistbaron Togwaggle, Garona Halforcen, Vanish
- Estado: Nuevo; queda armado con 4 rebotes de clase y gritos de pago ya en el pool

### Weapon / Pirate — paquete "Outlaws" (`weapon`, `pirate`)

- Iniciador: Swashburglar, Deadly Poison, Crystal Tusk, Patches the Pirate
- Habilitador: Cutthroat Buccaneer, Southsea Squidface, Southsea Captain, Perdition's Blade
- Recompensa: Kingsbane, Spectral Cutlass, Neferset Weaponsmith, Hench-Clan Burglar
- Motor: Crystal Tusk, Barbed Thorn
- Cierre: Crabatoa, Kingsbane
- Estado: Armas sobradas; piratas de clase justos, dependen de neutrales

### Deathrattle — paquete "Death Dealer" (`deathrattle`)

- Iniciador: Roll the Bones, Crystal Tusk, Loot Hoarder
- Habilitador: Unearthed Raptor, Necrium Blade, Sonya Shadowdancer, Baron Rivendare
- Recompensa: Lesser Onyx Spellstone, Southsea Squidface, Barbed Thorn
- Motor: Roll the Bones, Crystal Tusk
- Cierre: Drest'agath, N'Zoth, the Corruptor, Cairne Bloodhoof
- Estado: Justo en clase (9); necesita estertores neutrales del pool

### Stealth — paquete "Evasive" (`stealth`)

- Iniciador: Patient Assassin, Interrogation, Web of Deception
- Habilitador: Spirit of the Shark, Valeera the Hollow
- Recompensa: Mathias Shaw, Shaku, the Collector
- Motor: Mathias Shaw, Shaku, the Collector
- Cierre: Opu the Unseen, Valeera the Hollow
- Estado: Mínimo viable (8); Mathias Shaw le da motor de coste

### Quests

**Lie in Wait** (barajar cartas en el mazo 5 veces) arma un subsistema nuevo con el tag `shuffle`, dentro de Bag of Tricks: Lab Recruiter, Togwaggle's Scheme, Interrogation, Merchant of Legend, Crystal Tusk, Nab, Fal'dorei Strider, Kingsbane y Academic Espionage barajan; Knockback y Underbrush Tracker lo premian. **The Caverns Below** (Un'Goro, 37.0: jugar 4 esbirros con el mismo nombre; premio Crystal Core) cae en Bag of Tricks: devolver y copiar esbirros (Shadowstep, Vanish, Gang Up, Lab Recruiter, Shadowcaster, Mimic Pod, Kobold Illusionist, Togwaggle's Scheme). Entra Kidnapper.

### Recuperadas

- `CORE_KAR_069` Swashburglar (1, std): Iniciador de robo barato y pirata.
- `KAR_070` Ethereal Peddler (5, wild): Abarata toda la mano robada.
- `CORE_EX1_145` Preparation (0, std): Activa combos y abarata hechizos grandes.
- `CORE_DMF_511` Foxy Fraud (2, std): Abarata el combo grande del turno.
- `EX1_144` Shadowstep (0, wild): Repite gritos de batalla más barato.
- `CFM_693` Gadgetzan Ferryman (2, wild): Combo que devuelve tu mejor grito.
- `EDR_523` Web of Deception (2, std): Rebote que deja araña 4/4 sigilosa.
- `EDR_781` Harbinger of the Blighted (3, std): Recompensa de rebote: dos esbirros.
- `BOT_288` Lab Recruiter (2, wild): Copia tu mejor esbirro tres veces.
- `DAL_010` Togwaggle's Scheme (1, wild): Multiplica tu mejor grito o combo.
- `LOOT_165` Sonya Shadowdancer (3, wild): Recicla gritos y estertores por uno.
- `CAP_005` Mathias Shaw (4, std): Ataques sigilosos abaratan tu mano.
- `GIL_902` Cutthroat Buccaneer (3, wild): Pirata que mejora el arma.
- `OG_267` Southsea Squidface (4, wild): Puente pirata, arma y estertor.
- `ICC_201` Roll the Bones (2, wild): Motor de robo en cadena con estertores.
- `LOE_019` Unearthed Raptor (3, wild): Duplica tu mejor estertor.
- `BOT_286` Necrium Blade (3, wild): Arma que dispara estertores propios.
- `TLC_513` Lie in Wait (1, std): Quest de barajar: build de copias.
- `TLC_517` Knockback (1, std): Remoción que crece al barajar.
- `TLC_520` Underbrush Tracker (6, std): Se abarata con cada barajada.
- `BE_720` Broodchamber Tunneler (1, std) [diversión]: Larva con poder de otra clase.
- `TIME_039` Deja Vu (1, std) [diversión]: Descubre cartas de la mano jefe.
- `CAP_002` Follow the Footsteps (1, std) [diversión]: Cadena de esbirros con Sigilo.
- `EDR_522` Mimicry (1, std) [diversión]: El jefe roba, vos copiás.
- `TIME_876` Shapeshifter (1, std) [diversión]: Se transforma en esbirros del jefe.
- `TIME_711` Flashback (2, std) [diversión]: Dos esbirros de uno al azar.
- `BE_724` Incubate (2, std) [diversión]: Tres larvas con poderes ajenos.
- `BE_702` Shadowcrafter (2, std) [diversión]: Ensambla un esbirro de otra clase.
- `EDR_540` Twisted Webweaver (2, std) [diversión]: Rejugar esbirros roba cartas.
- `BE_722` Aqir Swarmer (3, std) [diversión]: Larvas con poderes de otras clases.
- `DINO_427` Costume Merchant (3, std) [diversión]: Máscara al azar de otra clase.
- `DINO_407` Mirrex, the Crystalline (3, std) [diversión]: Copia el último esbirro del jefe.
- `CAP_000` SI:7 Slayer (3, std) [diversión]: Los sigilosos crecen al atacar.
- `CATA_202` Stolen Power (3, std) [diversión]: Carta Shatter de otra clase.
- `JAIL_909` Defias Wannabe (4, std) [diversión]: Crece por cada carta del turno.
- `FIR_919` Everburning Phoenix (4, std) [diversión]: Fénix que vuelve cada turno.
- `TIME_710` Troubled Double (4, std) [diversión]: Combo: se copia a sí mismo.
- `CORE_DAL_720` Waggle Pick (4, std) [diversión]: Devuelve esbirros para rejugar gritos.
- `BE_725` The Unknowable One (5, std) [diversión]: Tus combos en mano pasan a 6/6.
- `DAL_728` Daring Escape (1, wild) [diversión]: Devuelve todo tu tablero a mano.
- `ICC_233` Doomerang (1, wild) [diversión]: Tira el arma y vuelve.
- `EX1_182` Pilfer (1, wild) [diversión]: Carta al azar de otra clase.
- `BOT_283` Pogo-Hopper (1, wild) [diversión]: Pogo-Hopper: cada copia crece más.
- `EX1_126` Betrayal (2, wild) [diversión]: El esbirro enemigo pega a vecinos.
- `BRM_007` Gang Up (2, wild) [diversión]: Baraja tres copias de un esbirro.
- `BOT_084` Violet Haze (2, wild) [diversión]: Dos Estertores al azar.
- `FP1_026` Anub'ar Ambusher (4, wild) [diversión]: Devuelve un aliado para rejugarlo.
- `ICC_811` Lilian Voss (4, wild) [diversión]: Cambia tus hechizos por ajenos.
- `ICC_240` Runeforge Haunter (4, wild) [diversión]: El arma no gasta durabilidad.
- `OG_080` Xaril, Poisoned Mind (4, wild) [diversión]: Toxinas al azar al entrar y salir.
- `TRL_409` Gral, the Shark (5, wild) [diversión]: Se come un esbirro del mazo.
- `CFM_634` Lotus Assassin (5, wild) [diversión]: Mata y vuelve al Sigilo.
- `BOT_243` Myra Rotspring (5, wild) [diversión]: Descubre y suma un Estertor.
- `BOT_242` Myra's Unstable Element (5, wild) [diversión]: Robá el mazo entero, apuesta total.
- `BOT_508` Necrium Vial (5, wild) [diversión]: Dispara un Estertor dos veces.
- `OG_291` Shadowcaster (5, wild) [diversión]: Copias 1/1 a coste uno.
- `TRL_127` Cannon Barrage (6, wild) [diversión]: Cañonazos al azar por pirata.
- `OG_073` Thistle Tea (6, wild) [diversión]: Roba una y suma dos copias.
- `GVG_028` Trade Prince Gallywix (6, wild) [diversión]: Copia cada hechizo del jefe.
- `TRL_077` Gurubashi Hypemon (7, wild) [diversión]: Descubre un grito a coste uno.
- `DAL_719` Tak Nozwhisker (7, wild) [diversión]: Barajar también te da copias.
- `CFM_630` Counterfeit Coin (0, wild) [ChatGPT]: Pieza de rampa (cotejo ChatGPT).
- `AT_029` Buccaneer (1, wild) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `EX1_128` Conceal (1, wild) [ChatGPT]: Pieza de sigilo (cotejo ChatGPT).
- `CFM_691` Jade Swarmer (1, wild) [ChatGPT]: Pieza de Jade (cotejo ChatGPT).
- `OG_072` Journey Below (1, wild) [ChatGPT]: Pieza de estertores (cotejo ChatGPT).
- `ICC_221` Leeching Poison (1, wild) [ChatGPT]: Pieza de robo de vida (cotejo ChatGPT).
- `TRL_074` Serrated Tooth (1, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `UNG_063` Biteweed (2, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `CS2_233` Blade Flurry (2, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `TRL_071` Bloodsail Howler (2, wild) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `LOOT_033` Cavern Shinyfinder (2, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `GIL_506` Cheap Shot (2, wild) [ChatGPT]: Pieza de remoción (cotejo ChatGPT).
- `LOOT_204` Cheat Death (2, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `LOOT_214` Evasion (2, wild) [ChatGPT]: Pieza de secretos (cotejo ChatGPT).
- `GVG_023` Goblin Auto-Barber (2, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `UNG_060` Mimic Pod (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `GIL_696` Pick Pocket (2, wild) [ChatGPT]: Pieza de robo de clase (cotejo ChatGPT).
- `EX1_581` Sap (2, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `TRL_156` Stolen Steel (2, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `GIL_827` Blink Fox (3, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `TRL_124` Raiding Party (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `ICC_850` Shadowblade (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `BOT_565` Blightnozzle Crawler (4, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `GIL_510` Mistwraith (4, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `GVG_022` Tinker's Sharpsword Oil (4, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `LOOT_412` Kobold Illusionist (5, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `TRL_126` Captain Hooktusk (8, wild) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `UNG_067` The Caverns Below (1, wild) [Un'Goro]: Quest: cuatro copias del mismo esbirro.
- `NEW1_005` Kidnapper (6, wild) [Un'Goro]: Devuelve un esbirro: reciclar para Caverns.

### Propuestas de la revisión que no entraron

- Pogo-Hopper (`BOT_283`): Solo escala con copias de sí mismo; Lab Recruiter y Togwaggle's Scheme ya copian el mejor esbirro del mazo, y Rogue no tiene tribu Mech que lo sostenga. Queda como opcional si el cupo crece..

### Neutrales que pide la clase

- Entraron: Youthful Brewmaster, Loot Hoarder, Bloodsail Raider.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Small-Time Buccaneer.

## Shaman

### Evolve — paquete "Mutations" (`evolve`)

- Iniciador: Evolve, Mutate
- Habilitador: Plucky Podling, Big Bad Voodoo, Totem Golem, Kobold Hermit
- Recompensa: Master of Evolution, Plucky Podling, Ascendance
- Motor: Ascendance, Big Bad Voodoo
- Cierre: Thrall, Deathseer, The Storm Bringer
- Estado: Completo: 8 piezas de clase, fichas y tótems como forraje

### Battlecry — paquete "Battlecrier" (`battlecry`)

- Iniciador: Blazing Invocation, Murmuring Elemental, Kobold Hermit
- Habilitador: Gallagio Goon, Brann Bronzebeard, Murmuring Elemental
- Recompensa: Fire Elemental, Chillspine Stegodon, Emberscarred Whelp, Morchok
- Motor: Grumble, Worldshaker, Barista Lynchen, Vanessa the Ringleader
- Cierre: Shudderwock, Kalimos, Primal Lord
- Estado: Completo con Shudderwock; Grumble y Brann multiplican gritos

### Totem — paquete "Totems" (`totem`)

- Iniciador: Kobold Hermit, Totem Golem, Tortotem
- Habilitador: Flametongue Totem, Wicked Witchdoctor
- Recompensa: Thing from Below, Flametongue Totem
- Motor: Mana Tide Totem, Wicked Witchdoctor, Primalfin Totem
- Cierre: Thing from Below, Primalfin Totem
- Estado: Ocho piezas; el poder de héroe suma tótems gratis

### Overload — paquete "Overload" (`overload`)

- Iniciador: Lightning Bolt, Totem Golem, Tunnel Trogg
- Habilitador: Flame Shock, Stormcrack, Lava Burst, Crushing Hand
- Recompensa: Thunderhead, Tunnel Trogg, Haywire Hornswog
- Motor: Thunderhead, Stormbinder
- Cierre: Doomhammer, Flamewreathed Faceless, Earth Elemental
- Estado: El más profundo: unas 15 cartas, curva baja buena

### Murloc — paquete "Murlocs" (`murloc`, `token`)

- Iniciador: Underbelly Angler, Primalfin Totem, Call in the Finishers
- Habilitador: Rockskipper, Sir Finley Mrrgglton, Murloc Warleader
- Recompensa: Everyfin is Awesome, Siltfin Spiritwalker, Old Murk-Eye
- Motor: Underbelly Angler, Neptulon, Siltfin Spiritwalker
- Cierre: Everyfin is Awesome, Neptulon, Spirits of the Forest
- Estado: Seis murlocs de clase más fichas; depende de neutrales murloc

### Quests

**Spirit of the Mountain** (6 esbirros de tipos distintos) cae en Battlecrier; Shaman tiene elementales, múrlocs, tótems, bestias y mechs en el pool. **Unite the Murlocs** (Un'Goro, 37.0: invocar 8 múrlocs propios; premio Megafin) cae en Murlocs. Entran Brrrloc (de clase) y los neutrales Murloc Tinyfin (0), Steamfin Thief (tres múrlocs de una carta) y Primalfin Challenger.

### Recuperadas

- `DAL_071` Mutate (0, wild): Evoluciona un esbirro por cero maná.
- `OG_328` Master of Evolution (4, wild): Cuerpo sólido que evoluciona otro esbirro.
- `TRL_082` Big Bad Voodoo (2, wild): Al morir deja algo mejor.
- `EDR_529` Plucky Podling (1, std): Evoluciona dos escalones: payoff barato.
- `LOOT_358` Grumble, Worldshaker (6, wild): Reutiliza gritos de batalla a uno.
- `LOOT_517` Murmuring Elemental (2, wild): Duplica el siguiente grito de batalla.
- `JAIL_802` Gallagio Goon (2, std): Mejora cada esbirro con grito.
- `BOT_411` Electra Stormsurge (3, wild): Duplica un hechizo, combos explosivos.
- `LOOT_062` Kobold Hermit (2, wild): Tótem a elección, iniciador barato.
- `KAR_021` Wicked Witchdoctor (3, wild): Cada hechizo invoca un tótem.
- `OG_028` Thing from Below (6, wild): Provocar casi gratis contando tótems.
- `LOE_018` Tunnel Trogg (1, wild): Uno de maná que crece sobrecargando.
- `END_030` Haywire Hornswog (6, std): Muro barato tras sobrecargar mucho.
- `DAL_049` Underbelly Angler (2, wild): Motor de murlocs infinito.
- `LOE_113` Everyfin is Awesome (7, wild): Buff masivo, casi gratis con murlocs.
- `CFM_310` Call in the Finishers (4, wild): Cuatro murlocs, ensancha el tablero.
- `GVG_040` Siltfin Spiritwalker (4, wild): Roba cuando mueren tus murlocs.
- `CS2_038` Ancestral Spirit (2, wild): Duplica el valor de cualquier esbirro.
- `TLC_229` Spirit of the Mountain (1, std): Quest de tipos distintos: Ashalon.
- `TIME_212` Lightning Rod (1, std) [diversión]: Sacrificio propio, blanco enemigo al azar.
- `JAIL_987` Low Security Wing (1, std) [diversión]: Lugar que regala esbirros chamán aleatorios.
- `CORE_GIL_531` Witch's Apprentice (0, std) [diversión]: Gratis y trae hechizo chamán aleatorio.
- `JAIL_452` Disguised Detective (1, std) [diversión]: Se juega en cualquier lado, rompe reglas.
- `TIME_217` Stormrook (5, std) [diversión]: Dañarlo con Naturaleza invoca esbirros aleatorios.
- `JAIL_EVENT_102` Desperate Bribe (3, std) [diversión]: Mesa aleatoria para ambos, la tuya evoluciona.
- `BE_870` Elemental of Madness (3, std) [diversión]: Descubre cualquier hechizo y sale gratis.
- `CATA_569` Ceremonial Clash (4, std) [diversión]: Tres esbirros aleatorios de golpe.
- `CATA_564` Air Support (5, std) [diversión]: Mega-Viento Furioso: ataques cuádruples locos.
- `JAIL_806` Hexmarshal (6, std) [diversión]: Hechizo caro aleatorio, sorpresa garantizada.
- `EDR_238` Merithra (6, std) [diversión]: Revive todos tus gigantes muertos.
- `EDR_232` Typhoon (10, std) [diversión]: Mezcla todos los esbirros en mazos al azar.
- `EX1_251` Forked Lightning (1, wild) [diversión]: Clásico de daño a blancos aleatorios.
- `GVG_038` Crackle (2, wild) [diversión]: Daño aleatorio de tres a seis.
- `TRL_352` Likkim (2, wild) [diversión]: Arma que premia vivir sobrecargado.
- `KAR_073` Maelstrom Portal (2, wild) [diversión]: Barrido más esbirro aleatorio de 1.
- `FP1_025` Reincarnate (2, wild) [diversión]: Mata y revive: dispara deathrattles.
- `UNG_956` Spirit Echo (2, wild) [diversión]: Todo tu tablero vuelve a la mano.
- `TRL_059` Bog Slosher (3, wild) [diversión]: Rebota y repite gritos de batalla.
- `LOOT_344` Primal Talismans (3, wild) [diversión]: Cada esbirro deja un tótem aleatorio.
- `GVG_029` Ancestor's Call (4, wild) [diversión]: Ambos jugadores sacan esbirros de mano.
- `CFM_697` Lotus Illusionist (4, wild) [diversión]: Se transforma al azar tras pegar.
- `LOE_016` Rumbling Elemental (4, wild) [diversión]: Cada grito de batalla dispara daño aleatorio.
- `GIL_583` Totem Cruncher (4, wild) [diversión]: Se come tus tótems y crece.
- `DAL_052` Muckmorpher (5, wild) [diversión]: Copia aleatoria de un esbirro del mazo.
- `DAL_726` Scargil (5, wild) [diversión]: Todos tus murlocs cuestan uno.
- `TRL_060` Spirit of the Frog (5, wild) [diversión]: Cadena de hechizos que se roban solos.
- `LOOT_518` Windshear Stormcaller (5, wild) [diversión]: Cuatro tótems básicos invocan a Al'Akir.
- `BOT_099` Eureka! (6, wild) [diversión]: Copia un esbirro aleatorio de mano.
- `ICC_289` Moorabi (6, wild) [diversión]: Cada congelado te da una copia.
- `LOOT_064` Lesser Sapphire Spellstone (7, wild) [diversión]: Copias de esbirros que mejoran sobrecargando.
- `ICC_090` Snowfury Giant (11, wild) [diversión]: Gigante gratis tras sobrecargar mucho.
- `CS3_007` Novice Zapper (1, std) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `CORE_BOT_451` Voltaic Burst (1, std) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `CORE_WC_042` Wailing Vapor (1, std) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `CORE_CS2_053` Far Sight (3, std) [ChatGPT]: Pieza de reducir costes (cotejo ChatGPT).
- `CORE_LOOT_373` Healing Rain (3, std) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `EX1_244` Totemic Might (0, wild) [ChatGPT]: Pieza de tótems (cotejo ChatGPT).
- `GIL_600` Zap! (0, wild) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `CFM_313` Finders Keepers (1, wild) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `DAL_433` Sludge Slurper (1, wild) [ChatGPT]: Pieza de murloc (cotejo ChatGPT).
- `TRL_012` Totemic Smash (1, wild) [ChatGPT]: Pieza de tótems (cotejo ChatGPT).
- `GIL_586` Earthen Might (2, wild) [ChatGPT]: Pieza de caos (cotejo ChatGPT).
- `BOT_093` Elementary Reaction (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `OG_026` Eternal Sentinel (2, wild) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `UNG_202` Fire Plume Harbinger (2, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `ICC_089` Ice Fishing (2, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `CFM_717` Jade Claws (2, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `BRM_011` Lava Shock (2, wild) [ChatGPT]: Pieza de sobrecarga (cotejo ChatGPT).
- `BOT_533` Menacing Nimbus (2, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `DAL_710` Soul of the Murloc (2, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `AT_046` Tuskarr Totemic (2, wild) [ChatGPT]: Pieza de tótems (cotejo ChatGPT).
- `CS2_039` Windfury (2, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `DAL_432` Witch's Brew (2, wild) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `TRL_058` Haunting Visions (3, wild) [ChatGPT]: Pieza de reducir costes (cotejo ChatGPT).
- `UNG_938` Hot Spring Guardian (3, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `BOT_291` Storm Chaser (4, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `UNG_208` Stone Sentinel (5, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `CFM_312` Jade Chieftain (6, wild) [ChatGPT]: Pieza de Jade (cotejo ChatGPT).
- `AT_054` The Mistcaller (6, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `GIL_807` Bogshaper (7, wild) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `UNG_942` Unite the Murlocs (1, wild) [Un'Goro]: Quest: ocho múrlocs, premio Megafin.
- `ICC_058` Brrrloc (2, wild) [Un'Goro]: Múrloc de clase barato que congela.

### Propuestas de la revisión que no entraron

- Spirit of the Frog (`TRL_060`): Cadena por coste exacto; mazo aleatorio la corta y 0/3 muere.
- Reincarnate (`FP1_025`): Ancestral Spirit cubre el nicho con más valor.

### Neutrales que pide la clase

- Entraron: Murloc Warleader, Murloc Tidecaller, Coldlight Seer, Gnawing Greenfin, Murloc Tidehunter, Old Murk-Eye, Murloc Tastyfin, Primalfin Lookout, Blubber Baron.

## Warlock

### Demon — paquete "Dire Demons" (`demon`)

- Iniciador: Flame Imp, Vulgar Homunculus, Dark Possession, Shadowflame Stalker
- Habilitador: Voidcaller, Skull of the Man'ari, Archwitch Willow, Kabal Trafficker
- Recompensa: Demonwrath, Krul the Unshackled, Bloodreaver Gul'dan, Moragg
- Motor: Kabal Trafficker, Shadowflame Stalker, Witchwood Piper
- Cierre: Lord Jaraxxus, Doomguard, Voidlord, Annihilation
- Estado: El más completo: muchos demonios grandes y ahora formas de ponerlos gratis

### Discard — paquete "Discard" (`discard`)

- Iniciador: Soulfire, Ocular Occultist, Disposable Acolytes
- Habilitador: Doomguard, Razidir, Dark Bargain, Story of Lakkari, Destructive Phoenix
- Recompensa: Silverware Golem, Fist of Jaraxxus, Duke of Below, Maloriak
- Motor: Malchezaar's Imp, RAFAAM LADDER!!, Kobold Librarian
- Cierre: Duke of Below, Maloriak, Story of Lakkari
- Estado: Ahora tiene pagos reales al descarte; 12 cartas de clase, curva baja con Soulfire e Imp

### Self-damage — paquete "Blood" (`self-damage`, `lifesteal`, `enrage`)

- Iniciador: Flame Imp, Vulgar Homunculus, Kobold Librarian, Dark Possession, Spirit Bomb
- Habilitador: Hellfire, Felfire Potion, Abyssal Enforcer, Twilight Timehopper, Chittering Tunneler
- Recompensa: Emberroot Destroyer, Floating Watcher, Lesser Amethyst Spellstone, Imp Gang Boss
- Motor: Kobold Librarian, Chittering Tunneler, Whispering Stone
- Cierre: Floating Watcher, Bloodreaver Gul'dan, Drain Soul
- Estado: Ya había muchas piezas de autodaño sin marcar; con los retags y dos payoffs queda armado

### Sacrifice — paquete "Sacrifice" (`sacrifice`, `deathrattle`)

- Iniciador: Sanguine Reveler, Grim Rally, Power Overwhelming
- Habilitador: Shadowflame, Void Terror, Avant-Gardening
- Recompensa: Voidlord, Voidcaller, Whispering Stone, Deathrot Maw, Rin, the First Disciple
- Motor: Avant-Gardening, Cult Master
- Cierre: Moragg, Voidlord, Shadowflame
- Estado: Salidas baratas de sacrificio más deathrattles fuertes; motor de robo depende de neutrales

### Zoo — paquete "Swarm" (`token`, `buff`, `cost-reduction`)

- Iniciador: Disposable Acolytes, Ritual of Summoning, Demonic Assault, Imp-losion
- Habilitador: Summoning Portal, Glinda Crowskin, Imp Gang Boss, Bat Mask
- Recompensa: Entropic Continuity, Grim Rally, Demonbolt, Power Overwhelming
- Motor: Summoning Portal, Glinda Crowskin, Knife Juggler
- Cierre: Story of Lakkari, Bat Mask, Sneaky Devil
- Estado: Mesa ancha con buffs; Portal más Glinda da el combo, faltan 1-drops de clase

### Control — paquete "Destruction" (`aoe`, `removal`)

- Iniciador: Defile, Drain Soul, Shadow Bolt, Conflagrate
- Habilitador: Hellfire, Blasphemy, Eldritch Tentacles, Siphon Soul
- Recompensa: Twisting Nether, DOOM!, Lord Godfrey
- Motor: DOOM!, RAFAAM LADDER!!
- Cierre: Lord Jaraxxus, Gigafin, Asphyxiodon
- Estado: Ya completo desde la primera pasada; base de remoción de la clase

### Quests

**Escape the Underfel** (6 cartas Temporales) arma el subsistema `temporary`, dentro de Swarm: Cursed Catacombs, Bloodpetal Biome (lugar: varias cargas), Spelunker, Tunnel Terror (da dos) y Frantic Forger neutral. **Lakkari Sacrifice** (descartar 6) cae en Discard, que tiene 13 cartas de clase.

### Recuperadas

- `FP1_022` Voidcaller (4, wild): Saca gratis un demonio grande de mano.
- `LOOT_420` Skull of the Man'ari (5, wild): Motor que invoca un demonio por turno.
- `KAR_089` Malchezaar's Imp (2, wild): Convierte cada descarte en robo.
- `CATA_493` Duke of Below (4, std): Crece con cada carta descartada.
- `CATA_494` Maloriak (7, std): Descartar esbirros los pone en mesa.
- `KAR_205` Silverware Golem (3, wild): Descartarlo lo invoca gratis.
- `CATA_499` Disposable Acolytes (2, std): Premia descarte, puente con zoo.
- `AT_022` Fist of Jaraxxus (4, wild): Descartarlo igual pega cuatro.
- `FIR_955` Emberroot Destroyer (3, std): Cada autodaño remueve un esbirro rival.
- `GVG_100` Floating Watcher (5, wild): Crece cada vez que te dañás.
- `CORE_LOOT_013` Vulgar Homunculus (2, std): Iniciador barato de autodaño con taunt.
- `GIL_543` Dark Possession (1, wild): Autodaño barato que descubre demonio.
- `EX1_304` Void Terror (3, wild): Devora vecinos y suma sus stats.
- `TRL_249` Grim Rally (1, wild): Sacrificio que potencia toda la mesa.
- `ICC_903` Sanguine Reveler (1, wild): Salida barata para deathrattles propios.
- `EX1_315` Summoning Portal (4, wild): Abarata todos tus esbirros dos.
- `GIL_618` Glinda Crowskin (6, wild): Eco a esbirros: combo con Portal.
- `DINO_402` Bat Mask (8, std): Llena la mesa de copias, brilla con afijos.
- `TLC_446` Escape the Underfel (1, std): Quest de cartas temporales.
- `UNG_829` Lakkari Sacrifice (1, wild): Quest de descarte: Portal del Vacío.
- `TLC_451` Cursed Catacombs (0, std): Tutor gratis que cuenta como temporal.
- `TLC_449` Bloodpetal Biome (1, std): Lugar que genera esbirros temporales.
- `TLC_450` Spelunker (2, std): Abarata la próxima carta temporal.
- `TLC_469` Tunnel Terror (3, std): Deja dos esbirros temporales.
- `CAP_402` Follow the Evidence (1, std) [diversión]: Imp-formantes al mazo rival, juegan para vos.
- `CAP_404` Harsh Sentence (2, std) [diversión]: Encarece al rival y le planta espías.
- `CAP_400` Kabal Conspirator (2, std) [diversión]: Espías en mazo rival que te ayudan.
- `CAP_406` Kabal Mastermind (5, std) [diversión]: Potencia a todos tus Imp-formantes.
- `EDR_491` Archdruid of Thorns (2, std) [diversión]: Roba los deathrattles de tus muertos.
- `CATA_496` Cursed Chains (2, std) [diversión]: Robo temporal, combina con sacrificios.
- `EDR_482` Rotten Apple (2, std) [diversión]: Curación enorme que luego te castiga.
- `TIME_008` Bygone Doomspeaker (3, std) [diversión]: Ambos descartan al azar, dos veces.
- `JAIL_399` Imp Gang Stooge (3, std) [diversión]: Siembra dos 8/8 en tu mazo.
- `CATA_498` Rafaams' Last Stand (3, std) [diversión]: Daño aleatorio que crece cada turno.
- `BE_728` Zakajz the Corruptor (4, std) [diversión]: Abarata todos tus esbirros, mano y mazo.
- `TIME_030` Divergence (5, std) [diversión]: Parte un esbirro aleatorio en dos.
- `TIME_032` Chronogor (6, std) [diversión]: Le regalás tus cartas baratas al jefe.
- `EDR_494` Hungering Ancient (8, std) [diversión]: Devora esbirros del mazo y crece.
- `OG_114` Forbidden Ritual (0, wild) [diversión]: Todo tu maná en tentáculos.
- `EX1_181` Call of the Void (1, wild) [diversión]: Demonio aleatorio por un maná.
- `LOE_116` Reliquary Seeker (1, wild) [diversión]: Mesa llena lo convierte en 5/5.
- `BOT_913` Demonic Project (2, wild) [diversión]: Ambos transforman esbirros en demonios.
- `DAL_606` EVIL Genius (2, wild) [diversión]: Sacrificio que reparte lacayos.
- `OG_118` Renounce Darkness (2, wild) [diversión]: Cambiás de clase a mitad de partida.
- `ICC_218` Howlfiend (3, wild) [diversión]: Cada golpe descarta al azar.
- `DAL_007` Rafaam's Scheme (3, wild) [diversión]: Imps que crecen cada turno esperado.
- `GIL_515` Ratcatcher (3, wild) [diversión]: Devora un aliado y embiste.
- `UNG_047` Ravenous Pterrordax (3, wild) [diversión]: Sacrificio por doble adaptación.
- `ICC_206` Treachery (3, wild) [diversión]: Regalale un esbirro maldito al jefe.
- `CFM_900` Unlicensed Apothecary (3, wild) [diversión]: 5/5 por tres que te quema.
- `ICC_469` Unwilling Sacrifice (3, wild) [diversión]: Muere uno tuyo y uno rival aleatorio.
- `UNG_832` Bloodbloom (4, wild) [diversión]: Hechizo pagado con vida.
- `TRL_252` High Priestess Jeklik (4, wild) [diversión]: Descartarla duplica la carta.
- `UNG_830` Cruel Dinomancer (5, wild) [diversión]: Revive un esbirro descartado aleatorio.
- `DAL_173` Darkest Hour (6, wild) [diversión]: Cambia tu mesa por esbirros del mazo.
- `BOT_433` Dr. Morrigan (6, wild) [diversión]: Al morir trae un esbirro del mazo.
- `BOT_521` Ectomancy (6, wild) [diversión]: Duplica todos tus demonios.
- `TRL_247` Soulwarden (6, wild) [diversión]: Recupera tres descartes aleatorios.
- `AT_023` Void Crusher (6, wild) [diversión]: Destrucción aleatoria con cada poder.
- `AT_027` Wilfred Fizzlebang (6, wild) [diversión]: Life Tap roba cartas gratis.
- `DAL_607` Fel Lord Betrug (8, wild) [diversión]: Cada esbirro robado se clona con embestida.
- `TRL_253` Hir'eek, the Bat (8, wild) [diversión]: Llena la mesa de murciélagos.
- `DAL_561` Jumbo Imp (10, wild) [diversión]: Gigante demoníaco que abaratan tus muertes.
- `CORE_YOD_026` Fiendish Servant (1, std) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `CORE_EX1_302` Mortal Coil (1, std) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `CORE_WON_096` Dark Peddler (2, std) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `OG_241` Possessed Villager (1, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `BOT_263` Soul Infusion (1, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `GIL_608` Witchwood Imp (1, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `OG_109` Darkshire Librarian (2, wild) [ChatGPT]: Pieza de descarte (cotejo ChatGPT).
- `TRL_251` Spirit of the Bat (2, wild) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `BOT_443` Void Analyst (2, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `AT_026` Wrathguard (2, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `OG_113` Darkshire Councilman (3, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `BOT_224` Doubling Imp (3, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `GIL_508` Duskbat (3, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `GIL_191` Fiendish Circle (3, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `DAL_605` Impferno (3, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `BOT_226` Nethersoul Buster (3, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `EX1_317` Sense Demons (3, wild) [ChatGPT]: Pieza de robo (cotejo ChatGPT).
- `GIL_693` Blood Witch (4, wild) [ChatGPT]: Pieza de autodaño (cotejo ChatGPT).
- `CFM_610` Crystalweaver (4, wild) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `LOOT_018` Hooked Reaver (4, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `EX1_313` Pit Lord (4, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `CFM_699` Seadevil Stinger (4, wild) [ChatGPT]: Pieza de murloc (cotejo ChatGPT).
- `GIL_565` Deathweb Spider (5, wild) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `LOOT_306` Possessed Lackey (5, wild) [ChatGPT]: Pieza de estertores (cotejo ChatGPT).
- `DAL_185` Aranasi Broodmother (6, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `TRL_257` Blood Troll Sapper (7, wild) [ChatGPT]: Pieza de sacrifice (cotejo ChatGPT).
- `EX1_185` Siegebreaker (7, wild) [ChatGPT]: Pieza de demon (cotejo ChatGPT).

### Propuestas de la revisión que no entraron

- Plot Twist (`DAL_602`): Solo recicla la mano sin ganar cartas; sin payoff de descarte ni combo en el pool, aporta casi nada.

### Neutrales que pide la clase

- Entraron: Sneaky Devil, Mad Summoner, Witchwood Piper, Crystallizer, Bittertide Hydra, Cult Master, Backroom Bouncer, Gemstone Hoarder.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Imprisoned Vilefiend.

## Warrior

### Armor — paquete "Armor" (`armor`)

- Iniciador: Shield Block, Bash, Tol'vir Vanguard, Armorsmith
- Habilitador: Fortify, Show of Force, Latorvian Armorer, Hookfist-3000
- Recompensa: Bladed Gauntlet, Barricade Basher, Shield Slam, Reckless Flurry, Shellnado, Forge of Origination, Heavy Metal!
- Motor: Animator of Iron, Shield Block, Hookfist-3000
- Cierre: Setesh, Geosculptor Yip, Tortolla, Windpeak Wyrm
- Estado: Completo y el más denso; la armadura ahora también roba y escala.

### Enrage/self-damage — paquete "Everybody Hurts" (`self-damage`, `enrage`)

- Iniciador: Inner Rage, Ominous Nightmares, Whirlwind, Warpath
- Habilitador: Axe of the Forefathers, Blood Razor, Death's Bite, Afflicted Devastator, Stonecarver
- Recompensa: Frothing Berserker, Armorsmith, Bloodhoof Brave, Redband Wasp, Security Rover, Rotface, Execute
- Motor: Battle Rage, Warpath
- Cierre: Grommash Hellscream, Nablya, the Watcher, King Mosh
- Estado: Completo; con Grim Patron y Gurubashi neutrales gana más cuerpos.

### Weapon — paquete "Weapons" (`weapon`)

- Iniciador: Fiery War Axe, Cataclysmic War Axe, Bladed Gauntlet
- Habilitador: Archaedas, Malkorok
- Recompensa: Hookfist-3000, Hand Cannon, Fool's Bane, Gorehowl, Axe of the Forefathers
- Motor: Hookfist-3000, Archaedas, Woecleaver
- Cierre: Arcanite Reaper (no está en el pool), Woecleaver, Scourgelord Garrosh, Gorehowl
- Estado: Completo en armas; faltan payoffs baratos de arma (neutrales piratas).

### Pirate (Cannoneers) — paquete "Pirates" (`pirate`)

- Iniciador: Cannonmaster, Hook n' Heave
- Habilitador: Land Ho!, Captain Crowley
- Recompensa: Hand Cannon, Captain Crowley, Hookfist-3000, Southsea Captain
- Motor: Land Ho!, Hookfist-3000, Hook n' Heave
- Cierre: Nellie, the Great Thresher, Captain Crowley
- Estado: Justo: 7 de clase; se apoya en neutrales piratas para llegar a 8+.

### Rush — paquete "Charge!" (`rush`, `charge`)

- Iniciador: Town Crier, Redband Wasp, Scorching Ravager
- Habilitador: Spirit of the Rhino, Dr. Boom, Mad Genius
- Recompensa: Darius Crowley, The Great Dracorex, Nablya, the Watcher
- Motor: Town Crier, Akali, the Rhino
- Cierre: Lo'Gosh, Blood Fighter, The Boomship, Akali, the Rhino, Grommash Hellscream
- Estado: Viable con neutrales rush (Mother Duck, Titanic Thrasher); curva media hueca.

### Taunt control — paquete "Taunt" (`taunt`)

- Iniciador: I Know a Guy, Tol'vir Vanguard, Forge of Origination
- Habilitador: Detonation Juggernaut
- Recompensa: Detonation Juggernaut, Bloodhoof Brave, Security Rover
- Motor: Forge of Origination, Security Rover, Obsidian Destroyer
- Cierre: Setesh, Tortolla, Chainbreaker Hogger, Ysondre, Rampaging Hound
- Estado: Completo; los taunts mech hacen puente con Dr. Boom.

### Quests

**Fire Plume's Heart** (jugar 7 esbirros con Provocar) cae en Taunt: 10 provocar de clase (entra Alley Armorsmith) más muchos neutrales. Ya estaba **Enter the Lost City**.

### Recuperadas

- `EX1_607` Inner Rage (0, wild): Habilitador de daño propio a cero maná.
- `EDR_570` Ominous Nightmares (1, std): Daña todo o premia a un dañado.
- `GIL_654` Warpath (2, wild): Whirlwind repetible con Eco, multiplica disparadores.
- `EX1_402` Armorsmith (2, wild): Puente entre daño propio y armadura.
- `EX1_392` Battle Rage (2, wild): Motor de robo del mazo dañado.
- `TLC_623` Stonecarver (2, std): Crece dañados cada turno, barato.
- `CORE_OG_218` Bloodhoof Brave (4, std): Taunt que pega fuerte estando dañado.
- `GIL_155` Redband Wasp (2, wild): Puente barato entre rush y enrage.
- `BOT_218` Security Rover (6, wild): Fábrica de taunts mech al recibir daño.
- `CORE_WW_329` Detonation Juggernaut (4, std): Payoff de taunts en mano, mech.
- `CORE_LOOT_044` Bladed Gauntlet (2, std): Convierte armadura acumulada en remoción.
- `DINO_400` Barricade Basher (3, std): Crece y ataca con cada armadura.
- `CORE_NX2_028` Hookfist-3000 (3, std): Pirata que roba y da armadura.
- `CAP_107` Cannonmaster (1, std): Pirata de uno que suma cañonero.
- `CAP_103` Hand Cannon (3, std): Payoff de cañoneros en cada ataque.
- `GIL_580` Town Crier (1, wild): Busca rush del mazo, uno maná.
- `TRL_327` Spirit of the Rhino (1, wild): Rush inmune: combo con Dracorex, Nablya.
- `TRL_329` Akali, the Rhino (8, wild): Cierre que encadena rush gigantes.
- `UNG_934` Fire Plume's Heart (1, wild): Quest de provocar: Sulfuras.
- `CFM_756` Alley Armorsmith (5, wild): Provocar que convierte daño en armadura.
- `EDR_456` Darkrider (1, std) [diversión]: Descubre dragón con Don Oscuro.
- `CAP_101` Follow the Fuse (1, std) [diversión]: Mecha aleatoria que salta entre piratas.
- `CORE_REV_990` Sanguine Depths (1, std) [diversión]: Taskmaster repetible desde una locación.
- `EDR_531` Siphoning Growth (1, std) [diversión]: Sacrifica aliado por ocho de armadura.
- `CORE_DRG_024` Sky Raider (1, std) [diversión]: Pirata barato que trae otro.
- `BE_558` Stone Gauntlet (1, std) [diversión]: Convierte tu vida en armadura, raro.
- `BE_042` Anvil of Reshaping (2, std) [diversión]: Se paga con armadura, no maná.
- `CAP_104` Blastpowder Engineer (2, std) [diversión]: Payoff de piratas y cañoneros.
- `BE_740` Chisel (2, std) [diversión]: Ensambla un provocar potenciado.
- `EDR_454` Clutch of Corruption (2, std) [diversión]: Huevo que copia un dragón.
- `JAIL_455` Disguised Watchman (2, std) [diversión]: Se juega en cualquier lado, daña.
- `CATA_582` Searing Fissure (2, std) [diversión]: Whirlwind con ataque de héroe.
- `TIME_873` Unleash the Crocolisks (2, std) [diversión]: Diez de armadura, bestias al rival.
- `CORE_BT_781` Bulwark of Azzinoth (3, std) [diversión]: Arma que absorbe todo el daño.
- `JAIL_029` Rioter (3, std) [diversión]: Premia sobrevivir al daño.
- `EDR_455` Succumb to Madness (3, std) [diversión]: Revive un dragón muerto.
- `TLC_622` City Defenses (4, std) [diversión]: Muros que crecen al ser golpeados.
- `TIME_034` Stadium Announcer (4, std) [diversión]: Ambos equipan arma aleatoria.
- `JAIL_421` Warptooth (4, std) [diversión]: Se invoca solo con daño propio.
- `CATA_586` Destructive Blaze (5, std) [diversión]: Se multiplica al sobrevivir daño.
- `TIME_871` Heir of Hereafter (5, std) [diversión]: Crece por cada esbirro dañado.
- `CATA_610` Lo'Gosh's Last Stand (5, std) [diversión]: Estertor que trampea esbirro de mano.
- `TIME_870` Gladiatorial Combat (6, std) [diversión]: Coliseo: tu esbirro contra un tigre.
- `CATA_591` Commander Geddon (7, std) [diversión]: Cambia tu robo por descubrir.
- `DINO_433` Guard Duty (7, std) [diversión]: Tres provocar aleatorios de golpe.
- `BE_560` Brassknuckle Brawler (8, std) [diversión]: Diez-diez con carga por armadura.
- `TIME_872` Undefeated Champion (8, std) [diversión]: Trece-trece y tablero rival absurdo.
- `ICC_238` Animated Berserker (1, wild) [diversión]: Daña cada esbirro que juegas.
- `GVG_050` Bouncing Blade (2, wild) [diversión]: Rebota hasta que algo muere.
- `NEW1_036` Commanding Shout (2, wild) [diversión]: Nadie muere: combo con daño propio.
- `ICC_091` Dead Man's Hand (2, wild) [diversión]: Copia tu mano dentro del mazo.
- `TRL_362` Dragon Roar (2, wild) [diversión]: Dos dragones aleatorios a mano.
- `UNG_922` Explore Un'Goro (2, wild) [diversión]: Todo tu mazo se vuelve descubrir.
- `CFM_716` Sleep with the Fishes (2, wild) [diversión]: Remata a todos los dañados.
- `OG_276` Blood Warriors (3, wild) [diversión]: Copia a mano tus dañados.
- `DAL_060` Clockwork Goblin (3, wild) [diversión]: Bomba escondida en el mazo rival.
- `TRL_360` Overlord's Whip (3, wild) [diversión]: Arma que daña tus esbirros.
- `KAR_026` Protect the King! (3, wild) [diversión]: Peones por cada esbirro rival.
- `ICC_408` Val'kyr Soulclaimer (3, wild) [diversión]: Escupe ghouls al recibir daño.
- `BRM_016` Axe Flinger (4, wild) [diversión]: Cada golpe recibido pega al héroe.
- `UNG_927` Sudden Genesis (4, wild) [diversión]: Copia todos tus esbirros dañados.
- `TRL_328` War Master Voone (4, wild) [diversión]: Duplica los dragones de tu mano.
- `DAL_063` Wrenchcalibur (4, wild) [diversión]: Arma que siembra bombas.
- `BOT_104` Dyn-o-matic (5, wild) [diversión]: Cinco de daño aleatorio salvo mechs.
- `BOT_406` Supercollider (5, wild) [diversión]: Obliga a esbirros a pegarse.
- `OG_033` Tentacles for Arms (5, wild) [diversión]: Arma que vuelve a tu mano.
- `LOOT_370` Gather Your Party (6, wild) [diversión]: Recluta un esbirro del mazo.
- `AT_130` Sea Reaver (6, wild) [diversión]: Al robarlo daña a tus esbirros.
- `LOOT_285` Unidentified Shield (6, wild) [diversión]: Escudo con bonus aleatorio.
- `GIL_152` Blackhowl Gunspire (7, wild) [diversión]: Torreta que dispara al recibir daño.
- `DAL_064` Blastmaster Boom (7, wild) [diversión]: Bots por cada bomba sembrada.
- `LOOT_203` Lesser Mithril Spellstone (7, wild) [diversión]: Gólem que crece con armas.
- `DAL_070` The Boom Reaver (10, wild) [diversión]: Copia un esbirro del mazo.
- `CORE_OG_149` Ravaging Ghoul (3, std) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `OG_314` Blood To Ichor (1, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `TRL_321` Devastate (1, wild) [ChatGPT]: Pieza de enfurecer (cotejo ChatGPT).
- `BOT_059` Eternium Rover (1, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `DAL_769` Improve Morale (1, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `OG_312` N'Zoth's First Mate (1, wild) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `EX1_409` Upgrade! (1, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `GVG_051` Warbot (1, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `AT_071` Alexstrasza's Champion (2, wild) [ChatGPT]: Pieza de carga (cotejo ChatGPT).
- `AT_068` Bolster (2, wild) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `EX1_603` Cruel Taskmaster (2, wild) [ChatGPT]: Pieza de enfurecer (cotejo ChatGPT).
- `LOOT_367` Drywhisker Armorer (2, wild) [ChatGPT]: Pieza de armadura (cotejo ChatGPT).
- `ICC_281` Forge of Souls (2, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `CS2_104` Rampage (2, wild) [ChatGPT]: Pieza de enfurecer (cotejo ChatGPT).
- `BRM_015` Revenge (2, wild) [ChatGPT]: Pieza de autodaño (cotejo ChatGPT).
- `BOT_067` Rocket Boots (2, wild) [ChatGPT]: Pieza de embestida (cotejo ChatGPT).
- `DAL_062` Sweeping Strikes (2, wild) [ChatGPT]: Pieza de hechizos (cotejo ChatGPT).
- `DAL_759` Vicious Scraphound (2, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `OG_315` Bloodsail Cultist (3, wild) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `CFM_755` Grimestreet Pawnbroker (3, wild) [ChatGPT]: Pieza de armas (cotejo ChatGPT).
- `CFM_754` Grimy Gadgeteer (3, wild) [ChatGPT]: Pieza de caos (cotejo ChatGPT).
- `TRL_326` Smolderthorn Lancer (3, wild) [ChatGPT]: Pieza de enfurecer (cotejo ChatGPT).
- `GIL_803` Militia Commander (4, wild) [ChatGPT]: Pieza de embestida (cotejo ChatGPT).
- `GVG_055` Screwjank Clunker (4, wild) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `ICC_450` Death Revenant (5, wild) [ChatGPT]: Pieza de enfurecer (cotejo ChatGPT).
- `TRL_323` Emberscale Drake (5, wild) [ChatGPT]: Pieza de dragon (cotejo ChatGPT).
- `GVG_053` Shieldmaiden (5, wild) [ChatGPT]: Pieza de armadura (cotejo ChatGPT).
- `DAL_059` Dimensional Ripper (10, wild) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).

### Neutrales que pide la clase

- Entraron: Gurubashi Berserker, Amani Berserker, Injured Tol'vir, Bloodsail Raider, Dread Corsair, Ship's Cannon, Annoy-o-Tron.
- Quedaron afuera (el arquetipo funciona sin ellas; candidatas para una tercera pasada): Southsea Deckhand.

## Neutrales std

- **Murloc** → Paladin Murloc, Shaman Murloc. Antes solo Rockskipper; ahora un paquete múrloc neutral completo
- **Mech** → Hunter Mech, Paladin Mech, Warrior Mech. Cinco mechs neutrales; Gorillabot necesita otro mech
- **Buff / Token / Divine Shield** → Paladin Divine Shield/Buff/Silver Hand, Druid Token, Hunter Token, Warlock Zoo, Priest Buff. Auras y señores para tableros anchos; escudos que valen afijos
- **Spell spam / Spell damage / Miracle** → Mage Spell spam/Spell damage, Priest Spell combo, Rogue Miracle, Druid Choose One. Gana daño de hechizo y motor de robo por hechizo
- **Deathrattle / Discard** → Hunter Deathrattle, Rogue Deathrattle, Warlock Discard/Sacrifice. Estertores baratos que alimentan payoffs de clase; Gemstone puentea descarte
- **Enrage / Self-damage / Weapon / Rush** → Warrior Enrage/Weapon/Rush, Warlock Self-damage, Rogue Weapon, Priest Heal. Tol'vir se autodaña: activa enrage, curas de Priest y Warlock
- **Elemental / Beast / Dragon (re-etiquetadas)** → Mage Elemental, Hunter Beast, Druid Big, Priest Dragon, Warlock Demon. Tribus ya bien cubiertas; solo se reordenaron tags tribales al frente

### Recuperadas

- `CORE_EX1_509` Murloc Tidecaller (1): Crece con cada múrloc invocado.
- `CORE_EX1_507` Murloc Warleader (3): Señor múrloc, +2 de ataque.
- `CORE_EX1_103` Coldlight Seer (3): Engorda a todos tus múrlocs.
- `CORE_EX1_506` Murloc Tidehunter (2): Dos múrlocs por dos maná.
- `CATA_180` War'loc (2): Próximo múrloc cuesta vida, no maná.
- `CORE_CFM_344` Finja, the Flying Star (5): Saca múrlocs del mazo al matar.
- `CORE_GVG_085` Annoy-o-Tron (2): Mech con escudo, recibe afijos.
- `CORE_LOE_039` Gorillabot A-3 (3): Descubre mechs, motor tribal.
- `BE_151` Vaultkeeper (5): Mech que potencia vecinos dos veces.
- `CORE_CS2_222` Stormwind Champion (7): Cierre clásico para tableros anchos.
- `CORE_CS2_122` Raid Leader (3): Aura de ataque para fichas.
- `CORE_EX1_162` Dire Wolf Alpha (2): Bestia barata con aura posicional.
- `JAIL_998` Defias Smuggler (3): Da ataque y Embestida a aliado.
- `TIME_100` Hourglass Attendant (4): Escudo y mejora toda tu mano.
- `CATA_EVENT_401` Tunneling Geomancer (3): Daño de hechizo +1 barato.
- `EDR_254` Animated Moonwell (3): Crece con cada hechizo lanzado.
- `CORE_EX1_096` Loot Hoarder (2): Estertor que roba, pieza base.
- `TLC_465` Stranglevine (3): Contagia su Estertor y afijos.
- `CATA_897` Gemstone Hoarder (3): Descarta y luego recupera más barata.
- `CORE_ULD_271` Injured Tol'vir (2): Se autodaña: activa sinergias de daño.
- `TLC_101` Undercover Cultist (3): +3 ataque herido, con Reencarnar.
- `CORE_NEW1_018` Bloodsail Raider (2): Escala con el ataque del arma.
- `CORE_NEW1_022` Dread Corsair (4): Provocar casi gratis con arma.
- `CORE_UNG_809` Fire Fly (1): Uno que trae otro elemental.
- `TLC_EVENT_400` Storm the Gates (1): Misión corta de bestias o no-muertos.
- `TLC_987` Questing Assistant (2): Remoción barata si jugaste una quest.
- `JAIL_986` Frantic Forger (2): Hechizo temporal para Underfel.
- `EDR_999` Gnawing Greenfin (1): Múrloc de uno que trae otro.
- `DINO_419` Herbivore Assistant (3): Potencia y da embestida a bestias.
- `YOG_514` Chaotic Tendril (1) [diversión]: Lanza un hechizo aleatorio.
- `EDR_849` Dreambound Raptor (1) [diversión]: Efecto adicional aleatorio a cada esbirro.
- `TIME_058` Paltry Flutterwing (1) [diversión]: Deja un dos aleatorio dormido.
- `TLC_603` Platysaur (1) [diversión]: Roba y descarta al morir.
- `CATA_210` Twilight Egg (1) [diversión]: Huevo cuyo dragón crece cada turno.
- `BE_207` Unstable Prototype (1) [diversión]: Reencarna y potencia la mano dos veces.
- `CORE_EX1_059` Crazed Alchemist (2) [diversión]: Intercambia ataque y vida.
- `TLC_255` Crystal Tender (2) [diversión]: Iguala tu maná al del jefe.
- `EDR_530` Daydreaming Pixie (2) [diversión]: Hechizo de Naturaleza aleatorio cada turno.
- `CORE_EX1_100` Lorewalker Cho (2) [diversión]: Copia hechizos entre ambos jugadores.
- `CORE_EX1_082` Mad Bomber (2) [diversión]: Tres de daño a cualquiera.
- `CORE_REV_308` Maze Guide (2) [diversión]: Invoca un dos aleatorio.
- `BE_997` Proto-Pandaren (2) [diversión]: Hechizos aleatorios para ambos.
- `JAIL_502` Alarm-o-Matic (3) [diversión]: Se intercambia con la mano rival.
- `EDR_780` Bloodthistle Illusionist (3) [diversión]: Duplicado; uno es ilusión secreta.
- `TLC_888` Cloud Serpent (3) [diversión]: Copia un elemental o dragón.
- `TLC_252` Dissolving Ooze (3) [diversión]: Devora un aliado y escupe huesos.
- `TLC_253` Petrified Ogre (3) [diversión]: Ogro que crece hasta despertar al azar.
- `DINO_410` The Egg of Khelos (3) [diversión]: Rompe el huevo: 20/20.
- `TIME_063` Timelord Nozdormu (3) [diversión]: Ocho-ocho por tres, dormido.
- `JAIL_101` Violet Punisher (3) [diversión]: Roba los efectos adicionales rivales.
- `EDR_873` Envoy of the Glade (4) [diversión]: Vuelve druidas tus neutrales al azar.
- `END_036` Morchie (4) [diversión]: Rebobinar se queda ambos resultados.
- `TLC_247` Primal Sabretooth (4) [diversión]: Copia lo que mata.
- `BE_327` Tome Translator (4) [diversión]: Grito misterioso que se descifra.
- `BE_996` Frontline Ironborn (5) [diversión]: Crece y gana efectos aleatorios.
- `CATA_206` Twisted Monstrosity (5) [diversión]: Cambia de efectos al azar en mano.
- `TIME_055` Unknown Voyager (5) [diversión]: Se transforma en un siete aleatorio.
- `JAIL_887` Zuramat's Prison (5) [diversión]: Libera a Zuramat descartando.
- `BE_999` Power Tiger (6) [diversión]: Ataca al azar cada turno.
- `EDR_844` Naralex, Herald of the Flights (7) [diversión]: Primer dragón del turno a uno.
- `TIME_EVENT_301` Disciple of Demise (8) [diversión]: Destrucción aleatoria por cada dragón.
- `EDR_888` Malorne the Waywatcher (8) [diversión]: Descubre un Dios Salvaje legendario.
- `JAIL_852` Togwaggle, Smuggler King (8) [diversión]: Mezcla tu mano con la rival.
- `CATA_616` Gronn Giant (9) [diversión]: Se abarata con la última jugada.
- `CORE_CFM_670` Mayor Noggenfogger (9) [diversión]: Todos los objetivos son aleatorios.
- `EDR_000` Ysera, Emerald Aspect (9) [diversión]: Quince de maná máximo para todos.
- `BE_017` N'Zoth, Dream's End (15) [diversión]: Dios Antiguo de estertores.
- `CORE_ULD_191` Beaming Sidekick (1) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `CORE_ULD_723` Murmy (1) [ChatGPT]: Pieza de murloc (cotejo ChatGPT).
- `TLC_831` Pterrordax Egg (3) [ChatGPT]: Pieza de estertores (cotejo ChatGPT).
- `TLC_429` Steamfin Thief (4) [Un'Goro]: Afinidad: tres múrlocs de una carta.
- `TLC_251` Primalfin Challenger (3) [Un'Goro]: Duplica la próxima Afinidad múrloc.

## Neutrales wild

- **Mech (Hunter, Paladin, Warrior)** → Hunter Mech, Paladin Mech, Warrior Mech. Reductores de coste; se suman a Kaboom Bot, Microtech, SN1P-SN4P, Replicating Menace, Zilliax, Dr. Boom
- **Murloc (Paladin, Shaman)** → Paladin Murloc, Shaman Murloc. Iniciador barato, motor de robo y payoff; con Sir Finley
- **Divine Shield (Paladin)** → Paladin Divine Shield, Paladin Buff. Payoff de escudos y puentes; con Argent Commander, Sunwalker, Giggling Inventor
- **Enrage / self-damage (Warrior)** → Warrior Enrage/self-damage, Warlock Self-damage. Con Unstable Ghoul, Hogger Doom of Elwynn e Imp Master re-etiquetados como habilitadores
- **Spell spam / Miracle (Mage, Rogue, Priest)** → Mage Spell spam, Mage Spell damage, Rogue Miracle, Priest Spell combo, Priest Buff. Payoffs de hechizos; Azure Drake y Malygos ahora marcan spell-damage
- **Sacrifice / Deathrattle (Warlock, Hunter, Rogue)** → Warlock Sacrifice, Warlock Zoo, Hunter Deathrattle, Rogue Deathrattle. Huevo para sacrificar o buffear, robo por muertes
- **Token / Zoo (Druid, Hunter, Warlock)** → Druid Token, Hunter Token, Warlock Zoo, Paladin Silver Hand. Carpet potencia los esbirros de 1 coste
- **Jade (Druid, Shaman, Rogue)** → Druid Jade. Con las jades de clase el arquetipo queda completo
- **Secret (Hunter, Mage, Paladin)** → Hunter Secret, Mage Secret. Única neutral de secretos útil en PvE
- **Bounce / Battlecry / Evolve (Rogue, Shaman)** → Rogue Bounce, Shaman Battlecry, Shaman Evolve. Brann, Cable Rat y Shifter Zerus re-etiquetados
- **Elemental (Mage)** → Mage Elemental, Shaman. Ragnaros y Baron Geddon ahora encabezan con elemental
- **Totem / end-of-turn (Shaman)** → Shaman Totem, Priest, C'Thun. Drakkari duplica Imp Master, Vargoth, Ragnaros, tótems

### Recuperadas

- `EX1_044` Questing Adventurer (3): Crece con cada carta jugada, payoff Miracle.
- `BRM_019` Grim Patron (5): Se multiplica con daño propio, motor Warrior.
- `DAL_773` Magic Carpet (3): Convierte esbirros de 1 en Rush.
- `GVG_006` Mechwarper (4): Abarata toda la mano de mecas.
- `BOT_907` Galvanizer (2): Mecas más baratos desde turno dos.
- `ICC_912` Corpsetaker (4): Copia palabras clave del mazo armado.
- `KAR_711` Arcane Giant (12): Gigante gratis tras muchos hechizos.
- `DAL_774` Exotic Mountseller (7): Cada hechizo invoca una bestia.
- `LOE_053` Djinni of Zephyrs (5): Duplica tus hechizos de buff.
- `FP1_007` Nerubian Egg (2): Blanco ideal para buffs y sacrificio.
- `EX1_595` Cult Master (4): Robo por cada esbirro propio muerto.
- `ICC_901` Drakkari Enchanter (3): Duplica efectos de final de turno.
- `CFM_715` Jade Spirit (4): Golem jade extra para Druid.
- `CFM_902` Aya Blackpaw (6): Dos golems jade en un cuerpo.
- `EX1_590` Blood Knight (3): Payoff de escudos divinos propios.
- `TRL_520` Murloc Tastyfin (4): Recarga dos murlocs del mazo.
- `UNG_089` Gentle Megasaur (4): Adapta a todos tus murlocs.
- `UNG_073` Rockpool Hunter (2): Murloc barato que buffea murlocs.
- `EX1_399` Gurubashi Berserker (5): Escala con cada golpe recibido.
- `EX1_049` Youthful Brewmaster (2): Reutiliza gritos de batalla, motor Bounce.
- `CFM_668` Doppelgangster (5): Tres cuerpos que evolucionar juntos.
- `FP1_004` Mad Scientist (2): Pone un secreto gratis del mazo.
- `UNG_816` Servant of Kalimos (5): Encadena elementales y descubre más.
- `ICC_913` Tainted Zealot (2): Daño de hechizo con escudo divino.
- `OG_281` Beckoner of Evil (2): Seguidor barato que agranda C'Thun.
- `BOT_445` Mecharoo (1): Mech de uno con dos cuerpos.
- `EX1_057` Ancient Brewmaster (4) [diversión]: Rebota tus gritos de batalla.
- `LOE_110` Ancient Shade (4) [diversión]: 7/4 barato con maldición propia.
- `TRL_517` Arena Fanatic (4) [diversión]: Engorda toda la mano.
- `TRL_525` Arena Treasure Chest (4) [diversión]: Cofre para sacrificar y robar.
- `AT_108` Armored Warhorse (4) [diversión]: Justa al azar por Carga.
- `CFM_658` Backroom Bouncer (4) [diversión]: Crece con cada muerte aliada.
- `OG_322` Blackwater Pirate (4) [diversión]: Armas baratísimas.
- `AT_121` Crowd Favorite (4) [diversión]: Crece con cada grito.
- `LOE_107` Eerie Statue (4) [diversión]: 7/7 que solo pelea solo.
- `GVG_107` Enhance-o Mechano (4) [diversión]: Palabras clave al azar al tablero.
- `BOT_532` Explodinator (4) [diversión]: Bombas goblin que explotan.
- `OG_174` Faceless Shambler (4) [diversión]: Copia las stats de tu mejor bicho.
- `CFM_808` Genzo, the Shark (4) [diversión]: Ambos rellenan la mano.
- `AT_122` Gormok the Impaler (4) [diversión]: Premia el tablero lleno.
- `ICC_026` Grim Necromancer (4) [diversión]: Esqueletos para el enjambre.
- `BOT_555` Harbinger Celestia (4) [diversión]: Se vuelve lo que juega el rival.
- `DAL_058` Hecklebot (4) [diversión]: El rival invoca de su mazo.
- `BRM_026` Hungry Dragon (4) [diversión]: Dragón grande, regalito al azar.
- `TRL_533` Ice Cream Peddler (4) [diversión]: Congelar da ocho de armadura.
- `GVG_094` Jeeves (4) [diversión]: Mano siempre llena.
- `CFM_619` Kabal Chemist (4) [diversión]: Poción aleatoria de cualquier clase.
- `CFM_063` Kooky Chemist (4) [diversión]: Intercambia ataque y vida.
- `GIL_125` Mad Hatter (4) [diversión]: Sombreros repartidos al azar.
- `AT_085` Maiden of the Lake (4) [diversión]: Poder de héroe a uno.
- `ICC_812` Meat Wagon (4) [diversión]: Saca bichos del mazo.
- `GVG_078` Mechanical Yeti (4) [diversión]: Repuestos aleatorios para ambos.
- `ICC_031` Night Howler (4) [diversión]: Se enfurece con cada golpe.
- `EX1_062` Old Murk-Eye (4) [diversión]: Jefe múrloc con Carga.
- `BOT_296` Omega Defender (4) [diversión]: A diez maná pega diez.
- `ICC_018` Phantom Freebooter (4) [diversión]: Copia las stats del arma.
- `BOT_267` Piloted Reaper (4) [diversión]: Suelta un bicho barato al azar.
- `DAL_582` Portal Keeper (4) [diversión]: Portales que invocan demonios.
- `ICC_025` Rattling Rascal (4) [diversión]: Esqueleto gigante, regalo envenenado.
- `GIL_581` Sandbinder (4) [diversión]: Busca elementales del mazo.
- `LOOT_136` Sneaky Devil (4) [diversión]: Diablillo oculto que potencia.
- `GIL_528` Swift Messenger (4) [diversión]: Intercambia stats en la mano.
- `TRL_015` Ticket Scalper (4) [diversión]: Sobrematar roba dos.
- `ICC_099` Ticking Abomination (4) [diversión]: Bomba propia para combos.
- `UNG_070` Tol'vir Stoneshaper (4) [diversión]: Premio elemental de cadena.
- `LOE_047` Tomb Spider (4) [diversión]: Descubre una bestia.
- `OG_272` Twilight Summoner (4) [diversión]: Uno por uno que trae 5/5.
- `LOOT_130` Arcane Tyrant (5) [diversión]: Gratis tras un hechizo grande.
- `TRL_521` Arena Patron (5) [diversión]: Se clona al sobrematar.
- `KAR_037` Avian Watcher (5) [diversión]: Premia tener secretos.
- `DAL_548` Azerite Elemental (5) [diversión]: Daño de hechizo que crece.
- `UNG_087` Bittertide Hydra (5) [diversión]: 8/8 que duele usar.
- `GVG_119` Blingtron 3000 (5) [diversión]: Armas al azar para todos.
- `CFM_669` Burgly Bully (5) [diversión]: Monedas por cada hechizo rival.
- `NEW1_024` Captain Greenskin (5) [diversión]: Capitán que mejora tu arma.
- `GIL_646` Clockwork Automaton (5) [diversión]: Duplica el poder de héroe.
- `ICC_257` Corpse Raiser (5) [diversión]: Da resurrección a un aliado.
- `OG_102` Darkspeaker (5) [diversión]: Intercambio de stats loco.
- `TRL_526` Dragonmaw Scorcher (5) [diversión]: Barrido chico con dragón.
- `FP1_015` Feugen (5) [diversión]: Mitad de Thaddius, combo memorable.
- `FP1_014` Stalagg (5) [diversión]: Mitad de Thaddius, combo memorable.
- `CS2_226` Frostwolf Warlord (5) [diversión]: Crece con el tablero.
- `UNG_079` Frozen Crusher (5) [diversión]: 8/8 por cinco que se congela.
- `LOOT_150` Furbolg Mossbinder (5) [diversión]: Transforma un aliado en 6/6.
- `LOOT_131` Green Jelly (5) [diversión]: Fábrica de mocos con provocar.
- `BOT_280` Holomancer (5) [diversión]: Copia los bichos rivales.
- `GVG_106` Junkbot (5) [diversión]: Crece cuando mueren mecas.
- `AT_119` Kvaldir Raider (5) [diversión]: Crece con el poder de héroe.
- `EX1_116` Leeroy Jenkins (5) [diversión]: Leeroy: icónico, puro flavor.
- `BOT_544` Loose Specimen (5) [diversión]: Daño al azar a los tuyos.
- `GVG_090` Madder Bomber (5) [diversión]: Seis de daño al azar.
- `KAR_702` Menagerie Magician (5) [diversión]: Premia tribus mezcladas.
- `GVG_111` Mimiron's Head (5) [diversión]: Arma el robot gigante V-07.
- `AT_090` Mukla's Champion (5) [diversión]: Buffea con el poder.
- `AT_127` Nexus-Champion Saraad (5) [diversión]: Hechizos aleatorios por poder.
- `AT_113` Recruiter (5) [diversión]: Escuderos con el poder.
- `DAL_749` Recurring Villain (5) [diversión]: Revive si lo buffeás.
- `CFM_060` Red Mana Wyrm (5) [diversión]: Crece con cada hechizo.
- `BOT_511` Seaforium Bomber (5) [diversión]: Bomba escondida en mazo rival.
- `ICC_019` Skelemancer (5) [diversión]: 8/8 si muere en turno rival.
- `LOE_086` Summoning Stone (5) [diversión]: Cada hechizo invoca al azar.
- `DAL_539` Sunreaver Warmage (5) [diversión]: Premia guardar hechizos grandes.
- `ICC_098` Tomb Lurker (5) [diversión]: Recupera estertores muertos.
- `OG_290` Ancient Harbinger (6) [diversión]: Trae gigantes de diez.
- `UNG_847` Blazecaller (6) [diversión]: Cinco de daño en cadena.
- `AT_124` Bolf Ramshield (6) [diversión]: Recibe el daño de tu héroe.
- `ICC_027` Bone Drake (6) [diversión]: Deja un dragón al azar.
- `KAR_033` Book Wyrm (6) [diversión]: Dragón que destruye.
- `OG_161` Corrupted Seer (6) [diversión]: Barrido que perdona múrlocs.
- `BOT_448` Damaged Stegotron (6) [diversión]: Llega dañado para enfurecer.
- `DAL_566` Eccentric Scribe (6) [diversión]: Cuatro pergaminos vengativos.
- `ICC_096` Furnacefire Colossus (6) [diversión]: Se come tus armas.
- `GVG_117` Gazlowe (6) [diversión]: Mecas al azar por hechizos baratos.
- `AT_118` Grand Crusader (6) [diversión]: Carta de paladín al azar.
- `AT_099` Kodorider (6) [diversión]: Kodos con el poder.
- `DAL_751` Mad Summoner (6) [diversión]: Llena ambos tableros de diablillos.
- `BOT_066` Mechanical Whelp (6) [diversión]: Dos por dos que trae 7/7.
- `BOT_107` Missile Launcher (6) [diversión]: Misiles a todos cada turno.
- `AT_088` Mogor's Champion (6) [diversión]: Ataca al enemigo equivocado.
- `TRL_564` Mojomaster Zihi (6) [diversión]: Pone a todos en cinco maná.
- `OG_122` Mukla, Tyrant of the Vale (6) [diversión]: Bananas para buffear.
- `ICC_900` Necrotic Geist (6) [diversión]: Ghouls por cada muerte.
- `DAL_565` Portal Overfiend (6) [diversión]: Portales que invocan demonios.
- `OG_271` Scaled Nightmare (6) [diversión]: Duplica su ataque cada turno.
- `AT_098` Sideshow Spelleater (6) [diversión]: Roba el poder del jefe.
- `BOT_102` Spark Drill (6) [diversión]: Chispas con embestida.
- `AT_128` The Skeleton Knight (6) [diversión]: Justa para volver a la mano.
- `GVG_115` Toshley (6) [diversión]: Repuestos aleatorios dos veces.
- `DAL_538` Unseen Saboteur (6) [diversión]: El rival lanza hechizo al azar.
- `LOE_089` Wobbling Runts (6) [diversión]: Tres runts al morir.
- `CFM_806` Wrathion (6) [diversión]: Roba hasta no-dragón.
- `EX1_188` Barrens Stablehand (7) [diversión]: Bestia al azar.
- `DAL_554` Chef Nomi (7) [diversión]: Mazo vacío: seis 6/6.
- `GIL_578` Countess Ashmore (7) [diversión]: Roba tres palabras clave.
- `TRL_569` Crowd Roaster (7) [diversión]: Siete de daño con dragón.
- `CFM_685` Don Han'Cho (7) [diversión]: +5/+5 a un bicho en mano.
- `EX1_190` High Inquisitor Whitemane (7) [diversión]: Revive lo muerto este turno.
- `TRL_528` Linecracker (7) [diversión]: Duplica ataque al sobrematar.
- `LOOT_184` Silver Vanguard (7) [diversión]: Recluta un ocho de coste.
- `AT_070` Skycap'n Kragg (7) [diversión]: Capitán pirata con carga.
- `BOT_552` Star Aligner (7) [diversión]: Tres bichos de siete vida.
- `GVG_118` Troggzor the Earthinator (7) [diversión]: Trogs por hechizos rivales.
- `OG_131` Twin Emperor Vek'lor (7) [diversión]: Emperadores gemelos de C'Thun.
- `DAL_550` Underbelly Ooze (7) [diversión]: Se clona al sobrevivir.
- `GIL_117` Worgen Abomination (7) [diversión]: Remata a los dañados.
- `EX1_187` Arcane Devourer (8) [diversión]: Crece con cada hechizo.
- `DAL_736` Archivist Elysiana (8) [diversión]: Reemplaza tu mazo entero.
- `DAL_592` Batterhead (8) [diversión]: Encadena ataques al matar.
- `GIL_119` Cauldron Elemental (8) [diversión]: Potencia a los elementales.
- `OG_255` Doomcaller (8) [diversión]: Engorda a C'Thun.
- `GVG_113` Foe Reaper 4000 (8) [diversión]: Golpe que parte vecinos.
- `NEW1_038` Gruul (8) [diversión]: Crece cada turno.
- `DAL_560` Heroic Innkeeper (8) [diversión]: Crece con el tablero.
- `DAL_752` Jepetto Joybuzz (8) [diversión]: Dos bichos a uno de coste.
- `LOOT_541` King Togwaggle (8) [diversión]: Intercambia mazos con el jefe.
- `LOOT_357` Marin the Fox (8) [diversión]: Cofre con botín legendario.
- `KAR_097` Medivh, the Guardian (8) [diversión]: Bastón que invoca al azar.
- `LOE_038` Naga Sea Witch (8) [diversión]: Todas tus cartas cuestan cinco.
- `UNG_907` Ozruk (8) [diversión]: Muro elemental enorme.
- `GIL_616` Splitting Festeroot (8) [diversión]: Se divide al morir.
- `OG_173` Blood of The Ancient One (9) [diversión]: Dos se funden en Ancient One.
- `LOOT_540` Dragonhatcher (9) [diversión]: Recluta dragones cada turno.
- `AT_125` Icehowl (9) [diversión]: Carga que solo limpia bichos.
- `BRM_027` Majordomo Executus (9) [diversión]: Te convierte en Ragnaros.
- `LOOT_521` Master Oakheart (9) [diversión]: Recluta tres de golpe.
- `GVG_116` Mekgineer Thermaplugg (9) [diversión]: Gnomos por cada muerte rival.
- `DAL_553` Big Bad Archmage (10) [diversión]: Seis de coste al azar.
- `OG_317` Deathwing, Dragonlord (10) [diversión]: Suelta todos tus dragones.
- `AT_120` Frost Giant (10) [diversión]: Gigante del poder de héroe.
- `TRL_541` Hakkar, the Soulflayer (10) [diversión]: Sangre corrupta que se multiplica.
- `EX1_009` Angry Chicken (1) [diversión]: Pollo 1/1 que pega 6 herido.
- `BRM_022` Dragon Egg (1) [diversión]: Huevo que escupe dragoncitos al dañarse.
- `BOT_447` Crystallizer (1) [diversión]: Te pegás para ganar armadura.
- `TRL_516` Gurubashi Offering (1) [diversión]: Ofrenda rara: ocho de armadura.
- `LOOT_218` Feral Gibberer (1) [diversión]: Se copia infinitamente al pegar cara.
- `EX1_001` Lightwarden (1) [diversión]: Crece con cada curación del tablero.
- `EX1_080` Secretkeeper (1) [diversión]: Crece con cada secreto jugado.
- `GIL_816` Swamp Dragon Egg (1) [diversión]: Dragón al azar al morir.
- `CFM_095` Weasel Tunneler (1) [diversión]: Comadreja que se mete en mazo rival.
- `EX1_508` Grimscale Oracle (1) [diversión]: Señor múrloc barato para enjambres.
- `DAL_077` Toxfin (1) [diversión]: Múrloc venenoso, combo con cargas.
- `GVG_082` Clockwork Gnome (1) [diversión]: Repuesto aleatorio al morir.
- `EX1_393` Amani Berserker (2) [diversión]: Clásico de enfurecer para guerrero.
- `EX1_412` Raging Worgen (3) [diversión]: Viento furioso herido, combo de meme.
- `GIL_815` Baleful Banker (2) [diversión]: Baraja copia de tu mejor esbirro.
- `FP1_003` Echoing Ooze (2) [diversión]: Se clona con sus buffs incluidos.
- `TRL_523` Firetree Witchdoctor (2) [diversión]: Descubre hechizo con dragón en mano.
- `AT_080` Garrison Commander (2) [diversión]: Poder de héroe dos veces por turno.
- `CFM_321` Grimestreet Informant (2) [diversión]: Descubre cartas de otras clases.
- `CFM_649` Kabal Courier (3) [diversión]: Descubre cartas de otras clases.
- `LOE_029` Jeweled Scarab (2) [diversión]: Descubrimiento barato de coste 3.
- `EX1_055` Mana Addict (2) [diversión]: Explota con cadenas de hechizos.
- `EX1_557` Nat Pagle (2) [diversión]: Moneda al aire por carta extra.
- `EX1_076` Pint-Sized Summoner (2) [diversión]: Abarata el primer esbirro cada turno.
- `UNG_937` Primalfin Lookout (2) [diversión]: Descubre múrlocs para el enjambre.
- `GVG_108` Recombobulator (2) [diversión]: Transforma un esbirro al azar.
- `TRL_503` Scarab Egg (2) [diversión]: Huevo que suelta tres escarabajos.
- `TRL_057` Serpent Ward (2) [diversión]: Tótem que quema la cara.
- `TRL_507` Sharkfin Fan (2) [diversión]: Piratas por cada ataque del héroe.
- `GVG_075` Ship's Cannon (2) [diversión]: Cañonazo aleatorio por cada pirata.
- `TRL_570` Soup Vendor (2) [diversión]: Roba cartas con curaciones grandes.
- `GIL_529` Spellshifter (2) [diversión]: Intercambia ataque y vida en mano.
- `TRL_312` Spellzerker (2) [diversión]: Daño de hechizo +2 herido.
- `EX1_006` Alarm-o-Bot (3) [diversión]: Trampolín aleatorio para bichos gigantes.
- `CFM_807` Auctionmaster Beardo (3) [diversión]: Hechizos recargan el poder de héroe.
- `BOT_559` Augmented Elekk (3) [diversión]: Duplica todo lo que barajás.
- `TRL_509` Banana Buffoon (3) [diversión]: Bananas para engordar esbirros.
- `GIL_561` Blackwald Pixie (3) [diversión]: Recarga el poder de héroe.
- `CFM_064` Blubber Baron (3) [diversión]: Engorda en mano con gritos.
- `UNG_113` Bright-Eyed Scout (3) [diversión]: Roba y fija coste 5, ruleta.
- `EX1_102` Demolisher (3) [diversión]: Dos de daño aleatorio cada turno.
- `TRL_527` Drakkari Trickster (3) [diversión]: Robás una carta del mazo rival.
- `AT_131` Eydis Darkbane (3) [diversión]: Cada hechizo sobre ella dispara daño.
- `AT_129` Fjola Lightbane (3) [diversión]: Escudo divino con cada hechizo.
- `GVG_092` Gnomish Experimenter (3) [diversión]: Roba y quizás convierte en pollo.
- `ICC_700` Happy Ghoul (3) [diversión]: Gratis si te curaste este turno.
- `GVG_104` Hobgoblin (3) [diversión]: Convierte esbirros 1 ataque en 3/3.
- `CS2_181` Injured Blademaster (3) [diversión]: Herido a propósito, combo con curas.
- `LOOT_347` Kobold Apprentice (3) [diversión]: Daño repartido al azar.
- `TRL_530` Masked Contender (3) [diversión]: Lanza un secreto gratis del mazo.
- `KAR_044` Moroes (3) [diversión]: Fábrica sigilosa de mayordomos.
- `TRL_546` Ornery Tortoise (3) [diversión]: Cuerpo grande a cambio de vida.
- `GIL_212` Ravencaller (3) [diversión]: Dos esbirros aleatorios de coste 1.
- `LOOT_389` Rummaging Kobold (3) [diversión]: Recupera tu mejor arma rota.
- `CFM_341` Sergeant Sally (3) [diversión]: Buffeala y explota en limpieza.
- `ICC_702` Shallow Gravedigger (3) [diversión]: Último aliento aleatorio a la mano.
- `LOOT_394` Shrieking Shroom (3) [diversión]: Esbirro aleatorio cada turno.
- `OG_256` Spawn of N'Zoth (3) [diversión]: Buff de tablero al morir.
- `UNG_843` The Voraxx (3) [diversión]: Duplica tus buffs en plantas.
- `EX1_083` Tinkmaster Overspark (3) [diversión]: Ardilla o diablosaurio, pura ruleta.
- `UNG_075` Vicious Fledgling (3) [diversión]: Se adapta cada vez que pega cara.
- `KAR_712` Violet Illusionist (3) [diversión]: Héroe inmune para pegar con armas.
- `LOOT_529` Void Ripper (3) [diversión]: Invierte ataque y vida de todos.
- `GIL_614` Voodoo Doll (3) [diversión]: Muñeca maldita que mata al morir.
- `GIL_819` Witch's Cauldron (3) [diversión]: Hechizos de chamán aleatorios por muerte.
- `EX1_008` Argent Squire (1) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `GVG_013` Cogmaster (1) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `BOT_079` Faithful Lumi (1) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `BOT_031` Goblin Bomb (1) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `DAL_544` Potion Vendor (1) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `KAR_029` Runic Egg (1) [ChatGPT]: Pieza de estertores (cotejo ChatGPT).
- `BOT_020` Skaterbot (1) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `LOOT_117` Wax Elemental (1) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `CS2_142` Kobold Geomancer (2) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `GIL_513` Lost Spirit (2) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `DAL_748` Mana Reservoir (2) [ChatGPT]: Pieza de elemental (cotejo ChatGPT).
- `ICC_851` Prince Keleseth (2) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `BOT_538` Spark Engine (2) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `DAL_089` Spellbook Binder (2) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `GIL_143` Vicious Scalehide (2) [ChatGPT]: Pieza de beast (cotejo ChatGPT).
- `BRM_033` Blackwing Technician (3) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `BOT_021` Bronze Gatekeeper (3) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `AT_083` Dragonhawk Rider (3) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `UNG_076` Eggnapper (3) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `AT_115` Fencing Coach (3) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `tt_004` Flesheating Ghoul (3) [ChatGPT]: Pieza de sacrifice (cotejo ChatGPT).
- `GVG_084` Flying Machine (3) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `LOOT_388` Fungal Enchanter (3) [ChatGPT]: Pieza de curación (cotejo ChatGPT).
- `EX1_556` Harvest Golem (3) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `ICC_852` Prince Taldaram (3) [ChatGPT]: Pieza de caos (cotejo ChatGPT).
- `GVG_102` Tinkertown Technician (3) [ChatGPT]: Pieza de potenciar (cotejo ChatGPT).
- `KAR_095` Zoobot (3) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `EX1_584` Ancient Mage (4) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `BRM_020` Dragonkin Sorcerer (4) [ChatGPT]: Pieza de dragon (cotejo ChatGPT).
- `LOOT_118` Ebon Dragonsmith (4) [ChatGPT]: Pieza de dragon (cotejo ChatGPT).
- `AT_093` Frigid Snobold (4) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `OG_249` Infested Tauren (4) [ChatGPT]: Pieza de fichas (cotejo ChatGPT).
- `CFM_651` Naga Corsair (4) [ChatGPT]: Pieza de pirate (cotejo ChatGPT).
- `ICC_853` Prince Valanar (4) [ChatGPT]: Pieza de provocar (cotejo ChatGPT).
- `AT_091` Tournament Medic (4) [ChatGPT]: Pieza de poder de héroe (cotejo ChatGPT).
- `AT_017` Twilight Guardian (4) [ChatGPT]: Pieza de dragon (cotejo ChatGPT).
- `FP1_016` Wailing Soul (4) [ChatGPT]: Pieza de combo (cotejo ChatGPT).
- `GIL_584` Witchwood Piper (4) [ChatGPT]: Pieza de demon (cotejo ChatGPT).
- `AT_096` Clockwork Knight (5) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `BOT_050` Rusty Recycler (5) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `BOT_563` Wargear (5) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `OG_138` Nerubian Prophet (6) [ChatGPT]: Pieza de undead (cotejo ChatGPT).
- `DAL_088` Safeguard (6) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `ICC_856` Spellweaver (6) [ChatGPT]: Pieza de daño de hechizo (cotejo ChatGPT).
- `BRM_029` Rend Blackhand (7) [ChatGPT]: Pieza de gritos de batalla (cotejo ChatGPT).
- `TRL_513` Mosh'Ogg Enforcer (8) [ChatGPT]: Pieza de escudo divino (cotejo ChatGPT).
- `GVG_121` Clockwork Giant (12) [ChatGPT]: Pieza de mech (cotejo ChatGPT).
- `LOEA10_3` Murloc Tinyfin (0) [Un'Goro]: Múrloc de 0: cuenta para Unite the Murlocs.

### Propuestas de la revisión (neutrales)

Entraron las 12 (todas son Wild): Questing Adventurer, Grim Patron, Magic Carpet, Mechwarper, Corpsetaker, Arcane Giant, Exotic Mountseller, Djinni of Zephyrs, Nerubian Egg, Cult Master, Galvanizer y Drakkari Enchanter.

## Barrida de diversión: notas por archivo

- **druid**: Sumé efectos aleatorios (esbirros/hechizos al azar, Alternate Reality, Commissary Crook), cambiadores de reglas (Loh, Krona, Astral Communion, Floop, Gloop Sprayer) y build-arounds de token/Treant y bombas (Ammunae, Hadronox, Mulchmuncher, Ash Worm). Afuera: vanilla, buffs simples, Druid of the X, Claw/Bite/Gnash, Moonfire, Starfire y rampa condicionada floja. Sin removals: ningún pick actual es relleno claro.
- **hunter**: Sumé muchas bestias y estertores aleatorios (Infest, Ball of Spiders, Bowman, Oozeling), cambiadores de compañero (Tame Pet, Roam Free), secretos caóticos (Misdirection, Wandering Monster, Pressure Plate), motores de uno-coste y build-arounds (Rhok'delar, Maluk, Gahz'rilla, Knuckles). Afuera: Arcane Shot, Hunter's Mark, Flare, armas sin swing, vanilla (Carrion Grub, Rallier) y dragones sin sinergia. Sin removals.
- **mage**: Sumé el paquete Leyline completo (escala y es caótico), transformaciones y esbirros aleatorios (Anomalize, Bootleg Alchemist, Vex Crow, Shifting Scroll), secretos raros que copian o roban al jefe (Frozen Clone, Mana Bind, Duplicate, Effigy, Faceless Enigma) y payoffs de hechizos grandes. Quedaron afuera los quemas y congelados baratos superados (Shooting Star, Icicle, Cone of Cold, Frost Nova, Scorch), vanillas con condición (Steam Surger, Cryomancer, Bonfire) y tech antihumano (Counterspell, Spellbender, Doomed Apprentice). No propongo sacar picks: los flojos son puentes de arquetipo.
- **neutral-std**: Sumé caos simétrico y que cambia reglas (Mayor Noggenfogger, Togwaggle, Lorewalker Cho, Alarm-o-Matic, Envoy of the Glade, Ysera Emerald Aspect), sinergias con afijos (Dreambound Raptor, Violet Punisher, Frontline Ironborn, Twisted Monstrosity) y build-arounds (Egg of Khelos, Naralex, Gronn Giant). Tempo-only: saco Slumbering Sprite y Curious Explorer (solo stats); Dangerous Variant pasa a chaos y Activated Golem a sacrifice/resurrect por su Reencarnar perpetuo. Afuera quedaron vainillas (Boulderfist, Sandmaw, Ultragigasaur, Sleepy Dragon), tech anti-humano (Dirty Rat, Black Knight, Steamcleaner) y condiciones imposibles en una run (Captured Archmage, Elise, Vyranoth, City Chief Esho).
- **neutral-wild high**: Sumé build-arounds raros (Thaddius, Chef Nomi, Naga Sea Witch, Togwaggle, Elysiana, Blood of the Ancient One), cartas caóticas (Summoning Stone, Madder Bomber, Mad Summoner, Big Bad Archmage, Medivh, Hakkar) y soportes de paquete por tag (inspirar, portales, mecas, dragones, estertores). Quedaron afuera los vainilla y keyword-only (Yeti, War Golem, Ultrasaur, Bog Creeper), techs inútiles contra la IA (Loatheb, Harrison, comesecretos, silencios) y condiciones imposibles con botín (Genn, Baku, Mecha'thun). Solo saco Sunwalker de los picks 4+.
- **neutral-wild low**: Sumé build-arounds raros (Hobgoblin, Sergeant Sally, The Voraxx, Augmented Elekk, Echoing Ooze), mucho caos (Tinkmaster, Void Ripper, Alarm-o-Bot, Recombobulator, generadores aleatorios), piezas de enfurecer/autodaño y de poder de héroe. Quedaron afuera vanillas y stat-sticks pasados (Wisp, Raptor, Magma Rager, Spider Tank), tech anti-humano (Ooze, Owl-likes, Saboteur, Dragonslayer), cartas que regalan recursos a la IA (Millhouse, Coldlight, Deathlord, Nat Darkfisher) y los príncipes con condición de mazo incontrolable. Mindbreaker sale: tech simétrica sin paquete.
- **paladin**: Sumé reglas raras (Sandfury Aura, Fins Beyond Time, Thekal, Kangor, Gelbin of Tomorrow), efectos aleatorios para el paquete Chaos (Inspiring Maul, Violet Treasuregill, Desperate Measures, Unidentified Maul, Silvermoon Portal) y payoffs de reclutas y escudos. Quedaron afuera buffs chicos superados (Blessing of Might, Divine Strength, Seal of Champions, Humility), secretos de efecto mínimo y curas sin gracia (Flash of Light, Seal of Light, Benevolent Djinn). No propongo sacar picks: Minibot y Righteous Protector fueron puentes pedidos en la segunda pasada.
- **priest**: Sumé reglas raras (Confuse, Topsy Turvy, Divine Augur, Lady in White, Temporus, Story of Amara), curación que daña (Ruby Sanctum, Auchenai Phantasm), copias de cartas del jefe (Benedictus, Talanji, Glimmerroot, Seance) y azar (Forbidden Shaping, Shadow Essence, Voidbulb). Afuera por relleno o power creep: curas sueltas (Flash Heal, Radiance, Binding Heal), buffs de vida (Talonpriest, Temple Enforcer, PW: Tentacles), silencios y cuerpos vanilla; Azalina queda afuera porque reescribe el mazo al inicio.
- **rogue**: Sumé larvas con poderes de otras clases, cartas que copian o transforman cartas del jefe (Shapeshifter, Mimicry, Gallywix, Lilian Voss), motores de rejugar o barajar (Pogo-Hopper, Daring Escape, Tak Nozwhisker, Necrium Vial) y apuestas (Myra's Unstable Element). Afuera por power creep o relleno: vanillas con Sigilo o Venenoso, Shiv, Sinister Strike, Defias Ringleader y buffs de arma chicos; Aya y Hooktail quedan afuera porque regalan monedas al jefe o cambian quién empieza.
- **shaman**: Sumé caos de Chamán clásico y moderno (Forked Lightning, Crackle, Ancestor's Call, Eureka!, Typhoon, Desperate Bribe, Stormrook), rebotes de gritos (Bog Slosher, Spirit Echo) y build-arounds raros (Scargil, Windshear Stormcaller, Snowfury Giant, Likkim). Quedaron afuera vainillas y efectos chicos superados: Dust Devil, Stormforged Axe, Rockbiter, Frost Shock, Zap!, Jade (sin paquete), Totemic Might, curas sueltas y robos planos.
- **warlock**: Sumé el paquete de Imp-formantes (espías en el mazo del jefe), sacrificios locos (Treachery, Darkest Hour, Ratcatcher, Pterrordax), caos de descarte (Bygone Doomspeaker, Soulwarden, Cruel Dinomancer, Howlfiend) y reglas rotas (Renounce Darkness, Bloodbloom, Wilfred, Zakajz, Fel Lord Betrug). Afuera: vainillas (Voidwalker, Fearsome Doomguard, Dread Infernal), molino contra la IA, rituales de C'Thun sin payoff y efectos chiquitos superados.
- **warrior**: Sumé piezas de Everybody Hurts con reglas raras (Disguised Watchman, Commanding Shout, Bouncing Blade, Warptooth, Sudden Genesis), un mini paquete de bombas (Clockwork Goblin, Wrenchcalibur, Blastmaster Boom) y caos con drawback divertido (Undefeated Champion, Gladiatorial Combat, Explore Un'Goro, Stadium Announcer). Quedaron afuera stats vainilla (Kor'kron Elite, Fierce Monkey, Public Defender), efectos chiquitos superados (Cruel Taskmaster, Iron Hide, Heroic Strike, Upgrade!) y condiciones muertas (Scrappy Defender, Omega Devastator, Ancient Shieldbearer). Saco solo Arcanite Reaper (arma vainilla). Geosculptor Yip merece chaos pero ya tiene 4 tags (no lo retagueé).

## Sacadas del pool

- `EDR_469` Slumbering Sprite (neutral-std, entró en la pasada 1): relleno: 3/3 dormido sin texto propio, solo stats.
- `TLC_244` Curious Explorer (neutral-std, entró en la pasada 1): relleno: 3/5 cuyo estertor ayuda al rival, nada que construir.
- `EX1_032` Sunwalker (neutral-wild, entró en la pasada 1): power creep: solo Provocar y Escudo divino por seis, sin efecto.
- `ICC_902` Mindbreaker (neutral-wild, entró en la pasada 1): relleno: tech simétrica, apaga también tu poder; ningún paquete le sirve.
- `CS2_146` Southsea Deckhand (neutral-wild, entró en la pasada 2): power creep: 2/1 con carga condicional, cualquier pirata actual rinde más.
- `BRM_004` Twilight Whelp (priest, entró en la pasada 2): power creep: 2/1 o 2/3 por uno, sin efecto propio.
- `DAL_714` Underbelly Fence (rogue, entró en la pasada 2): power creep: 2/3 por dos con condición, sin nada interesante.
- `CS2_112` Arcanite Reaper (warrior, entró en la pasada 1): relleno: arma 5/2 sin texto, superada por Gorehowl y otras armas del pool.

## Coherencias revisadas

- **C'Thun** (Wild, ya estaba): entran Beckoner of Evil y Cult Sorcerer (Mage), junto a Disciple of C'Thun y Blade of C'Thun que ya estaban. Twin Emperor Vek'lor, Twilight Darkmender y Ancient Shieldbearer siguen afuera: piden C'Thun de 10 de ataque. Del C'Thun nuevo (habilidades) entran Dark Deacon y ya estaba Gargantuan Slitherer; C'Thun, Eye of the Empire sigue afuera. No hay paquete propio de C'Thun (ninguna clase tiene 6 cartas de C'Thun): sus piezas caen en otros paquetes por sus otros tags y en la elección suelta. Por eso Twilight Elder, que propuso la revisión de neutrales, queda afuera: sin paquete no se ofrecería nunca y sola no hace nada.
- **Shudderwock**: entran Grumble, Murmuring Elemental, Gallagio Goon y Electra; tres picks viejos ganan `battlecry` para que haya qué repetir.
- **Necromechanic** (Hunter): entran Feign Death, Play Dead y Fireworks Tech, y los mechs con Deathrattle (Mechacycle, Mecharoo).
- **Jade**: Druid tiene 3 cartas Jade; entran Jade Spirit y Aya Blackpaw neutrales y Jade va dentro de Mana Growth.
- **Murlocs**: el pool neutral tenía solo Rockskipper y Sir Finley; entran Tidecaller, Warleader, Coldlight Seer, Tidehunter, War'loc, Finja, Gnawing Greenfin, Rockpool Hunter, Murloc Tastyfin y Gentle Megasaur.
- **Neutrales sin ofrecer**: el muestreo de neutrales de cada paquete ahora prefiere las que menos paquetes tienen, y se suma el paquete de apoyo Greed (robo, descubrir, generar). Así casi toda neutral curada aparece en algún paquete (ver pendientes).
- **Propuestas de los agentes que no entraron**: Black Market Auctioneer (Prepare a 9 de coste, no sabemos cómo lo abarata el motor); Twilight Elder (sin paquete de C'Thun); Cursed Disciple, Rumbletusk Shaker, Frost Elemental y Spiteful Smith (relleno pasado por el power creep); Subject 9 (es de Hunter). Mend se queda aunque la barrida proponía sacarla: es de 2024 y roba.

## Pendientes para revisar

- Subject 9 (`BOT_573`) figura en `neutral.tsv` pero en el juego es de Hunter: revisar la clasificación en `card_candidates.py`. Queda afuera mientras tanto.
- Paquetes chicos (menos de 15 cartas): druid-destruction (12), paladin-destruction (12). Se sacan con reposición, así que funcionan, pero repiten más.
- Paquetes grandes (más de 90 cartas): hunter-beast-training (123), hunter-chaos (94), mage-arcane (113), mage-greed (122), warlock-swarm (96). Diluyen las piezas clave; si molesta, se puede partir el arquetipo (por ejemplo Wee Beasts / Big Beasts).
- Neutrales curadas que ningún paquete toma (nunca se ofrecen): 2: Doomcaller, Nerubian Prophet.
- 67 cartas de clase solo caen en Unique y en la elección suelta (sus tags no coinciden con ningún arquetipo de su clase). Se ofrecen igual, pero menos.
- Los tags de las agregadas por el cotejo con ChatGPT salen de un etiquetado automático por texto y raza: conviene una pasada a mano.
- Las variantes `loot-v1.bot-round1*.json` no se regeneraron (las usa la sesión de instalación).
