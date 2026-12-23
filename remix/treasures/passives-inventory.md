# Tesoros pasivos: inventario de todas las aventuras

Fecha: 2026-12-05. Rama `remix/dungeon-run-plus`. Cliente 37.0.0.254477.

**Resultado: el remix ofrece 108 tesoros pasivos** (antes 14). Los 14 de Kobolds & Catacombs ya estaban; se suman 36:
14 de Dalaran Heist, 9 de Monster Hunt y 13 de Tombs of Terror, y después 58 de Duels (PVPDR) en dos tandas (ver abajo). Rumble Run, Galakrond's Awakening y Book of Heroes/Mercenaries no aportan ninguno (ver abajo).

**remix 8.23: 16 pasivas menos en la variante del README (110 a 94), `--drop-passives`.** Repetidas o sin uso en esta run (el usuario
las aprobó el 8/12). En cada par se queda la original de Dungeon Run, Monster Hunt o Tombs, salvo Hagatha's Embrace (queda la de
Duels, más fuerte). Siguen registradas en el motor (una run guardada que las tenga las conserva, y un jefe puede traer una como
reliquia propia), pero ya no salen en ofertas del jugador.

- Iguales: GILA_513 (queda DALA_736), PVPDR_AV_Passive37 (queda LOOTA_804).
- Versión más débil: PVPDR_SCH_Passive17, 14, 08, 05, 09, 07 y 10.
- Casi iguales: PVPDR_SCH_Passive12 (queda DALA_733), PVPDR_DMF_Passive02 (queda GILA_511), PVPDR_SW_Passive20 (queda ULDA_116),
  DALA_744 (queda PVPDR_SW_Passive21).
- No sirven: TRLA_805, TRLA_803 (solo tocan Shrines) y GILA_602 (solo con Cañones).
- Miembros de los sets que quedan: ejercito 26, arcano 21, ecos 10, poder 9, tempo 14, guardia 14.

## Fuentes y criterio

- Candidatos: toda fila de `facts/violet-hold-2026-09.json` con texto "Passive" (o tag 783) en LOOTA, GILA, TRLA, DALA,
  ULDA, BOTA y TB, más el export público de cartas del build 254477 (HearthstoneJSON) para comparar con el texto del cliente.
  Detalles de mecánica: hearthstone.wiki.gg (páginas de cada carta).
- Quedan afuera: los Hero Powers pasivos de jefes y héroes (`*_BOSS_*p`, `TB_*`; son el poder fijo de un héroe) y los
  tesoros que solo tienen sentido con las reglas de su aventura.
- Los textos del cliente 37.0 coinciden con `facts` salvo **Mummy Magic** (ULDA_005): el parche 26.0.4 le agregó "tu primer
  esbirro con Último aliento de cada turno". Se implementó el texto del cliente.
- Dificultad: fácil (aura o trigger que el motor ya tiene), media (hace falta combinar piezas o una regla chica),
  difícil (falta una regla del motor o del plugin que no existe), no viable.

## Cómo están hechos

Igual que los de K&C (`DungeonRunTreasures.cs`): cada tesoro es un efecto de Start of Game del loadout. Los que duran toda
la pelea enganchan el "Player Enchantment" que el propio cliente tiene para ese tesoro (`DALA_7xxe`, `GILA_xxxe`,
`ULDA_xxxe`) y ese enchantment lleva el aura o el trigger, como Captured Flag y Cloak of Invisibility. Archivos:

- `engine/SabberStoneCore/src/CardSets/Client/Adventures/DungeonRun/DalaranHeistTreasures.cs`
- `.../DungeonRun/MonsterHuntTreasures.cs`
- `.../DungeonRun/TombsOfTerrorTreasures.cs`
- `engine/SabberStoneCore/src/Actions/FatigueImmunityRules.cs` (regla nueva, un registro como `PermanentStealthRules`) y una
  línea en `Actions/Draw.cs` para Elixir of Vim.
- Los helpers `Passive`, `PlayerEnchant`, `EnchantCards` y `Enchantment` de `DungeonRunTreasures.cs` pasaron de `private`
  a `internal` para compartirlos.

Pruebas en `tests/engine-proof/AdventureTreasuresProof.cs` (suite `engine-proof`), un grupo por aventura más uno de
partidas al azar:

