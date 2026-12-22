# Jefes de Monster Hunt (remix.9, tanda 2; completada en R9)

- **Motor:** `engine/.../DungeonRun/MonsterHuntBosses.cs`, registrado en `DungeonRunCards.cs` con una línea.
  - Las formas de poder compartidas (con o sin objetivo, pasivas, encantamientos, aura pasiva, ataque forzado, vecinos)
    están en `BossHelpers`, en el mismo archivo. Las usa también Tombs of Terror.
  - Los 7 jefes de R9 están en el bloque "Second pass", al final de `Apply`.
- **Pruebas:** `tests/engine-proof/MonsterHuntTombsBossesProof.cs`, grupo `--monster-hunt-bosses-only`, con un chequeo
  por poder.
- **Datos:** `monster-hunt-bosses.json`, con la ronda, la fuente, los paquetes de tema y el mazo de cada jefe.
- **No entra en remix.7.** remix.7 elige sus archivos con `--adventure-files dalaran,naxx-brm`. Para sumar este lote:
  `--adventure-files dalaran,naxx-brm,monster-hunt,tombs-of-terror`, o `--adventure-bosses` (carga todos los
  `*-bosses.json`).
- **Suite `runs`** (2026-12-05), con la línea de remix.8 y los cuatro archivos: `PASS runs (59676 checks)`, 430/430
  entradas de jefe. Con `--adventure-bosses` (también Kara/LoE): `PASS (59937 checks)`.

Solo se usan los poderes normales (`p`). Las fases (`h2`) y las versiones heroicas (`px`) no entran.

## Hechos: 47

Las rondas siguen la vida de retail:
- 10-15 de vida: ronda 1.
- 20-30: rondas 2-3.
- 35-50: rondas 4-5.
- 60 o más: rondas 6-7.

La vida en la run es la de base de su primera ronda (`baseHealth`: 10, 20, 35 o 50).

| Ronda | Jefes |
|---|---|
| 1 | A Mangy Wolf, Rottooth, Ravencaller Cozzlewurt, Gobbles |
| 2-3 | Cutthroat Willie, Groddo, Manhunter Ivan, Blood Witch Gretta, Gnarlroot, Niira, Chupacabran, Griselda, Wharrgarbl, Baran the Blind, Doctor Sezavo, The Mute, The Whisperer |
| 4-5 | Grubb, Sazzmi, The Scarecrow, Inquisitor Hav'nixx, Splintergraft, Cultist S'thara, Vitus, Shudderwock, Garrow, Crooked Pete, Cragtorr, Azalina, Gustave, Sephira, Winslow Tobtock, Plaguemaster Rancel, Gnomenapper, Gravekeeper Damph, Glinda Crowskin, Grum, Ratcatcher Hannigul |
| 6-7 | Experiment 3C, Forlorn Lovers, Infinite Toki, Face Collector, Raeth Ghostsong, Lord Godfrey, Captain Shivers, Hagatha, Brushwood Centurion |

- **Mazos:** 30 cartas fijas, de paquetes de botín de la clase del jefe. Siguen la curva de `deckRules` y la preferencia
  por raza, keyword o hechizos.
  - Se regeneran con `make_bosses.py --adventure-decks`.
  - Ese comando reescribe todos los `*-bosses.json`. Si cambiaron los paquetes, cambia también los mazos de remix.7.
  - Los mazos de los 7 de R9 se generaron solo para sus filas (`generate_decks` es determinista por id). Los mazos
    anteriores no cambiaron.
- **Decisiones de diseño:**
  - **Hagatha** es la jefa final de Monster Hunt (100 de vida en retail). Acá va en las rondas 6-7, con 50 de vida y su
    Embrujar de Bosque Negro (`GIL_504h`, ya implementado). La ronda 8 queda para los finales de Kobolds.
  - **Crooked Pete:** solo la primera fase. Sigilo hasta su próximo turno, como Power Overwhelming al revés.
  - **Shudderwock:** sus gritos de batalla dobles valen para los dos jugadores, como dice el texto.
  - **Raeth Ghostsong:** el poder vuelve a estar listo si su daño mata algo. Es un poder activo con disparador:
    `BossRules.MarkStandingTrigger`.
  - **Inquisitor Hav'nixx:** la mitad de la vida actual del héroe, redondeada para arriba. La armadura no se toca.
  - **Winslow Tobtock:** cada jugador baraja la mano en su mazo y roba la misma cantidad.

### R9: los 7 que faltaban

- **Gnomenapper (26):** transforma un esbirro enemigo en la bolsa `GILA_BOSS_26t`. La bolsa guarda el dbf del esbirro en
  `TAG_SCRIPT_DATA_NUM_1`, y su estertor lo devuelve.
- **Brushwood Centurion (41):** en orden de juego, cada esbirro en pie de los dos lados ataca a un esbirro rival en pie al
  azar (dice la wiki). El ataque forzado es `BossHelpers.ForcedAttack`: no gasta el ataque del turno ni cuenta como
  opción jugada.
- **Gravekeeper Damph (43):** dispara dos veces el estertor de cada esbirro en mesa, de los dos lados, en orden de juego.
- **Glinda Crowskin (49):** inmune mientras tenga un esbirro (aura `Restless` con condición sobre el héroe).
- **The Whisperer (50):** Eco en los hechizos de las dos manos (aura de manos, `ECHO`).
- **Grum (58):** cualquier esbirro va al mazo de su dueño, como carta nueva y 4 más barata (`GILA_BOSS_58e`).
- **Ratcatcher Hannigul (67):** cuando muere un esbirro, los vecinos en pie ganan +1 de ataque. Los vecinos se leen
  antes de sacar al muerto de la mesa (`FastExecution`).
- **Decisiones propias:** Grum puede apuntar a cualquier esbirro. La bolsa de Gnomenapper solo apunta a enemigos.

## Salteados (1) y por qué

- **Beastly Pete (52h2):** es la segunda fase de Crooked Pete.

## Fuentes

Las 47 URLs están verificadas en la wiki (`sourceChecked: true`). Se corrigieron 6 que necesitaban el sufijo
`_(boss)`. El texto de cada poder sale de los datos de las cartas (`facts/`).

## Tablas de IA

`GILA_BOSS_26t` entró como fila nueva en `plugin/Npc/DeathValueData.cs`, generada con `DeathProbe`. Ninguna fila
existente cambió.

## Para mirar en el juego

- Retrato e intro de los 47.
- **Cutthroat Willie, Experiment 3C:** el robo durante el poder.
- **Raeth:** que el poder se vea listo de nuevo después de matar.
- **Winslow:** que las dos manos se vean bien al barajar y robar.
- **Infinite Toki:** el esbirro con Megaviento furioso muere al final del turno.
- **Brushwood:** los ataques forzados se tienen que ver como ataques, uno por uno.
- **Gnomenapper:** la bolsa en la mesa, y el esbirro que vuelve al morir.
- **Glinda:** el brillo de inmune en el héroe, y que se apague cuando no le quedan esbirros.
- **The Whisperer:** el borde de Eco en los hechizos de tu mano.
- **Grum:** la carta barajada con costo 4 menos cuando se roba.
