# Jefes de Tombs of Terror (remix.9, tanda 2; completada en R9)

- **Motor:** `engine/.../DungeonRun/TombsOfTerrorBosses.cs`, registrado en `DungeonRunCards.cs` con una línea. Usa las
  formas de poder de `BossHelpers` (en `MonsterHuntBosses.cs`). Los jefes de R9 están en el bloque "Second pass".
- **Pruebas:** `tests/engine-proof/MonsterHuntTombsBossesProof.cs`, grupo `--tombs-of-terror-bosses-only`, con un
  chequeo por poder.
- **Datos:** `tombs-of-terror-bosses.json`.
- **No entra en remix.7**, igual que Monster Hunt (ver `monster-hunt.md`).
- **Suite `runs`:** pasa con la línea de remix.8 y los cuatro archivos (430/430 entradas de jefe; ver `monster-hunt.md`).

Solo se usan los poderes normales (`p`). Las fases (`h2`, `h3`) y las versiones heroicas (`px`) no entran.

## Hechos: 64

Los datos de las cartas dan 10 de vida a todos los jefes de Uldum. Por eso la ronda sale de la fuerza del poder, no de
la vida de retail.

| Ronda | Jefes |
|---|---|
| 1 | Snakeflinger Scalesnout, Suspicious Palm Tree, Beetle Herder Zenda, Edra, Water-Toting Murlocs, Runaway Ruby |
| 2-3 | Cardish, Squeamlish, Demolisher 3V-11, Terraviss, Lt. Herring, Ichabod, Twizzleflux, Sothis, Colossus of the Sun, Skarik, Thudd Lockspring, Ol' Toomba, Pillager Drasar, Alda Petrik, Totally Normal Jar, Craz, Taskmaster Maru, Janak, Sand Puffer Frog, Winged Guardian, Dire Bat, Weaponized Wasp, Ammunae, Glack the Scorpid, Mister Chu, Sinkhole, Kham, Illidara Sunsdawn, Kasa Softspeaker, Trap Room, Siamat, Avozu, Gorebite, Armadillobot |
| 4-5 | Nash, R.O.B.O.L.D., Ozara, Dovo Fastfuse, Jolene Knottley, Belloc Brightblade, Thrud, Rajh, Tarkus, Octosari, Earthrager Ptah, Sandshaper Rhogi, Ilza Grimdrum, Kyriss, Vessina, Isiset, Setesh |
| 6-7 | Battrund, Ermavar, Wildtooth, Zaraam, General Husam, High Prophet Barim, Lich Baz'hial |

- **Mazos:** fijos, como en Monster Hunt. Los de R9 se generaron solo para sus filas; los anteriores no cambiaron.
  - **Kham** prefiere armas (`prefer [187]`, Durabilidad): 11 armas en el mazo.
  - **Gorebite** suma el pool `druid-jungle-king` a `warrior-weapons`: 5 armas.
- **Ids:** el Ol' Toomba de Uldum es `ol-toomba-uldum`, porque Dalaran ya tiene un `ol-toomba`.
- **Decisiones de diseño:**
  - **Rajh:** el +3 de daño de hechizos va en el héroe, no en el jugador. Un encantamiento de un turno sobre el jugador
    rompe la limpieza del fin de turno.
  - **Ozara:** el disparador de Sobrecarga se ejecuta en el acto (`FastExecution`, como LOOT_064). Si no, la tarea queda
    en la cola y no se invoca el diablo.
  - **Zaraam:** el daño es el `TAG_SCRIPT_DATA_NUM_1` del poder. La carta lo trae en 1, y sube 1 por cada esbirro propio
    que muere. Es un poder activo con disparador: `BossRules.MarkStandingTrigger`.
  - **Ol' Toomba, Jolene:** copian una carta al azar de la mano del jugador. Jolene solo copia hechizos.
  - **Thrud:** roba de verdad, con `Generic.DrawFrom`: la carta sale del mazo del jugador.
  - **Nash:** invoca un esbirro muerto de cualquiera de los dos lados. Desde R9 cuenta solo los que murieron (en el
    cementerio con `ToBeDestroyed`); antes contaba también los descartados.
  - **Pillager Drasar:** +1/+1, escudo divino o provocar, una de las tres al azar.
  - **Octosari:** el poder solo se puede usar con 8 o más esbirros en la mesa.

### R9: los 20 que faltaban (17 en la run, 3 solo en el motor)

Datos de la wiki: Baz'hial arranca en 20; Avozu arranca en 1 y sube 1; Setesh pega 2 al final del turno del dueño;
Isiset copia el primer hechizo de cada turno; la trampa de Sinkhole es `ULDA_030`; el sirviente de Siamat es `ULDA_026`.

- **Glack (05):** el esbirro marcado muere al recibir daño (`ULDA_BOSS_05e`).
- **Mister Chu (06):** si el héroe mata un esbirro al atacar, se equipa un arma al azar (pool estilo Blingtron).
- **Sinkhole (08):** baraja `ULDA_030` en el mazo rival. Al robarla, quema las 2 cartas de arriba y se roba otra
  (`TopdeckTask`, como `DALA_Warrior_HP2t`).