| Grupo | Qué prueba |
|---|---|
| `dalaran-heist-treasures` | cada pasivo de Dalaran, en la pelea recién empezada y después de un snapshot |
| `monster-hunt-treasures` | ídem Monster Hunt |
| `tombs-of-terror-treasures` | ídem Tombs of Terror |
| `adventure-treasures-random-games` | cada pasivo (menos Book of Wonders, ver abajo) en 2 partidas completas de jugadas legales al azar de ambos lados, con snapshot cada dos turnos: sin excepciones, sin cuelgues, la partida termina (unos 40 s) |

Correr uno solo: `dotnet <EngineProof.dll> --dalaran-heist-treasures-only` (o el nombre del grupo con `--...-only`).

## A la run

- Lista: `remix/treasures/passives.json` (id, aventura, nombre).
- `remix/tools/extra_passives.py` los suma a `treasures.passive`; `make_remix.py` lo llama (dos líneas: el import y la
  llamada, más una línea en el resumen). Solo: `python remix/tools/extra_passives.py <variante.json>`.
- `remix/variants/loot-v1.remix.json` regenerada: `passive treasures 50/50` admitidos y la suite `runs` pasa con la variante
  (2864 checks) y con los datos retail.
- El cliente conoce todas las cartas (están en el export del build 254477 con el mismo id).

## Inventario

Estado: **sí** = implementado en esta rama; **ya** = ya estaba; **no** = no se implementó.

### Kobolds & Catacombs (Dungeon Run, LOOTA)

| Id | Nombre | Efecto (resumen) | Motor | Dificultad |
|---|---|---|---|---|
| LOOTA_800 | Potion of Vitality | Vida inicial doble | ya | fácil |
| LOOTA_801 | Crystal Gem | Un cristal de maná extra al empezar | ya | fácil |
| LOOTA_802 | Justicar's Ring | El poder cuesta (1) menos | ya | media |
| LOOTA_803 | Scepter of Summoning | Esbirros de 5+ cuestan (5) | ya | fácil |
| LOOTA_804 | Small Backpacks | Roba 2 al empezar | ya | fácil |
| LOOTA_818 | Grommash's Armguards | Armas cuestan (1) | ya | fácil |
| LOOTA_824 | Khadgar's Scrying Orb | Hechizos cuestan (1) menos | ya | fácil |
| LOOTA_825 | Robe of the Magi | Daño con hechizos +3 | ya | fácil |
| LOOTA_828 | Captured Flag | Tus esbirros +1/+1 | ya | fácil |
| LOOTA_831 | Glyph of Warding | Esbirros enemigos cuestan (1) más | ya | fácil |
| LOOTA_832 | Cloak of Invisibility | Sigilo permanente | ya | media |
| LOOTA_833 | Mysterious Tome | Juega 3 secretos al azar | ya | media |
| LOOTA_845 | Totem of the Dead | Últimos alientos dos veces | ya | fácil |
| LOOTA_846 | Battle Totem | Gritos de batalla dos veces | ya | fácil |

### Dalaran Heist (DALA_7xx): 14 de 16

