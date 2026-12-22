# Ascension y reliquias de jefe: spec para el motor de la run

Diseño de la sesión de jefes (2026-12-05). Datos: `ascension.json` y `relics.json` en esta carpeta. Lo implementa quien
es dueño de `plugin/Runs/` (remix-card-remove). Acá nada toca `plugin/`.

## 1. Los niveles

Hay 6 niveles. Cada uno suma su modificador a los de los niveles anteriores: Ascension 5 trae los modificadores 1 a 5.
Ganar una run en el nivel N, con cualquier clase, desbloquea el nivel N+1. Ascension 0 es el remix de base: la curva de
vida de `README.md` y el jefe final con su reliquia.

| Nivel | Antes | Modificador | Campo en `ascension.json` |
|---|---|---|---|
| 1 | 3 | Los jefes de las rondas 6 y 7 arrancan con su reliquia | `bossRelicRounds: [6, 7]` |
| 2 | 5 | La ronda 3 ya no ofrece tesoro activo | `dropRewards: [{round: 3, reward: activeTreasure}]` |
| 3 | 6 | Los jefes tienen +25 % de vida (rondas 2 a 8) | `bossHealthPercent: 25` |
| 4 | 8 | Los jefes de la ronda 5 arrancan con su reliquia | `bossRelicRounds: [5]` |
| 5 | 8 | El jefe final tiene dos reliquias | `finalBossRelics: 2` |
| 6 | 7 | Los jefes de las rondas 4 a 8 arrancan con 1 cristal de maná más: el único nivel donde el jefe tiene más maná que vos | `bossStartingManaBonus: {fromRound: 4, mana: 1}` |

Remix 8.76 (usuario, 16/12/2026: "igualemos las condiciones"): el maná del jefe pasó del 4 al 6. Remix 8.77 (usuario, 16/12/2026): ningún nivel muestra
menos tesoros ("hay que sacar eso, no me gusta"); el 8 de antes quedó repartido entre el 4 y el 5. `was` sigue siendo el
número que lee una partida de antes (7 → 4, 8 → 5, 9 → 6), no el modificador que tenía.

Hasta remix 8.71 eran 10. El 1, el 2 y el 10 sumaban afijos de jefe (el 10, una anomalía hostil) y el 4 no tenía nada: sin
afijos ni anomalías no cambiaban nada, y el usuario pidió sacarlos (16/12/2026). `was` guarda el número de antes, para que
una partida guardada en el nivel 7, 8, 9 o 10 siga en el 4, 5, 6 o 6 (`RunRemixOptions.AscensionOf`). El motor todavía lee
los campos de los niveles que se fueron (`bossAffixes`, `untilAnomalies`, `hostileAnomaly`, `lootOptions`); lo que sigue de
esta spec habla con los números de antes.

Reglas de combinación:
- `bossHealthPercent` vale el del nivel más alto que lo define (hoy solo el 6).
- `bossAffixes` se suma: cada nivel agrega sus puntos al presupuesto de las rondas desde `fromRound` (ver
  `README.md`, "Afijos de jefe"). En el nivel 10 sin anomalías, la ronda 6 tiene 16 + 2 + 4 = 22 puntos.
- `bossRelicRounds` sí se suma: es la unión de las rondas de `relics.json` (`defaultRounds`, que es `[8]`) y las de cada
  nivel. En el nivel 8 son las rondas 5, 6, 7 y 8.
- El resto de los campos: vale el valor del nivel más alto que lo define.
- La vida final del jefe es `round(vida de base x (100 + pct) / 100)`, con tope de 1000. La vida de base es `"health"`
  del jefe, o la de su héroe si no tiene. Redondear a 5, como `make_bosses.py`.

## 2. Datos en la definición

`make_remix.py --boss-relics --ascension` escribe todo. El parser de hoy ignora estos campos: la suite `runs` pasa con
ellos.

- Raíz, `"ascension"`: la lista de `ascension.json` (`levels`). Si falta, el modo no tiene Ascension (nivel máximo 0).
- Raíz, `"bossRelics": {"rounds": [8], "count": 1}`: las reliquias de Ascension 0.
- Jefe, `"relics": ["LOOTA_803", "DALA_728"]`: la primera es la suya; la segunda solo la usa un jefe final con
  `finalBossRelics: 2`. Cada id tiene que ser un tesoro pasivo que el motor implementa y el cliente conoce.

