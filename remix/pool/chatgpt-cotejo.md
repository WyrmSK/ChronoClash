# Cotejo con las decisiones de ChatGPT

Entrada: `decisiones-chatgpt.csv` (1.737 cartas que estaban afuera antes de la segunda pasada, con prioridad AGREGAR, CONDICIONAL o MANTENER_FUERA). Se cotejó contra el pool después de la segunda pasada (arquetipos y barrida de diversión). Criterio para resolver: el del usuario ([CURATION.md](CURATION.md#segunda-pasada-potencial-combinatorio)); juice es diversión, las quests entran siempre, y afuera queda lo pasado por el power creep, el relleno y lo que contra la IA no hace nada. Las justificaciones de ChatGPT son a menudo genéricas, así que se juzgó por la carta.

## Resumen

| | cartas |
|---|---|
| Acuerdo: AGREGAR y ya estaba adentro | 235 |
| Acuerdo: MANTENER_FUERA y sigue afuera | 795 |
| Agregadas por el cotejo (AGREGAR o CONDICIONAL que estaban afuera) | 294 |
| CONDICIONAL que ya estaban adentro (quedan) | 32 |
| Desacuerdo: AGREGAR o CONDICIONAL que quedan afuera | 25 |
| Desacuerdo: MANTENER_FUERA que están adentro | 356 |

Acuerdos totales: 1356 de 1737. Las agregadas llevan `"pass": 2, "source": "chatgpt"` en `picks/<clase>.json`; sus tags salen de un etiquetado automático por texto y raza (revisable).

Casi todos los MANTENER_FUERA que están adentro son de la barrida de diversión o de los arquetipos: ChatGPT miró el pool con un criterio de rendimiento y de paquetes prioritarios, y el usuario pidió priorizar lo divertido y lo de build-around. Se mantiene la decisión propia salvo que la carta sea relleno o esté pasada.

## Desacuerdos: AGREGAR o CONDICIONAL que quedan afuera

| id | carta | clase | ChatGPT | decisión | por qué |
|---|---|---|---|---|---|
| `AT_042` | Druid of the Saber | DRUID | AGREGAR | afuera | power creep: 2/1 con carga o 3/2 con sigilo |
| `CS2_008` | Moonfire | DRUID | AGREGAR | afuera | power creep: 1 de daño, cualquier remoción actual rinde más |
| `TRL_243` | Pounce | DRUID | AGREGAR | afuera | relleno: +2 de ataque al héroe sin más |
| `TRL_223` | Spirit of the Raptor | DRUID | AGREGAR | afuera | relleno: depende de que el héroe ataque y mate |
| `CORE_DS1_185` | Arcane Shot | HUNTER | AGREGAR | afuera | power creep: 2 de daño por uno, superado |
| `GIL_607t` | Hunting Mastiff | HUNTER | AGREGAR | afuera | relleno: 2/1 con Eco y embestida, sin texto propio |
| `AT_058` | King's Elekk | HUNTER | AGREGAR | afuera | relleno: justa que casi nunca roba algo útil |
| `GIL_826` | Baku the Mooneater | NEUTRAL | CONDICIONAL | afuera | Start of Game: no está claro cómo lo resuelve una run |
| `FP1_009` | Deathlord | NEUTRAL | CONDICIONAL | afuera | le regala al jefe un esbirro de su mazo |
| `CORE_CFM_790` | Dirty Rat | NEUTRAL | CONDICIONAL | afuera | tech: contra la IA le saca un esbirro gratis al jefe |
| `GIL_692` | Genn Greymane | NEUTRAL | CONDICIONAL | afuera | Start of Game: no está claro cómo lo resuelve una run |
| `OG_152` | Grotesque Dragonhawk | NEUTRAL | AGREGAR | afuera | relleno: 5/5 con viento furioso por siete |
| `UNG_840` | Hemet, Jungle Hunter | NEUTRAL | CONDICIONAL | afuera | destruye media run de cartas del mazo |
| `FP1_030` | Loatheb | NEUTRAL | CONDICIONAL | afuera | tech: encarece hechizos del jefe un turno, poco efecto |
| `CFM_120` | Mistress of Mixtures | NEUTRAL | CONDICIONAL | afuera | relleno: cura simétrica de 4 |
| `FP1_017` | Nerub'ar Weblord | NEUTRAL | CONDICIONAL | afuera | tax simétrico que castiga a los gritos de batalla propios |
| `BE_014` | Spawn of C'Thun | NEUTRAL | CONDICIONAL | afuera | pide C'Thun, Eye of the Empire, que no está en el pool |
| `BOT_573` | Subject 9 | NEUTRAL | AGREGAR | afuera | en el juego es de Hunter: no puede ir como neutral |
| `CS2_169` | Young Dragonhawk | NEUTRAL | AGREGAR | afuera | relleno: 1/1 con viento furioso |
| `ICC_212` | Acolyte of Agony | PRIEST | AGREGAR | afuera | relleno: 3/3 con robo de vida, sin efecto |
| `OG_070` | Bladed Cultist | ROGUE | AGREGAR | afuera | power creep: 1/2 que pasa a 2/3, sin gracia |
| `HERO_03` | Valeera Sanguinar | ROGUE | CONDICIONAL | afuera | es el héroe base, no una carta de botín |
| `GIL_678` | Ghost Light Angler | SHAMAN | AGREGAR | afuera | relleno: 2/2 con Eco, sin texto propio |
| `DAL_602` | Plot Twist | WARLOCK | AGREGAR | afuera | no gana cartas y ninguna pieza del pool la premia |
| `GVG_018` | Queen of Pain | WARLOCK | AGREGAR | afuera | relleno: 1/4 con robo de vida |

## Agregadas por el cotejo

- **Druid** (26): Acornbearer, Astral Tiger, Biology Project, Blessing of the Ancients, Crystal Power, Dendrologist, Dreamway Guardians, Druid of the Scythe, Druid of the Swarm, Earthen Scales, Feral Rage, Ferocious Howl, Force of Nature, Greedy Sprite, Grizzled Guardian, Grove Tender, Landscaping, Lesser Jasper Spellstone, Lunar Visions, Mark of Y'Shaarj, Mark of the Lotus, Predatory Instincts, Shellshifter, Tending Tauren, Volcanic Lumberer, Waveshaping.
- **Hunter** (11): Bestial Wrath, Bloodscalp Strategist, Bomb Toss, Candleshot, Eaglehorn Bow, Houndmaster, Hunter's Mark, Infested Wolf, Metaltooth Leaper, On the Hunt, Stitched Tracker.
- **Mage** (34): Arcane Artificer, Arcane Blast, Arcanosaur, Blast Wave, Bonfire Elemental, Book of Specters, Breath of Sindragosa, Celestial Emissary, Counterspell, Curio Collector, Daring Fire-Eater, Fallen Hero, Freezing Potion, Frost Nova, Ice Barrier, Ice Walker, Icicle, Inkmaster Solia (C), Jan'alai, the Dragonhawk, Kabal Crystal Runner, Kirin Tor Mage, Leyline Manipulator, Magic Trick, Manic Soulcaster, Medivh's Valet, Messenger Raven, Molten Reflection, Pyromaniac, Research Project, Shooting Star, Simulacrum, Snowchugger, Steam Surger, Tome of Intellect.
- **Neutral** (50): Ancient Mage, Argent Squire, Beaming Sidekick, Blackwing Technician, Bronze Gatekeeper, Clockwork Giant, Clockwork Knight, Cogmaster, Dragonhawk Rider, Dragonkin Sorcerer, Ebon Dragonsmith, Eggnapper, Faithful Lumi, Fencing Coach, Flesheating Ghoul, Flying Machine, Frigid Snobold, Fungal Enchanter (C), Goblin Bomb, Harvest Golem, Infested Tauren, Kobold Geomancer, Lost Spirit, Mana Reservoir, Mosh'Ogg Enforcer, Murmy, Naga Corsair, Nerubian Prophet, Potion Vendor (C), Prince Keleseth (C), Prince Taldaram (C), Prince Valanar (C), Pterrordax Egg, Rend Blackhand, Runic Egg, Rusty Recycler, Safeguard, Skaterbot, Spark Engine, Spellbook Binder, Spellweaver, Tinkertown Technician, Tournament Medic, Twilight Guardian, Vicious Scalehide, Wailing Soul (C), Wargear, Wax Elemental, Witchwood Piper, Zoobot.
- **Paladin** (34): Adaptation, Argent Protector, Autodefense Matrix, Avenge, Bellringer Sentry, Blessing of Wisdom, Call to Adventure, Cathedral Gargoyle, Chillblade Champion, Crystology, Dragon Consort, Dragon Speaker, Forbidden Healing, Getaway Kodo, Glow-Tron, Howling Commander, Lesser Pearl Spellstone, Light's Sorrow, Lightforged Blessing, Mysterious Challenger, Nightbane Templar, Noble Sacrifice, Paragon of Light, Potion of Heroism, Rallying Blade, Redemption, Seal of Champions, Selfless Hero, Shirvallah, the Tiger (C), Shotbot, Small-Time Recruits, Smuggler's Run, Solemn Vigil, The Glass Knight.
- **Priest** (28): Binding Heal, Bwonsamdi, the Dead, Coffin Crasher, Dead Ringer, Divine Hymn, EVIL Conscripter, Embrace the Shadow, Extra Arms, Flash Heal, Gilded Gargoyle, Grave Horror, Greater Healing Potion, Kabal Talonpriest, Light of the Naaru, Pint-Size Potion, Potion of Madness, Power Word: Shield, Priest of the Feast, Purify, Regenerate, Shifting Shade, Silence, Squashling, Twilight's Call, Unidentified Elixir, Unsleeping Soul, Velen's Chosen, Wyrmrest Agent.
- **Rogue** (27): Biteweed, Blade Flurry, Blightnozzle Crawler, Blink Fox, Bloodsail Howler, Buccaneer, Captain Hooktusk, Cavern Shinyfinder, Cheap Shot, Cheat Death, Conceal, Counterfeit Coin, Evasion, Goblin Auto-Barber, Jade Swarmer, Journey Below, Kobold Illusionist, Leeching Poison, Mimic Pod, Mistwraith, Pick Pocket, Raiding Party, Sap, Serrated Tooth, Shadowblade, Stolen Steel, Tinker's Sharpsword Oil.
- **Shaman** (29): Bogshaper, Earthen Might, Elementary Reaction, Eternal Sentinel, Far Sight, Finders Keepers, Fire Plume Harbinger, Haunting Visions, Healing Rain, Hot Spring Guardian, Ice Fishing, Jade Chieftain, Jade Claws, Lava Shock, Menacing Nimbus, Novice Zapper, Sludge Slurper, Soul of the Murloc, Stone Sentinel, Storm Chaser, The Mistcaller, Totemic Might, Totemic Smash, Tuskarr Totemic, Voltaic Burst, Wailing Vapor, Windfury, Witch's Brew, Zap!.
- **Warlock** (27): Aranasi Broodmother, Blood Troll Sapper, Blood Witch, Crystalweaver, Dark Peddler, Darkshire Councilman, Darkshire Librarian, Deathweb Spider, Doubling Imp, Duskbat, Fiendish Circle, Fiendish Servant, Hooked Reaver, Impferno, Mortal Coil, Nethersoul Buster, Pit Lord, Possessed Lackey, Possessed Villager, Seadevil Stinger, Sense Demons, Siegebreaker, Soul Infusion, Spirit of the Bat, Void Analyst, Witchwood Imp, Wrathguard.
- **Warrior** (28): Alexstrasza's Champion, Blood To Ichor, Bloodsail Cultist, Bolster, Cruel Taskmaster, Death Revenant, Devastate, Dimensional Ripper, Drywhisker Armorer, Emberscale Drake, Eternium Rover, Forge of Souls, Grimestreet Pawnbroker, Grimy Gadgeteer, Improve Morale, Militia Commander, N'Zoth's First Mate, Rampage, Ravaging Ghoul, Revenge, Rocket Boots, Screwjank Clunker, Shieldmaiden, Smolderthorn Lancer, Sweeping Strikes, Upgrade!, Vicious Scraphound, Warbot.

(C) = CONDICIONAL para ChatGPT; entran por ser build-arounds o piezas de arquetipo (por ejemplo Inkmaster Solia: los mazos de una run casi nunca repiten cartas).

## Desacuerdos: MANTENER_FUERA que están adentro

El motivo es el `why` de la carta en el pool.

| id | carta | clase | ChatGPT | decisión | por qué |
|---|---|---|---|---|---|
| `TIME_707` | Alternate Reality | DRUID | MANTENER_FUERA | adentro | Mano y mazo reemplazados: caos total |
| `BE_852` | Ammunae | DRUID | MANTENER_FUERA | adentro | Duplica cada estertor el resto partida |
| `MEND_040` | Ash Worm | DRUID | MANTENER_FUERA | adentro | 6/6 por uno si llenás tablero |
| `AT_043` | Astral Communion | DRUID | MANTENER_FUERA | adentro | Diez cristales y adiós mano: locura |
| `CATA_EVENT_400` | Commissary Crook | DRUID | MANTENER_FUERA | adentro | Todo el maná en esbirro aleatorio |
| `GVG_041` | Dark Wispers | DRUID | MANTENER_FUERA | adentro | Cinco fuegos o +5/+5 |
| `BE_801` | Efflorescence | DRUID | MANTENER_FUERA | adentro | Hechizo natural que se lanza dos veces |
| `TIME_703` | Endangered Dodo | DRUID | MANTENER_FUERA | adentro | Dodo desesperado que se duplica |
| `TLC_234` | Eternal Bloodpetal | DRUID | MANTENER_FUERA | adentro | Flor eterna que vuelve a brotar |
| `OG_051` | Forbidden Ancient | DRUID | MANTENER_FUERA | adentro | Gasta todo y crece igual |
| `EDR_271` | Grove Shaper | DRUID | MANTENER_FUERA | adentro | Cada hechizo natural brota un Treant |
| `JAIL_200` | Infest the Scullery | DRUID | MANTENER_FUERA | adentro | Dos esbirros aleatorios que escalan |
| `TIME_730` | Kaldorei Cultivator | DRUID | MANTENER_FUERA | adentro | Bestias +5/+5 al fondo del mazo chico |
| `TIME_705` | Krona, Keeper of Eons | DRUID | MANTENER_FUERA | adentro | Fondo del mazo a uno: mazo chico |
| `TLC_257` | Loh, the Living Legend | DRUID | MANTENER_FUERA | adentro | Todo cuesta cinco: gigantes baratos |
| `GVG_034` | Mech-Bear-Cat | DRUID | MANTENER_FUERA | adentro | Repuestos aleatorios al recibir daño |
| `KAR_075` | Moonglade Portal | DRUID | MANTENER_FUERA | adentro | Seis-coste aleatorio más cura |
| `JAIL_861` | Noxious Bribe | DRUID | MANTENER_FUERA | adentro | Elige uno doble; el rival recibe copia |
| `JAIL_507` | Spiteful Chef | DRUID | MANTENER_FUERA | adentro | Provocar aleatorio, seis-coste con diez maná |
| `END_009` | Splintered Reality | DRUID | MANTENER_FUERA | adentro | Treants que crecen con cada muerte |
| `BE_851` | Steward of the Vale | DRUID | MANTENER_FUERA | adentro | Ensamblá tu propia bestia a medida |
| `UNG_078` | Tortollan Forager | DRUID | MANTENER_FUERA | adentro | Esbirro grande aleatorio a la mano |
| `UNG_100` | Verdant Longneck | DRUID | MANTENER_FUERA | adentro | Adaptar: elegí la mutación |
| `EDR_060` | Ward of Earth | DRUID | MANTENER_FUERA | adentro | Cinco-coste aleatorio con provocar |
| `CATA_139` | Wickerfang | DRUID | MANTENER_FUERA | adentro | Colosal raro cuyas patas lo alimentan |
| `EDR_261` | Amphibian's Spirit | HUNTER | MANTENER_FUERA | adentro | Buff que salta de esbirro en esbirro |
| `TRL_347` | Baited Arrow | HUNTER | MANTENER_FUERA | adentro | Overkill: devilsaurio de premio |
| `CATA_560` | Confront the Tol'vir | HUNTER | MANTENER_FUERA | adentro | Revive todos tus uno-coste jugados |
| `LOE_020` | Desert Camel | HUNTER | MANTENER_FUERA | adentro | Saca un uno-coste de cada mazo |
| `JAIL_876` | Dig for Freedom | HUNTER | MANTENER_FUERA | adentro | Dos cuatro-coste aleatorios al morir |
| `CFM_335` | Dispatch Kodo | HUNTER | MANTENER_FUERA | adentro | Remoción que escala con buffs |
| `OG_292` | Forlorn Stalker | HUNTER | MANTENER_FUERA | adentro | Buffea los estertores en mano |
| `BOT_437` | Goblin Prank | HUNTER | MANTENER_FUERA | adentro | Buff suicida que dispara estertores |
| `TLC_827` | Grazing Stegodon | HUNTER | MANTENER_FUERA | adentro | Crece en mano, mazo y mesa |
| `JAIL_878` | Guard Dog | HUNTER | MANTENER_FUERA | adentro | Estertor aleatorio de uno |
| `TIME_042` | King Maluk | HUNTER | MANTENER_FUERA | adentro | Tira la mano por banana infinita |
| `CFM_333` | Knuckles | HUNTER | MANTENER_FUERA | adentro | Cada ataque también pega al héroe |
| `MEND_303` | Migrating Elekk | HUNTER | MANTENER_FUERA | adentro | Compañeros aleatorios más grandes |
| `BE_588` | Mimiron | HUNTER | MANTENER_FUERA | adentro | Descubre la carta tech perfecta |
| `EX1_533` | Misdirection | HUNTER | MANTENER_FUERA | adentro | Redirige el golpe a cualquiera |
| `EDR_481` | Mythical Runebear | HUNTER | MANTENER_FUERA | adentro | Se duplica si lo buffeás |
| `TLC_824` | Odd Map | HUNTER | MANTENER_FUERA | adentro | Mapa raro: dos bestias de una |
| `CFM_337` | Piranha Launcher | HUNTER | MANTENER_FUERA | adentro | Cada golpe suelta una piraña |
| `CORE_ULD_152` | Pressure Plate | HUNTER | MANTENER_FUERA | adentro | Destruye un esbirro al azar |
| `BE_731` | Primal Rockfang | HUNTER | MANTENER_FUERA | adentro | Roba estertores de sus vecinos |
| `JAIL_882` | R4T-C4TCH3R | HUNTER | MANTENER_FUERA | adentro | Copia todos los hechizos del mazo |
| `DINO_434` | Raptor-Nest Nurse | HUNTER | MANTENER_FUERA | adentro | Uno-coste y hechizo aleatorios |
| `TLC_825` | Ravasaur Matriarch | HUNTER | MANTENER_FUERA | adentro | Pega según su ataque |
| `MEND_307` | Roam Free | HUNTER | MANTENER_FUERA | adentro | Compañeros aleatorios mucho más grandes |
| `JAIL_395` | Sewer Swimmer | HUNTER | MANTENER_FUERA | adentro | Dispara un estertor aliado |
| `EDR_416` | Shepherd's Crook | HUNTER | MANTENER_FUERA | adentro | Cada golpe deja una oveja dormida |
| `MEND_300` | Tame Pet | HUNTER | MANTENER_FUERA | adentro | Compañeros reemplazados por bestias aleatorias |
| `FIR_960` | Tending Dragonkin | HUNTER | MANTENER_FUERA | adentro | Copia tu bestia barata |
| `BE_553` | Tinker | HUNTER | MANTENER_FUERA | adentro | Ensamblá un mecánico a medida |
| `UNG_913` | Tol'vir Warden | HUNTER | MANTENER_FUERA | adentro | Roba dos uno-coste del mazo |
| `END_015` | Triennium Rex | HUNTER | MANTENER_FUERA | adentro | Estertor aleatorio rebajado |
| `TIME_620` | Untimely Death | HUNTER | MANTENER_FUERA | adentro | Revive al esbirro recién caído |
| `EDR_014` | Verdant Dreamsaber | HUNTER | MANTENER_FUERA | adentro | Ataca dos esbirros al azar |
| `TIME_859` | Anomalize | MAGE | MANTENER_FUERA | adentro | Dos esbirros al azar con stats mezclados |
| `BE_EVENT_101` | Arrival of the Titans | MAGE | MANTENER_FUERA | adentro | Turno de hechizos con maná extra |
| `BOT_101` | Astral Rift | MAGE | MANTENER_FUERA | adentro | Dos esbirros aleatorios a la mano |
| `JAIL_313` | Bootleg Alchemist | MAGE | MANTENER_FUERA | adentro | Transforma una carta en hechizo gordo |
| `MEND_500` | Bursting Leyline | MAGE | MANTENER_FUERA | adentro | Leyline que escala y pega al azar |
| `GIL_147` | Cinderstorm | MAGE | MANTENER_FUERA | adentro | Cinco de daño repartido al azar |
| `BE_252` | Constellar's Calling | MAGE | MANTENER_FUERA | adentro | Convierte un esbirro en otro al azar |
| `MEND_502` | Crystallized Leyline | MAGE | MANTENER_FUERA | adentro | Leyline que invoca esbirros al azar |
| `BE_250` | Discs of Norgannon | MAGE | MANTENER_FUERA | adentro | Elegís robar de arriba o abajo |
| `LOOT_172` | Dragon's Fury | MAGE | MANTENER_FUERA | adentro | Limpieza según el hechizo revelado |
| `AT_002` | Effigy | MAGE | MANTENER_FUERA | adentro | Reemplaza al caído por uno aleatorio |
| `TIME_860` | Faceless Enigma | MAGE | MANTENER_FUERA | adentro | Secreto para vos y otro al jefe |
| `ICC_086` | Glacial Mysteries | MAGE | MANTENER_FUERA | adentro | Todos tus secretos de golpe |
| `MEND_501` | Ley Walker | MAGE | MANTENER_FUERA | adentro | Abarata Leylines y regala otra |
| `UNG_024` | Mana Bind | MAGE | MANTENER_FUERA | adentro | Robás los hechizos del jefe gratis |
| `BOT_601` | Meteorologist | MAGE | MANTENER_FUERA | adentro | Lluvia de daño según tu mano |
| `AT_005` | Polymorph: Boar | MAGE | MANTENER_FUERA | adentro | Convierte en jabalí con carga |
| `TLC_461` | Scrappy Scavenger | MAGE | MANTENER_FUERA | adentro | Descubre según el maná que sobra |
| `LOOT_104` | Shifting Scroll | MAGE | MANTENER_FUERA | adentro | Pergamino que cambia cada turno |
| `FIR_911` | Smoldering Grove | MAGE | MANTENER_FUERA | adentro | Robo que crece pero se quema |
| `MEND_503` | Surge Needle | MAGE | MANTENER_FUERA | adentro | Leylines disparan una vez más |
| `MEND_505` | The Arcanomicon | MAGE | MANTENER_FUERA | adentro | Las tres Leylines y su mejora |
| `JAIL_319` | The Skeleton Key | MAGE | MANTENER_FUERA | adentro | Refrescar opciones con ruleta de daño |
| `TLC_462` | Unearthed Artifacts | MAGE | MANTENER_FUERA | adentro | Esbirro aleatorio, mejor tras descubrir |
| `EDR_519` | Wisprider | MAGE | MANTENER_FUERA | adentro | Mejora el poder y lo dispara |
| `EX1_006` | Alarm-o-Bot | NEUTRAL | MANTENER_FUERA | adentro | Trampolín aleatorio para bichos gigantes |
| `JAIL_502` | Alarm-o-Matic | NEUTRAL | MANTENER_FUERA | adentro | Se intercambia con la mano rival |
| `EX1_393` | Amani Berserker | NEUTRAL | MANTENER_FUERA | adentro | Clásico de enfurecer para guerrero |
| `LOE_110` | Ancient Shade | NEUTRAL | MANTENER_FUERA | adentro | 7/4 barato con maldición propia |
| `DAL_736` | Archivist Elysiana | NEUTRAL | MANTENER_FUERA | adentro | Reemplaza tu mazo entero |
| `TRL_517` | Arena Fanatic | NEUTRAL | MANTENER_FUERA | adentro | Engorda toda la mano |
| `TRL_521` | Arena Patron | NEUTRAL | MANTENER_FUERA | adentro | Se clona al sobrematar |
| `TRL_525` | Arena Treasure Chest | NEUTRAL | MANTENER_FUERA | adentro | Cofre para sacrificar y robar |
| `AT_108` | Armored Warhorse | NEUTRAL | MANTENER_FUERA | adentro | Justa al azar por Carga |
| `KAR_037` | Avian Watcher | NEUTRAL | MANTENER_FUERA | adentro | Premia tener secretos |
| `DAL_548` | Azerite Elemental | NEUTRAL | MANTENER_FUERA | adentro | Daño de hechizo que crece |
| `CFM_658` | Backroom Bouncer | NEUTRAL | MANTENER_FUERA | adentro | Crece con cada muerte aliada |
| `EX1_188` | Barrens Stablehand | NEUTRAL | MANTENER_FUERA | adentro | Bestia al azar |
| `DAL_553` | Big Bad Archmage | NEUTRAL | MANTENER_FUERA | adentro | Seis de coste al azar |
| `UNG_087` | Bittertide Hydra | NEUTRAL | MANTENER_FUERA | adentro | 8/8 que duele usar |
| `OG_322` | Blackwater Pirate | NEUTRAL | MANTENER_FUERA | adentro | Armas baratísimas |
| `EDR_780` | Bloodthistle Illusionist | NEUTRAL | MANTENER_FUERA | adentro | Duplicado; uno es ilusión secreta |
| `CFM_064` | Blubber Baron | NEUTRAL | MANTENER_FUERA | adentro | Engorda en mano con gritos |
| `AT_124` | Bolf Ramshield | NEUTRAL | MANTENER_FUERA | adentro | Recibe el daño de tu héroe |
| `CFM_669` | Burgly Bully | NEUTRAL | MANTENER_FUERA | adentro | Monedas por cada hechizo rival |
| `YOG_514` | Chaotic Tendril | NEUTRAL | MANTENER_FUERA | adentro | Lanza un hechizo aleatorio |
| `TLC_888` | Cloud Serpent | NEUTRAL | MANTENER_FUERA | adentro | Copia un elemental o dragón |
| `OG_161` | Corrupted Seer | NEUTRAL | MANTENER_FUERA | adentro | Barrido que perdona múrlocs |
| `AT_121` | Crowd Favorite | NEUTRAL | MANTENER_FUERA | adentro | Crece con cada grito |
| `TLC_255` | Crystal Tender | NEUTRAL | MANTENER_FUERA | adentro | Iguala tu maná al del jefe |
| `BOT_448` | Damaged Stegotron | NEUTRAL | MANTENER_FUERA | adentro | Llega dañado para enfurecer |
| `EDR_530` | Daydreaming Pixie | NEUTRAL | MANTENER_FUERA | adentro | Hechizo de Naturaleza aleatorio cada turno |
| `EX1_102` | Demolisher | NEUTRAL | MANTENER_FUERA | adentro | Dos de daño aleatorio cada turno |
| `TIME_EVENT_301` | Disciple of Demise | NEUTRAL | MANTENER_FUERA | adentro | Destrucción aleatoria por cada dragón |
| `TLC_252` | Dissolving Ooze | NEUTRAL | MANTENER_FUERA | adentro | Devora un aliado y escupe huesos |
| `CFM_685` | Don Han'Cho | NEUTRAL | MANTENER_FUERA | adentro | +5/+5 a un bicho en mano |
| `TRL_527` | Drakkari Trickster | NEUTRAL | MANTENER_FUERA | adentro | Robás una carta del mazo rival |
| `EDR_849` | Dreambound Raptor | NEUTRAL | MANTENER_FUERA | adentro | Efecto adicional aleatorio a cada esbirro |
| `LOE_107` | Eerie Statue | NEUTRAL | MANTENER_FUERA | adentro | 7/7 que solo pelea solo |
| `EDR_873` | Envoy of the Glade | NEUTRAL | MANTENER_FUERA | adentro | Vuelve druidas tus neutrales al azar |
| `LOOT_218` | Feral Gibberer | NEUTRAL | MANTENER_FUERA | adentro | Se copia infinitamente al pegar cara |
| `BE_996` | Frontline Ironborn | NEUTRAL | MANTENER_FUERA | adentro | Crece y gana efectos aleatorios |
| `CS2_226` | Frostwolf Warlord | NEUTRAL | MANTENER_FUERA | adentro | Crece con el tablero |
| `UNG_079` | Frozen Crusher | NEUTRAL | MANTENER_FUERA | adentro | 8/8 por cinco que se congela |
| `LOOT_150` | Furbolg Mossbinder | NEUTRAL | MANTENER_FUERA | adentro | Transforma un aliado en 6/6 |
| `ICC_096` | Furnacefire Colossus | NEUTRAL | MANTENER_FUERA | adentro | Se come tus armas |
| `GVG_092` | Gnomish Experimenter | NEUTRAL | MANTENER_FUERA | adentro | Roba y quizás convierte en pollo |
| `AT_122` | Gormok the Impaler | NEUTRAL | MANTENER_FUERA | adentro | Premia el tablero lleno |
| `AT_118` | Grand Crusader | NEUTRAL | MANTENER_FUERA | adentro | Carta de paladín al azar |
| `LOOT_131` | Green Jelly | NEUTRAL | MANTENER_FUERA | adentro | Fábrica de mocos con provocar |
| `ICC_026` | Grim Necromancer | NEUTRAL | MANTENER_FUERA | adentro | Esqueletos para el enjambre |
| `CFM_321` | Grimestreet Informant | NEUTRAL | MANTENER_FUERA | adentro | Descubre cartas de otras clases |
| `CATA_616` | Gronn Giant | NEUTRAL | MANTENER_FUERA | adentro | Se abarata con la última jugada |
| `NEW1_038` | Gruul | NEUTRAL | MANTENER_FUERA | adentro | Crece cada turno |
| `TRL_516` | Gurubashi Offering | NEUTRAL | MANTENER_FUERA | adentro | Ofrenda rara: ocho de armadura |
| `TRL_541` | Hakkar, the Soulflayer | NEUTRAL | MANTENER_FUERA | adentro | Sangre corrupta que se multiplica |
| `BOT_555` | Harbinger Celestia | NEUTRAL | MANTENER_FUERA | adentro | Se vuelve lo que juega el rival |
| `DAL_058` | Hecklebot | NEUTRAL | MANTENER_FUERA | adentro | El rival invoca de su mazo |
| `DAL_560` | Heroic Innkeeper | NEUTRAL | MANTENER_FUERA | adentro | Crece con el tablero |
| `BOT_280` | Holomancer | NEUTRAL | MANTENER_FUERA | adentro | Copia los bichos rivales |
| `BRM_026` | Hungry Dragon | NEUTRAL | MANTENER_FUERA | adentro | Dragón grande, regalito al azar |
| `TRL_533` | Ice Cream Peddler | NEUTRAL | MANTENER_FUERA | adentro | Congelar da ocho de armadura |
| `AT_125` | Icehowl | NEUTRAL | MANTENER_FUERA | adentro | Carga que solo limpia bichos |
| `CS2_181` | Injured Blademaster | NEUTRAL | MANTENER_FUERA | adentro | Herido a propósito, combo con curas |
| `LOE_029` | Jeweled Scarab | NEUTRAL | MANTENER_FUERA | adentro | Descubrimiento barato de coste 3 |
| `CFM_619` | Kabal Chemist | NEUTRAL | MANTENER_FUERA | adentro | Poción aleatoria de cualquier clase |
| `CFM_649` | Kabal Courier | NEUTRAL | MANTENER_FUERA | adentro | Descubre cartas de otras clases |
| `LOOT_541` | King Togwaggle | NEUTRAL | MANTENER_FUERA | adentro | Intercambia mazos con el jefe |
| `LOOT_347` | Kobold Apprentice | NEUTRAL | MANTENER_FUERA | adentro | Daño repartido al azar |
| `EX1_116` | Leeroy Jenkins | NEUTRAL | MANTENER_FUERA | adentro | Leeroy: icónico, puro flavor |
| `BOT_544` | Loose Specimen | NEUTRAL | MANTENER_FUERA | adentro | Daño al azar a los tuyos |
| `CORE_EX1_100` | Lorewalker Cho | NEUTRAL | MANTENER_FUERA | adentro | Copia hechizos entre ambos jugadores |
| `CORE_EX1_082` | Mad Bomber | NEUTRAL | MANTENER_FUERA | adentro | Tres de daño a cualquiera |
| `GIL_125` | Mad Hatter | NEUTRAL | MANTENER_FUERA | adentro | Sombreros repartidos al azar |
| `DAL_751` | Mad Summoner | NEUTRAL | MANTENER_FUERA | adentro | Llena ambos tableros de diablillos |
| `GVG_090` | Madder Bomber | NEUTRAL | MANTENER_FUERA | adentro | Seis de daño al azar |
| `BRM_027` | Majordomo Executus | NEUTRAL | MANTENER_FUERA | adentro | Te convierte en Ragnaros |
| `EDR_888` | Malorne the Waywatcher | NEUTRAL | MANTENER_FUERA | adentro | Descubre un Dios Salvaje legendario |
| `TRL_530` | Masked Contender | NEUTRAL | MANTENER_FUERA | adentro | Lanza un secreto gratis del mazo |
| `CORE_CFM_670` | Mayor Noggenfogger | NEUTRAL | MANTENER_FUERA | adentro | Todos los objetivos son aleatorios |
| `CORE_REV_308` | Maze Guide | NEUTRAL | MANTENER_FUERA | adentro | Invoca un dos aleatorio |
| `GVG_078` | Mechanical Yeti | NEUTRAL | MANTENER_FUERA | adentro | Repuestos aleatorios para ambos |
| `GVG_116` | Mekgineer Thermaplugg | NEUTRAL | MANTENER_FUERA | adentro | Gnomos por cada muerte rival |
| `BOT_107` | Missile Launcher | NEUTRAL | MANTENER_FUERA | adentro | Misiles a todos cada turno |
| `AT_088` | Mogor's Champion | NEUTRAL | MANTENER_FUERA | adentro | Ataca al enemigo equivocado |
| `TRL_564` | Mojomaster Zihi | NEUTRAL | MANTENER_FUERA | adentro | Pone a todos en cinco maná |
| `END_036` | Morchie | NEUTRAL | MANTENER_FUERA | adentro | Rebobinar se queda ambos resultados |
| `OG_122` | Mukla, Tyrant of the Vale | NEUTRAL | MANTENER_FUERA | adentro | Bananas para buffear |
| `BE_017` | N'Zoth, Dream's End | NEUTRAL | MANTENER_FUERA | adentro | Dios Antiguo de estertores |
| `EDR_844` | Naralex, Herald of the Flights | NEUTRAL | MANTENER_FUERA | adentro | Primer dragón del turno a uno |
| `EX1_557` | Nat Pagle | NEUTRAL | MANTENER_FUERA | adentro | Moneda al aire por carta extra |
| `ICC_031` | Night Howler | NEUTRAL | MANTENER_FUERA | adentro | Se enfurece con cada golpe |
| `BOT_296` | Omega Defender | NEUTRAL | MANTENER_FUERA | adentro | A diez maná pega diez |
| `TRL_546` | Ornery Tortoise | NEUTRAL | MANTENER_FUERA | adentro | Cuerpo grande a cambio de vida |
| `UNG_907` | Ozruk | NEUTRAL | MANTENER_FUERA | adentro | Muro elemental enorme |
| `TIME_058` | Paltry Flutterwing | NEUTRAL | MANTENER_FUERA | adentro | Deja un dos aleatorio dormido |
| `TLC_253` | Petrified Ogre | NEUTRAL | MANTENER_FUERA | adentro | Ogro que crece hasta despertar al azar |
| `ICC_018` | Phantom Freebooter | NEUTRAL | MANTENER_FUERA | adentro | Copia las stats del arma |
| `TLC_603` | Platysaur | NEUTRAL | MANTENER_FUERA | adentro | Roba y descarta al morir |
| `DAL_582` | Portal Keeper | NEUTRAL | MANTENER_FUERA | adentro | Portales que invocan demonios |
| `DAL_565` | Portal Overfiend | NEUTRAL | MANTENER_FUERA | adentro | Portales que invocan demonios |
| `BE_999` | Power Tiger | NEUTRAL | MANTENER_FUERA | adentro | Ataca al azar cada turno |
| `TLC_247` | Primal Sabretooth | NEUTRAL | MANTENER_FUERA | adentro | Copia lo que mata |
| `BE_997` | Proto-Pandaren | NEUTRAL | MANTENER_FUERA | adentro | Hechizos aleatorios para ambos |
| `GIL_212` | Ravencaller | NEUTRAL | MANTENER_FUERA | adentro | Dos esbirros aleatorios de coste 1 |
| `AT_113` | Recruiter | NEUTRAL | MANTENER_FUERA | adentro | Escuderos con el poder |
| `BOT_511` | Seaforium Bomber | NEUTRAL | MANTENER_FUERA | adentro | Bomba escondida en mazo rival |
| `EX1_080` | Secretkeeper | NEUTRAL | MANTENER_FUERA | adentro | Crece con cada secreto jugado |
| `TRL_057` | Serpent Ward | NEUTRAL | MANTENER_FUERA | adentro | Tótem que quema la cara |
| `LOOT_394` | Shrieking Shroom | NEUTRAL | MANTENER_FUERA | adentro | Esbirro aleatorio cada turno |
| `AT_098` | Sideshow Spelleater | NEUTRAL | MANTENER_FUERA | adentro | Roba el poder del jefe |
| `LOOT_184` | Silver Vanguard | NEUTRAL | MANTENER_FUERA | adentro | Recluta un ocho de coste |
| `ICC_019` | Skelemancer | NEUTRAL | MANTENER_FUERA | adentro | 8/8 si muere en turno rival |
| `AT_070` | Skycap'n Kragg | NEUTRAL | MANTENER_FUERA | adentro | Capitán pirata con carga |
| `LOOT_136` | Sneaky Devil | NEUTRAL | MANTENER_FUERA | adentro | Diablillo oculto que potencia |
| `BOT_102` | Spark Drill | NEUTRAL | MANTENER_FUERA | adentro | Chispas con embestida |
| `GIL_529` | Spellshifter | NEUTRAL | MANTENER_FUERA | adentro | Intercambia ataque y vida en mano |
| `BOT_552` | Star Aligner | NEUTRAL | MANTENER_FUERA | adentro | Tres bichos de siete vida |
| `DAL_539` | Sunreaver Warmage | NEUTRAL | MANTENER_FUERA | adentro | Premia guardar hechizos grandes |
| `GIL_528` | Swift Messenger | NEUTRAL | MANTENER_FUERA | adentro | Intercambia stats en la mano |
| `DINO_410` | The Egg of Khelos | NEUTRAL | MANTENER_FUERA | adentro | Rompe el huevo: 20/20 |
| `AT_128` | The Skeleton Knight | NEUTRAL | MANTENER_FUERA | adentro | Justa para volver a la mano |
| `TRL_015` | Ticket Scalper | NEUTRAL | MANTENER_FUERA | adentro | Sobrematar roba dos |
| `ICC_099` | Ticking Abomination | NEUTRAL | MANTENER_FUERA | adentro | Bomba propia para combos |
| `TIME_063` | Timelord Nozdormu | NEUTRAL | MANTENER_FUERA | adentro | Ocho-ocho por tres, dormido |
| `JAIL_852` | Togwaggle, Smuggler King | NEUTRAL | MANTENER_FUERA | adentro | Mezcla tu mano con la rival |
| `UNG_070` | Tol'vir Stoneshaper | NEUTRAL | MANTENER_FUERA | adentro | Premio elemental de cadena |
| `BE_327` | Tome Translator | NEUTRAL | MANTENER_FUERA | adentro | Grito misterioso que se descifra |
| `GVG_118` | Troggzor the Earthinator | NEUTRAL | MANTENER_FUERA | adentro | Trogs por hechizos rivales |
| `CATA_210` | Twilight Egg | NEUTRAL | MANTENER_FUERA | adentro | Huevo cuyo dragón crece cada turno |
| `CATA_206` | Twisted Monstrosity | NEUTRAL | MANTENER_FUERA | adentro | Cambia de efectos al azar en mano |
| `DAL_550` | Underbelly Ooze | NEUTRAL | MANTENER_FUERA | adentro | Se clona al sobrevivir |
| `TIME_055` | Unknown Voyager | NEUTRAL | MANTENER_FUERA | adentro | Se transforma en un siete aleatorio |
| `DAL_538` | Unseen Saboteur | NEUTRAL | MANTENER_FUERA | adentro | El rival lanza hechizo al azar |
| `BE_207` | Unstable Prototype | NEUTRAL | MANTENER_FUERA | adentro | Reencarna y potencia la mano dos veces |
| `UNG_075` | Vicious Fledgling | NEUTRAL | MANTENER_FUERA | adentro | Se adapta cada vez que pega cara |
| `KAR_712` | Violet Illusionist | NEUTRAL | MANTENER_FUERA | adentro | Héroe inmune para pegar con armas |
| `JAIL_101` | Violet Punisher | NEUTRAL | MANTENER_FUERA | adentro | Roba los efectos adicionales rivales |
| `CFM_095` | Weasel Tunneler | NEUTRAL | MANTENER_FUERA | adentro | Comadreja que se mete en mazo rival |
| `LOE_089` | Wobbling Runts | NEUTRAL | MANTENER_FUERA | adentro | Tres runts al morir |
| `GIL_117` | Worgen Abomination | NEUTRAL | MANTENER_FUERA | adentro | Remata a los dañados |
| `CFM_806` | Wrathion | NEUTRAL | MANTENER_FUERA | adentro | Roba hasta no-dragón |
| `EDR_000` | Ysera, Emerald Aspect | NEUTRAL | MANTENER_FUERA | adentro | Quince de maná máximo para todos |
| `JAIL_887` | Zuramat's Prison | NEUTRAL | MANTENER_FUERA | adentro | Libera a Zuramat descartando |
| `EDR_264` | Aegis of Light | PALADIN | MANTENER_FUERA | adentro | Esbirro aleatorio con taunt e Imbue |
| `GVG_063` | Bolvar Fordragon | PALADIN | MANTENER_FUERA | adentro | Crece en la mano con cada muerte |
| `MEND_805` | Charity | PALADIN | MANTENER_FUERA | adentro | Recuperás los caídos con +3/+3 |
| `TLC_430` | Creature of the Sacred Cave | PALADIN | MANTENER_FUERA | adentro | Repite un hechizo sagrado al azar |
| `DAL_141` | Desperate Measures | PALADIN | MANTENER_FUERA | adentro | Dos secretos aleatorios por uno |
| `MEND_803` | Emboldening Blade | PALADIN | MANTENER_FUERA | adentro | Reclutas +1/+1 toda la partida |
| `TIME_009` | Gelbin of Tomorrow | PALADIN | MANTENER_FUERA | adentro | Pone todas tus auras en juego |
| `CATA_472` | Inspiring Maul | PALADIN | MANTENER_FUERA | adentro | Dispara un fin de turno al azar |
| `TIME_018` | Mend the Timeline | PALADIN | MANTENER_FUERA | adentro | Hechizos sagrados aleatorios con rebobinado |
| `BE_146` | Oathbinder's Aura | PALADIN | MANTENER_FUERA | adentro | Soldados escudados por cada hechizo |
| `MEND_801` | Resilient Savior | PALADIN | MANTENER_FUERA | adentro | Reclutas más duros toda la partida |
| `EX1_184` | Righteousness | PALADIN | MANTENER_FUERA | adentro | Escudo divino a todo el tablero |
| `CATA_480` | Sandfury Aura | PALADIN | MANTENER_FUERA | adentro | Fines de turno se disparan dos veces |
| `CORE_KAR_077` | Silvermoon Portal | PALADIN | MANTENER_FUERA | adentro | Buff y esbirro aleatorio de dos |
| `FIR_914` | Smoldering Strength | PALADIN | MANTENER_FUERA | adentro | Buff que crece pero se quema |
| `MEND_900` | Teamwork | PALADIN | MANTENER_FUERA | adentro | Cuatro reclutas en mesa y mano |
| `TIME_706` | The Fins Beyond Time | PALADIN | MANTENER_FUERA | adentro | Volvés a tu mano inicial un turno |
| `TLC_477` | Threshrider's Blessing | PALADIN | MANTENER_FUERA | adentro | Buff que deja esbirro aleatorio |
| `TLC_438` | Violet Treasuregill | PALADIN | MANTENER_FUERA | adentro | Lanza un hechizo aleatorio del mazo |
| `TLC_811` | Archaios | PRIEST | MANTENER_FUERA | adentro | Copia su vida a quien ataca |
| `ICC_215` | Archbishop Benedictus | PRIEST | MANTENER_FUERA | adentro | Tu mazo se llena de cartas jefe |
| `DINO_428` | Behemoth Mask | PRIEST | MANTENER_FUERA | adentro | Un 8/10 que obliga a atacarlo |
| `BE_227` | Blade of The Black Empire | PRIEST | MANTENER_FUERA | adentro | Arma de fatiga: el jefe o vos |
| `BOT_435` | Cloning Device | PRIEST | MANTENER_FUERA | adentro | Descubre esbirros del mazo del jefe |
| `AT_016` | Confuse | PRIEST | MANTENER_FUERA | adentro | Da vuelta todo el tablero |
| `TIME_429` | Divine Augur | PRIEST | MANTENER_FUERA | adentro | Iguala stats al mayor en mano |
| `BE_223` | Elder Word: Flay | PRIEST | MANTENER_FUERA | adentro | Daño aleatorio que se repite solo |
| `OG_101` | Forbidden Shaping | PRIEST | MANTENER_FUERA | adentro | Esbirro al azar del maná gastado |
| `DAL_723` | Forbidden Words | PRIEST | MANTENER_FUERA | adentro | Gasta todo tu maná para destruir |
| `TLC_815` | Gravedawn Voidbulb | PRIEST | MANTENER_FUERA | adentro | Uno o dos esbirros al azar |
| `TIME_432` | Intertwined Fate | PRIEST | MANTENER_FUERA | adentro | Copia una carta tuya y del jefe |
| `EX1_341` | Lightwell | PRIEST | MANTENER_FUERA | adentro | Motor clásico de curación con Clérigo |
| `CS2_003` | Mind Vision | PRIEST | MANTENER_FUERA | adentro | Copia una carta de la mano jefe |
| `TRL_259` | Princess Talanji | PRIEST | MANTENER_FUERA | adentro | Invoca todo lo robado de golpe |
| `CAP_806` | Raith Van Geist | PRIEST | MANTENER_FUERA | adentro | Revive reencarnados que atacan al azar |
| `TLC_818` | Resuscitate | PRIEST | MANTENER_FUERA | adentro | Revive tres esbirros con Reencarnación |
| `CATA_301` | Ruby Sanctum | PRIEST | MANTENER_FUERA | adentro | La curación pasa a hacer daño |
| `CAP_800` | Sinful Steed | PRIEST | MANTENER_FUERA | adentro | Reencarna conservando todos los buffs |
| `FIR_916` | Smoldering Ascent | PRIEST | MANTENER_FUERA | adentro | Barrido que crece hasta descartarse |
| `TLC_835` | Story of Amara | PRIEST | MANTENER_FUERA | adentro | Vida a 40 en una run corta |
| `TRL_500` | Surrender to Madness | PRIEST | MANTENER_FUERA | adentro | Apuesta: maná por mazo gigante |
| `LOOT_538` | Temporus | PRIEST | MANTENER_FUERA | adentro | Dos turnos para cada uno |
| `BE_790` | Zer'Ontu | PRIEST | MANTENER_FUERA | adentro | Saca tres esbirros y suma stats |
| `FP1_026` | Anub'ar Ambusher | ROGUE | MANTENER_FUERA | adentro | Devuelve un aliado para rejugarlo |
| `BE_722` | Aqir Swarmer | ROGUE | MANTENER_FUERA | adentro | Larvas con poderes de otras clases |
| `EX1_126` | Betrayal | ROGUE | MANTENER_FUERA | adentro | El esbirro enemigo pega a vecinos |
| `BE_720` | Broodchamber Tunneler | ROGUE | MANTENER_FUERA | adentro | Larva con poder de otra clase |
| `DINO_427` | Costume Merchant | ROGUE | MANTENER_FUERA | adentro | Máscara al azar de otra clase |
| `JAIL_909` | Defias Wannabe | ROGUE | MANTENER_FUERA | adentro | Crece por cada carta del turno |
| `TIME_039` | Deja Vu | ROGUE | MANTENER_FUERA | adentro | Descubre cartas de la mano jefe |
| `FIR_919` | Everburning Phoenix | ROGUE | MANTENER_FUERA | adentro | Fénix que vuelve cada turno |
| `TIME_711` | Flashback | ROGUE | MANTENER_FUERA | adentro | Dos esbirros de uno al azar |
| `CAP_002` | Follow the Footsteps | ROGUE | MANTENER_FUERA | adentro | Cadena de esbirros con Sigilo |
| `BE_724` | Incubate | ROGUE | MANTENER_FUERA | adentro | Tres larvas con poderes ajenos |
| `CFM_634` | Lotus Assassin | ROGUE | MANTENER_FUERA | adentro | Mata y vuelve al Sigilo |
| `EDR_522` | Mimicry | ROGUE | MANTENER_FUERA | adentro | El jefe roba, vos copiás |
| `DINO_407` | Mirrex, the Crystalline | ROGUE | MANTENER_FUERA | adentro | Copia el último esbirro del jefe |
| `ICC_240` | Runeforge Haunter | ROGUE | MANTENER_FUERA | adentro | El arma no gasta durabilidad |
| `CAP_000` | SI:7 Slayer | ROGUE | MANTENER_FUERA | adentro | Los sigilosos crecen al atacar |
| `BE_702` | Shadowcrafter | ROGUE | MANTENER_FUERA | adentro | Ensambla un esbirro de otra clase |
| `TIME_876` | Shapeshifter | ROGUE | MANTENER_FUERA | adentro | Se transforma en esbirros del jefe |
| `CATA_202` | Stolen Power | ROGUE | MANTENER_FUERA | adentro | Carta Shatter de otra clase |
| `BE_725` | The Unknowable One | ROGUE | MANTENER_FUERA | adentro | Tus combos en mano pasan a 6/6 |
| `TIME_710` | Troubled Double | ROGUE | MANTENER_FUERA | adentro | Combo: se copia a sí mismo |
| `EDR_540` | Twisted Webweaver | ROGUE | MANTENER_FUERA | adentro | Rejugar esbirros roba cartas |
| `CATA_564` | Air Support | SHAMAN | MANTENER_FUERA | adentro | Mega-Viento Furioso: ataques cuádruples locos |
| `CATA_569` | Ceremonial Clash | SHAMAN | MANTENER_FUERA | adentro | Tres esbirros aleatorios de golpe |
| `JAIL_EVENT_102` | Desperate Bribe | SHAMAN | MANTENER_FUERA | adentro | Mesa aleatoria para ambos, la tuya evoluciona |
| `JAIL_452` | Disguised Detective | SHAMAN | MANTENER_FUERA | adentro | Se juega en cualquier lado, rompe reglas |
| `BE_870` | Elemental of Madness | SHAMAN | MANTENER_FUERA | adentro | Descubre cualquier hechizo y sale gratis |
| `EX1_251` | Forked Lightning | SHAMAN | MANTENER_FUERA | adentro | Clásico de daño a blancos aleatorios |
| `JAIL_806` | Hexmarshal | SHAMAN | MANTENER_FUERA | adentro | Hechizo caro aleatorio, sorpresa garantizada |
| `TIME_212` | Lightning Rod | SHAMAN | MANTENER_FUERA | adentro | Sacrificio propio, blanco enemigo al azar |
| `JAIL_987` | Low Security Wing | SHAMAN | MANTENER_FUERA | adentro | Lugar que regala esbirros chamán aleatorios |
| `KAR_073` | Maelstrom Portal | SHAMAN | MANTENER_FUERA | adentro | Barrido más esbirro aleatorio de 1 |
| `EDR_238` | Merithra | SHAMAN | MANTENER_FUERA | adentro | Revive todos tus gigantes muertos |
| `ICC_289` | Moorabi | SHAMAN | MANTENER_FUERA | adentro | Cada congelado te da una copia |
| `TIME_217` | Stormrook | SHAMAN | MANTENER_FUERA | adentro | Dañarlo con Naturaleza invoca esbirros aleatorios |
| `EDR_232` | Typhoon | SHAMAN | MANTENER_FUERA | adentro | Mezcla todos los esbirros en mazos al azar |
| `CORE_GIL_531` | Witch's Apprentice | SHAMAN | MANTENER_FUERA | adentro | Gratis y trae hechizo chamán aleatorio |
| `EDR_491` | Archdruid of Thorns | WARLOCK | MANTENER_FUERA | adentro | Roba los deathrattles de tus muertos |
| `TIME_008` | Bygone Doomspeaker | WARLOCK | MANTENER_FUERA | adentro | Ambos descartan al azar, dos veces |
| `EX1_181` | Call of the Void | WARLOCK | MANTENER_FUERA | adentro | Demonio aleatorio por un maná |
| `TIME_032` | Chronogor | WARLOCK | MANTENER_FUERA | adentro | Le regalás tus cartas baratas al jefe |
| `CATA_496` | Cursed Chains | WARLOCK | MANTENER_FUERA | adentro | Robo temporal, combina con sacrificios |
| `BOT_913` | Demonic Project | WARLOCK | MANTENER_FUERA | adentro | Ambos transforman esbirros en demonios |
| `TIME_030` | Divergence | WARLOCK | MANTENER_FUERA | adentro | Parte un esbirro aleatorio en dos |
| `CAP_402` | Follow the Evidence | WARLOCK | MANTENER_FUERA | adentro | Imp-formantes al mazo rival, juegan para vos |
| `CAP_404` | Harsh Sentence | WARLOCK | MANTENER_FUERA | adentro | Encarece al rival y le planta espías |
| `TRL_253` | Hir'eek, the Bat | WARLOCK | MANTENER_FUERA | adentro | Llena la mesa de murciélagos |
| `ICC_218` | Howlfiend | WARLOCK | MANTENER_FUERA | adentro | Cada golpe descarta al azar |
| `EDR_494` | Hungering Ancient | WARLOCK | MANTENER_FUERA | adentro | Devora esbirros del mazo y crece |
| `JAIL_399` | Imp Gang Stooge | WARLOCK | MANTENER_FUERA | adentro | Siembra dos 8/8 en tu mazo |
| `CAP_400` | Kabal Conspirator | WARLOCK | MANTENER_FUERA | adentro | Espías en mazo rival que te ayudan |
| `CAP_406` | Kabal Mastermind | WARLOCK | MANTENER_FUERA | adentro | Potencia a todos tus Imp-formantes |
| `CATA_498` | Rafaams' Last Stand | WARLOCK | MANTENER_FUERA | adentro | Daño aleatorio que crece cada turno |
| `LOE_116` | Reliquary Seeker | WARLOCK | MANTENER_FUERA | adentro | Mesa llena lo convierte en 5/5 |
| `OG_118` | Renounce Darkness | WARLOCK | MANTENER_FUERA | adentro | Cambiás de clase a mitad de partida |
| `EDR_482` | Rotten Apple | WARLOCK | MANTENER_FUERA | adentro | Curación enorme que luego te castiga |
| `ICC_206` | Treachery | WARLOCK | MANTENER_FUERA | adentro | Regalale un esbirro maldito al jefe |
| `CFM_900` | Unlicensed Apothecary | WARLOCK | MANTENER_FUERA | adentro | 5/5 por tres que te quema |
| `AT_023` | Void Crusher | WARLOCK | MANTENER_FUERA | adentro | Destrucción aleatoria con cada poder |
| `BE_728` | Zakajz the Corruptor | WARLOCK | MANTENER_FUERA | adentro | Abarata todos tus esbirros, mano y mazo |
| `BE_042` | Anvil of Reshaping | WARRIOR | MANTENER_FUERA | adentro | Se paga con armadura, no maná |
| `CAP_104` | Blastpowder Engineer | WARRIOR | MANTENER_FUERA | adentro | Payoff de piratas y cañoneros |
| `GVG_050` | Bouncing Blade | WARRIOR | MANTENER_FUERA | adentro | Rebota hasta que algo muere |
| `BE_560` | Brassknuckle Brawler | WARRIOR | MANTENER_FUERA | adentro | Diez-diez con carga por armadura |
| `CORE_BT_781` | Bulwark of Azzinoth | WARRIOR | MANTENER_FUERA | adentro | Arma que absorbe todo el daño |
| `BE_740` | Chisel | WARRIOR | MANTENER_FUERA | adentro | Ensambla un provocar potenciado |
| `TLC_622` | City Defenses | WARRIOR | MANTENER_FUERA | adentro | Muros que crecen al ser golpeados |
| `EDR_454` | Clutch of Corruption | WARRIOR | MANTENER_FUERA | adentro | Huevo que copia un dragón |
| `CATA_591` | Commander Geddon | WARRIOR | MANTENER_FUERA | adentro | Cambia tu robo por descubrir |
| `EDR_456` | Darkrider | WARRIOR | MANTENER_FUERA | adentro | Descubre dragón con Don Oscuro |
| `CATA_586` | Destructive Blaze | WARRIOR | MANTENER_FUERA | adentro | Se multiplica al sobrevivir daño |
| `JAIL_455` | Disguised Watchman | WARRIOR | MANTENER_FUERA | adentro | Se juega en cualquier lado, daña |
| `UNG_922` | Explore Un'Goro | WARRIOR | MANTENER_FUERA | adentro | Todo tu mazo se vuelve descubrir |
| `CAP_101` | Follow the Fuse | WARRIOR | MANTENER_FUERA | adentro | Mecha aleatoria que salta entre piratas |
| `TIME_870` | Gladiatorial Combat | WARRIOR | MANTENER_FUERA | adentro | Coliseo: tu esbirro contra un tigre |
| `DINO_433` | Guard Duty | WARRIOR | MANTENER_FUERA | adentro | Tres provocar aleatorios de golpe |
| `TIME_871` | Heir of Hereafter | WARRIOR | MANTENER_FUERA | adentro | Crece por cada esbirro dañado |
| `CATA_610` | Lo'Gosh's Last Stand | WARRIOR | MANTENER_FUERA | adentro | Estertor que trampea esbirro de mano |
| `JAIL_029` | Rioter | WARRIOR | MANTENER_FUERA | adentro | Premia sobrevivir al daño |
| `CORE_REV_990` | Sanguine Depths | WARRIOR | MANTENER_FUERA | adentro | Taskmaster repetible desde una locación |
| `AT_130` | Sea Reaver | WARRIOR | MANTENER_FUERA | adentro | Al robarlo daña a tus esbirros |
| `CATA_582` | Searing Fissure | WARRIOR | MANTENER_FUERA | adentro | Whirlwind con ataque de héroe |
| `EDR_531` | Siphoning Growth | WARRIOR | MANTENER_FUERA | adentro | Sacrifica aliado por ocho de armadura |
| `TIME_034` | Stadium Announcer | WARRIOR | MANTENER_FUERA | adentro | Ambos equipan arma aleatoria |
| `BE_558` | Stone Gauntlet | WARRIOR | MANTENER_FUERA | adentro | Convierte tu vida en armadura, raro |
| `EDR_455` | Succumb to Madness | WARRIOR | MANTENER_FUERA | adentro | Revive un dragón muerto |
| `OG_033` | Tentacles for Arms | WARRIOR | MANTENER_FUERA | adentro | Arma que vuelve a tu mano |
| `TIME_872` | Undefeated Champion | WARRIOR | MANTENER_FUERA | adentro | Trece-trece y tablero rival absurdo |
| `LOOT_285` | Unidentified Shield | WARRIOR | MANTENER_FUERA | adentro | Escudo con bonus aleatorio |
| `TIME_873` | Unleash the Crocolisks | WARRIOR | MANTENER_FUERA | adentro | Diez de armadura, bestias al rival |
| `JAIL_421` | Warptooth | WARRIOR | MANTENER_FUERA | adentro | Se invoca solo con daño propio |