| Id | Nombre | Efecto (resumen) | Motor | Dificultad / motivo |
|---|---|---|---|---|
| DALA_728 | Recycling | Al morir un esbirro tuyo, +2 de armadura | sí | fácil |
| DALA_731 | Rocket Backpacks | Tus esbirros tienen Embestida | sí | fácil (aura de tablero) |
| DALA_733 | Emerald Goggles | La carta de más a la izquierda de tu mano cuesta (2) menos | sí | fácil (aura de mano) |
| DALA_735 | Robes of Gaudiness | Tus cartas cuestan la mitad, pero solo podés jugar 2 por turno | no | **difícil**: el motor no tiene costo "a la mitad" (sus modificadores suman, restan, multiplican o fijan) ni un tope de cartas jugadas por turno; harían falta dos reglas nuevas y revisar la predicción del cliente |
| DALA_736 | Stargazing | Poder de héroe dos veces por turno y (1) menos | sí | media (se re-habilita después del primer uso, como Garrison Commander) |
| DALA_737 | Resourcefulness | Al empezar, equipa un arma al azar con +1/+1 | sí | fácil (pool de Blingtron 3000) |
| DALA_738 | A Prince's Ring | Reemplaza tu poder por uno de Caballero de la Muerte al azar | sí | media (los 9 poderes de los héroes DK de Frozen Throne, como lista la wiki) |
| DALA_739 | Book of Wonders | Mezcla 10 Scrolls of Wonder (LOOT_106t) en tu mazo | sí | media; ver "Para revisar" |
| DALA_740 | Wondrous Wisdomball | "De vez en cuando da buenos consejos" | no | **no viable**: son unos 15 comportamientos con condiciones y probabilidades que la wiki no documenta (y suben según la ronda); habría que inventarlos |
| DALA_741 | Togwaggle's Dice | Al final de tu turno, costo al azar para toda tu mano | sí | media; rango supuesto 0–10 (ni el texto ni la wiki lo dicen). Cada tirada reemplaza la anterior |
| DALA_743 | Dr. Boom's Remote | Al empezar, invoca 3 Boom Bots | sí | fácil; el enchantment "Sleepy" (DALA_743e, sin texto) no se usa |
| DALA_744 | Hagatha's Embrace | Al empezar tu turno, +1/+1 a un esbirro al azar de tu mano | sí | fácil |
| DALA_745 | The Hand of Rafaam | Al empezar, el rival recibe 2 cartas "Cursed!" | sí | fácil |
| DALA_746 | Elixir of Vigor | Al jugar un esbirro, mezcla 2 copias que cuestan (1) | sí | fácil (usa el enchantment genérico del cliente GBL_001e "Cost = 1", registrado acá) |
| DALA_747 | Elixir of Vim | Robás 2 cartas extra por turno; inmune a la fatiga | sí | media (regla nueva `FatigueImmunityRules`; los 2 extra se roban al empezar el turno) |
| DALA_748 | Elixir of Vile | Tus hechizos cuestan vida en vez de maná | sí | fácil (el aura de Cho'gall) |

### Monster Hunt (GILA): 9 de 14

| Id | Nombre | Efecto (resumen) | Motor | Dificultad / motivo |
|---|---|---|---|---|
| GILA_414 | Companionship | Tus Bloodhounds +2 de ataque | no | fuera: los Bloodhounds son del poder de Houndmaster Shaw |
| GILA_415 | Lunar Signet | Al jugar un esbirro, se dispara su Último aliento | sí | fácil |
| GILA_506 | First Aid Kit | Al final de tu turno, 2 de vida a todos tus personajes | sí | fácil |
| GILA_511 | Sticky Fingers | Las cartas que no empezaron en tu mazo cuestan (1) menos | sí | fácil (la condición de Leyline Manipulator) |
| GILA_513 | Cult of the Wolf | Poder dos veces por turno y (1) menos | sí | media (igual que Stargazing) |
| GILA_602 | Victorious Rally | Al disparar tus Cañones... | no | fuera: Cañones de Darius Crowley |
| GILA_603 | Tactical Reinforcements | Al disparar tus Cañones... | no | fuera: Cañones de Darius Crowley |
| GILA_605 | Dragonfire Ammo | Tus Cañones hacen 1 más | no | fuera: Cañones de Darius Crowley |
| GILA_607 | Pillage the Fallen | Si tu arma se destruye, equipa una al azar | sí | media: solo si el héroe queda sin arma (si no, reemplazar un arma por otra entraba en un ciclo sin fin; lo encontró la prueba al azar) |
| GILA_805 | Entrenchment | Tus esbirros +2 de vida | sí | fácil |
| GILA_813 | Expedite | Tus esbirros cuestan (1) menos | sí | fácil (aura de mano: vale también para los que entren después) |
| GILA_814 | Caltrops | Cuando el rival juega un esbirro, 1 de daño | sí | fácil |
| GILA_911 | Rewind | Si tu héroe muere, reinicia la pelea y se quita del mazo | no | **no viable en el motor**: es lógica de la run (reiniciar la pelea, sacar el tesoro); se podría hacer en `RunEngine`/plugin, no es un efecto de carta |
| GILA_913 | Double Time | Tu primer hechizo de cada turno se lanza otra vez (objetivos al azar) | sí | media (el lanzamiento al azar de Yogg-Saron; la copia no vuelve a disparar el tesoro) |

### Rumble Run (TRLA): 0 de 9

TRLA_801 a TRLA_809 (Sacred Ritual, Favor of the Gods, Fortified Spirit, Everlasting Devotion, Pact with the Loa, Wrath of
the Loas, Boon Reaper, Roaring Edifice, Windfall Blessing): **fuera**. Todos modifican los Shrines, que solo existen en
Rumble Run (el héroe empieza con uno). No hay otros pasivos de Rumble Run en los datos.

### Tombs of Terror (ULDA): 13 de 16

| Id | Nombre | Efecto (resumen) | Motor | Dificultad / motivo |
|---|---|---|---|---|
| ULDA_005 | Mummy Magic | Tu primer esbirro con Último aliento de cada turno gana Reencarnación (texto 37.0) | sí | fácil |
| ULDA_007 | Crook and Flail | Al lanzar un hechizo, un esbirro de tu mazo entra al campo | sí | fácil (Recruit) |
| ULDA_009 | Unlocked Potential | Al empezar, ataque = vida en los esbirros de mano y mazo | sí | fácil |
| ULDA_011 | VIP Membership | Las tabernas que visitás mejoran | no | fuera: tabernas de Tombs of Terror |
| ULDA_014 | Disks of Legend | Al jugar un legendario, invoca una copia | sí | fácil |
| ULDA_042 | Darklight Torch | Tras jugar una carta de costo par, el poder se refresca y cuesta (0) ese turno | sí | media (costo con el que se jugó) |
| ULDA_045 | Primordial Bulwark | Bloquea un daño letal y hace 20 al héroe rival (una vez) | sí | media (el trigger queda en el tesoro apartado, como el aura de Battle Totem; la forma de secreto ULDA_045t se agotaría en tu propio turno) |
| ULDA_046 | Band of Bees | Tus esbirros de costo 2 o menos tienen Veneno | sí | fácil |
| ULDA_101 | Band of Scarabs | Esbirros enemigos −1 de ataque | sí | fácil |
| ULDA_102 | Disks of Swiftness | El rival pasa sus 2 primeros turnos | no | **difícil**: el motor solo termina un turno después de una acción del jugador (`AutoPlayRules`); no hay "saltear turno" ni cómo mostrarlo en el cliente |
| ULDA_103 | Alchemist's Stone | Tras jugar una carta de costo impar, tu mano cuesta (1) menos | sí | fácil |
| ULDA_116 | Ever-Changing Elixir | Al final de tu turno, un esbirro tuyo se transforma en uno que cuesta (1) más | sí | fácil (la transformación de Evolve) |
| ULDA_117 | Scroll of Nonsense | Daño con hechizos +10, pierde 1 al final de cada turno tuyo | sí | media (cuenta en el enchantment; se va al llegar a 0) |
| ULDA_205 | Lucky Spade | Tras Descubrir, 2 copias más, todas (2) menos | no | **difícil**: el motor no tiene un evento "después de Descubrir" (Dwarven Archaeologist, ULD_309, tampoco está implementado) |
| ULDA_208 | Titanic Ring | Tus esbirros +1 de vida y Provocar | sí | fácil |
| ULDA_508 | Robes of Diminishing | Al robar un hechizo, cuesta (0) ese turno | sí | fácil |

### Galakrond's Awakening, Book of Heroes, Book of Mercenaries

- Galakrond's Awakening (YOD/DRGA) no tiene tesoros. El cliente tiene una variante de Wondrous Wisdomball (DRGA_011) que no
  está en `facts`.
- Book of Heroes / Book of Mercenaries: no hay filas en `facts` ni tesoros en el cliente.

### Duels (PVPDR_*): 58, cartas definidas en código

El cliente 37.0 tiene unos 100 pasivos de Duels, pero **no tienen fila en `facts`** y las reglas del repo prohíben agregar
datos sacados del cliente. La salida es un paso de carga aparte y aditivo, `engine/SabberStoneCore/src/Loader/RemixCodeCards.cs`
(lo llama `CardLoader.Load` después del overlay del cliente y antes de los módulos de efectos): cada carta lleva solo el
id del cliente, un AssetId sintético en el rango reservado del remix (desde 900 000 000, solo se agrega al final) y los tags
que elige el remix (tipo, costo 0, clase neutral). Sin nombre ni texto: el cliente dibuja los suyos. El plugin pide el dbf
real al cliente (`NativeRunModes.Dbf`). Son no coleccionables y fuera de los pools al azar (lo prueba `duels-passives`).

Efectos en `.../DungeonRun/DuelsPassives.cs` (primera tanda) y `DuelsPassives.SecondBatch.cs` (segunda), pruebas en
`tests/engine-proof/DuelsPassivesProof.cs`: grupos `duels-passives` (la primera tanda, las cartas de código y los pools) y
`duels-passives-2` (la segunda), cada pasivo en la pelea recién empezada y después de un snapshot.

Primera tanda:

| Id | Nombre | Qué hace | Set |
|---|---|---|---|
| PVPDR_SCH_Passive11 | Rocket Backpacks | el primer esbirro de cada turno tiene Embestida (no es el DALA_731) | tempo |
| PVPDR_SCH_Passive39 | The Floor is Lava | al primer esbirro de cada turno: 1 de daño y +2 de ataque | tempo |
| PVPDR_SCH_Passive23 | Fireshaper | después de un hechizo, 1 de daño a un enemigo al azar (cuenta el Daño de hechizos) | arcano |
| PVPDR_SCH_Passive14 | Crystal Gem | un cristal de maná temporal extra en los dos primeros turnos | tempo |
| PVPDR_AV_Passive04 | Shadowcasting 101 | el primer esbirro de cada turno deja en la mano una copia 1/1 que cuesta (1) | ejercito |
| PVPDR_AV_Passive23 | Bronze Signet | al robar un esbirro, una copia a la mano | ejercito |
| PVPDR_AV_Passive30 | Ring of Refreshment | después de un hechizo, el poder de héroe se renueva | poder |
| PVPDR_SW_Passive_03 | Greedy Gains | tus esbirros tienen +2/+2 y cuestan (2) más | ejercito |
| PVPDR_SW_Passive_04 | Meek Mastery | tus esbirros neutrales tienen +1/+1 y cuestan (1) menos, no menos de (2) | ejercito |
| PVPDR_BAR_Passive11 | Special Delivery | el primer esbirro con Embestida de cada turno se copia con 1 de vida | tempo |
| PVPDR_BAR_Passive06 | Hold the Line | tus esbirros con Provocar tienen +3 de ataque en el turno rival | guardia |
| PVPDR_REV_Passive2 | Ring of Haste | el tercer esbirro que jugás en un turno cuesta (1) | tempo |
| PVPDR_SCH_Passive19 | Cannibalism | cuando muere un esbirro tuyo, sus vecinos ganan +1 de ataque | ejercito |
| PVPDR_TSC_Passive5 | Cookie's Ladle | después de tu primer Múrloc de cada turno, robás un Múrloc | ejercito |


Segunda tanda: todos los "fáciles" del inventario de Duels (variantes de tesoros que ya están, auras y triggers, y los de
escuela de hechizo), menos los cinco repetidos y cinco que resultaron necesitar algo más (abajo).

| Id | Nombre | Qué hace | Set |
|---|---|---|---|
| PVPDR_SCH_Passive17 | Recycling | después de que muere un esbirro tuyo, 1 de armadura | guardia |
| PVPDR_SCH_Passive10 | Lunar Band | el primer esbirro con Último aliento de cada turno lo dispara al jugarse | ecos |
| PVPDR_SCH_Passive07 | Robes of Shrinking | un hechizo robado cuesta (1) menos ese turno | arcano |
| PVPDR_SCH_Passive09 | Robe of the Apprentice | Daño de hechizos +1 | arcano |
| PVPDR_SW_Passive20 | Ever-Changing Elixir | al final de tu turno, un esbirro tuyo se transforma en uno que cuesta (2) más | ejercito |
| PVPDR_DMF_Passive02 | Sticky Fingers | las cartas que no empezaron en tu mazo cuestan (1) menos, no menos de (1) | tempo |
| PVPDR_AV_Passive03 | Ring of Phaseshifting | después de jugar un esbirro legendario, uno legendario al azar a la mano, (1) menos | ejercito |
| PVPDR_AV_Passive27 | Battle Stance | tu héroe tiene +2 de ataque en tu turno | poder |
| PVPDR_AV_Passive34 | Sunstrider's Crown | el tercer hechizo de cada turno cuesta (1) | arcano |
| PVPDR_AV_Passive37 | Small Backpacks | al empezar, robás 2 | tempo |
| PVPDR_SCH_Passive05 | Rhonin's Scrying Orb | el primer hechizo de cada turno cuesta (1) menos | arcano |
| PVPDR_SCH_Passive08 | Small Pouches | al empezar, robás 1 | tempo |
| PVPDR_SCH_Passive12 | Emerald Goggles | la carta de más a la izquierda cuesta (2) menos, no menos de (1) | tempo |
| PVPDR_SCH_Passive18 | All Shall Serve | la primera vez que muere un Demonio tuyo en un turno, robás un esbirro con +1 de ataque | ejercito |
| PVPDR_SCH_Passive20 | Dragon Affinity | el primer Dragón de cada turno cuesta (1) menos | tempo |
| PVPDR_SCH_Passive21 | Dragonblood | la primera vez que muere un Dragón tuyo en un turno, +1/+1 a los esbirros de la mano | ejercito |
| PVPDR_SCH_Passive32 | Sandy Surprise | un esbirro de (3) o menos que jugás gana Sigilo | tempo |
| PVPDR_SCH_Passive34 | Staking A Claim | después de tu primera carta con Descubrir del turno, +1 de ataque a tus esbirros | ejercito |
| PVPDR_SCH_Passive36 | Starving | la primera vez que muere una Bestia tuya en tu turno, robás 1 | ecos |
| PVPDR_BAR_Passive01 | Rally the Troops | después de tu primera carta con Grito de batalla del turno, robás 1 que cuesta (2) menos, no menos de (1) | ecos |
| PVPDR_BAR_Passive02 | All Together Now | tus cartas con Grito de batalla cuestan (1) menos, no menos de (2) | ecos |
| PVPDR_BAR_Passive03 | Righteous Reserves | después de tu primer esbirro con Escudo divino del turno, otro esbirro tuyo gana Escudo divino | guardia |
| PVPDR_BAR_Passive05 | Endurance Training | tus esbirros con Provocar cuestan (2) menos, no menos de (1) | guardia |
| PVPDR_BAR_Passive09 | Conduit of the Storms | al empezar tu turno con Sobrecarga, +2 de ataque ese turno | poder |
| PVPDR_SW_Passive21 | Hagatha's Embrace | al empezar tu turno, +1/+1 a dos esbirros al azar de la mano | ejercito |
| PVPDR_SW_Passive_02 | Inspiring Presence | después de jugar un esbirro legendario, una carta al azar de la mano cuesta (2) menos | ejercito |
| PVPDR_DMF_Passive01 | Grommash's Armguards | al empezar, robás un arma; tus armas cuestan (1) menos | poder |
| PVPDR_TSC_Passive2 | Coil Casting | después de tu primer Naga del turno, un hechizo de (1) al azar a la mano | arcano |
| PVPDR_TSC_Passive4 | Beckoning Bicorn | después de tu primer Pirata del turno, Patches the Pirate a tu mazo | ejercito |
| PVPDR_AV_Passive19 | Mulch Madness | cuando muere un esbirro neutral en tu turno, un cristal de maná temporal | tempo |
| PVPDR_AV_Passive13 | Unstable Magic | después de un hechizo Arcano, un esbirro enemigo al azar se vuelve Oveja | arcano |
| PVPDR_AV_Passive16 | Flames of the Kirin Tor | después de tu primer hechizo de Fuego del turno, un hechizo de Fuego no legendario de tu clase a la mano | arcano |
| PVPDR_AV_Passive20 | Iron Roots | después de un hechizo de Naturaleza, un esbirro tuyo al azar gana +1/+1 y Provocar | guardia |
| PVPDR_BAR_Passive14 | Mending Pools | después de tu primer hechizo de Naturaleza del turno, 2 de vida a todos tus personajes | guardia |
| PVPDR_BAR_Passive15 | Spreading Saplings | después de un hechizo de Naturaleza, invoca un Sapling 1/1 (AT_037t) | ejercito |
| PVPDR_BAR_Passive16 | Arcanite Crystal | después de un hechizo Arcano, una carta de la mano cuesta (1) menos, no menos de (1) | arcano |
| PVPDR_BAR_Passive17 | Arcane Flux | después de tu primer hechizo Arcano del turno, Descubrí una carta de tu clase | arcano |
| PVPDR_BAR_Passive18 | Corrupted Felstone | después de un hechizo Vil, +2/+1 a los esbirros de más a la izquierda y a la derecha de la mano | arcano |
| PVPDR_BAR_Passive19 | Wither the Weak | después de tu primer hechizo Vil del turno, 1 de daño al enemigo con menos vida | arcano |
| PVPDR_BAR_Passive22 | Firekeeper's Idol | después de un hechizo de Fuego, invoca un Flame Elemental 2/2 (UNG_809t1, +1 de ataque) con Embestir (remix 8.44; antes 1/2 y otro a la mano) | ejercito |
| PVPDR_BAR_Passive23 | Flame Waves | al final de tu turno, 2 de daño a los esbirros enemigos por cada hechizo de Fuego del turno | arcano |
| PVPDR_BAR_Passive24 | Invigorating Light | después de un hechizo Sagrado, +1 de vida a todos tus personajes | guardia |
| PVPDR_BAR_Passive25 | Divine Illumination | después de tu primer hechizo Sagrado del turno, Descubrí una carta de tu clase | arcano |
| PVPDR_BAR_Passive27 | Staff of Pain | después de un hechizo de Sombra, 2 de daño a cada héroe | arcano |

Diferencias y notas:

- **Greedy Gains**: "(hasta 10)" se hace así: solo los esbirros de (8) o menos suman (2); uno de (9) queda en (9), no (10).
- **Cannibalism**: el motor guarda el lugar de un esbirro muerto solo si se lo piden (`DeathContextRules.PositionAnchor`,
  como Vaultkeeper). La regla ahora acepta el pedido también en el jugador (un cambio de dos líneas en `CaptureBatch`), y
  el tesoro lo pone en el suyo. Un esbirro tuyo silenciado no guarda su lugar (la regla ignora a los silenciados), así
  que su muerte no da nada.
- **Los "no menos de (N)"** (Emerald Goggles, Sticky Fingers, All Together Now, Endurance Training, Meek Mastery) se
  miran con el costo impreso de la carta, no con el actual: una carta que ya bajó de costo por otra cosa puede quedar
  por debajo del mínimo. Rally the Troops y Arcanite Crystal sí miran el costo actual de la carta. Todos usan la misma
  cuenta (`CostRules.FlooredReduction`; las auras, `FlooredDiscount.Hand`), como Summoning Portal, Arcane Luminary y
  Tae'thelan Bloodwatcher.
- **Rally the Troops** (8.37): el piso es (1), no (2): una carta de (2) robada queda en (1); una de (1) no cambia.
- **Battle Stance** y **Conduit of the Storms**: un encantamiento de un turno que se pone al empezar tu turno.
- **Robe of the Apprentice**: el cliente no tiene encantamiento de jugador para él; el aura de Daño de hechizos vive en
  el tesoro apartado (como Greedy Gains), así que no hay ícono en el tablero.
- **Robes of Shrinking**: también rebaja el robo del primer turno (es un robo).
- **Righteous Reserves**: elige otro esbirro tuyo sin Escudo divino; si no hay, nada.
- **Ring of Phaseshifting** y **Coil Casting** sacan la carta del pool al azar de la partida, de cualquier clase;
  **Flames of the Kirin Tor**, **Arcane Flux** y **Divine Illumination**, solo de la clase del héroe.
- **Afuera por ahora** (necesitan una ficha propia de Duels o una regla nueva): From the Swamp (SCH_Passive24: el Bloated
  Zombie de `facts` es 1/3 con Último aliento, no 1/1), Guardian Light (AV_Passive15: Ancient Guardian), Imp-credible
  Trousers (AV_Passive17: Fel Rift), Glacial Downpour (AV_Passive36: Water Elemental 2/3) y Eerie Stone (BAR_Passive26:
  hace falta saber qué hechizo mató al esbirro).
- Cinco pasivos de Duels repiten tesoros que ya están (Disks of Legend, Elixir of Vigor, Caltrops, Pillage, Band of Bees):
  no se suman.
- Los grupos "regla nueva" y "difícil" del inventario de Duels quedan para otras tandas, con el mismo camino.

## Ids que usa otra parte del remix

`RemixTreasures.cs` (otra sesión, tesoros "multiplicadores" propios del remix) toma la cara de cartas que ninguna run
ofrece: DALA_740 (Wisdomball), GILA_911 (Rewind) y los Shrines de Rumble Run (TRLA_80x). No se cruzan con los 36 de esta
lista; si alguna vez se implementa Wisdomball o Rewind con su efecto original, hay que elegir otra cara para esos.

## Para revisar en el juego

Las pruebas son del motor; estas necesitan mirarse con el cliente:

- **Elixir of Vile**: que el cliente deje arrastrar un hechizo sin maná suficiente y muestre el costo en vida (Cho'gall ya
  usa esa regla, pero no está probado con el pasivo). Toca la predicción del arrastre (AGENTS.md, regla R7).
- **Rocket Backpacks**: que el cliente muestre Embestida y deje atacar esbirros (no al héroe) el turno en que se juega.
- **Emerald Goggles, Togwaggle's Dice, Expedite, Sticky Fingers, Alchemist's Stone, Robes of Diminishing, Darklight
  Torch**: que los costos en mano se actualicen en vivo en el cliente.
- **Stargazing / Cult of the Wolf**: que el botón del poder vuelva a estar disponible después del primer uso.
- **A Prince's Ring**: que el cliente muestre el poder DK nuevo (y que Build-A-Beast, ICC_828p, ande con su pantalla).
- **Dr. Boom's Remote, The Hand of Rafaam, Book of Wonders, Elixir of Vigor**: cartas y esbirros creados al empezar la pelea.
- **Book of Wonders**: un Scroll of Wonder robado lanza un hechizo al azar de todo el juego. La prueba al azar mostró que,
  si ese hechizo queda esperando una elección, el snapshot no se puede volver a cargar ("Suspended effect decision does not
  match its frame") y a veces la respuesta siguiente se rechaza. **Pasa igual sin el tesoro**, con Scrolls en el mazo (es
  lo que hace Deck of Wonders, LOOT_106), así que es un problema previo del motor, no del tesoro. Book of Wonders lo hace
  más probable (10 Scrolls). Si molesta, sacarlo de `passives.json` hasta arreglar el motor.
- **Primordial Bulwark**: no tiene ícono en el tablero (el trigger vive en el tesoro apartado); el bloqueo y los 20 de daño
  se ven solo cuando pasan.
- **Double Time**: que la copia se vea lanzar en el cliente.
- **Duels (PVPDR)**: que el cliente muestre nombre, texto y arte de cada uno en la pantalla de tesoro, en el resumen de la
  run y en el tablero (el motor no tiene nombre ni texto para ellos), y que el dbf que pide el plugin
  (`GameUtils.TranslateCardIdToDbId`) sea el del cliente. Cookie's Ladle y Shadowcasting 101 crean cartas en la mano; Ring
  of Haste y Greedy Gains cambian costos en la mano en vivo; Hold the Line cambia el ataque al pasar el turno.

## Ideas para ampliar después

- Robes of Gaudiness, Disks of Swiftness y Lucky Spade: cada uno necesita una regla nueva del motor (costo a la mitad + tope
  de cartas; saltear turno; evento de Descubrir).
- Rewind: en `RunEngine` (perder la pelea con Rewind = reintentarla y quitar el tesoro).
- Poderes pasivos de jefes (por ejemplo Monstrous Aura "+1/+1 a tus esbirros", Frumiousity, Cannibalism, Made of Coins):
  el brief los dejó afuera por ser el poder fijo de un héroe, pero muchos funcionarían como reliquia. Son Hero Powers en el
  cliente, así que la pantalla de tesoro los mostraría con otra forma.
- Duels (PVPDR): más tandas por el mismo camino (`RemixCodeCards` + `DuelsPassives.cs`).
