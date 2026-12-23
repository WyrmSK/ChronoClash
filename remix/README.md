# SoloStone Remix: Dungeon Run "a esteroides"

Rama `remix/dungeon-run-plus`, creada desde `c83d275` (release 0.5.0, la versión instalada).

## Fase 0: estado

| Paso | Resultado |
|---|---|
| Requisitos | .NET SDK 10.0.402 en `%LOCALAPPDATA%\Microsoft\dotnet`, Python 3.12, Git 2.56 |
| Cliente | 37.0.0.254477; los 4 hashes de `installer/tested-client.json` coinciden |
| Referencias | `references/game/` (13 DLL de `%LOCALAPPDATA%\SoloStone\client\Hearthstone_Data\Managed`) y `references/bepinex/` (`loader_inputs.py fetch`, hashes OK). Git las ignora |
| Compilación | `dotnet build plugin/OfflineProbe.csproj -c Debug -p:EngineSource=true -p:Installer=true -p:NuGetAudit=false`: 0 errores |
| Pruebas | `runs`, `progression`, `native-bindings-logic`, `native-bindings` (cliente) y `engine-proof` pasan |

Arreglo hecho: `tests/progression/ProgressionTests.csproj` llamaba a `python3` fijo (no existe en Windows). Ahora usa
`$(SoloStonePython)` como los demás proyectos de prueba. Sirve para un PR al autor.

## Entorno para compilar (PowerShell)

```powershell
$env:DOTNET_ROOT="$env:LOCALAPPDATA\Microsoft\dotnet"; $env:PATH="$env:DOTNET_ROOT;$env:PATH"
```

El `dotnet` de `C:\Program Files\dotnet` no tiene SDK; el que sirve es el de tu usuario.

## Variante: jefe de la ronda 1 = mazo de bot

`remix/tools/make_bot_round1.py` genera `remix/variants/loot-v1.bot-round1.json`: saca a Giant Rat, Wee Whelp y Bink y
pone un solo jefe de ronda 1 hecho con un mazo de `data/npc/decks-v1.json` (por defecto `npc-hunter-face`: Rexxar
`HERO_05` con Steady Shot `DS1h_292`, 30 cartas). Con `--deck <id>` se elige otro (sin sideboard).

Probarla con las pruebas (y volver atrás):

```powershell
python remix/tools/make_bot_round1.py
Copy-Item remix/variants/loot-v1.bot-round1.json data/runs/loot-v1.json
python tests/run.py --suite runs -v
git checkout -- data/runs/loot-v1.json
```

Resultado: `loot v1: bosses 45/45`, run lista; las corridas simuladas de las 9 clases pelean la ronda 1 contra el bot.

Cosas a tener en cuenta:
- El jefe usa la vida del héroe (30) y la vida del jugador en la ronda 1 es 15: la pelea es difícil a propósito.
- La prueba `runs` exige que cada jefe tenga como fuente una página de hearthstone.wiki.gg; para los bots se usa la del
  héroe. En la Fase 1 conviene proponer al autor una regla aparte para jefes que salen de `data/npc`.

## Instalación de prueba (hecha el 2026-12-05)