`RunDefinition`:
- `RunBoss.Relics` (`IReadOnlyList<string>`, vacía por defecto). Que sea un id de carta válido, como `PlayerHand`.
- `RunDefinition.BossRelicRounds` (`IReadOnlyList<int>`) y `BossRelicCount` (`int`), de `bossRelics`. Por defecto, ninguna
  ronda.
- `RunDefinition.Ascension` (`IReadOnlyList<RunAscensionLevel>`), con los niveles 1..N en orden y sin huecos. Cada nivel
  tiene los campos de la tabla. Una clave que el parser no conoce es un error, para que un typo no quede en silencio.
- Rechazar: un porcentaje fuera de 0..500, `lootOptions` o `treasureOptions` fuera de 1..3, una ronda fuera de 1..8 y un
  `dropRewards` que pida algo que esa ronda no ofrece.

## 3. Estado y save

- `RunState.Ascension` (`int`, 0..10). Se fija en `Start` y no cambia durante la run. `RunEngine.Start(cls, hero, seed,
  ascension = 0)` rechaza un nivel mayor que el máximo de la definición.
- `LocalRunRecord.Ascension`: se guarda solo si no es 0, como `Rerolls`. Si falta, vale 0, así que los saves de hoy
  siguen iguales.
- `LocalRunSlot.AscensionUnlocked` (`int`, 0..10): el nivel más alto que se puede elegir. Al ganar una run en el nivel N
  pasa a `max(actual, min(N + 1, máximo))`. No cuenta una run de debug (`DebugRun`), igual que las victorias.
- `LocalRunSlot.AscensionWins`: por clase, el nivel más alto ganado (`List<LocalRunClassAscension { Class, Level }>`). Es
  para mostrarlo y para logros. No hace falta para desbloquear.
- Validación del save (`LocalProfile` línea ~2321): `0 <= Ascension <= AscensionUnlocked <= 10`.
- Cambiar de nivel no cambia el sorteo. La misma semilla da los mismos jefes y las mismas ofertas en cualquier nivel
  (salvo cuántas opciones se muestran), así que dos runs se pueden comparar.

## 4. Dónde se aplica cada modificador

`RunEngine.Modifiers(state)` calcula una vez los modificadores del nivel. Lo usan:

| Modificador | Dónde |
|---|---|
| Vida del jefe | `RunEncounterSpec.ToSpec`: `NpcStartingHealth`. `RunSaveData`: `NextBossHealth`, con el mismo cálculo (en la pantalla y en la vista previa de la ronda 1, con el nivel que se va a jugar). |
| Vida del jugador | `RunEngine.PlayerHealth(state)`: base + `playerHealthBase`, y `playerHealthPerWin` en lugar de `HealthPerWin`. Nunca menos de 1. Potion of Vitality duplica el resultado. |
| Reliquias del jefe | Nuevo `EncounterSpec.NpcLoadout`. Si la ronda está en las rondas de reliquia: `boss.Relics.Take(ronda 8 ? finalBossRelics ?? count : count)`. `NativeMatch` (línea ~872): `Player2Loadout = setup?.NpcLoadout`. El motor ya lo soporta (`Game.cs` 848, `RunSetupProof`). |
| Opciones de botín y de tesoro | `RunAdmission.OfferSize` (3) pasa a ser por oferta: `lootOptions` / `treasureOptions`. Las opciones se sortean igual y se cortan después, para no cambiar el sorteo. |
| Quitar recompensas | El calendario de recompensas de la ronda, sin las de `dropRewards`. La admisión (el recorrido de cada clase y el mínimo de `cardRemove`) tiene que usar el calendario del nivel más alto. |
| Maná del jefe | `RunEncounter.BossStartingMana` + `mana` desde `fromRound` (en el remix la ronda 8 ya no trae los 2 de la base: `--boss-mana-even`). |
| Anomalía hostil | Cuando existan las anomalías. |