- **Kham (20):** sigilo mientras tenga un arma. No es un aura (el motor no aplica Sigilo por aura): un disparador múltiple
  sincroniza el sigilo al equipar, jugar, lanzar, atacar y al empezar y terminar cada turno.
- **Illidara (21):** cada carta con Descubrir que se juega da +1/+1 a todos los esbirros.
- **Runaway Ruby (33):** 1 de daño al esbirro del medio de cada mesa (a los dos del medio si son pares).
- **Earthrager Ptah (35):** destruye un esbirro con 2 o menos de vida y a sus vecinos.
- **Kasa (36):** +1 de ataque este turno y ataca hasta 3 esbirros enemigos distintos al azar. Para si el héroe muere.
- **Trap Room (44):** pone en juego un secreto al azar de la mano o el mazo que no esté ya activo.
- **Sandshaper Rhogi (42):** baraja una copia de un esbirro enemigo en su mazo; al robarla, se invoca.
- **Ilza (48):** cada jugador saca un esbirro del mazo a la mesa, y el del jefe ataca al rival.
- **Lich Baz'hial (52):** cura 20, y 1 menos por cada esbirro que muere (nunca menos de 0).
- **Kyriss (61):** 1 de daño y salta a un vecino en pie al azar hasta que muera un esbirro (tope de 20 golpes).
- **Vessina (63):** los hechizos del jefe cuestan 2 menos y cada uno le deja Sobrecarga (1). La Sobrecarga no se puede
  poner por aura (el motor la lee de la carta), así que un disparador al lanzar suma 1 a la que se debe.
- **Siamat (66):** invoca `ULDA_026` con Provocar, Embestida, Viento furioso o Escudo divino al azar.
- **Isiset (69):** el primer hechizo de cada turno (de cualquiera) vuelve a la mano de quien lo lanzó.
- **Setesh (72):** maldice un esbirro enemigo: al final del turno de su dueño, 2 de daño a ese héroe.
- **Avozu (75):** daño que arranca en 1 y sube 1 por uso; vuelve a 1 cuando mata.
- **Gorebite (77):** suma el ataque del héroe otra vez este turno.
- **Armadillobot (79):** un Mecánico propio gana +2 de ataque este turno y ataca a un esbirro enemigo al azar.
- **Solo en el motor (con prueba):** Zafarr (02) y Kasmut (51), porque los paquetes casi no tienen esbirros con
  Reencarnar; Vera Ridley (03), porque los paquetes de guerrero no dan lacayos.
- **Decisiones propias:** Kyriss salta en la misma mesa; Armadillobot apunta a un Mecánico propio; Chu cuenta solo
  ataques del héroe; en Ilza ataca el esbirro del jefe; Vera sube 1 por lacayo (la wiki no dice cuánto).
- **Arreglo del motor (compartido):** las opciones del poder de héroe no filtraban por `Card.SourceTargetingPredicate`, y
  las cartas jugadas sí (`Controller.Options`). Lo necesitan Ptah y Armadillobot.

## Salteados (15) y por qué

- **Lores de la plaga (37-40, 67):** jefes finales con varias fases y 300 de vida.
- **Bazaar Bob (99):** tabernero, sin poder.
- **Pyramad (12):** Descubrir; el motor no tiene la elección para jefes.
- **Sword Dancer Sirinell (14):** baraja de nuevo el arma destruida con sus encantamientos.
- **Sazin (28):** cambia esbirros de mano y mesa en los dos lados.
- **Jythiros (58):** adivinanza, una elección del cliente.
- **A Beautiful Oasis (62):** la ilusión que descarta no tiene id en los datos.
- **Zafarr (02), Vera (03), Kasmut (51):** implementados, fuera de la run (ver arriba).
- **Variantes:** fases y versiones heroicas.

## Fuentes

Las 64 URLs están verificadas en la wiki (`sourceChecked: true`). Se corrigieron 7 de las viejas; 5 de las nuevas
(Glinda, Vessina, Siamat, Isiset y Setesh) usan el sufijo `_(boss)`.

## Tablas de IA

`ULDA_BOSS_36p` (Kasa) entró en `TriggerValueData.HeroPowerAttack`, generado con `TriggerProbe.ArmingHeroPowers`.
Ninguna fila existente cambió.

## Para mirar en el juego

- Retrato e intro de los 64.
- **Rajh:** el número de daño de hechizos en el héroe.
- **Zaraam, Avozu, Baz'hial:** que el número del texto cambie con cada uso o muerte.
- **Belloc, Ol' Toomba, Jolene, Isiset:** las copias en la mano.
- **General Husam:** la embestida que da el aura.
- **Kham:** el sigilo del héroe al equipar y al perder el arma.
- **Kasa, Ilza, Armadillobot:** los ataques forzados, uno por uno.
- **Sinkhole:** la trampa al robarla (se lanza sola y se roba otra).
- **Trap Room:** el secreto que aparece en el héroe del jefe.
- **Vessina:** la Sobrecarga en los cristales del jefe.