- Backup del save previo: `%USERPROFILE%\Proyectos\SoloStone-Backups\20261205-013115` (`saves\` + `install.json`).
- Armado: `installer/stage.py` (con la variante copiada y restaurada después) y `installer/build.ps1 -Staged`, versión
  `0.5.0-remix.1`, salida en `..\SoloStone-Remix-build`. `build.ps1` sin `-Staged` falla en esta compu: la prueba del
  launcher "excluded firewall interface" choca con el firewall apagado para "Ethernet" en el perfil Público.
- Instalada sin Inno (su Setup.exe usa `AppId=SoloStone` y la carpeta de la instalación normal): app copiada a
  `%USERPROFILE%\SoloStoneRemix\app` y `SoloStone.exe setup --root %USERPROFILE%\SoloStoneRemix --source <cliente>`.
  Tres reglas de firewall de salida `SoloStone-13bb7f80...`. La instalación normal no se tocó.
- `0.5.0-remix.1` ocultó Dungeon Run ("round 1: no admitted boss"): la admisión preguntaba al cliente por `DS1h_292`, que
  el cliente 37.0 llama `HERO_05bp`. Arreglo en `plugin/NativeRunModes.cs` (`EngineFor`: `ClientKnowsCard(NativeMatch.TransportCardId(id))`,
  y el log lista lo bloqueado cuando el modo se oculta). Reinstalada como `0.5.0-remix.2`.
- `0.5.0-remix.3`: los jefes aceptan `"health"` (1..1000) en `data/runs/*.json`. La pelea los arranca con esa vida
  (`EncounterSpec.NpcStartingHealth` -> `Player2StartingHealth` del motor) y la pantalla la muestra (`RunSaveData` NextBossHealth).
  La variante pone al bot con 10 (`make_bot_round1.py --health N`).
- Actualizar la copia de prueba SIN reinstalar (sin UAC, sin copiar el cliente): armar con `stage.py` + `build.ps1 -Staged`
  y después `python remix/tools/update_test_install.py`. Reemplaza `app\`, las DLL cambiadas del cliente y el payload de
  `install.json`; solo actúa sobre instalaciones `0.5.0-remix.*` y con el juego cerrado.
- `0.5.0-remix.4` (variante fácil: Rexxar con 1 de vida y Moonfire `CS2_008` en la mano), probada en el juego el
  2026-12-05: Modes > Dungeon Run > Druida, Moonfire a la cara de Rexxar con arrastre real, victoria, pantalla de
  tesoros (Cloak of Invisibility / Scepter of Summoning / Battle Totem), pantalla de botín (3 paquetes druida), el mazo
  pasa de 10 a 14 cartas y la ronda 2 muestra a Seriona (Challenge 2/8). La run vieja de remix.3 se descartó sola al
  cambiar la variante.
- `0.5.0-remix.5` (pool de botín curado + elección suelta), probada en el juego el 2026-12-05. Variante de prueba:
  `make_remix.py --bot-round1 --health 1 --player-hand CS2_008 --pick-rounds 1,2,4,6` (cardPick también en la ronda 1).
  La run vieja de remix.4 NO se descartó sola (misma versión de definición): se retiró a mano. Druida, Moonfire a la cara
  de Rexxar, victoria y después, en orden: tesoro pasivo (Khadgar's Scrying Orb / Potion of Vitality / Totem of the Dead),
  elección suelta en la pantalla de tesoro con 3 cartas normales (Alexstrasza / OC91 Chariot / Emperor Thaurissan) y botín
  con paquetes del remix (Dragon Heart / Big Beasts / Deathrattle). Mazo: 10 -> 11 (el pasivo se lista, como en retail)
  -> 12 (Thaurissan) -> 15 (Big Beasts); ronda 2 contra Pathmaker Hamm. Detalles: el retrato muestra 20 de vida justo
  después de elegir Potion of Vitality y 40 al volver a entrar (no se refresca en vivo; el dato servido está bien), y un
  paquete puede traer la misma carta dos veces (Broodwatcher x2, Seeding Dragon x2), igual que el sorteo de siempre.
  Capturas en `evidence/remix5/` (ignorada por git: tienen arte del juego).
- La prueba `runs` distingue retail (108 paquetes, cada título LOOTA_ de su clase) del remix: con retail corre las
  pruebas de fidelidad; con el remix, chequeos propios (lista y sin bloqueados, >= 6 paquetes por clase con títulos
  distintos, listas de >= 6 cartas sin repetir, cartas de la clase o neutrales, `<clase>-unique`). La run completa por
  clase anda con los dos y cuenta loot, cardPick y tesoros según las rondas. Pasa con retail, `loot-v1.remix.json` y la
  variante de prueba.
- Abrir: `%USERPROFILE%\SoloStoneRemix\app\SoloStone.exe launch --root %USERPROFILE%\SoloStoneRemix`.
- Deshacer: `SoloStone.exe firewall --remove --root %USERPROFILE%\SoloStoneRemix`, borrar `%USERPROFILE%\SoloStoneRemix`
  y, si hace falta, restaurar `saves\` desde el backup. No usar `uninstall` (limpia datos de la cuenta compartidos).

## Recompensa: quitar una carta (`cardRemove`)

- Nueva recompensa de run (`plugin/Runs/`): 3 cartas distintas sacadas al azar del mazo de la run, en la pantalla de
  tesoro (subkey `TreasureOption`, como `cardPick`). La elegida pierde una copia (si hay dos, queda una).
- Nunca ofrece un tesoro: ni los pasivos (que la lista del mazo muestra) ni los activos.
- Mínimo: el mazo nunca baja del mazo inicial de la clase (`RunAdmission.MinimumDeck`, 10 en Dungeon Run). Con el mazo en el
  mínimo, la oferta no sale y pasa a la siguiente recompensa. La admisión recorre las rondas de cada clase con lo que una run
  seguro suma (botín +3, `cardPick` +1, tesoro activo +1) y marca un problema si una remoción podría encontrar el mazo en
  el mínimo o con menos de 3 cartas distintas para ofrecer. Por eso no se puede quitar en la ronda 1.
- Sin "saltear": la pantalla de tesoro del cliente tiene 3 lugares y ningún botón para no elegir. Haría falta un botón
  propio del plugin.
- `make_remix.py --remove-rounds` (por defecto `3,5,7`), antes del botín. Alterna con `cardPick` (2, 4, 6): en cada
  ronda de la 2 a la 7 hay una decisión extra y nunca dos juntas. En la ronda 3 el mazo ya tiene ~18 cartas, y la 7
  limpia el mazo justo antes del jefe final. El mazo termina con 33 cartas en vez de 36.
- Prueba: `CardRemoves()` en `tests/runs/Program.cs`. La run completa por clase cuenta las remociones. Pasa con retail,
  `loot-v1.remix.json` y la variante de prueba en el juego.
- Falta probarlo en el juego: la pantalla de tesoro muestra solo las cartas, sin un texto que diga "quitar".

## Saltear y volver a sortear

- `RunEngine.Skip(state)`: rechaza la oferta actual, sea del tipo que sea. No suma ni quita nada y la run sigue igual
  que con `Choose`: misma recompensa siguiente, mismo paso del sorteo, mismo jefe.
- `RunEngine.Reroll(state)` / `RerollsLeft(state)`: vuelve a sortear la oferta actual (mismo tipo y reglas; puede
  repetir opciones). El límite es por run: `"rerolls": N` en la raíz de la definición (0..100, por defecto 0 = ninguno).
  `make_remix.py --rerolls N` lo escribe (por defecto 3; 0 oculta el botón).
- **Por oferta (remix 8.6, `--rerolls-per-offer N`, 0..10; remix.8 usa 1 con `--rerolls 0`).** `"rerollsPerOffer": N`
  da a cada oferta N rerolls propios, que se gastan antes que los de la run y vuelven con cada oferta nueva (volver a
  sortear no cuenta como oferta nueva; cambiar de pestaña o de página en la tienda tampoco). Los de la run quedan de
  extra. El botón muestra la suma y se oculta en 0.
- **Por jefe vencido (remix 8.8, `--rerolls-per-win N`, 0..10).** `"rerollsPerWin": N` suma N a los de la run por cada
  jefe vencido. remix.8.8 deja de usar el reroll por oferta (al usuario le resultó demasiado) y usa `--rerolls 3
  --rerolls-per-win 1`: 3 al empezar y 1 más por jefe.
- El contador `Rerolls` (todos los de la run; `OfferRerolls` de ellos fueron propios de una oferta) y los de la oferta
  abierta (`LocalRunOffer.Rerolls`) se guardan en el save (`LocalRunRecord`), y solo se escriben si son distintos de 0.
- Volver a sortear o saltear suena con el clic del cliente y las opciones salen con su efecto antes de que entren las
  nuevas (`NativeRunRemixUI.ReplaceOffer`); en la tienda, las pestañas y las flechas de página hacen lo mismo.
- Flechas de página (13/12): en cada visita con varias páginas (pestañas de la tienda y del laboratorio, mercado negro,
  biblioteca, taberna, herrería, eventos), «<  2/4  >» reemplaza a «Más»: «<» va a la página anterior, «>» a la siguiente,
  y la cuenta queda entre las dos. Desde remix 8.37 dan la vuelta: en la última página «>» vuelve a la 1 y en la primera
  «<» va a la última; ninguna se apaga (con una sola página no se muestran). Un solo helper (`NativeRunPageArrows`,
  `RunPageArrows`) sirve a las pantallas 8.14 y v2; el motor da `ShopTurnPage` (`RunShopPages.Turn`).
- Las cartas de todas las visitas entran con la animación del cliente y su aura, como cualquier oferta. La 8.37 las había dejado sin aura ni
  estallido («páginas al instante»); la 8.39 lo deshizo porque se lo sacaba a todas.
- Botones: `plugin/NativeRunOfferButtons.cs` (sesión remix-client-spike) dibuja "Volver a sortear (N)" y "Saltar" en la
  pantalla de recompensas. `NativeRunModes.Install` le asigna `NativeRunOfferButtons.Actions`, que lee la run actual en
  cada llamada y pasa por `LocalProfile.RerollRunOffer` / `SkipRunReward`. Saltar se permite siempre que haya una oferta.
- Prueba: `SkipAndReroll()` y `RerollsPerOffer()` en `tests/runs/Program.cs`, `RunOfferRerollsReload` en
  `tests/progression`. Los botones y la animación se prueban en el juego.

## Afijos aleatorios (v2: común, raro y épico)

- "Empezar mega-vanilla, terminar cósmico": cada carta que ofrece un botín, un `cardPick` o un tesoro activo trae un
  afijo con la probabilidad de su ronda (la del jefe que acabás de vencer): 10, 15, 25, 35, 45, 55, 65 y 75 % de la
  ronda 1 a la 8. Al elegirla, el afijo pasa al id de la carta, o sea a todas sus copias, y se acumula. Los tesoros
  pasivos, `cardRemove` y el draft inicial no tiran.
- Rangos por ronda: común 80, raro 18, épico 2 en las rondas 1 y 2; común 30, raro 30, épico 25, legendario 12, mítico 3
  en las 7 y 8; en línea recta entre medio. Legendario y mítico todavía no tienen afijos (remix.8): su peso pasa a épico
  (`"foldInto"`), así que en la ronda 8 sale épico el 40 % de las veces. La regla de lástima (`"pity"`: un legendario
  ofrecido a más tardar en la ronda 6) queda en los datos para remix.8.
- Datos: `"affixes"` en la definición (`remix/tools/affixes.py`; `make_remix.py` lo pone solo con `--affixes`, que
  remix.7 usa; `--affix-cap N`, `--affix-chance P` para un porcentaje fijo, `--no-affix-deck-bias`). Campos: `chance`
  (un número o uno por ronda), `tiers`, `lateTiers`, `curve` (`early`, `late`), `foldInto`, `pity`, `maxPerCard`
  (máximo 3 por carta), `deckBias`, `pools`. Sin familias.
- Los números se apilan (`cost-1`, `cost-2`, `spell-damage`, `empowered`, `durability`, `veteran`, `reinforced`,
  `sharpened`); el resto sale una vez, y una keyword nunca sale si la carta ya la tiene impresa.
- Elegibilidad (`RunAffixes.CanTake`, sobre lo que la carta ya tiene):
  - compatible: el afijo es del tipo de la carta y no repite una keyword;
  - efectivo: Viento furioso, Venenoso y Robo de vida en esbirros piden ataque > 0; Robo de vida, Potente y
    Sobrecargado en hechizos piden un hechizo de daño; un afijo de coste pide que alcance el coste que queda (nunca
    baja de 0, sin "cuesta 2 menos" en una carta de 1);
  - seguro: sin Eco en un hechizo que cuesta 0, ni un afijo de coste que deje en 0 un hechizo con Eco; sin disparadores
    nuevos en una carta cuyo disparador propio funciona desde la mano; Hoja arcana solo en armas sin aura propia.
- Esbirros: común taunt, rush, lifesteal, spell-damage, veteran (+1/+1), reinforced (+2 de vida), sharpened (+1 de
  ataque), fortified (2 de armadura al jugarla), last-gift (Último aliento: restaura 2 al héroe) / raro divine-shield,
  windfury, poisonous, stealth, reborn, elusive, cost-1, scholar (Grito de batalla: robá una), apprentice (Último aliento:
  una Moneda), empowered (+2 de daño de hechizos), vengeance (+1 de ataque al recibir daño y sobrevivir), parasite (+1/+1
  al matar atacando) / épico mega-windfury, cost-2, deathrattle-copy, battlecry-discover, spellforged (+1/+1 por hechizo),
  bloodforged (+2 de ataque cuando tu héroe recibe daño), necromancer (+1/+1 cuando muere otro esbirro tuyo), recycling
  (Último aliento: robá 2).
- Armas: común sharpened, durability, fortified / raro lifesteal, windfury, repairing (+1 de durabilidad al matar),
  soulbound (robá una al romperse) / épico poisonous, executioner (+1 de ataque al matar), arcane-blade (+2 de daño de
  hechizos mientras esté equipada), immune-attacking.
- Hechizos: común lifesteal, fortified, potent (+1 de daño en este hechizo) / raro twinspell, resourceful (robá una
  después), refund (1 de maná de vuelta) / épico cost-1, cost-2, echo, replication (baraja una copia normal), overcharged
  (+3 de daño en este hechizo).
- Quedaron afuera, por ahora: Restauración (+2 de curación: el motor no tiene un bono de curación por hechizo),
  Preparación (falta un encantamiento de "el próximo hechizo cuesta 1 menos" de un solo uso), Acelerado (efectos de fin
  de turno dos veces), Emboscada (al ser invocado), Lanzar dos veces y Reacción en cadena (repetir un hechizo con
  objetivo, elecciones y disparadores no es limpio).
- "Deathrattle: invocá una copia", la copia de Twinspell, la de Replicación y las cartas descubiertas son la carta
  normal, sin afijos, para que no se encadenen.
- Motor: `engine/SabberStoneCore/src/Actions/RunAffixes.cs` arma una variante de la carta con los tags y poderes nuevos
  y el mismo id. Los disparadores nuevos se suman al de la carta con un `MultiTrigger`. Potente y Sobrecargado suben el
  daño de hechizos del jugador mientras se resuelve ese hechizo y lo bajan al terminar.
- Run: `plugin/Runs/RunAffixRules.cs` (tirada y acumulación) y `RunAffixCards.cs` (respuestas del motor y mazo de la
  pelea, solo con `ENGINE_SOURCE`). `NativeMatch.Configure` cambia las copias del mazo de la run por la variante.
- Fuera de la pelea: `NativeRunModes.Serve` llama a `NativeRunAffixDisplay.Refresh(run)` (sesión remix-client-spike),
  que pone los afijos de la run y los de la oferta en las definiciones de carta del cliente.
- Save: `RunState.Affixes` y `RunOption.Affixes`, guardados en `LocalRunRecord.Affixes` y `LocalRunOption.Affixes`. Solo
  se escriben si hay afijos.
- Pruebas: `AffixRolls` (probabilidad y rangos por ronda sobre muchas semillas), `AffixEligibility`, `AffixOffers` (el
  motor tira con la ronda de cada oferta) y
  `AffixMatches` en `tests/runs` (una partida del motor por afijo), y `AffixSaveChecks` en `tests/progression`.

## Draft inicial (`"draftStart": N`)

- La run empieza sin mazo: antes de la primera pelea, N elecciones de 1 entre 3 cartas del pool de la clase (los cubos
  de botín admitidos de la clase, con sus neutrales; lo mismo que `cardPick`), en la pantalla de tesoro. Nunca ofrece
  una carta que el mazo ya tenga.
- `make_remix.py --draft-start` (10 cartas; `--draft-start N` para otro tamaño, 0..30). Sin la opción, cada clase usa su
  mazo fijo. remix.7 sale con draft de 10.
- Una elección del draft no se puede saltar (el mazo tiene que llegar a su tamaño) y no trae afijos (salvo con
  `--draft-affixes`, abajo); sí se puede volver a sortear. El jefe de la ronda 1 se elige antes del draft, así que es el mismo que muestra la vista previa.
- El mínimo del mazo para `cardRemove` pasa a ser el tamaño del draft.
- Prueba: `DraftStart()` en `tests/runs`, con las 9 clases.
- A probar en el juego: que el cliente muestre la pantalla de tesoro antes de la primera pelea.

## Botín en elecciones sueltas y afijos en todo (remix.7.2)

Lo pidió el usuario después de jugar remix.7.1: "todas las cartas" con afijo, y "3 elecciones 3 tandas, y podemos hacer
skip si queremos en cada una".

- `--loot-picks 3` (`"lootPick"`, `RunRewardKind.LootPick`): cada ronda, en vez de 1 paquete entre 3, 3 elecciones
  seguidas de 1 carta entre 3, en la pantalla de tesoro (como el draft). Cada carta sale de un paquete distinto de la
  clase (los mismos cubos que los paquetes: clase y neutrales, con sus pesos; un cubo `"pool": "class"` muestra una carta
  que el mazo no tiene mientras le quede alguna). Las 3 cartas de una elección son distintas, y puede volver una que el
  mazo ya tiene (los afijos se apilan y la fusión por triple la cuenta). Cada elección se puede saltear (solo esa) y
  volver a sortear (los rerolls de la run). Desde remix 8.21 ningún nivel de Ascension corta el botín.
- Orden de la ronda: tesoro, las 3 elecciones, y después `cardPick` (rondas 2, 4, 6) o `cardRemove` (3, 5, 7).
  Desde remix 8.8 el comando de remix.8 pasa `--pick-rounds none`: sin `cardPick`, solo las 3 elecciones del botín
  (decisión del usuario: la cuarta carta era de más).
- `--affix-chance 100`: toda carta ofrecida en botín, `cardPick` y tesoros activos trae un afijo mientras pueda tomar
  uno (una carta en el tope de 3 no muestra ninguno). La rareza sigue la curva por ronda de siempre. Los tesoros pasivos y
  `cardRemove` nunca tiran.
- `--draft-affixes` (`"affixes": { "draft": true }`): el draft inicial también tira, con las rarezas de la ronda 1 (casi
  todo común).
- Con la chance al 100 %, el bonus de 3 de K&C (+15 de chance) pasa a +1 reroll (`remix8.py`).
- Pruebas: `LootPicks()` y `AffixesEverywhere()` en `tests/runs`, `LootPickSaveChecks` en `tests/progression`.
- Comando de remix.7.2:

```powershell
python remix/tools/make_remix.py --affixes --draft-start --boss-curve medium --adventure-files dalaran,naxx-brm --loot-picks 3 --affix-chance 100 --draft-affixes
```

## remix.8 (todo apagado por defecto)

Sin sus flags, `make_remix.py` no escribe nada de esto y la variante remix.7 sale igual. Código: `plugin/Runs/RunRemixOptions.cs`
(definición y reglas), `plugin/Runs/RunChallenges.cs` (desafíos), `plugin/Runs/RunRemixState.cs` (lo que guarda la run),
`remix/tools/remix8.py` (datos). Pruebas: `RemixOptions()`, `RemixRuns()` y `RelicSetsGoneAndChallenges()` en `tests/runs`,
`RemixSaveChecks` en `tests/progression`.

Comando de remix.8: los jefes de todas las aventuras (K&C más los 7 archivos de `remix/bosses/*-bosses.json`) y todo
prendido (los sets de reliquias se sacaron en remix 8.37); una reliquia por ronda (`--relic-every-round`). Desde remix.8.2, la vida de los jefes sigue la curva completa (`--boss-curve full`, ×2.25 en la
ronda 8). La suite `remix-variant` arma esta misma variante en su carpeta `obj/` y la revisa.

```powershell
python remix/tools/make_remix.py --affixes --legendary-affixes --draft-start --boss-curve full --adventure-files dalaran,icc,kara-loe,monster-hunt,naxx-brm,rastakhan,tombs-of-terror --boss-relics --ascension --boss-affixes --triple-merge --hero-powers choose --relic-every-round --loot-picks 3 --pick-rounds none --affix-chance 100 --draft-affixes --class-share 0.66 --class-mix 2:1 --other-classes --boss-deck-size 10,14,18,22,26 --boss-affix-floor --boss-deck-upgrade --places --midrange-finals --remix-relics --relic-list --shop --lab --events --events-retired --training --training --map-rules --map-enhanced --rerolls 3 --rerolls-per-win 1 --boss-golden 3:1,4:2,5:3,6:4,7:5,8:6 --boss-comeback 4:1,6:2 --boss-treasures 4:2,5:3,6:4,7:5,8:6 --boss-mana 1:-1,2:0,7:1 --boss-mana-even --boss-curve-fix 4 --boss-mana-cap 3 --boss-no-hand-discount --boss-refill 3:2:1 --chronos 5:2 --companions 2,5,7:2,5,7 --reinforcements 3:3 --smithy --camp
```

El segundo modo, Balance, sale de esa misma variante y va en la misma versión, como `data/runs/balance-v1.json`:

```powershell
python remix/tools/balance.py loot-v1.json balance-v1.json
```

- **La lista de reliquias (remix 8.44, `--relic-list`).** Los pools de tesoros son exactamente las 167 reliquias de
  `remix/treasures/relics.json` (137 pasivas, 30 activas, con las nueve de Demon Hunter y Death Knight; 160 hasta la 8.83, que sacó Lucky Pouch y le dio Sticky Fingers a Pícaro; la 8.88 cambió Cloak of Invisibility por Radiant Aegis; la 8.99 rehizo las de Mago, una por arquetipo: Fuego, Arcano, Elementales, Secretos, Congelar y hechizos caros; la 9.2 sacó Iron Roots, Mending Pools y The Hand of Rafaam y puso Jade Reflection, Ancient Bark y Overtime; `remix/tools/relic_list.py`), cada una con su rareza (común, rara,
  épica, legendaria: el aura blanca, azul, violeta o dorada de la oferta) y las probabilidades por ronda (R1-2 65/25/8/2,
  R3-5 45/30/18/7, R6-8 25/30/28/17; cada fila suma 100). Una reliquia de clase solo se ofrece a esa clase (6 por clase, al menos
  una épica, ninguna legendaria; marco de su clase, el partido del cliente si son 2, el de tu clase si son 3 o más) y nunca va a
  un jefe. Las reliquias solo salen de las peleas (`"fightsOnly"`): ni la tienda, ni el mercado negro, ni los eventos. Un jefe de
  mesa ancha (tótems, fichas) no recibe Band of Bees sino Khadgar's Scrying Orb (`"swarm"` de `remix/bosses/boss-power.json`).
  Código: `plugin/Runs/RunRelicRules.cs`, `RunAffixDisplay.RelicFrame`, `RunOfferAuraRules.RelicAura`. Pruebas: `RunRelics844Tests`
  en `tests/runs`, `RelicList` en `tests/remix-variant`, `RemixRelics844Proof` y `RemixRelics857Proof` en
  `tests/engine-proof`.
- **Ofertas que siguen al arquetipo (remix 8.31, siempre).** `make_remix.py` escribe el bloque `archetypes` (los tags de
  `picks/*.json` y la tabla de `remix/pool/archetypes.json`) y `chosenWeight: 12` en cada paquete (un paquete ya elegido
  pesa el triple). Cada carta de una oferta pesa más si es del arquetipo que arma el mazo (los tags del mazo, los específicos
  como tribus o Secretos cuentan 3 y los genéricos 1) o apoya una carta eje que el mazo tiene (C'Thun, Galakrond, N'Zoth, Reno,
  quests...): con una carta eje cada oferta trae al menos una carta que la apoya, y siempre queda una opción fuera del arquetipo
  dominante. Un mazo sin arquetipo sortea igual que antes. Con 3 cartas de lo que pide una Quest de la clase (`"calls"`, 26 de las
  36) y ninguna Quest en el mazo, una oferta la muestra una vez como opción (9.01, `SteerQuest`). Código: `plugin/Runs/RunArchetypes.cs` y `RunEngineArchetypes.cs`.
  Pruebas: `RunArchetypeTests` en `tests/runs`.
- **Temas con nombre propio (remix 9.12).** Las cartas que nombran Void Souls, Treants, Silver Hand Recruits, Imps, Soul Fragments,
  Abyssal Curses o Volatile Skeletons llevan el tag de su tema (`tagRules`), con placa y peso 3: dos en el mazo ya empujan más.
  Pruebas: `Themes` en `tests/remix-variant/Offers853.cs`.
- **Innate que no entra en la mano (remix 9.12).** Con más cartas innatas que lugares (3, o 4 si vas segundo), las que sobran quedan
  arriba del mazo, también después del mulligan; una devuelta va a un lugar al azar. Código: `Game.StackInnate`.
- **Reglas de las ofertas (remix 8.53, siempre; `"offers"` y `"typeMix"` de `remix/pool/archetypes.json`).** La idea: las
  ofertas cuidan la identidad de la clase y dejan armar cualquier arquetipo. Ninguna oferta, ni la tienda, muestra una carta
  que el mazo ya tiene 2 veces (`copies`; una legendaria, 1); Duplicar del laboratorio puede pasarse. Una carta ofrecida y no
  elegida no vuelve por 3 ofertas (`ignoredRest`) y, ignorada 2 veces (`ignoredOut`), no vuelve en la run; rechazar una oferta
  entera o volver a tirarla ignora sus tres. Si por eso faltan cartas, primero vuelven las ignoradas. Con un arquetipo activo,
  el lugar neutral sale de todos los neutrales del arquetipo (`openNeutrals`), no solo de los que trae cada clase. Una carta de
  otra clase aparece solo si es del arquetipo, en el 10, 25 o 50 % de las ofertas según cuántas cartas de él tiene la clase
  contando neutrales (20 o más, 10 a 19, menos de 10: `otherClass`), con un tope de 2, 4 u 8 en el mazo; las compradas en
  lugares no cuentan. Una de las cartas
  de clase es siempre del arquetipo que arma el mazo, mientras queden (`classFirst`, remix 8.64). Con menos de 6 cartas propias del arquetipo (`ownClassMin`) la oferta es 1 carta de clase y 2 libres. Un
  mazo de 8 cartas o más con menos de 25 % de hechizos ve siempre exactamente un hechizo entre las 3 (`typeMix`: primero
  removal o limpieza de la clase, después del arquetipo, después cualquiera), y uno de puros hechizos, un esbirro. Código:
  `plugin/Runs/RunOfferRules.cs`, `RunEngineOfferRules.cs`, `RunEngineArchetypes.SteerExact`. Pruebas: `RunOffers853Tests` en
  `tests/runs`, `Offers853` en `tests/remix-variant` (con una simulación de 400 ofertas por arquetipo).
- **La primera oferta del draft (remix 8.53, `"opening"` de `"offers"`).** Sus 3 cartas son de 3 arquetipos reales distintos de
  la clase (un tag con peso, con 3 cartas propias o más), cada una con su placa; un reroll muestra otros 3 mientras queden.
- **El eco del arquetipo (remix 8.53, `"echo"` de `"offers"`).** Desde la primera carta elegida de un arquetipo real y hasta que
  el mazo llega a su umbral, cada oferta de cartas trae una opción de ese arquetipo (remix 8.59; antes, la mitad). Si el jugador la
  deja pasar, baja al 50 %, y a la segunda vez se apaga; elegir otra carta del arquetipo lo vuelve a prender. Sigue al último arquetipo elegido.
  Código de las dos: `plugin/Runs/RunEngineEcho.cs`.
- **La carta que falta (remix 8.62, `"needed"` en una carta eje).** Invocar sin Galakrond, o los cultistas sin C'Thun, no hacen casi
  nada: desde la primera carta que la pide, cada oferta muestra la carta eje hasta que el jugador la elige o la descarta dos veces.
- **La carta eje que ya no querés alimentar (remix 8.59, `"keyPasses"` de `"offers"`).** Con una carta eje en el mazo (Galakrond),
  cada oferta trae una opción que la apoya. Si el jugador deja pasar esa opción 2 ofertas seguidas, la carta eje deja de empujar, y
  también su arquetipo si la clase tiene menos de 20 cartas de él (Invocar). Elegir otra la vuelve a prender. Tienda y lugares no
  cambian. Un reroll no cuenta como dejar pasar, ni acá ni en el eco (remix 8.63): descansa las cartas, no el arquetipo. Y
  apagada no es para siempre: después de 3 ofertas vuelve a ofrecer una vez; si se la deja pasar, descansa otras 3.
- **Solo lo que la clase juega (remix 8.63, `"follow"` de `"offers"`).** Una carta de cualquier arquetipo puede salir y elegirse, pero ofertas,
  eco, tienda y lugares empujan solo los que tienen 3 cartas propias de la clase o más
  (una tribu: 3 propias que la premien, `tribes`, remix 8.64; `make_remix.py` calcula qué clases); `also` suma Excavar, Lacayos, Jade y C'Thun donde
  la clase los juega con menos. Una carta clave que el mazo necesita (`needed`) se ofrece igual.
- **El arquetipo principal de una carta (remix 8.64).** Con varios empatados manda el que más juega la clase (sus cartas propias), no el
  alfabeto; resucitar pesa menos que lo que resucita (Merithra es Big).
- **La bolsa de 9 (remix 8.65).** Con un rumbo, las ofertas de una carta salen de una bolsa mezclada de nueve fichas (`bag`): 4 del
  arquetipo, 2 de lo que le falta al mazo o una herramienta, 2 buenas solas y 1 cualquiera. Nunca tres del arquetipo ni dos ofertas
  seguidas sin él. Una sola carta no es un rumbo (remix 8.66): hasta que el mazo arma el arquetipo, cada oferta trae una de él y una de
  otro que juega la clase, y al segundo reroll de la misma oferta, ninguna. Un arquetipo rechazado una vez vuelve con una sola carta, al lado de otro
  arquetipo; rechazado dos, falta en la oferta siguiente y después pregunta otra vez con una (remix 8.67). Una carta que sin otra cosa no hace nada ("el próximo Draenei", "tu arma") no sale si ni el mazo ni la clase la
  tienen; si es de otra clase, alcanza con que falte en el mazo: `asks` en `archetypes.json` dice qué se pide y `make_remix.py` arma las listas. La biblioteca usa la misma idea en cada página.
- **Las dos mitades de un arquetipo (remix 8.68, `"ratio"`).** Una carta clave dice cuántas de las otras pide por cada una, en
  porcentaje (Big: un esbirro grande pide media carta que lo baje; una carta que los baja pide dos esbirros grandes). La bolsa trae
  primero la mitad de la que no hay nada y después la que quedó corta.
- **Reliquias según el mazo (remix 8.68, `"suits"` en `treasures/relics.json`).** Cada reliquia dice qué cartas premia. Con el arquetipo
  armado, una de las tres se cambia por una de esas 45 de cada 100 veces, si no salió sola (25 si ya dejaste pasar una; 80 y 40 hasta la 8.79); nunca en la primera oferta. Una que en el mazo
  no haría nada no sale.
- **Mazos de jefe más grandes y parejos (remix 8.90, `--boss-deck-size 10,14,18,22,26`).** El jefe pelea con al menos esa cantidad
  de cartas en las rondas 1 a 5 y con su mazo entero (30) desde la 6. Si tu mazo tiene más, lleva las mismas que vos (remix 8.92), así
  que comprar mucho no da ventaja en cantidad y saltear no se lo achica (de la 8.74 a la 8.89 llevaba siempre las mismas que vos). Al achicarlo guarda su núcleo y sus limpiezas, y el resto sale en la proporción de coste de su mazo entero (3 o menos,
  4 y 5, 6 o más); antes ese resto era al azar.
- **Ramp de Druida (remix 8.89, `"classBase"` de `pool/archetypes.json`).** Mientras el mazo tenga menos de 2 cartas que den o
  refresquen cristales, el 15 % de las ofertas del draft muestra una entre sus opciones, 30 % después del primer jefe, 45 % después
  del segundo y 15 % desde el tercero, además de las que ya salen solas. No cambia el arquetipo que sigue la oferta.
- **Reposición (remix 8.68).** En la tienda, el laboratorio y la biblioteca, una carta comprada deja su lugar a otra de su rareza.
- **Qué juega cada clase (remix 8.65).** Un arquetipo es de la clase con 7 cartas propias (`min`); los paquetes cerrados de una expansión,
  con 3 (`packages`); Big, con 10 (`own`). `tech`: los bichos que silencian o destruyen también son herramientas.
- **Una herramienta no cambia el rumbo (remix 8.64, `"tools"`).** Una limpieza de mesa, o un hechizo o arma que elimina o roba, no
  empieza ni mueve el eco y no cuenta como dejar pasar el arquetipo. Tres del mismo arquetipo sí lo arman.
- **Big y los que premian (remix 8.63).** `tagRules` reconoce por el texto lo que va con Big (invocar de la mano o del mazo, "cuesta (5) o
  más", Reclutar, cristales) y las cartas que premian armas, curación, cartas de otra clase y daño propio; `"tagCosts": {"big": 8}`
  marca todo esbirro de 8 o más que no se abarata solo. Big se activa con 2 cartas. Cada mitad pide la otra: con 2 esbirros grandes
  se ofrece lo que los baja y al revés (claves `big-bodies` y `big-helpers`); lo mismo para resucitar, 3 Últimos alientos y 3 cartas de mesa ancha.
- **Lo que le falta al mazo (remix 8.53, `"needs"` al lado de `"boardClear"`).** Con 8 cartas o más, cada oferta mira cuánto
  robo, removal a un objetivo, curación o armadura (no para un mazo agresivo) y curva le falta al mazo según los jefes vencidos,
  y lo más urgente suma `push` (8) al peso de sus cartas en un solo lugar de la oferta: menos que el arquetipo (12 y 20), y nada
  si la oferta ya trae una limpieza o un hechizo por necesidad. Código: `plugin/Runs/RunOfferNeeds.cs`.
- **Sin afijos por defecto (remix 8.31, `[Remix] Affixes` del cfg del plugin, `false`).** Apagados, nada sortea afijos
  (ofertas, tienda, lugares, eventos, el dorado de la herrería, la fusión, los jefes), no se ofrecen desafíos y cada bono de
  afijos de un set de reliquias (Arcano, Ecos...) es una tirada más. Innata e Innata+ (copia dorada) y Aligerar siguen; las
  cartas doradas siguen doradas. `true` vuelve a la run de antes. Código: `RunEngine.AffixesOff`, `plugin/NativeRunAffixMode.cs`.
  Pruebas: `RunAffixesOffTests` en `tests/runs`.
- **Sin elección de poder de héroe por defecto (remix 8.32, `[Remix] HeroPowerChoice` del cfg del plugin, `false`).** Los
  poderes alternativos le sacaban la gracia a las cartas de héroe: apagada, la run no ofrece la elección de 1 de 3 al empezar
  (ni sortea uno con `"pick": "random"`), el campamento no mejora el poder (ofrece solo quitar una carta) y cada pelea usa el
  poder básico de la clase, también en una run guardada que ya había elegido o mejorado uno. Las cartas de héroe lo reemplazan
  como en Hearthstone. Los jefes siguen con sus poderes y las reliquias no cambian (Anillo del príncipe y Anillo del Justicar
  siguen cambiando o mejorando el poder dentro de la partida). `true` vuelve a la run de antes. Código:
  `RunEngine.HeroPowerChoiceOff`, `plugin/NativeRunHeroPowerMode.cs`; en el simulador, `--hero-power-choice-off`. Pruebas:
  `RunHeroPowerChoiceOffTests` en `tests/runs`.
- **Visitas del mapa (remix 8.56, `"visits"` de `remix/tools/map.py`).** Regla del usuario: las ofertas normales cuidan la
  identidad de la clase; donde el jugador paga y elige, se empuja su arquetipo lo más posible, con cartas de otras clases, así
  mezclar clases es una decisión. Las filas de elección de una run nueva sortean dos de cuatro visitas: **tienda, biblioteca,
  laboratorio y herrería**. El campamento, la taberna, el mercado negro y el santuario ya no salen. Vale para el layout 9 del
  mapa (`RunMapLayout.VisitsVersion`): una run guardada antes conserva su mapa, sus nodos viejos se abren igual y por eso la
  variante sigue llevando sus bloques (`--places`, `--camp`). Sin la lista, el motor sortea entre todas las que la run tenga.
  - *Biblioteca prohibida* (`--library`): 3 cartas de otras clases por rareza (`--library-stock`), de común a legendaria, una
    página por rareza con los mismos botones y el mismo lugar que «Fabricar» del laboratorio; 6/9/14/30 de oro más los afijos de
    la carta (`--library-price` cambia el de la legendaria). Salen de los pools de las otras clases que la run usa para "una carta
    de otra clase" (`RunEngine.OtherClassPool`): nunca una neutral, una de la clase de la run ni una que no funcione fuera de su
    clase, con el tope de 2 copias (1 legendaria) y la lista de ignoradas de las ofertas. Con un arquetipo activo, 2 de cada 3 son
    del que el mazo más arma mientras el pool tenga, y 1 es una sorpresa que no va con nada de lo que arma; sin arquetipo se
    reparten entre clases como antes. Un reroll gratis por visita, de la rareza en pantalla, sin repetir ninguna carta ya
    mostrada. Lo comprado no cuenta para el tope de cartas de otras clases de las ofertas. Del 13/12 a la 8.55 vendía 6
    legendarias de otras clases.
  - *Tienda*: solo cartas de la clase y neutrales (de la 8.39 a la 8.55 también de otras clases). Con un arquetipo activo, las
    neutrales son solo de ese arquetipo y 4 de las 6 cartas son de él mientras el pool tenga; las otras 2 son de la clase y no van
    con él. Precios y lugares, los de antes.
  - *Herrería*: un trabajo más, el poder de héroe cuesta (1) menos el resto de la run, 10 de oro (15 hasta la 8.83), nunca por debajo de (1); si no
    puede bajar, no se ofrece. Es el descuento que daba el campamento.
  Código: `RunEngineArchetypes.cs` (`Pushed`), `RunEnginePlaces.cs`, `RunEngineShop.cs`, `RunEngineSmithy.cs`, `RunMapRules.Visits`.
  Pruebas: `RunVisits856Tests` en `tests/runs`; `Visits856` en `tests/remix-variant` imprime una muestra con semilla de un
  Chamán de Dragones, Daño de hechizos y Naves estelares.
- **Lugares del mapa (remix 8.19; desde la 8.56 solo la biblioteca sale en runs nuevas, los otros tres en las guardadas antes; `--places`, o uno por uno con `--black-market`, `--library`, `--tavern`, `--sanctuary`; van
  con `--shop`).** Nodos nuevos de las filas de elección del mapa, solo en runs nuevas (`RunRemixState.Places`; una run
  guardada antes sigue con su mapa). Cada uno abre la visita de la tienda con pestañas propias, en las pantallas de 8.14.
  Números en `remix/tools/places.py` (`DEFAULTS`), código en `plugin/Runs/RunPlaces.cs` y `RunEnginePlaces.cs`.
  *Mercado negro*: una carta de otra clase por pestaña, cartas épicas o legendarias de la
  clase, mejoras de una carta del mazo al afijo más fuerte que pueda tomar y reliquias; se paga en maldiciones (`LOE_007t`, hasta 3
  en el mazo, `--market-curses`, `--market-max-curses`), vida máxima (nunca por debajo de 10, `--market-min-health`) o pactos
  (cada uno +1 cristal de maná a todos los jefes, 1 por run, `--market-max-pacts`). Las maldiciones no se fusionan nunca.
  *Biblioteca prohibida*: ver "Visitas del mapa". *Taberna*: el apostador de
  8.7 (10 o 20 de oro; el doble, nada o, desde la 8.39, una carta rara, épica o legendaria de la clase o neutral que va con
  el arquetipo del mazo, con el mismo peso de las ofertas; antes una carta dorada), 3 trueques (una carta del mazo por una del mismo coste y más rara, 6 de
  oro) y el forastero (afijos a precio de tienda, +4 de vida máxima por 10). *Santuario*: una bendición gratis por 3 peleas
  ganadas (+5 de vida, La Moneda en la mano inicial o Escudo divino en el primer esbirro), traspaso de un afijo sacrificando
  la carta que lo tiene (6 de oro) y purificar una maldición (10). Pruebas: `RunPlacesTests` en `tests/runs`, los lugares de
  `RunMapProfileChecks` en `tests/progression`, `RunPlaceScreenTests` en `tests/native-bindings-logic`, `Places` en
  `tests/remix-variant`.
- **Rebalance provisional de jefes (remix 8.37, `--boss-treasures 4:2,5:3,6:4,7:5,8:6 --boss-mana 1:-1,2:0`).** Sin
  afijos, sin estadísticas sueltas y sin tocar el oro. *Cartas fuera de plan:* venían de los cambios de la curva y las
  limpiezas (todo el pool de la clase, en orden al azar: Ragnaros con Tar Creeper y Dragon's Fury), de la mejora del mazo
  (cartas al azar de su tema), de los mazos de los finales armados al azar por `finals.py` y de tesoros que juegan cartas al
  azar (Mysterious Tome le dio Snake Trap y Sacred Trial). Arreglo compartido: `RunBossPlan` (`plugin/Runs/RunBossPlan.cs`,
  números en `"plan"` de `remix/bosses/boss-power.json`) lee el plan del mazo (sus tags de arquetipo específicos) y ordena cada
  candidato: primero los de su plan, después los más fuertes (remoción, limpieza, robo, Provocar...); nunca uno `chaos` ni de
  otra tribu o mecánica si hay otro. Lo usan la curva, las limpiezas y la mejora del mazo. Los jefes curados ya no quedan
  quietos: desde la ronda 4 cambian `plannedSwaps` (3/4/5/6/6) de sus cartas que no son núcleo, solo por otras más fuertes de
  su plan. Los 4 finales que se armaban al azar (Ragnaros, Lich King, Nefarian, Malchezaar) tienen mazo curado en
  `remix/bosses/archetypes.json`. *Tesoros:* un tesoro más por ronda desde la 4 y 2 más para el jefe final (`finalTreasures`):
  en Ascensión 4 el final lleva 9 (reliquia propia + 6 + 2) y la élite más dura 7; primero los de mesa y recursos
  (`treasures.prefer`), nunca los que juegan cartas al azar ajenas a su plan (`withheld`). Desde 8.39 (el usuario: que el
  jefe "haga enhance de su juego, sin caer en repetitivo"): puede curar, revivir o copiar mientras amenace; fuera solo lo que
  repite sin peligro (Shadowcasting 101, Ring of Refreshment), y como mucho un tesoro de `sustain` (curación, vida o armadura:
  Recycling, First Aid Kit, Mending Pools, Invigorating Light, Entrenchment; o pura defensa: Titanic Ring, Hold the Line),
  nunca de los preferidos: nada de guerras de desgaste. *Ronda 1:* el jefe juega toda la
  pelea con 1 cristal menos (`"bossMana": [{"fromRound": 1, "mana": -1}, {"fromRound": 2, "mana": 0}]`,
  `GameConfig.Player2ManaBehind`); desde la 2 el maná va parejo. *Santuarios de Rastakhan:* arrancan dormidos 3 turnos del
  jefe (`rastakhan.md`). Pruebas: `RunBossPlanTests` en `tests/runs`, `BossRebalance` en `tests/remix-variant`.
- **Sin Treasure Vault (13/12, el usuario: "hay que rajarlo").** `make_remix.py` saca de la variante los jefes del bloque
  `drop` de `remix/bosses/bosses.json` (`make_bosses.drop_bosses`, también con `--retail-bosses`); `data/runs/loot-v1.json` no
  cambia. Treasure Vault (rondas 6 y 7) no tenía mazo, solo 7 Treasure Coffer en la mesa y Doors Are Closing ("End the game")
  como poder: en el remix no hacía nada. Revisados los demás encuentros "chiste": ninguno más tiene el mazo vacío o un poder
  que solo termina la partida (A. F. Kay, con Idle "Do nothing", y Tad pelean con su mazo). La suite `remix-variant` falla
  si un jefe de la variante tiene el mazo vacío o un poder que termina la partida.
- **Jefes con maná extra (remix 8.6, `--boss-mana R:M,...`; remix.8.8 usaba `2:1,4:2,6:3`; en 8.11, `3:1,4:2,6:3`; en 8.12, `3:1,4:2,6:3,8:4`; desde 8.19, `3:1,4:2,5:3,6:4,8:5`, sin maná extra en las rondas 1 y 2 y con 5 para el jefe final; desde 8.34 la línea de la variante ya no lo pasa: maná igual a igual, decidido por el usuario el 12/12 al sacar afijos, poderes elegidos y cartas doradas).** El jefe empieza la pelea con
  cristales de más, por tramos de rondas. En remix.8.8 (el usuario, 2026-12-06): la ronda 1 sin extra, 1 en las rondas 2 y
  3, 2 en la 4 y la 5, y 3 de la 6 a la 8. La 8.6 y la 8.7 usaban `3:1,6:2`. El jugador no cambia. En la definición es
  `"bossMana": [{ "fromRound": 2, "mana": 1 }, { "fromRound": 4, "mana": 2 }, { "fromRound": 6, "mana": 3 }]`; cada tramo vale hasta el
  siguiente, así que una run de 12 rondas lo sigue sin cambios. Se aplica sobre el `bossStartingMana` de cada ronda (queda el
  mayor; la ronda 8 de la base ya traía 2) y el +1 de Ascensión 4 (antes 7) se suma encima. Llega a la pelea por el mismo camino que la
  ronda 8 (`RunEncounterSpec.NpcStartingMana`). Prueba: `BossManaSchedule()` en `tests/runs`.
- **Jefes con cartas doradas (remix 8.16, `--boss-golden R:N,...`; el comando de arriba usa `3:1,4:2,5:3,6:4,7:5,8:6` desde 8.19; antes `3:1,5:2,7:3,8:4`).** Desde
  la ronda R, N cartas del mazo con el que pelea el jefe son doradas, con las mismas reglas que las doradas del jugador:
  esbirro y arma con Ataque y Salud (o Durabilidad) ×2, Grito de batalla y Último aliento dos veces, hechizo que se lanza dos
  veces, y sus afijos en versión «+». Cuáles: una copia dorada por carta distinta; primero sus cartas centrales (lo que define
  al jefe), después las que tienen afijos (así se ve el «+»), después el resto en un orden sorteado con la semilla de la run y
  el jefe (`RunEngine.BossGolden`): mezcla cartas fuertes y comunes, no solo las peores. Una élite usa el valor de la ronda
  siguiente, como el resto de su fuerza. En la definición es `"bossGolden": [{ "fromRound": 3, "cards": 1 }, ...]`; cada
  tramo vale hasta el siguiente. En la partida se ven doradas (PREMIUM del motor) y el panel de cada copia dorada muestra sus
  afijos con «+». Prueba: `BossGoldenCards()` en `tests/runs`.
- **Mismas condiciones (remix 8.76, `--boss-mana-even`, sin `--boss-hand`; usuario, 16/12/2026).** El jefe tiene el maná, la
  mano inicial y la cantidad de cartas del jugador: se fueron las 2 o 3 cartas de más en la mano desde la ronda 4, los 2
  cristales del jefe final y el del jefe mejorado. En 8.72, con Ascension 5, el jefe de la ronda 4 jugaba 4 cartas hasta su
  turno 3 contra 2,5 del jugador. Siguen la vida, los tesoros, las doradas, las limpiezas y el robo con 2 cartas o menos.
- **Jefes con curva, respuestas, mano y tesoros (remix 8.19, `--boss-curve-fix 4 --boss-comeback 4:1,6:2 --boss-hand 4:2,6:3 --boss-treasures 4:1,5:2,6:3,7:4,8:5`).**
  El usuario (Ascensión 3, pícaro) pasó las rondas 5 a 8 sin recibir daño: después del tercer jefe los jefes no tenían
  mesa, ni cómo dar vuelta una mesa llena, ni cartas en la mano, ni tempo, y sus mazos eran pilas de cartas caras sin
  curva. Más vida no lo arregla (el usuario no la quiere: los jefes quedan con su vida, Nefarian con 100). Todo va en el
  bloque `"bossPower"` de la definición (`plugin/Runs/RunBossPower.cs`), con los números en `remix/bosses/boss-power.json`;
  cada parte lee la ronda del escalón de la pelea (una élite o un jefe mejorado, la de arriba). Nada se guarda: todo sale de
  la semilla de la run, el jefe y la ronda, sin tomar pasos de la run. *Curva* (`curveFix`): desde la ronda R el mazo con el
  que pelea tiene como mucho 4 cartas de coste 7 o más y 7 de 6 o más (el exceso, primero lo que no es núcleo, va por
  esbirros de su clase o neutrales de 2 a 4 de los mismos pools que la mejora del mazo) y al menos 10 esbirros de 3 o menos;
  los de Provocar primero, nunca Cargar, Viento furioso ni Sigilo (presencia en el tablero que lo cuida, no daño a la cara).
  *Limpiezas* (`comeback`): después de la curva, al menos N cartas con la etiqueta `aoe` de `remix/pool/picks` de su clase o
  neutrales, en lugar de sus cartas más baratas que no son núcleo; el recorte de `--boss-deck-size` las conserva. *Mano*
  (`hand`): N cartas de más en la mano después del mulligan, sacadas de su mazo, en curva con su maná de esa pelea (maná del
  tramo, Ascensión, jefe mejorado): la primera para su turno 1, la segunda para el 2, la tercera para el 3, del coste justo o
  el más cercano por debajo, esbirros primero (uno con Provocar antes que otro del mismo coste) y después remoción o
  limpiezas. Nunca daño directo (etiqueta `burn` o texto que hace daño y no es limpieza), Cargar, Viento furioso, Sigilo,
  armas ni cartas con afijo de Embestida, Cargar, Viento furioso, Sigilo o daño, para que el jefe no mate antes
  del turno 3 o 4 del jugador. Llevan sus afijos y doradas como el mazo (`RunAffixCards.NpcCards`,
  `GameConfig.Player2StartingHandCards`). *Tesoros* (`treasures`): N tesoros pasivos del pool del jugador además de sus
  reliquias, en su loadout (se muestran y juegan igual que sus reliquias); nunca los de `treasures.withheld` (War Echoes,
  A Prince's Ring, Chaotic Power, Primordial Bulwark, Potion of Vitality, Elixir of Vile, Justicar's Ring: no andan para el
  jefe o rompen la pelea; Crystal Gem, Scepter of Summoning, Expedite, Alchemist's Stone, Robes of Diminishing: abaratan
  sus cartas encima de `--boss-mana` y en las sims lo hacían letal antes del turno 4; Darklight Torch, Stargazing, Cult of
  the Wolf: repiten el poder del jefe, hecho para una vez por turno; los motivos están en el json), ni los
  que la run ya tiene, ni sus reliquias, ni los de `--drop-passives`. Prueba: `tests/runs/RunBossPower819Tests.cs`.
- **Jefes que no matan en los turnos 1 a 3 ni se quedan sin cartas (remix 8.23, `--boss-mana-cap 3 --boss-no-hand-discount
  --boss-refill 3:2:1`).** Caso real: Jeeru, élite de la ronda 5, abrió con 5 de maná contra 1, un 8/8 con `cost-2` en su
  mano inicial y hechizos gratis de una reliquia, y tres turnos después su mazo estaba vacío. Las tres reglas van en el
  bloque `"bossPower"` (`plugin/Runs/RunBossPower.cs`); sin su clave cada una está apagada y la run, las partidas guardadas y
  el modo clásico siguen igual. *Maná repartido* (`"manaSpread": { "cap": 3 }`): el maná extra del jefe de la ronda
  (`--boss-mana`, Ascensión, jefe mejorado) empieza como mucho en `cap`; lo que tenía de más llega de a un cristal al inicio
  de su 3.er, 4.o, 5.o... turno propio (mismo total, solo más tarde; pasado el 10 se pierde). Los pactos del mercado negro
  van encima y sin tope: el jugador los compró sabiendo su precio. Motor: `GameConfig.Player2ManaLater`
  (`RunBossTempoRules`, etiquetas privadas del jugador 2: viajan en los snapshots y en las copias de la búsqueda de la IA).
  *Mano sin descuento* (`"noHandDiscount": ["cost-0","cost-1","cost-2","lightened"]`, la lista está en
  `remix/bosses/boss-power.json`): las cartas que coloca `--boss-hand` no llevan afijos que bajan el coste; cada uno se
  cambia por otro afijo que la carta pueda tener (del mismo rango primero), con semilla de la run, el jefe y la ronda, así los
  puntos de afijos se gastan igual (`EncounterSpec.NpcHandAffixes`; las copias del mazo conservan los suyos). *Relleno*
  (`"refill": { "fromRound": 3, "hand": 2, "cards": 1 }`): desde la ronda 3, después de su robo normal al inicio de su turno,
  si el jefe tiene 2 cartas o menos en la mano y su mazo no está vacío, roba 1 más; un robo común (el cliente lo muestra
  igual) y nunca fatiga. Una élite o un jefe mejorado usan la ronda de su escalón. Pruebas: `tests/runs/RunBossTempoTests.cs`.
- **Jefes más fuertes por regla (remix 8.9, `--boss-affix-floor --boss-deck-upgrade`).** Nada se toca jefe por jefe; los
  números están en `remix/bosses/boss-power.json`. *Piso de afijos* (`affixFloor`, necesita `--boss-affixes`): después del
  presupuesto de puntos, cada carta distinta del mazo del jefe que quedó sin afijo y puede tomar uno recibe un común gratis
  (`tier`, desde la ronda `fromRound`); las entradas raras, épicas y legendarias del presupuesto quedan igual, y el recorte de
  `--boss-deck-size` sigue priorizando solo esas. *Mazo que crece* (`deckUpgrade`): desde la ronda 2 el jefe cambia sus
  `swaps` cartas de botín más baratas (nunca su núcleo, su tablero ni sus cartas propias) por cartas de su tema que cuestan
  más, hasta `costGain` de maná; el tema son los `themeBuckets` paquetes del botín con más cartas de su mazo. Para afinar:
  `swaps` (hoy `0,2,3,4,5,6,8,10` por ronda) y `costGain` (`1,1,1,2,2,2,3,3`). Motor: `RunBossAffixRules` en
  `plugin/Runs/RunRemixOptions.cs` y `plugin/Runs/RunBossDeckUpgrade.cs`; prueba: `tests/runs/BossPowerTests.cs`.
- **Finales de mitad de curva (remix 8.10, `--midrange-finals`).** Al usuario los 5 finales de Kobolds (Azari, Togwaggle,
  The Darkness, Vustrasz, Xol) le resultaban peleas lentas de control: salen de la run (`loot-v1.json` no se toca). La ronda
  8, y solo ella, queda con The Lich King, Ragnaros, Nefarian, Prince Malchezaar, General Husam y Captain Hooktusk (la forma
  Pirate's Mark), con mazos nuevos de intercambio: curva baja y media, esbirros que cambian bien, daño a la cara y algunas
  respuestas de a un objetivo; sin barridas, sin curar ni armadura, sin robar mazo ni tomar control. Todo está en
  `remix/bosses/finals.json`: `health` (100 en la ronda 8 con la curva completa), `drop`, las reglas del mazo (`deckRules`:
  curva, hechizos, `denyText`) y por jefe sus paquetes, su tema, sus cartas propias (`keep`) y sus reliquias. Los mazos los
  escribe `python remix/tools/finals.py --decks` (semilla fija por jefe); no se editan a mano. Quedan afuera de la mejora del
  mazo de la 8.9 (`bossDeckUpgrade.keep`), que los volvería lentos; el piso de afijos y el maná +3 de la ronda 8 sí los
  tocan. Sin LAVA! de Nefarian ni Demonic Presence de Malchezaar (barrida y 10 de armadura). Si Hooktusk ya apareció en
  otra forma antes en la run, no vuelve como final (misma familia). Prueba: `Finals` en `tests/remix-variant`.
  **Azari volvió el 20/12** (pedido del usuario): Devour se come la carta de arriba de SU mazo y pega su costo (9.2), y juega un
  mazo propio de demonios caros ("warlock-festin" en `archetypes.json`). Los otros cuatro de Kobolds siguen afuera.
- **Oro y tienda de la run (remix 8.5, `--shop`).** Cada pelea ganada paga oro de la run (`--shop-gold 18,2`: 18 + 2 x la
  ronda desde la 8.82, 182 en las 7 peleas, lo de la primera run de oro: el usuario lo devolvió porque los jefes quedaron difíciles; fueron 98 en la 8.53 y 147 en la 8.68; los precios
  no cambiaron), que se pierde con la run y no toca el oro del
  perfil. Es la única moneda de la run: la tienda, el laboratorio, la herrería y los lugares cobran en oro. Después de las demás recompensas de cada ronda
  (`--shop-every N` para espaciarla) se abre la tienda en la pantalla de tesoros: 6 cartas de 1 a 3 afijos (a veces doradas),
  3 afijos para una carta de tu mazo, quitar una carta y 3 reliquias. Una carta cuesta 6/9/14/30 por rareza (desde la 9.8; antes 4/6/9/30),
  lo mismo que en la biblioteca (`remix/tools/prices.py`). Los demás precios de partida están en `remix/tools/shop.py`
  (`--shop-prices PCT` los escala). Motor: `plugin/Runs/RunShop.cs` y `RunEngineShop.cs`; pantalla: `plugin/NativeRunShop.cs`.
  Pruebas: `RunShop()` en `tests/runs`, `RunShopProfileChecks` en `tests/progression`, `RunShopScreenTests` en
  `tests/native-bindings-logic`.
- **Laboratorio de la run (remix 8.6, `--lab`, va con `--shop`).** Se paga con el oro de la run. Hasta el 12/12 tenía su
  propia moneda, el polvo arcano de la run (30 cada 2 rondas ganadas); el usuario la sacó ("sacar el dust, todo se mueve con
  oro"): los precios del polvo pasaron a oro a la mitad (2 de polvo = 1 de oro, redondeado para arriba; así fabricar queda
  5/10/20/40, cerca de lo que cuesta en la tienda una carta con afijos y por encima de una sin elegir) y el polvo que pagaban
  las peleas (unos 45 de oro por run) se sumó al oro por pelea (+6). Una run guardada con polvo lo carga como oro a la misma
  tasa, y una variante vieja con el bloque `"dust"` se rechaza (hay que armarla de nuevo). El polvo del perfil no cambió.
  Después de las demás recompensas (`--lab-every N`) se abre el laboratorio, en la misma visita que la tienda si la ronda
  tiene las dos (un botón pasa de las pestañas de la tienda a las del laboratorio). Pestañas: Fabricar (3 cartas por rareza
  del pool de la clase, una por visita; 5/10/20/40 de oro), Desencantar (una carta del mazo por visita; paga 4/6/9/20 de oro
  + 1 por afijo) y Duplicar (una copia de una carta del mazo; lo que cuesta fabricarla, y otra vez ese
  precio por cada copia que ya pagaste de esa carta en la run: 5, 10, 15... una común, remix 8.94). Precios en
  `remix/tools/lab.py` (`--lab-prices PCT`). Motor: `plugin/Runs/RunLab.cs` y `RunEngineLab.cs` (duplicar es
  `RunEngine.Duplicate`, para el espejo de la 8.7); pantalla: la de la tienda. Pruebas: `RunLab()` en `tests/runs`,
  `RunLabProfileChecks` en `tests/progression`, `RunShopScreenTests` en `tests/native-bindings-logic`.
- **Eventos aleatorios entre peleas (remix 8.7, `--events`).** Después de ganar una pelea (nunca la última), con una
  probabilidad (`--events-chance 33`), aparece un personaje del cliente con su retrato, una línea nuestra y, si el cliente
  tiene una, su propia voz (cargada al vuelo, nada extraído). Va antes de la tienda y el laboratorio, cada evento una vez por
  run mientras queden otros (`--events-list` para elegir cuáles). Tabernero (afijo gratis o +5 de vida máxima), un jefe
  vencido (una carta suya con afijo o una reliquia), diablo (reliquia por 8 de vida máxima o con una carta maldita),
  apostador (10 o 20 de oro: doble, nada o una carta dorada), alquimista (una carta pasa a otra del mismo coste y mayor
  rareza), herrero (un afijo sube de nivel, o +1 de un afijo numérico), ladrón (se lleva una carta: rescate en oro o su
  botín), espejo (duplica una carta con sus afijos) y fuente (sacá cartas, 3 de vida máxima cada una, sin bajar de 10).
  Motor: `plugin/Runs/RunEvents.cs` y `RunEngineEvents.cs`; pantalla: la de la tienda (`plugin/RunEventScreen.cs`).
  Pruebas: `RunEvents()` en `tests/runs`, `RunEventProfileChecks` en `tests/progression`, `RunEventScreenTests` en
  `tests/native-bindings-logic`.
- **Sin eventos en las runs nuevas (remix 8.17, `--events-retired`; el comando lo usa).** El mapa de una run nueva (versión 5)
  no tiene nodos de evento: la tienda y el laboratorio ocupan su lugar, como ya lo hacían en las filas donde no salía un
  evento. Una run guardada con eventos (mapa de versión 1 a 4) los sigue mostrando y sirviendo, y un evento abierto se cierra
  como siempre: por eso `--events` queda en el comando (el bloque `"events"` lleva `"newRuns": false`). El código de los
  eventos sigue entero; para traerlos de vuelta alcanza con sacar el flag. Un solo punto decide: `RunEngine.EventsOn`.
  Prueba: `EventsRetired()` en `tests/runs`.
- **Los nodos del mapa rotan (remix 8.19, mapa de versión 6).** Cada fila de elección sortea con la semilla de la run qué 2
  tipos de visita ofrece entre todos los que la run tiene, y de qué lado va cada uno: ningún tipo va siempre a la izquierda.
  La lista de tipos de visita es una sola, `RunEngine.MapVisitKinds` (`plugin/Runs/RunEngineMap.cs`): un tipo nuevo es su
  valor de `RunMapKind`, una línea ahí (qué recompensa abre y si la run lo tiene) y su moneda en `RunMapScreen.Coins` (icono,
  nombre y texto). Una run guardada con un mapa de versión 1 a 5 lo conserva igual. Prueba: `Rotation()` en `tests/runs`.
- **Coronas del selector de héroe (remix 9.10).** La corona de cada clase dice cuántas runs ganó: madera 1, bronce 5, plata 10, oro 25,
  diamante 50, con el número en la franja (blanco, trazo negro). Sale de las victorias del save, así que cuentan las de antes. Es la corona
  del cliente con otros colores (`plugin/Runs/RunCrowns.cs`, `plugin/NativeHeroCrown.cs`); el modo clásico conserva la suya.
- **Entrenamiento (remix 9.3, `--training`, mapa de versión 11; el comando lo usa).** Un nodo solo en su fila, entre las dos
  primeras peleas (moneda: Instructor Fireheart). Ofrece los tres poderes de héroe especiales de la clase, siempre los mismos
  (`remix/heropowers/training.json`): no salen de otra forma en la run, y no hay de cartas de héroe ni básicos mejorados.
  Salir sin elegir deja el que ya tenías. No se rehace y no depende de `[Remix] HeroPowerChoice` (la elección al empezar sigue
  apagada). La herrería abarata el poder elegido, nunca por debajo de 1. Burning Wit cuesta 2 y "Relicologist" 1
  (`AdventureHeroPowers.cs`). Una run guardada antes conserva su mapa. Prueba: `RunTrainingTests` en `tests/runs`.
  Remix 9.12: Demon Hunter cambia Nether Rage (el básico pero más fuerte) por Collapsing Star, y Boogie Woogie pasa a ser Illidari
  Rebirth: mismo efecto y costo, otro nombre y arte (`DALA_BOSS_53px`, `plugin/NativePowerDress.cs`). Regla: un poder de
  entrenamiento juega distinto al básico.
- **Cronos (remix 9.13, `--chronos 5:2`; el comando lo usa).** Desde la pelea 5, el lado que queda muy atrás recibe gratis, al
  empezar su turno, una de seis cartas: Revive (vuelven sus 3 esbirros más fuertes, con Rush), Break (destruye los esbirros del
  rival), Refill (5 de sus mejores cartas a la mano, (3) menos este turno, y 5 al mazo), Invasion (4 esbirros de costo 5) o Future
  (roba 5); la sexta, Life, tiene su regla propia (abajo). Cada una trae además su guardián: corrompido del lado del jefe, santificado del tuyo, con las mismas reglas.
  Puntaje de un lado: ataque y vida de su mesa, 5 por carta en mano (hasta 7), 1 por carta del mazo (hasta 10) y hasta 20 por la
  vida que le queda. Con 40 o más de desventaja dos turnos seguidos, desde su turno 5, sale la que responde a lo que le falta.
  Una por lado y por pelea, dos por lado en la run, y después de la de uno el otro espera 3 turnos. El turno antes de que pueda
  salir una aparece una frase misteriosa que no dice de quién ni cuál (remix 9.14).
  Life (remix 9.16): cura 20 al héroe y trae a Alexstrasza (4/8, Provocar, cura 5 al final del turno). Sale antes de robar, sin
  frase, si el lado tiene un tercio de su vida o menos, va perdiendo por 15 o más y todavía puede remontar: 3 cartas en mano y maná
  para jugar 2 de ellas. Desde su turno 3; cuenta como el evento de ese lado en la pelea. Números:
  `engine/SabberStoneCore/src/Actions/RunChronoRules.cs`; cartas: `RemixChronos.cs`; nombres, textos y arte:
  `plugin/NativeChronos.cs` (las imágenes no van en el repositorio). Se apagan en las opciones del juego, SoloStone Options,
  "Chrono Events" (`[Remix] Chronos`), desde la pelea siguiente. Prueba: `run-chronos` en `engine-proof`.
- **Companions (remix 9.14, `--companions 2,5,7:2,5,7`; el comando lo usa).** Un compañero por lado, en un lugar propio al lado del
  poder de héroe, a la mitad de tamaño. No es un esbirro ni un poder de héroe: no ocupa tablero, no cuesta maná y nada que mejore el
  poder lo toca. El tuyo sale al azar de la semilla de la run: se une después de la pelea 1 y evoluciona después de la 4 y de la 6,
  con un globo del posadero. Cada jefe desde la pelea 2 trae uno de otro tipo, en la misma forma, que se usa solo. Las tres formas:
  - Dragón: 1/2/3 de daño a un esbirro enemigo aleatorio, cada 2 turnos. Demonio: -1/-2/-3 de ataque a un esbirro enemigo, cada 2.
  - Bestia: cambia una carta de tu mano por la próxima del mazo, cada 3/2/1 turnos (con más de 6 en mano muestra 6).
  - Elemental: congela 1 esbirro enemigo cada 3 turnos, 1 cada 2, 2 cada 2.
  - Tótem: cada 2 turnos ves tu próxima carta (la dejás o va al fondo), o elegís entre 2, o entre 3.
  - Solos: Mecánico, frena 1/2/3 del próximo daño a tu héroe y descansa 2 turnos. No-muerto, al morir un esbirro tuyo otro recibe
    +1/+1, +2/+2 o +3/+3 y descansa 2. Murloc, +1/+2/+3 de vida al primer esbirro de cada turno. Naga, +1/+2/+3 de ataque a uno
    tuyo con el primer hechizo de cada turno. Jabalí, 1/2/3 al primer enemigo que ataca a tu héroe en cada turno.

  Reglas: `engine/SabberStoneCore/src/Actions/RunCompanionRules.cs`; cartas: `RemixCompanions.cs`; run:
  `plugin/Runs/RunCompanionOptions.cs`; nombres, textos y pantalla: `plugin/NativeCompanions.cs` (las imágenes no van en el
  repositorio). Se apagan con `[Remix] Companions`; `[Remix] CompanionTest` prueba uno (`dragon-2`, o `dragon-2,mech`: el tuyo y el
  del jefe). Pruebas: `run-companions` en `engine-proof` y `RunCompanionTests` en `tests/runs`.
- **Refuerzos (remix 9.17, `--reinforcements 3:3`; el comando lo usa).** Desde la pelea 3 cada lado puede llamar, una vez por pelea y
  pagando su maná, a un personaje que entra como esbirro y hace una sola cosa. El tuyo es un héroe de otra clase, el mismo toda la
  run, sorteado con su semilla (un globo avisa quién se suma); el del jefe es un villano distinto en cada pelea, nunca él mismo, y lo
  llama solo, al empezar su turno, cuando puede pagarlo y lo necesita (remix 9.18): cuando lo que hace al entrar rinde (Hagatha espera
  un esbirro grande, Cyanigosa varios chicos, Sharky uno dañado que valga), cuando tu mesa lo amenaza o lo supera, con un tercio de la
  vida si le sirve, y con un cuarto sin esperar más. Su círculo está al lado del lugar del
  arma, en espejo del compañero; sin arma se ve el aro vacío, en gris.
  - Tuyos (maná, cuerpo): Illidan 6 5/3, Valeera 4 4/3, Jaina 6 4/4, Malfurion 7 3/5, Anduin 6 4/5, Thrall 6 3/4, Gul'dan 6 5/5,
    Garrosh 7 5/7, Rexxar 7 4/4, Uther 7 4/5, Poxi 8 5/5 (Caballero de la Muerte; hasta la 9.19 era Arthas, el Rey Exánime, enemigo de la run).
  - De los jefes: Sharky McFin 5 5/4, S'thara 5 4/4, Lana'thel 6 4/5, Hagatha 6 3/4, Rafaam 6 4/4 (9.20: Arch-Villain, sus tres diablillos son 2/1 con Embestida), Gnomenapper 6 4/4, Baz'hial 6 4/4,
    Zaraam 6 3/5, Cyanigosa 7 5/5, los gemelos malvados (George 3/4 y Karl 3/5) 8.

  Reglas: `engine/SabberStoneCore/src/Actions/RunReinforcementRules.cs`; cartas: `RemixReinforcements.cs`; run:
  `plugin/Runs/RunReinforcementOptions.cs`; nombres, textos, voces y pantalla: `plugin/NativeReinforcements.cs` (las imágenes de los
  gemelos no van en el repositorio). Se apagan con `[Remix] Reinforcements`; `[Remix] ReinforcementTest` prueba uno (`jaina`, o
  `jaina,hagatha`: el tuyo y el del jefe). Pruebas: `run-reinforcements` en `engine-proof` y `RunReinforcementTests` en `tests/runs`.
- **Reliquias en monedas (remix 9.19, la maqueta B).** En una pelea cada reliquia es una moneda redonda (el aro del arma del cliente con
  el dibujo de la reliquia) en un racimo de dos columnas al lado de su héroe: las tuyas a la izquierda de tu héroe, desde su altura
  hacia arriba; las del jefe a la derecha del suyo, hacia abajo. Con más de cinco filas se suma una columna hacia afuera, y si no
  entran se achican todas igual. Solo se miden los lugares de los héroes, así que no se mueven de una pasada a otra y se ven con
  cualquier cantidad de reliquias (LISTA-BUGS 9: con cinco o más a veces no aparecían). El mouse encima muestra la carta grande al
  lado del racimo, hacia el tablero. Cuando la reliquia hace algo (un bloque del juego que viene de ella o de lo que ella creó), su
  moneda late con un halo dorado detrás (9.20: no en los primeros segundos, cuando se disparan las del comienzo). 9.20: la moneda muestra
  un cuadrado del centro del dibujo (las cartas traen franjas blancas arriba y abajo), mira a la cámara para verse redonda y no aparece
  hasta que termina el mulligan. Las visitas y las ofertas siguen con la tira de cartas. Código: `plugin/RunRelicStrips.cs`
  (`LayCoins`, `Fired`), `plugin/NativeRunRelicStrips.cs`, `plugin/NativeBoardCoin.cs`; pruebas: `RunRelicStripsTests` en
  `tests/native-bindings-logic`.
- **Jefe mejorado (remix 8.19, `--map-enhanced`, con `--map-rules` y `--boss-relics`; el comando lo usa).** Cada run
  trae de 1 a 2 en el mapa (`enhancedMin`, `enhancedMax`, desde la ronda 3, nunca el jefe final), en lugar de uno de los dos
  jefes de una fila. No hay más élites (remix 8.53, `"elites": false`: se parecían demasiado); una run guardada antes conserva
  su mapa con élites. Es el mismo jefe de la ronda, más fuerte en todo. Pelea como la ronda siguiente (afijos, doradas, maná y mazo que
  crece), con 50 % más de vida, 1 de maná más, 4 puntos de afijos más (más afijos y más altos) y su propia reliquia de
  `remix/bosses/relics.json`. Cuenta como la pelea de la ronda, paga el 150 % del oro, una reliquia legendaria a elegir entre 3 y una
  activa a elegir entre 3 (remix 9.16; una sola activa, aunque la ronda ya diera una)
  (`enhancedRarity`, remix 8.53: lo que pagaba la élite, en lugar de las reliquias de los jefes). Los números están en el
  bloque `"map"` (`remix/tools/map.py`, `ENHANCED`; `plugin/Runs/RunMapRules.cs`). Prueba: `EnhancedBoss()` en `tests/runs`.
- **Avisos del tabernero (remix 9.16).** La primera vez que pasa algo (un Chrono Event, la primera mascota, un élite a la vista o
  vencido, el laboratorio, una derrota, el jefe final, el fin de una run) el tabernero lo explica, una sola vez en la vida del
  perfil. Se apagan en las opciones («Innkeeper Tips»); al prenderlos de nuevo se repiten. Textos y reglas: `plugin/RunTipRules.cs`;
  cuándo: `plugin/NativeRunTips.cs`.
- **Revancha (remix 8.37).** Una pelea de ronda que no se gana (un empate, una pelea cortada o una derrota revivida) devuelve
  su fila: se pueden volver a elegir todas sus peleas, la misma, la élite o el jefe mejorado incluidos. Una fila con una sola
  pelea (el jefe final) la repite. Antes, el revivir cerraba la pelea que mató al jugador; ya no cierra ninguna. La élite
  ganada en la revancha paga igual (un tesoro pasivo y uno activo). Código: `RunEngine.ReopenMapRow`
  (`plugin/Runs/RunEngineMap.cs`). Pruebas: `EliteRematch` en `tests/runs/RunMapForksTests.cs`, `RunRevive825Tests`.
  Desde remix 8.39 se abren todas las peleas de ronda de la fila, también las que el camino tomado no alcanza (caso real de
  la 8.38: la visita llevaba solo a la élite, y después de revivir volvía a ofrecer solo la élite); se guarda en
  `RunRemixState.MapRowOpen` hasta que se elige una, y la pantalla del mapa dibuja la línea a cada una (`RunEngine.MapEdges`).
- **Sin pelea opcional (remix 8.39, mapa de versión 7).** El usuario: nunca se elegían. Con `"optionalFights": false` en el
  bloque `"map"` (lo pone `--map-rules`, `remix/tools/map.py`; `--map-optional-fights` las vuelve a poner) las filas de
  elección quedan con sus dos visitas, y dos filas de dos nodos se unen todos con todos (con dos carriles rectos la primera
  elección decidía todo el camino). Una run guardada con un mapa de versión 1 a 6 conserva sus peleas opcionales.
- **La élite nunca es el único camino (remix 8.39, mapas de versión 4 en adelante, también los guardados).** Un nodo cuyas
  líneas a una fila de peleas llegan solo a una élite o a un jefe mejorado también lleva al jefe común más cercano
  (`RunMapLayout.PlainWayOn`). La élite sigue pagando un tesoro pasivo y uno activo. Pruebas: `MapVisits839` en
  `tests/runs/RunMapForksTests.cs`.
- **Herrería y campamento (remix 8.19, `--smithy --camp`; el comando los usa; desde la 8.56 el campamento solo está en las runs
  guardadas antes, y la herrería abarata el poder).** Dos nodos del mapa, en las filas de
  elección junto a la tienda y el laboratorio, solo en las runs empezadas con la opción (una run guardada antes no cambia su
  mapa). Se abren con la pantalla de la tienda (el molde clásico de 8.14), con sus propias pestañas. La **herrería** hace tres
  trabajos (y el del poder, 8.56) sobre una copia del mazo, cada uno una vez por visita: *dorar* (la copia pasa a dorada y tira afijos hasta tener 3;
  la opción ya muestra cuáles; 13/15/20/25 de oro por rareza, el polvo de antes a la mitad), *innata* (10 de oro: la carta empieza en la mano inicial; sin
  tope en el mazo; si hay más innatas que lugares, 3 yendo primero y 4 yendo segundo, salen al azar entre ellas; la que se
  devuelve en el mulligan vuelve al mazo en un lugar al azar) y *aligerar* (12 de oro: cuesta 1 menos, en la oferta y en la
  partida; nunca baja de 1 una carta con Eco). Las marcas innata y aligerada no cuentan para el tope de afijos. El
  **campamento** ofrece una sola elección gratis: sacar una carta del mazo (si sobra del mínimo) o mejorar el poder de
  héroe básico de la clase a su forma de Justicar Trueheart (`AT_132_<CLASE>`, Rango 2: Daga de 2/2, Fuego de 2, Curar 4,
  etc.): son cartas reales del cliente que el motor ya juega, salen en el retrato y en la partida por el mismo camino que un
  poder elegido, y no piden reglas ni pantallas nuevas. Un poder ya cambiado (elegido de `heroPowers`) no tiene mejora; el
  campamento ofrece entonces solo sacar una carta. Desde remix 8.37 hay una tercera elección, **abaratar el poder**: el poder
  de héroe que juegue la run (el básico, el mejorado o uno elegido) cuesta (1) menos el resto de la run
  (`RunRemixState.HeroPowerDiscount`, guardado; la pelea lo aplica con `GameConfig.Player1HeroPowerDiscount`). Se ofrece en
  cada campamento, pero el poder nunca baja de (1): un poder de (2) se abarata una sola vez, y si después cambia por uno más
  barato el descuento se recorta (`RunEngine.CampHeroPowerDiscount`). `"discount": false` en el bloque `"camp"` la saca.
  `--smithy-prices PCT` escala los precios, `--smithy-golden-affixes N` cambia el tope de los afijos del dorado y
  `--camp-no-power` saca la mejora (quedan quitar una carta y abaratar). Motor: `plugin/Runs/RunSmithy.cs`,
  `RunEngineSmithy.cs`, `RunAffixes` (marcas) y `Game.BeginDraw` (mano inicial); script: `remix/tools/smithy.py`.
  Pruebas: `RunSmithyTests` en `tests/runs`, `Places` en `tests/remix-variant`.
- **Ningún jefe cambia un poder de héroe.** Los mazos de `remix/bosses/*-bosses.json` ya no tienen cartas que reemplazan o
  cambian un poder (Sir Finley, Justicar, Majordomo, Sideshow Spelleater, Fencing Coach, Vilefin Inquisitor, Renounce
  Darkness): Highlord Omokk perdía ME SMASH con Sir Finley. `remix-variant` juega cada carta de cada mazo de jefe en el motor
  y falla si alguna cambia el poder (o el héroe) de cualquiera de los dos; `make_bosses.py` las deja fuera de los mazos que
  genera (`HERO_POWER_CHANGERS`, que la suite comprueba). Los mazos que las tenían quedaron de 25 a 29 cartas.
- **Los afijos sobreviven a una transformación propia.** Una carta de la run que en la mano o el mazo se vuelve una forma
  suya (un objeto Unidentified revelado, una mejora en la mano) sigue con sus afijos (`RunAffixes.CarryOver`, llamado desde
  `Generic.ChangeEntity`); Polymorph o un efecto del rival que la transforma en otra carta se los saca.
- **Fallar sin cerrar el juego.** Si el motor no puede armar la variante de una carta, la pelea la juega con menos afijos (o
  la carta normal) y el log dice `RUN_AFFIX_FALLBACK`; la run guarda sus afijos igual. La pelea de una run se arma en la
  pantalla de la run (`ClientBridge.StartRunMatch`), así que un error vuelve a esa pantalla con "The fight could not start".

- **Afijos legendarios y míticos** (`--legendary-affixes`): pools propios, el mítico fuera del tope de 3. La regla de
  lástima (`pity`) ya corre: si a la ronda 6 ninguna oferta mostró un legendario, se fuerza uno en una carta de la oferta
  (después de las tiradas normales, que no cambian). Con remix.7 no hace nada: ahí el legendario no tiene pool.
- **Afijos persistentes** (Evolution, Soul Collector, Robo de alma, Eternal Knowledge): lo que crecen en una pelea
  ganada queda en la run (`RunState.Remix.Growth`) y la próxima pelea lo juega. Una derrota no guarda nada.
- **Dorado por triple** (`--triple-merge`): tres copias normales de un esbirro (nunca un tesoro) se fusionan en una dorada
  al elegir la tercera. La dorada tiene doble ataque y vida, PREMIUM para el brillo del cliente y su Battlecry y su
  Deathrattle dos veces. Herencia baraja 3 copias doradas sin afijos.
- **Anomalías** (`--anomalies`, `--anomaly-every N`): una por run, o una nueva cada N rondas, sorteada con la semilla. No
  gasta tiradas de la run, así que los jefes y las ofertas no cambian. Va a los dos jugadores con `RunAnomalies.Apply`.
  Battle Scars y Multiclassing quedan afuera (su regla es de la run). Con `--anomaly-choose` (remix.8.3; el comando lo
  usa) la run arranca con una elección en la pantalla de tesoros, después del poder de héroe: 3 anomalías del pool (del
  pool hostil en Ascension 10) o el botón "Sin anomalía" ("No anomaly" en inglés). Lo elegido, ninguna incluida, queda
  para toda la run (`RunRemixState.AnomalyChosen` y `Anomaly`); no se combina con `--anomaly-every`. La oferta usa su
  propia semilla y no gasta tiradas de la run. Se ve en la pantalla de la run (la primera fila del mazo) y al empezar
  cada pelea (el cartel "Anomaly" del mulligan, `GAME_TAG` ANOMALY1).
- **Poder de héroe** (`--hero-powers choose|random`): elegir 1 de 3 de `remix/heropowers/heropowers.json` antes del
  draft (el básico de la clase es una opción más; saltear deja el del héroe), o uno al azar por run.
- **Ascension** (`--ascension`, de `remix/bosses/ascension.json`): 6 niveles (10 hasta remix 8.72; los cuatro que no hacían nada sin afijos ni anomalías se fueron). Ganar una run en el nivel N desbloquea el
  N+1 (las de debug no cuentan), y la próxima run arranca en el más alto desbloqueado. Vida del jugador, opciones de botín
  y de tesoro, recompensas quitadas (se sortean igual y se descartan, para que la semilla dé lo mismo en todos los
  niveles), vida, maná y reliquias del jefe, puntos extra de afijos de jefe y anomalía hostil.
- **Reliquias de jefe** (`--boss-relics`): van al loadout del jefe en las rondas de reliquia.
- **Afijos de jefe** (`--boss-affixes`): cada jefe gasta un presupuesto de puntos por ronda de
  `remix/bosses/boss-affixes.json` (común 1, raro 2, épico 4, legendario 8; 2 puntos en la ronda 1 hasta 25 en la 8).
  Sortea rangos con los pesos de la franja de la ronda hasta que no le alcanza para nada que entre, así que un jefe
  sale con muchos afijos chicos y otro con pocos grandes. Ascension suma puntos. Sembrado por semilla y jefe; nada se
  guarda ([bosses/README.md](bosses/README.md), "Afijos de jefe").
- **Sets de reliquias: se sacaron en remix 8.37** (el usuario). Ya no hay sets, bonus de 2 o 3, `favor` ni la línea
  "set N/M" en las cartas; `--relic-sets` ya no existe y un bloque `"relicSets"` viejo no cambia nada. Todas las reliquias
  de la tienda cuestan lo mismo (`Relic`, 15 de oro; las de un set costaban 20). Los ganchos del motor que daban los bonus
  siguen (`EncounterSpec`, `GameConfig`); la run solo usa el del poder de héroe, para la herrería (y el campamento de las runs guardadas).
- **Desafíos** (`--challenges`, necesita afijos; desde remix 8.14 el comando de arriba ya no los pide, así que la variante
  no los trae): al empezar, después del poder de héroe y antes del draft, la pantalla de
  tesoros ofrece 3 desafíos; se puede saltear. Cumplido, la ronda siguiente empieza con el regalo: 1 de 3 cartas del mazo
  (nunca un tesoro), cada una con un afijo legendario que puede tomar. Sin castigo si no se cumple. Los 4 de v1:
  `lean-deck` (al ganar la ronda 5, 20 cartas o menos), `no-treasure` (al ganar la 4, 2 tesoros pasivos o menos),
  `golden-pair` (1 dorado hasta la 6, solo con `--triple-merge`) y `affix-hoarder` (hasta la 5: 4 cartas con afijo; con la
  chance de afijo al 100 %, donde toda carta trae uno, 7 cartas con afijo raro o mejor con `--draft-affixes` y 4 sin él,
  `affixTier`; el porqué está en `remix/tools/remix8.py`, `hoarder_goal`).
  `no-reroll` quedó afuera: termina con la run y su premio no puede ser una oferta. Desde la 8.5 el premio suma 30 de oro
  de la run con `--shop`, o una oferta de reliquia después del afijo sin ella.
- **Cartas de la clase** (`--class-share P`, remix.8.3; el comando usa 0.66): cada carta ofrecida (draft, elección suelta,
  botín en paquetes o en elecciones) primero sortea clase o neutral, de la clase con probabilidad P, y después sale de ese
  lado con los pesos de siempre (el `favor` de los sets); si un lado no tiene cartas, sale del otro. Usa el mismo sorteo
  sembrado de la oferta. Sin el flag (`"classShare"` ausente) el sorteo es el de antes, carta por carta: `ClassShareOffers()`
  en `tests/runs` lo comprueba con las ofertas de 100 semillas.
- **Siempre 2 de la clase y 1 neutral** (`--class-mix 2:1`, remix 8.17; el comando lo usa): cada oferta de 3 cartas (draft,
  elección suelta, botín en elecciones o en paquetes) trae exactamente 2 cartas de la clase y 1 neutral, siempre en
  ese orden (remix 8.19: 1ª y 2ª de la clase, 3ª neutral; si falta la neutral, su lugar lo ocupa una de la clase). Los paquetes, los pools y el `favor` de los sets siguen eligiendo qué carta sale; la
  mezcla decide solo de qué lado. Si un lado no tiene cartas, ese lugar sale del otro y el log lo dice (`RUN_CLASS_MIX`).
  Manda sobre `--class-share` en esas ofertas; la tienda y el laboratorio siguen con `--class-share`. `ClassMixOffers()` en
  `tests/runs` lo comprueba.
- **La tercera carta, de cualquier clase** (`--other-classes`, remix 8.39, el usuario: "le da un poco de sazón a las runs"; el
  comando lo usa). Desde la 8.53 las ofertas siguen las reglas de las ofertas (arriba), y las cinco
  clases con Galakrond reciben también cartas de Invocar de otras clases. Desde la 8.56 la tienda no vende de otras clases (es lo de la biblioteca), así que el
  sorteo que sigue solo vale sin esas reglas. La carta que no es de la clase (la 3ª de `--class-mix`, o la que `--class-share` sortea neutral) primero sortea su lado entre neutral y cada una de las otras 8 clases, todas
  con la misma chance (1 de 9 cada una; nunca la clase propia ahí), y después sale de ese lado con el arquetipo del mazo: de
  otra clase, una carta que va con el arquetipo mientras esa clase tenga alguna (un Chamán de múrlocs al que le toca
  Paladín recibe un múrloc de Paladín). Solo cartas de los pools de la run de esa clase que el motor juega y que funcionan
  fuera de su clase: nunca una carta de héroe, ni de Galakrond o Invocar para una clase sin Galakrond. Cuántas cartas trae una oferta y los lugares de la
  clase no cambian; la carta entra al mazo, se guarda y se juega como las del mercado negro. Código:
  `plugin/Runs/RunEngineOtherClasses.cs`. Pruebas: `RunOtherClassesTests` en `tests/runs`, `RunProfileChecks` en
  `tests/progression`.

A probar en el juego:
- La copia dorada se ve dorada al robarla, jugarla y arrastrarla. Cambia lo que una carta jugada manda al cliente, así
  que necesita la regla R7 de `native-match` y una prueba en vivo arrastrando con el mouse.
- La pantalla de tesoro con poderes de héroe (los muestra como cartas) y el poder elegido en la pelea.
- El botín con 2 paquetes y el tesoro con 2 opciones (Ascension 6): la pantalla tiene 3 lugares.
- La anomalía y las reliquias del jefe en el loadout de cada lado.
- La vida del jefe con Ascension 3 en la pantalla de la run y en la pelea.
- Los desafíos: hoy se ven como los contratos de Dalaran (DAL_366t1-t4) con su texto original, hasta que
  remix-client-spike les ponga el texto (ver [desafios-y-sets.md](desafios-y-sets.md), "Lo que falta del cliente").
- El regalo legendario: la carta del mazo con el afijo ofrecido escrito en la pantalla de tesoros.
- El descuento de Dalaran 3 en la mano inicial (cambia el costo de una carta en la mano: R7 y una prueba arrastrando).
- El botón "Ascension N" de la pantalla de la run (un clon de Back, de remix-client-spike) pasa por los niveles
  desbloqueados; la run se juega en el elegido (`LocalRunSlot.AscensionChoice`; -1 = el más alto).

## Balance y ritmo: lo que registra el log (remix.8.3)

Cada pelea de run deja en `client/BepInEx/LogOutput.log` una línea `RUN_FIGHT_SUMMARY` cuando su resultado queda guardado,
y cada run que termina (ganada, perdida o abandonada con Retire) una `RUN_SUMMARY`. Cada una es un objeto JSON en una
sola línea (`plugin/Runs/RunTelemetry.cs`, que el simulador de runs también compila; el plugin la llena en
`plugin/NativeRunTelemetry.cs`). Solo lee: no cambia la run, y si algo falla escribe `RUN_TELEMETRY` como advertencia y
sigue.

```text
RUN_FIGHT_SUMMARY {"mode":"loot","seed":1001,"class":"MAGE","round":2,"boss":"...","bossName":"...","asc":2,"result":"win","turns":9,"gameTurns":17,"hpStart":20,"armorStart":0,"hpEnd":4,"armorEnd":3,"bossHpStart":30,"bossHpEnd":0,"deck":14,"relics":1,"affixed":3,"golden":1,"anomaly":null,"seconds":123.5}
RUN_SUMMARY {"mode":"loot","seed":1001,"class":"MAGE","result":"lost","rounds":3,"bossesDefeated":2,"asc":2,"fights":3,"turns":35,"seconds":1560.5,"deck":17,"relics":1}
```

- `result` de la pelea: `win`, `loss`, `concede` o `tie`; de la run: `won`, `lost` o `abandoned`.
- `turns`: los turnos propios del jugador; `gameTurns`: los del motor (los dos jugadores).
- Vida y armadura al empezar: las del juego pasado el mulligan (sin eso, la vida con que se armó la pelea). `deck`,
  `relics` (tesoros pasivos), `affixed` (copias con afijo) y `golden` (copias doradas): el mazo con que se entró.
- `seconds`: tiempo real desde que se arma la pelea hasta su resultado. En `RUN_SUMMARY`, `fights`, `turns` y `seconds`
  suman solo lo que registró esta sesión del juego (una run continuada otro día cuenta lo de ese día).

`python remix/tools/log_triage.py --root <instalación> --out <informe.md>` las junta en la sección "Runs" del informe:
una tabla por run con una fila por pelea y las marcas **paseo** (ganada con más del 90 % de la vida), **muro** (perdida o
concedida antes del turno 8, o ganada con 5 de vida o menos) y **larga** (más de 20 turnos). La suite `log-triage` la
prueba con un log sintético.

### Marcar un bug (F10) y la sección "Posibles bugs"

- **Marcar.** Cuando algo se ve mal, apretá **F10**. Se puede cambiar en `[Diagnostics] BugMarkKey` del cfg del plugin, y `None` la apaga.
  - El juego responde "Bug marcado #n": en partida con su mensaje de juego, y fuera de partida en la línea de estado.
  - El log del plugin recibe un bloque `BUG_MARK #n … BUG_MARK end #n`, y el journal de la partida también, si hay uno abierto.
- **Qué guarda el bloque en partida:** la hora, la partida y el turno.
  - Las manos, los tableros, el maná, la vida y la armadura de los dos, según el motor.
  - El poder de héroe, con `EXHAUSTED` y si el cliente le acepta input.
  - Las opciones que el motor ofrece en ese momento.
  - El estado de input del cliente: modo de objetivo, subopción o elección, carta en la mano del mouse, grito de batalla esperando, y qué bloquea al procesador.
  - Los últimos `MATCH_EVENT`.
- **Qué guarda fuera de partida:** la escena, la pantalla de la run, la tienda y el estado de la run (paso, ronda, oferta y nodo del mapa).
- **Fin de turno.** Cada fin de turno del jugador escribe `PLAYER_TURN_END`: el maná que quedó, las opciones sin usar y cuánto tiempo pasó sin input.
- **Efectos que no corrieron.** Con `[Diagnostics] FxTelemetry = true`, cada efecto que nunca corrió escribe `FX_GAP`: el cliente tiró una excepción, o el hechizo no cargó. `remix/tools/update_test_install.py` lo deja activado en la instalación de prueba.
- **El informe.** `log_triage.py` arma la sección "Posibles bugs" antes de "Runs". Ahí van:
  - cada marca, con las líneas del log de antes;
  - el poder de héroe trabado y el vigía de hechizos;
  - los `RESYNC` por carta;
  - los turnos con input posiblemente trabado: maná y opciones sin usar, y 20 s o más sin input antes de terminar el turno;
  - las excepciones;
  - los `FX_GAP`;
  - los assets que faltan en el `Asset.log` del cliente. Con `--client-logs <cliente>\Logs` también lee esa carpeta.

### Tablero de peleas (`playlog.py dashboard`)

Un solo HTML, sin servidor, sin red ni scripts, con tasa de victorias por ronda, por jefe y por tipo de nodo, largo promedio
de pelea y las ultimas peleas. Se vuelve a generar con el mismo comando despues de cada sesion de juego:

    python remix/tools/playlog.py dashboard --root C:\\Users\\<usuario>\\SoloStoneRemix --out tablero.html --last 30

`--root` suma, solo en lectura, `<root>/playlog/fights.jsonl` al historial de `--dir` (por defecto `private/playlog`).

## Probarla en el juego: notas técnicas

- El launcher verifica en cada arranque que `SoloStone.Plugin.dll` y `SabberStoneCore.dll` coincidan con el manifiesto
  de la instalación (`installer/SoloStone.Launcher/WindowsHost.cs`, `RunGame`). Reemplazar la DLL a mano no anda.
- El camino oficial es armar un instalador propio: `installer/stage.py` y después `installer/build.ps1`
  (`docs/BUILDING.md`, pasos 4 y 5), con la variante copiada sobre `data/runs/loot-v1.json` mientras se arma.
- El save está siempre en `%LOCALAPPDATA%\SoloStone\saves`, aunque se instale en otra carpeta con `--root`.
  Antes de cualquier prueba: backup de `saves\` (y de la instalación si se instala encima).