Cliente, sin probar todavía:
- Botín con 2 paquetes: la pantalla tiene 3 lugares (`LootOptionA/B/C`). Hay que ver si deja vacío el tercero o si se
  rompe. Si se rompe: mandar 3 y bloquear uno (peor), o dejar el nivel 4 para cuando haya UI propia.
- Tesoro con 2 opciones: lo mismo con `TreasureOption`. `cardPick` y `cardRemove` siguen mostrando 3.
- Reliquias del jefe: `FairBotState` (línea ~659) ya muestra el loadout de los dos jugadores. Falta ver que la reliquia
  del jefe se vea de su lado.
- Elegir el nivel: no hay botón. Hasta que remix-client-spike haga uno, se juega en el nivel más alto desbloqueado, con
  un ajuste del perfil (`AscensionChoice`, por defecto "el más alto") para bajarlo. El número podría ir en el texto de la
  pantalla de la run, como "Challenge 2/8", si hay dónde ponerlo.

## 5. Pruebas (suite `runs`)

- Parse: los niveles en orden, la regla del mayor porcentaje, la unión de rondas de reliquia y los rechazos de la sección 2.
- Encuentro: con Ascension 0 el jefe final lleva 1 reliquia y el de la ronda 7, ninguna. Con 3, el de la ronda 7 lleva 1.
  Con 8, el final lleva 2. La vida del spec y la de `NextBossHealth` coinciden en cada nivel.
- Calendario: en el nivel 5, la ronda 3 no ofrece tesoro activo. La run completa por clase pasa en los niveles 0 y 10.
- Save: un record sin `Ascension` carga como 0. El desbloqueo sube solo con una victoria que no sea de debug. Un nivel
  mayor que el desbloqueado se rechaza.
- Sorteo: misma semilla en los niveles 0 y 10, mismos jefes.
- `engine-proof`: cada reliquia de `relics.json` puesta en `Player2Loadout` arranca una partida sin error, y su efecto es
  del jefe y no del jugador. Ojo con Togwaggle's Dice, Cloak of Invisibility, Elixir of Vim y Hand of Rafaam, que hacen
  algo con "tu mano" o "tu oponente".

## 6. Reliquias por jefe

La lista está en `relics.json`. La idea es que la reliquia sea la identidad del jefe llevada al extremo:

- **Final (ronda 8, Ascension 0):**
  - Azari: Scepter of Summoning (sus demonios grandes cuestan 5).
  - Togwaggle: Togwaggle's Dice.
  - The Darkness: Cloak of Invisibility (sus bichos tienen Stealth).
  - Vustrasz: Robe of the Magi (Holy Nova de 5).
  - Xol: Elixir of Vim (roba 2 más por turno, para descartar).
  - Desde Ascension 8 cada uno suma una segunda: Recycling, Sticky Fingers, Entrenchment, Hagatha's Embrace y
    Alchemist's Stone.
- **Rondas 6 y 7 (Ascension 3):**
  - Pathmaker rango 2: Dr. Boom's Remote.
  - Blackseed rango 2: Ever-Changing Elixir.
  - Waxmancer rango 2 y Spiritspeaker Azun: Lunar Signet.
  - Trapped Room: Mysterious Tome.
  - Tad: Stargazing (pesca dos veces).
  - Mothergloop: Hagatha's Embrace.
  - Jeeru: Robes of Diminishing.
  - Lava-Filled Chamber: Scroll of Nonsense.
  - Voodoomaster Vex: Mummy Magic.
  - George and Karl: Captured Flag.
  - Los demás, en `relics.json`.
- **Ronda 5 (Ascension 8):**
  - Thaddock: Sticky Fingers.
  - Russell: The Hand of Rafaam (hasta la 9.2, que sacó la reliquia).
  - Mushhuckster: Alchemist's Stone.
  - Lyris: Khadgar's Scrying Orb.
  - Kraxx: Grommash's Armguards.
  - A. F. Kay: Scepter of Summoning (sus gigantes cuestan 5).

No se usa Potion of Vitality (la run la trata aparte, solo para el jugador) ni A Prince's Ring (cambia el poder del héroe,
que en un jefe es su identidad). Las anomalías de jefe quedan para cuando remix-passives las implemente.
