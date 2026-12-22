# Spike: cartas cambiadas en el cliente, Reroll/Saltar y segunda vida

Fecha: 2026-12-05. Cliente 37.0.0.254477. Leído de `references/game/Assembly-CSharp.dll` con un inspector local (fuera
del repo). Acá van solo nombres de clases y métodos; nada de código del cliente.

## Veredicto

| Idea | Veredicto | Por qué |
|---|---|---|
| Mejora de cartas (todas las copias de un id) | **Viable** | Un solo punto de carga de definiciones. Todas las pantallas lo leen o lo clonan. Falta probarlo en el juego. |
| Afijos aleatorios | **Viable si el afijo vale para el id** (todas las copias) | Es el mismo mecanismo que la mejora. Un afijo distinto por copia necesitaría ids nuevos en el cliente, y eso no está investigado. |
| Reroll de recompensas | **Viable** | Se clona el botón Back de la pantalla, como el botón de revancha. La pantalla ya sabe volver a llenar sus 3 lugares. `RunEngine.Reroll` ya existe; faltan el envoltorio y la conexión. |
| Saltar una recompensa | **Viable** | El cliente no tiene ese control: es otro clon de Back, con la confirmación nativa. Sirve para las cinco ofertas porque todas usan las mismas pantallas. `RunEngine.Skip` ya existe. |
| Segunda vida (reintentar la pelea perdida) | **Viable, sin prototipo** | Un popup nativo en la pantalla de derrota, antes de que la Dungeon Run muestre la tumba. Hace falta `RunEngine.Revive`. |

Condición para las dos primeras: el motor tiene que jugar lo mismo que muestra el cliente. En la pelea, el costo y los
stats salen de los tags que manda el motor. La definición del cliente solo pone la base (el color del número) y el texto.

## A. Cómo el cliente arma una carta

### Dónde se cargan las definiciones

- `DefLoader.Initialize` llama a `DefLoader.LoadAllEntityDefs` una vez por sesión (también la llaman `CheatMenu` y las
  vistas previas de `Hearthstone.UI.Card`/`CardTile`). Ese método arma la lista de ids con `GameUtils.GetAllCardIds` y llama a
  `EntityDef.LoadBatchCardEntityDefs`.
- `EntityDef.LoadBatchCardEntityDefs` crea un `EntityDef` por id con `GameUtils.TryGetCardTagRecords` (los `CardTagDbfRecord`
  del DBF) y `EntityDef.LoadTagFromDBF` → `LoadTagFromDBF_SetTags` (los tags de referencia van a `m_referencedTags`).
- El resultado queda en `DefLoader.m_entityDefCache` (`Dictionary<string, EntityDef>`, lo devuelve `GetAllEntityDefs`).
  `DefLoader.ClearEntityDefs` lo vacía (lo llaman `Clear` y `WillReset`).
- `DefLoader.GetEntityDef(string)` / `GetEntityDef(int dbId)` devuelven **el objeto cacheado**. Con un id desconocido hay
  un error fatal de desarrollo (por eso el prototipo lee el diccionario y no llama a `GetEntityDef`).
- `DefLoader.LoadFullDef` / `GetFullDef` usan `GetEntityDef`, así que dan el mismo objeto.
- `EntityDef.Clone` copia los tags del objeto cacheado. Lo usan `Entity.GetOrCreateDynamicDefinition`,
  `CollectionDeckSlot.CreateEntityDefOverride`, `Hearthstone.UI.Card.CreateObject`, el jefe de la Dungeon Run
  (`AdventureDungeonCrawlDisplay.OnBossFullDefLoaded`) y más. Un clon hecho **después** del cambio lo hereda.

### Quién lee costo, ataque y vida

- `Actor.UpdateTextComponentsDef` / `UpdateCostTextMesh(EntityDef)` leen `GetTag(COST/ATK/HEALTH)` de la definición del actor.
  Es lo que muestran la colección, el botín, los tesoros y las cartas grandes fuera de la pelea.
- `CollectibleCard.ManaCost/Attack/Health` leen en vivo su `m_EntityDef` (el cacheado). Los usan los filtros, el orden y la
  curva de la colección. `CollectibleCard.m_CardName` se cachea al crearse; el nombre no cambia.
- En la pelea, `Actor.UpdateCostTextMesh(Entity)` muestra `entity.GetCost()` (el tag del motor) y lo colorea con
  `UpdateTextColor(…, entity.GetDefCost(), entity.GetCost(), …)`. `Entity.GetDefCost/GetDefATK/GetDefHealth` leen
  `GetEntityDef()`, que es el objeto cacheado o su clon dinámico. **Conclusión:** en la pelea, el número sale del motor y
  el color sale de comparar con la definición. Si los dos coinciden, el número se ve blanco, como una carta normal.
- **Pantalla de botín:** `AdventureDungeonCrawlRewardOption.SetRewardData` → `DefLoader.LoadFullDef` →
  `OnTreasureFullDefLoaded` → `OnTreasureActorLoaded` → `Actor.SetEntityDef(fullDef.EntityDef)`. La lista de cartas del
  paquete (`SetLootCrateContents`) usa `DefLoader.GetEntityDef(dbId)`. **El costo del botín sale de la definición, no de
  una entidad.**
- **Pantalla de tesoros:** usa el mismo `AdventureDungeonCrawlRewardOption`, con `OptionType` de tesoro.
- **Mazo de la run:** usa la bandeja de mazo (`AdventureDungeonCrawlDeckTray`) con fichas de colección, que leen la definición.
- Lo que lee el DBF **crudo**, sin pasar por `EntityDef`: `GameUtils.GetCardTagValue`, `GameDbfIndex.GetCardTagValue` y
  `TryGetCardTagRecords` (en `RewardUtils.CreateCardDataModelFromRecord`, `RewardFactory`, reglas de Zilliax, coleccionable,
  poder de héroe, clase). Ninguno lee costo ni stats para las pantallas de la run. `Hearthstone.UI.Card.GetDesiredData` toma
  los stats del `CardDataModel` cuando el widget tiene `m_useStatsFromDataModel`; si no, los toma de `EntityDef.GetCost/GetATK/GetHealth`.

### Cómo se arma el texto

- `EntityDef.GetCardTextInHand` → `GetCardTextBuilder()` (elige el constructor con `OVERRIDECARDTEXTBUILDER` o
  `CardDbfRecord.CardTextBuilderType`, y lo cachea en `m_cardTextBuilder`) → `BuildCardTextInHand(EntityDef)` →
  `CardTextBuilder.GetDefaultCardTextInHand` → `GetCardTextInHandForAssembledMinon` → **`CardTextBuilder.GetRawCardTextInHand(string cardId)`**
  → `GetCardRecordTextInHand` (`CardDbfRecord.TextInHand`, ya en el idioma del cliente) → `TextUtils.GetDefaultTextVariant`.
  Después, `TextUtils.TransformCardText` resuelve `$`, `#`, `@` y los demás tokens.
- Unos 40 constructores especiales (Herald, Galakrond, Decorate, Modular…) también piden el texto a `GetRawCardTextInHand`.
  Solo la variante "ensamblada" (`BuildCardTextInHand(Entity, true)`) lee `GetCardRecordTextInHand` directo.
- El plugin ya tiene un prefijo en `GetRawCardTextInHand` (`ClientBridge.LocalRawCardText`). En la pelea (`staged`), da el
  texto del motor en el idioma del cliente.
- Negrita: el texto crudo trae `<b>…</b>` y se dibuja tal cual.
- Ayuda de palabras clave: `TooltipPanelManager.UpdateKeywordHelpForAdventure/ForCollectionManager(EntityDef, …)` →
  `SetUpPanels` → `SetupKeywordPanelIfNecessary` → `GetEntityTagValuesForKeywordPanel`, que mira `HasTag/GetTag` y
  `GetReferencedTag` de la definición. **Con poner el tag `LIFESTEAL` en la definición aparece el cuadro de Robavida.**
  El nombre traducido se obtiene con `GameStrings.GetKeywordName(GAME_TAG)`.

### El punto de parche más angosto

1. **Stats y palabras clave:** un postfix en `DefLoader.LoadAllEntityDefs` que escribe los tags de la tabla en los
   `EntityDef` cacheados. También se escriben al instante si las definiciones ya estaban cargadas. Es un solo lugar y
   cubre todas las pantallas, porque todas leen o clonan ese objeto.
2. **Texto:** un postfix (prioridad `Last`) en `CardTextBuilder.GetRawCardTextInHand(string)`. Corre después del prefijo de
   `ClientBridge`, así que vale igual en la pelea y fuera de ella.

Se descartaron:
- Cambiar `CardTagDbfRecord` o `CardDbfRecord.TextInHand`: lo lee más gente, incluido el DBF crudo, y es más difícil de deshacer.
- Parchear `EntityDef.GetTag`: es muy caliente y lo usan todas las entidades.

## Prototipo A (hecho, sin probar en el juego)

| Archivo | Qué hace |
|---|---|
| [`plugin/CardDefOverrideRules.cs`](../../plugin/CardDefOverrideRules.cs) | Lógica pura, sin cliente. `CardDefOverride` (id, `Cost`, `Attack`, `Health`, `AddKeywords` como tags, `Text` por idioma). `Refusal` dice qué no se puede aplicar: stats o palabras clave en algo que no es esbirro ni arma, valores fuera de rango, un tag que no es palabra clave conocida. `TagWrites` da las escrituras. `Text` pone `<b>Palabra</b>` adelante (separadas por coma, sin repetir las que el texto ya nombra, y después de `[x]`) o reemplaza el texto entero para un idioma. `Examples` arma el demo. |
| [`plugin/CardDefOverrides.cs`](../../plugin/CardDefOverrides.cs) | Los dos postfix. `Set(entries)` reemplaza la tabla: primero devuelve los valores viejos y después escribe los nuevos. `Clear()` la vacía. Guarda el valor original de cada tag y solo lo devuelve si el objeto cacheado sigue siendo el mismo. Si el cliente recarga, vuelve a escribir. Deja logs `CARD_DEF_OVERRIDE …`. |
| `plugin/OfflineProbe.cs` | Una línea de registro (más un comentario) después de `NativeLanguageOption.Initialize`. |
| [`tests/native-bindings-logic/CardDefOverrideRulesTests.cs`](../../tests/native-bindings-logic/CardDefOverrideRulesTests.cs) | 26 chequeos de las reglas. Están registrados en el `.csproj` y el `Program.cs` de la suite. `python tests/run.py --suite native-bindings-logic` pasa. |

Config (`BepInEx/config/solostone.plugin.cfg`, sección `[Remix]`, la crea el juego en el primer arranque):

```ini
[Remix]
CardDefOverrideDemo = false        # true: aplica el demo al arrancar
CardDefOverrideDemoCards = EX1_393 # ids de esbirros, separados por coma: costo 1 + Robavida
```

El plugin compila con las definiciones del instalador (build aislado en el scratchpad, 0 errores). No se armó ni se
instaló nada.

### Riesgos A

1. **El cambio es global por id.** Si nadie llama a `Clear()` al salir de la run, la colección y los mazos de ranked
   muestran la carta cambiada, aunque el motor de ranked juegue la original. La tabla tiene que tener dueño (ver
   "Integración").
2. **Coherencia con el motor en la pelea.** El número de costo, ataque y vida viene del motor. Si el motor no aplica la
   mejora, la carta muestra la base cambiada como referencia: un 2 coloreado contra una base de 1, y el texto dice
   "Robavida" aunque no la tenga. Las copias del **rival** con el mismo id también comparten la definición y el texto. Hay
   que aplicar la mejora en el motor a todas las copias de ese id del jugador, y evitar ids mejorados en los mazos de
   jefes (o aplicárselos también a ellos).
3. **Caches.** Lo que ya está dibujado no se redibuja solo, y los clones viejos (`Entity` dinámicas de una pelea en
   curso, `UI.Card` ya creadas, `CollectionDeckSlot`) conservan los valores viejos. Hay que llamar a `Set` **antes** de
   entrar a la pantalla o la pelea. El texto no se cachea (se pide en cada armado). `CollectibleCard` cachea el nombre y
   los tokens de búsqueda: buscar "Robavida" en la colección puede no encontrar la carta (es menor). `m_cardTextBuilder`
   no se toca.
4. **Texto.** El texto agregado es el nombre traducido de la palabra clave, así que anda en los 13 idiomas. Un texto
   reemplazado entero necesita una entrada por idioma (si falta, queda el texto del cliente con las palabras clave
   adelante). Para cartas con constructor especial (Herald, modulares, ensambladas) la palabra clave sale igual porque
   pasa por el mismo método, pero el reemplazo entero no se probó. Los cambios de costo **no** cambian textos con
   números ("Cuesta (1) menos", `$`/`#`). Un afijo como "+1 de daño de hechizos" necesitaría texto por idioma.
5. **Chequeos propios del juego.** Las reglas de mazo, el crafteo, la rareza y el "coleccionable" leen el DBF crudo o
   tags que no se tocan. La jugabilidad en la pelea (maná, arrastre, predicción de la jugada, regla R7) usa la entidad
   del motor: el prototipo no cambia nada de lo que se manda en una jugada. Los filtros de costo de la colección usan la
   definición cambiada. Si la pantalla de premios del final de la run usa widgets con stats del `CardDataModel`
   (`RewardUtils.CreateCardDataModelFromRecord`), ahí se ve el costo del DBF. No aplica a las cartas mejoradas, porque los
   premios son cartas base.
6. **Palabras clave con efecto visual en mesa** (Provocar, Escudo divino): en la mesa se dibujan desde la entidad del
   motor, no desde la definición. Fuera de la pelea solo se ve el texto y el cuadro de ayuda.
7. **`client-bindings.txt`.** Ya figuran `CardTextBuilder.GetRawCardTextInHand`, `DefLoader.GetAllEntityDefs/HasLoadedEntityDefs`,
   `EntityBase.GetTag` y `AdventureDungeonCrawlDisplay.OnRewardOptionSelected`. Faltan: `DefLoader.LoadAllEntityDefs` y
   `AdventureDungeonCrawlPlayMat.SetPlayMatState` (ganchos), `EntityBase.SetTag(int, int)` y `GameStrings.GetKeywordName`
   (llamadas), y `AdventureDungeonCrawlDisplay.m_gameSaveDataServerKey/SetPlayMatStateFromGameSaveData` (reflexión).
   Si alguno no existe, el módulo lo registra en el log y no se instala; el resto del plugin sigue. Antes de un PR hay
   que regenerar la lista con `tool bindings --write` (ver `docs/TESTING-GUIDE.md`).

## B. Reroll y Saltar en la pantalla de recompensas

### Qué hay en el cliente

- La pantalla es `AdventureDungeonCrawlDisplay` (singleton `Get()`). Sus botones son `m_BackButton` (`UIBButton`),
  `m_ShowDeckButton` (`UIBButton`, ver mazo), el de retirarse (`m_retireButtonReference`, un widget asíncrono) y el Play del
  `AdventureDungeonCrawlPlayMat`. Ninguno sobra: Back, Ver mazo y Retirarse se usan, y Play no se ve mientras hay ofertas.
- **No hay ningún control de "saltar" o "no gracias".** En la Dungeon Run original elegir es obligatorio. En todo
  `Assembly-CSharp` no aparece ningún botón de saltar ni de reroll en las clases `AdventureDungeonCrawl*`. Los reroll
  nativos son de otros sistemas: `RerollUIManager` y `PlayerLeaderboardMainCardActor.m_heroRerollButton` (Battlegrounds),
  `MulliganManager.m_refreshButton`, `QuestTile` y `RedundantNDEPopup.m_rerollButton`. Vienen atados a sus propios widgets,
  FSM y modelos de datos, así que no conviene trasplantarlos. **Hay que agregar los botones.**
- Las cinco ofertas (botín, tesoro pasivo, tesoro activo, elección suelta y quitar una carta) pasan por las mismas dos
  pantallas. El botín usa `ShowLootOptions` y las otras cuatro usan `ShowTreasureOptions` (como la sirve `RunSaveData`).
  Las dos dejan el play mat en `SHOWING_OPTIONS` con los mismos 3 `AdventureDungeonCrawlRewardOption`. Por eso **un solo
  mecanismo cubre las dos pantallas y las cinco ofertas**.
- La oferta llega por el save: `SetPlayMatStateFromGameSaveData` (privado) lee las subclaves
  `DUNGEON_CRAWL_LOOT_OPTION_A/B/C`, `DUNGEON_CRAWL_TREASURE_OPTION` y `…_PLAYER_CHOSEN_LOOT/TREASURE` del server key
  (`m_gameSaveDataServerKey`, estático privado). Con oferta, llama a `ShowLootOptions(a, b, c)` o `ShowTreasureOptions(list)`.
  Sin oferta, llama a `ShowNextBoss(GetPlayButtonTextForNextMission())`.
- `ShowLootOptions/ShowTreasureOptions` **reusan** los 3 lugares (`m_rewardOptions`) y llaman a `SetRewardData` en cada
  uno, que destruye el actor anterior (`m_bigCardActor`) antes de cargar el nuevo. Llamarlas de nuevo con otra oferta está
  dentro de lo que la pantalla sabe hacer. Lo que hay que mirar en vivo es la animación al repetir la transición desde
  `SHOWING_OPTIONS`, y el paso de `SHOWING_OPTIONS` a `SHOWING_NEXT_BOSS` sin que se haya elegido una opción (después de Saltar).
- **Cómo llega hoy la elección al plugin:** el click en una opción hace que el cliente escriba `PLAYER_CHOSEN_LOOT/TREASURE`
  en el save. `NativeUIProbe` lo intercepta → `NativeRunModes.TryWrite` → `RunSaveData.Interpret` (`ChooseLoot/ChooseTreasure`)
  → `LocalProfile.ChooseRunReward` → `RunEngine.Choose`. Después el plugin vuelve a servir con `NativeRunModes.Serve`.
  El cliente no tiene ninguna escritura que signifique "saltar" o "reroll", y no conviene inventar valores en sus subclaves.
  **Los dos botones nuevos le hablan al plugin directamente** (listener de Unity en el clon), sin pasar por el save del cliente.

### Diseño (uno para los dos)

| | Reroll | Saltar |
|---|---|---|
| Cuándo se ve | Play mat en `SHOWING_OPTIONS`, server key de un modo run y `RerollsLeft() > 0` | Igual, con `CanSkip()` |
| Botón | Clon de `m_BackButton` con el texto del cliente `GLUE_BACON_REROLL` + " (N)" | Clon de `m_BackButton` con `GLOBAL_SKIP` |
| Dónde | Encima de Saltar (o encima de Back si Saltar no está) | Justo encima de Back |
| Confirmación | No (cuesta un reroll, que se ve en el contador) | Sí: `AlertPopup` del cliente, `CONFIRM_CANCEL`, Escape cancela |
| Lado de la run | `RunEngine.Reroll` (ya existe) | `RunEngine.Skip` (ya existe) |
| Después | `NativeRunModes.Serve` + `SetPlayMatStateFromGameSaveData`: tres opciones nuevas | Lo mismo: la oferta siguiente, o el próximo jefe con Play |

Los dos se ocultan al elegir una opción (postfix en `OnRewardOptionSelected`) y al salir de `SHOWING_OPTIONS`. Mientras
corre una acción quedan deshabilitados.

### Prototipo B (hecho, inerte, sin probar en el juego)

[`plugin/NativeRunOfferButtons.cs`](../../plugin/NativeRunOfferButtons.cs), registrado con una línea en `OfflineProbe.cs`
(reemplaza al primer intento, `NativeRunReroll.cs`, que solo tenía Reroll). Compila. Ganchos: un postfix en
`AdventureDungeonCrawlPlayMat.SetPlayMatState` y otro en `AdventureDungeonCrawlDisplay.OnRewardOptionSelected`. No se
ve nada hasta que el lado de la run asigna `NativeRunOfferButtons.Actions`:

```csharp
// En NativeRunModes.Install (o donde se arme el engine), leyendo SIEMPRE la run actual:
NativeRunOfferButtons.Actions = new NativeRunOfferButtons.RunOfferActions {
    RerollsLeft = () => engine.RerollsLeft(profile.RunOf(definition)),   // 0 oculta Reroll
    Reroll      = () => { profile.RerollRunOffer(engine); return true; }, // envoltorio nuevo, como ChooseRunReward
    CanSkip     = () => profile.RunOf(definition)?.Offer != null,       // false oculta Saltar
    Skip        = () => { profile.SkipRunReward(engine); return true; },  // envoltorio nuevo
};
```

Le pasé esta forma de llamada a la sesión `remix-card-remove`. Falta del lado de la run: los envoltorios
`LocalProfile.RerollRunOffer/SkipRunReward` (con `ChangeRun`, como `ChooseRunReward`) y esa asignación. Si devuelve
`false` o tira una excepción, la acción queda rechazada: queda en el log y la pantalla no cambia.

Riesgos B:
- La posición de los botones, a confirmar en vivo (puede chocar con Ver mazo; también en celular).
- La animación al volver a entrar a `SHOWING_OPTIONS` y el salto directo a `SHOWING_NEXT_BOSS`.
- Un click durante la intro de las cartas: los botones se deshabilitan mientras corre la acción.
- La semilla del reroll tiene que ser estable, para que reabrir la pantalla no cambie la oferta.
- El texto de la confirmación de Saltar está en inglés. El cliente no tiene una frase de "saltar recompensa"; los
  rótulos de los botones sí salen traducidos del cliente.

## C. UI nueva con aspecto nativo (regla del usuario)

Regla: botones, textos y elementos de HUD hechos con piezas del propio cliente (prefabs, `UIBButton`/`NormalButton`,
`UberText`, materiales, sonidos y popups). Nada de IMGUI ni de overlays externos. Hoy hay dos módulos viejos que
dibujan con IMGUI (`NativeBrandLabel`, `NativeFpsCounter`): no hay que copiarlos.

### Cómo el plugin crea o clona UI del cliente en tiempo de ejecución

1. **Clonar un objeto vivo de la escena** (lo más simple y seguro). `UnityEngine.Object.Instantiate(fuente, fuente.transform.parent)`,
   `ClearEventListeners()`, `SetText(...)`, `NativeButtonKit.Fit/FitOrThrow` (estira solo el centro de la placa y ajusta la
   caja del texto), ubicar en pantalla con la cámara de la capa (`CameraUtils.FindFirstByLayerMask`) y
   `AddEventListener(UIEventType.RELEASE, …)`. Se hereda todo lo nativo: placa, fuente, hover y sonido. Ejemplos:
   `NativeRematchUI` (Back del selector de mazos), `NativeRewardUI.CloneDone` (Done de la pantalla de premios, con su
   animación `Spell` BIRTH), `NativeGuideCards`, `NativePackFlip`, `NativeDeckPickerGuide` y, ahora, `NativeRunOfferButtons`.
   `NativeButtonTint` cambia el color de la placa. Para texto suelto, `NativeProfileSelector` y `NativeShopTilePrices`
   clonan un `UberText` o un encabezado existente.
2. **Cargar un prefab del cliente por nombre de asset.** `AssetLoader.LoadGameObject` (por reflexión, firma de 5
   parámetros) más `Instantiate`. Ejemplos: `NativeRewardUI.LoadRaw` (cajas de premio, rango), `NativeResultsUI`,
   `NativeShopTileArt`. Sirve cuando en la escena no hay nada para clonar.
3. **Popups y avisos del cliente.** `DialogManager.ShowPopup/ShowUniquePopup(new AlertPopup.PopupInfo{…})` para confirmar o
   avisar (`NativeHelpUI`, `NativeCrafting`). `NotificationManager.CreatePopupText` para un globo con flecha
   (`NativeFormatLock`). Los rótulos con `NativeStrings.Get("GLOBAL_…", fallback)` salen traducidos por el cliente.
   Claves útiles que existen: `GLOBAL_SKIP`, `GLOBAL_RETRY`, `GLUE_BACON_REROLL`, `GLOBAL_CONFIRM`, `GLOBAL_CANCEL`,
   `GLOBAL_CONTINUE`.
4. **Paneles con el estilo de las opciones.** `NativeOptionsPanels` y `ProfileFormKit` clonan casillas y planchas del menú
   de opciones.

Los assets se cargan del cliente en tiempo de ejecución. No se copia ni se commitea ninguno (AGENTS.md).

### Un elemento nativo en el HUD de la pelea (enfoque reusable)

- **Texto con contador** (vidas, rerolls, una reliquia): clonar un `UberText` del tablero que ya tenga el estilo
  correcto, por ejemplo `Actor.m_healthTextMesh`/`m_nameTextMesh` del actor del héroe o
  `ManaCrystalMgr.m_friendlyManaText`. Engancharlo como hijo de un transform estable del lado del jugador (el actor del
  héroe o un hueso del tablero) con un offset local fijo, así acompaña las animaciones sin trabajo por cuadro. Crearlo
  cuando la escena `GAMEPLAY` está lista (donde hoy se enganchan `NativeBoardCorners` y `NativeNpcPresence`) y
  destruirlo al terminar la pelea.
- **Ícono con tooltip:** usar el actor de una carta del cliente (como hace la pantalla de tesoros con la "cara" de un
  pasivo) y el tooltip nativo (`TooltipPanelManager`/`KeywordHelpPanel`), no un dibujo propio.
- **Mensaje pasajero:** `NotificationManager.CreatePopupText` (globo nativo) o el banner de turno.
- Antes de agregar HUD, mirar `NativeBoardCorners` y `NativeNpcPresence`, que ya ponen cosas nativas en el tablero, y la
  regla R7 si algo toca la entidad de una carta.

## D. Segunda vida: reintentar el combate perdido (propuesta, sin prototipo)

Qué es: cuando un jefe te gana, en lugar de terminar la run aparece un botón nativo para volver a jugar esa misma pelea
desde cero, con el mismo mazo y los mismos tesoros. Una vez por run, o N veces.

### Por dónde pasa la derrota hoy

1. Termina la pelea. `NativeRunModes.TrySettleFight` (corre cada cuadro desde `ClientBridge.Update`) llama a
   `RunEngine.ResolveFight(…, Lost)`, que pone `Status = Lost`, `LostTo = NextBoss` y `NextBoss = null`, y lo guarda.
2. **Pantalla de derrota del cliente:** `EndGameScreen` (`DefeatScreen`). `NativeRunModes` ya tiene ganchos en `Show`
   (`EndScreenShowing/EndScreenShown`), `ContinueEvents` y `ContinueButtonPress_PrevMode/_Common`, en
   `EndScreenContinue`. El único control es `m_hitbox`, que es "clic para continuar" (no es un `UIBButton`).
3. De vuelta en la pantalla de la Dungeon Run, el save ya dice "run perdida".
   `AdventureDungeonCrawlBossGraveyard.ShowRunEnd` → `PlayDefeatSequence` muestra la tumba de jefes. Al terminar, el
   cliente escribe `RunEndSeen` (`RunSaveData.Interpret` → `MarkRunEndSeen`) y el plugin encola los premios de la run.

### Dónde va el botón: recomendación

**En la pantalla de derrota, antes de volver a la Dungeon Run.** Es el único momento en que la decisión todavía no se
mostró como "run terminada": la secuencia de la tumba sale del save apenas se entra a la pantalla de la run.

- Cuando `EndScreenContinue` ve una derrota de run con vidas disponibles (y la run sin `RunEndSeen`), en lugar de seguir
  muestra un `AlertPopup` nativo `CONFIRM_CANCEL`. Confirmar: "`GLOBAL_RETRY` (N)". Cancelar: "Terminar la run"
  (`GLOBAL_CONTINUE`). Escape = terminar. Otra opción es un clon de un `UIBButton`/`NormalButton` cargado como prefab,
  pero esta pantalla no tiene un botón propio para clonar. El popup es nativo y ya está probado en el plugin.
- **Cómo llega al plugin:** el callback de la respuesta del popup corre en el plugin. Sin escritura del save del cliente.
  - Confirmar: el lado de la run llama a un `RunEngine.Revive(state)` nuevo, con `Status Lost → Active`,
    `NextBoss = LostTo`, `LostTo = null`, `LivesUsed++` y la vida de la pelea igual que antes. Se exige `Status == Lost`,
    `!RunEndSeen` y vidas disponibles. Después se deja seguir la cadena de continuar: el cliente vuelve a la Dungeon Run y
    el save muestra el mismo jefe con Play. La pelea arranca desde cero con el mazo y los tesoros guardados en la run.
  - Cancelar: se sigue como hoy (tumba, `RunEndSeen`, premios).
- Alternativa sin popup: en la pantalla de la run, con la run perdida pero "revivible", servir el save como run activa y
  cambiar el texto del botón Play (postfix en `GetPlayButtonTextForNextMission`) a "`GLOBAL_RETRY` (N)". Retirarse
  sería aceptar la derrota. Es más integrado, pero el cliente salta la secuencia de derrota para una run retirada, así que
  rendirse no mostraría la tumba. Por eso conviene la del popup.
- Es el mismo mecanismo que Reroll y Saltar: un control nativo cuyo evento llega al plugin, un cambio en `RunEngine`
  guardado con `ChangeRun` y volver a servir el save.

Lo que hay que probar en vivo: que bloquear el "continuar" de la pantalla de derrota mientras está el popup no traba el
flujo (`NativeRunModes` ya bloquea con `return false` para la mascota y el guardado), y que la tumba no se dispare si
`Revive` ya guardó antes de salir de `GAMEPLAY`.

## remix.7: afijos fuera de la pelea y botones conectados

### Qué se ve y de dónde sale

- **Dueño de los datos:** `RunState.Affixes` (`cardId → afijos`, de remix-card-remove) y, mientras hay una oferta en
  pantalla, `RunOption.Cards`/`RunOption.Affixes` (el afijo que sacó cada carta ofrecida, `null` si ninguno). El plugin
  solo los lee; no guarda nada propio.
- **Traducción:** `plugin/RunAffixDisplay.cs` (puro, sin cliente ni motor) arma un `CardDefOverride` por id:
  - palabras clave: taunt, rush, lifesteal, divine-shield, windfury, poisonous, stealth, reborn, echo, twinspell;
  - spell-damage: "Daño de hechizos +1" en la línea de palabras clave;
  - elusive: CANT_BE_TARGETED_BY_SPELLS + HERO_POWERS;
  - mega-windfury: el tag 1207 más WINDFURY;
  - deathrattle-copy, battlecry-discover e immune-attacking: tag silencioso y una línea propia
    ("**Estertor:** Invoca una copia de este esbirro.", etc.). La palabra en negrita sale de `GameStrings` del cliente;
    el resto de la frase está en inglés y en español (esES/esMX), y los otros idiomas usan el inglés;
  - cost-1: costo −1, como delta sobre el costo del cliente;
  - durability: HEALTH +1 en el arma (la durabilidad de un arma es su HEALTH en la definición).
- **Aplicación:** `plugin/NativeRunAffixDisplay.cs`. `Refresh(run)` llama a `CardDefOverrides.Set(...)` solo si cambió la
  firma (`id:afijos|…`); con la run inactiva o nula, limpia la tabla.
- **Limpieza:** un postfix en `SceneMgr.SetNextMode` limpia al ir a cualquier escena que no sea ADVENTURE, y también al ir
  a GAMEPLAY cuando la pelea no es de la run (`NativeRunModes.OwnsMatch` falso; la run lo marca antes de pedir la escena).
  Así Práctica, la colección y la escalera nunca ven los afijos.

### Cartas ofrecidas (antes de elegir)

Es un override temporal por id mientras la oferta está en pantalla. `Refresh` suma a lo que el id ya tiene el afijo que
sacó cada carta ofrecida, y al elegir, saltar o rerollear, `Serve` vuelve a llamar a `Refresh` con el estado nuevo. Dos
consecuencias aceptadas:

- **Copias en el mazo:** si una carta ofrecida con afijo también está en el mazo, la lista del mazo la muestra con el
  afijo mientras dura la oferta, porque el cliente indexa por id y no por copia. Se corrige solo al resolver la oferta.
- **Id ambiguo:** si el mismo id se ofrece con dos afijos nuevos distintos (por ejemplo, en dos paquetes), no se muestra
  ninguno de los dos para ese id. El log lo dice (`offered affix not shown (two on one id)`).

### Contrato de conexión (propuesto a remix-card-remove; dueño de `plugin/Runs/` y de las dos llamadas)

1. En `plugin/LocalProfileRuns.cs`, junto a `ChooseRunReward`:
   ```csharp
   internal RunState SkipRunReward(RunEngine engine) => ChangeRun(engine, engine.Skip);
   internal RunState RerollRunOffer(RunEngine engine) => ChangeRun(engine, engine.Reroll);
   ```
2. En `NativeRunModes.Install`, asignar `NativeRunOfferButtons.Actions` con las cuatro funciones. `RerollsLeft` es
   `EngineFor(Current).RerollsLeft(run)`; `Reroll`/`Skip` llaman a lo de arriba y devuelven `true` si no tiraron
   excepción. `CanSkip` es "hay una run activa con oferta" (se decidió no agregar una bandera de saltar). Sin
   `Actions` asignado, no aparece ningún botón.
3. En `NativeRunModes.Serve`, en la rama de la clave del servidor, después de leer `run`:
   `NativeRunAffixDisplay.Refresh(run);`. Es la única llamada que necesita la tabla: corre al entrar a la pantalla y
   después de cada elección, salto, reroll y pelea. Por eso se refresca cuando cambia el mazo.

Estado: remix-card-remove aplicó los tres cambios. Saltar no tiene bandera propia: se permite siempre que la run
activa tenga una oferta (`CanSkip`). El reroll usa `"rerolls"` de la definición: `make_remix.py` escribe 3 por
defecto, y con 0 el botón no aparece. Reroll y Saltar primero llaman a `FlushFailedStart()` y no hacen nada si quedó
la marca de una pelea que no terminó bien.

### Riesgos remix.7

- **Actores ya dibujados:** el cliente copia la definición al armar cada carta. Una carta ya dibujada no cambia hasta
  que la pantalla la vuelva a armar. `SetPlayMatStateFromGameSaveData` rearma las 3 opciones, pero la lista del mazo
  puede quedar con la versión anterior hasta reabrirla. Lo verifica el paso R6.
- **Texto:** las tres líneas propias están solo en inglés y español. Un afijo nuevo en el motor sin entrada en
  `RunAffixDisplay` hace fallar `RunAffixDisplayTests`, que lee el catálogo de `RunAffixes.cs`. En el juego, el log
  avisa con `no display for affix`.
- **Bindings:** `SceneMgr.SetNextMode(Mode)` y `DefLoader.LoadAllEntityDefs` se resuelven por reflexión y nombre. Si
  falta alguno, el log lo dice y la tabla sigue hasta el próximo `Refresh`. Hay que sumarlos a la lista de miembros de
  `client-bindings` antes de un PR al repo original.
- **Pelea:** el número en mano sale del motor, que ya aplica el afijo, y el color compara contra la definición. Con
  cost-1, los dos coinciden: el costo se ve normal, no "más barato".

## Prueba en el juego (para la sesión principal)

Armado: el de siempre (`stage.py` + `build.ps1 -Staged` + `python remix/tools/update_test_install.py`). Variante con
la mano forzada: `make_remix.py --bot-round1 --health 1 --player-hand EX1_393,CS2_008`.

1. Arrancar el juego una vez y cerrarlo. En `%USERPROFILE%\SoloStoneRemix\client\BepInEx\config\solostone.plugin.cfg`
   poner `CardDefOverrideDemo = true` y `CardDefOverrideDemoCards = EX1_393, AT_039, LOE_050` (Amani Berserker, Savage
   Combatant y Mounted Raptor; los dos últimos están en el mazo inicial del druida).
2. Arrancar. En `client\BepInEx\LogOutput.log` tiene que aparecer: `CARD_DEF_OVERRIDE hooks installed`,
   `RUN_OFFER_BUTTONS hooks installed` y `CARD_DEF_OVERRIDE EX1_393 applied 48:2->1 685:0->1` (más una línea parecida para
   AT_039 y LOE_050). Ningún `CARD_DEF_OVERRIDE … skipped/failed`.
3. **Colección:** Mis colecciones → buscar "Amani" (con "mostrar cartas no obtenidas" si no la tenés). Esperado: costo
   **1**, 2/3, texto "**Robavida**" en negrita en una línea y abajo "Tiene +3 p. de ataque mientras está dañado.". Al pasar
   el mouse aparece el cuadro de Robavida. Con el filtro de maná 1 la carta aparece; con el de 2, no.
4. **Mazo de la run:** Modos → Dungeon Run → Druida → Ver mazo. Savage Combatant y Mounted Raptor se ven con costo 1.
   La ficha muestra 1 y la carta grande muestra 1 y Robavida.
5. **Pelea (diferencia esperada):** en la ronda 1, Amani Berserker en la mano muestra **2** (el motor juega la carta real)
   con color de "más caro que la base" y el texto con Robavida. Al pasar el mouse aparece la carta grande con el mismo
   texto. Jugarla con un arrastre real: tiene que costar 2 y no tener Robavida (el motor no cambió). Eso confirma que el
   número en la pelea sale del motor y que el texto y el color salen de la definición.
6. **Botín y tesoros:** si alguna de las tres cartas aparece en un paquete de botín o en la elección suelta, tiene que
   verse con costo 1 y Robavida en la carta grande y en la lista del paquete. Para forzarlo, agregar a
   `CardDefOverrideDemoCards` las cartas de un balde druida del remix.
7. **Apagado:** poner `CardDefOverrideDemo = false`, reiniciar y repetir el paso 3: Amani Berserker vuelve a costo 2 sin Robavida.
8. **Reroll/Saltar sin conectar:** mientras nadie asigne `NativeRunOfferButtons.Actions`, no tiene que aparecer ningún
   botón nuevo en el botín ni en los tesoros.
9. **Reroll/Saltar conectados** (cuando la sesión de la run asigne `Actions` y la definición tenga `"rerolls": 1`):
   - En el primer botín, encima de Back se ven "Skip"/"Saltar" y, arriba, "Reroll (1)" con la placa, la fuente y el sonido de Back.
   - Reroll: las 3 opciones cambian y el botón desaparece (queda 0). En el log: `RUN_OFFER_BUTTONS reroll done`.
   - Saltar → popup nativo → Cancelar: no cambia nada. Saltar → Confirmar: la oferta desaparece y se ve la siguiente o el
     jefe con Play. El mazo no cambió (Ver mazo).
   - Repetir Saltar en un tesoro pasivo, en uno activo, en la elección suelta y en quitar una carta.
   - Salir y volver a entrar a la pantalla: la oferta del reroll sigue siendo la misma.

### Checklist remix.7 (con las tres ediciones del contrato aplicadas)

Armado: el de siempre, con `CardDefOverrideDemo = false` (el demo y la run comparten la tabla; con la run activa manda
la run). Definición del remix con `"rerolls": 3` (el default de `make_remix.py`).

- **R1 · Arranque.** En `LogOutput.log` aparecen `CARD_DEF_OVERRIDE hooks installed`, `RUN_OFFER_BUTTONS hooks installed`
  y `RUN_AFFIX_DISPLAY hooks installed`. No aparece ningún `… unavailable`.
- **R2 · Entrar a la run con afijos.** Modos → Dungeon Run con una run activa que ya tenga una carta con afijo (o jugar
  hasta el primer botín que traiga uno). En el log aparece `RUN_AFFIX_DISPLAY <id>:<afijo>|…`. Ver mazo → esa carta:
  - La ficha muestra el costo con el afijo aplicado (cost-1: uno menos).
  - La carta grande al pasar el mouse muestra la palabra clave en negrita arriba del texto, o la línea propia abajo
    (deathrattle-copy, battlecry-discover, immune-attacking).
  - Al pasar el mouse aparece el cuadro de la palabra clave.
- **R3 · Botín ofrecido.** En una oferta de botín donde una carta sacó afijo, esa carta muestra el afijo en la lista
  del paquete y en la carta grande, antes de elegir. Una carta del mismo paquete sin afijo se ve normal.
- **R4 · Elegir.** Elegir el paquete con la carta con afijo. La carta queda en Ver mazo con el afijo. Las cartas de
  los paquetes no elegidos vuelven a verse normales (si alguna estaba en el mazo, reabrir Ver mazo para comprobarlo).
  En el log aparece una línea `RUN_AFFIX_DISPLAY` nueva con la firma sin las ofrecidas.
- **R5 · Tesoro y elección suelta.** Igual que R3 en una pantalla de tesoro y en la elección suelta, si sus opciones
  traen cartas con afijo.
- **R6 · Refresco del mazo.** Con Ver mazo abierto, elegir o saltar una recompensa. Al cerrar y abrir Ver mazo, cada
  carta muestra solo lo que tiene. Anotar si hizo falta reabrirlo (riesgo de actores ya dibujados).
- **R7 · Pelea de la run.** En la mano, una carta con afijo de palabra clave muestra la palabra en el texto, y el costo
  sin color de "más caro/más barato". Jugarla con un arrastre real: tiene la palabra clave en el tablero (el motor la
  aplica). Si el afijo es cost-1, cuesta uno menos y el color es normal.
- **R7b · Texto en la pelea.** Una carta con Spellforged muestra la línea de Spellforged ("Whenever you cast a spell,
  gain +1/+1." / "Cada vez que lanzas un hechizo, obtiene +1/+1.") en la mano, en la carta grande al pasar el mouse por
  la mano y en la carta grande al pasar el mouse por el esbirro en el tablero. Lo mismo para cualquier afijo de efecto
  (Scholar, Last Gift, Recycling, etc.). Ruta verificada en el cliente: `Actor.SetEntity`/`BigCard` →
  `Entity.GetCardTextInHand` → builder de la carta → `CardTextBuilder.GetRawCardTextInHand(cardId)`. En la pelea,
  `ClientBridge.LocalRawCardText` (prefix) da el texto del motor y el postfix de `CardDefOverrides` le agrega el nuestro.
- **R7c · Copias del rival.** Si el jefe juega una carta con el mismo id que una carta con afijo de tu mazo, la suya se
  ve sin tus afijos. La guarda es un prefix en `Entity.GetCardTextInHand`/`GetCardTextInHistory`, y en el log aparece
  `CARD_DEF_OVERRIDE match text owner hooks installed`.
- **R8 · Fuera de la run.** Volver a Modos → Práctica (la misma escena de aventura) y empezar una pelea. Una carta que
  en la run tiene afijo se ve normal y en el log aparece `RUN_AFFIX_DISPLAY cleared (leaving for GAMEPLAY)`. Mis
  colecciones: la misma carta se ve normal (`cleared (leaving for COLLECTIONMANAGER)` o similar).
- **R9 · Reroll.** En una oferta, aparece "Reroll (3)" arriba de Saltar. Al apretarlo cambian las opciones, los afijos
  ofrecidos nuevos se ven en las cartas nuevas y el número baja; con 0 el botón desaparece. En el log: `RUN_OFFER_BUTTONS reroll done` y una
  firma nueva. Salir y volver: la oferta rerolleada sigue igual.
- **R10 · Saltar.** En toda oferta aparece "Saltar" sobre Back.
  - Saltar → Cancelar: no cambia nada.
  - Saltar → Confirmar: la oferta desaparece, el mazo no cambia y los afijos ofrecidos dejan de verse.
  - Repetirlo en botín, tesoro pasivo, tesoro activo, elección suelta y quitar una carta.
  - Con `"rerolls": 0` no aparece Reroll; Saltar sigue apareciendo.
- **R10b · Draft inicial.** Con `"draftStart": 10`, antes de la primera pelea aparece el draft en la pantalla de tesoro.
  Muestra Reroll pero no Saltar, y ninguna carta ofrecida trae afijo.
- **R11 · Fin de run.** Perder o retirar la run. En el log aparece `RUN_AFFIX_DISPLAY cleared (no active run)` al volver
  a la pantalla, y Ver mazo de la run nueva no muestra afijos viejos.

### Checklist remix.7: cosméticos de la run y jefes que hablan (parche v2 de `run-hero-skin-patch.md`, ya aplicado)

Armado: la variante remix.7 con `"cosmetics": {"heroSkin":"random","cardBack":"random","coin":"random","board":"themed","bossVoices":true}`
(`make_remix.py --cosmetics random`).

**Skin, dorso y Moneda**

- **S1 · Empezar una run.** Modos → Dungeon Run → Cazador → Jugar. En el log: `run started … skin=HERO_05xx back=N coin=N`.
- **S2 · Pantalla de la run.** El retrato del héroe en la pantalla de la run es el del skin sorteado, no Rexxar ni el
  skin favorito.
- **S3 · Pelea.**
  - El héroe es el skin, con su poder de héroe cosmético si lo tiene; el poder hace lo mismo que el de la clase.
  - El ataque del héroe con arma no se cuelga (skins de "ataque estático").
  - El dorso de tus cartas es el sorteado.
  - Si empezás segundo, la Moneda tiene el skin sorteado.
- **S4 · Misma run.** Salir y volver: la pantalla y la pelea siguiente tienen el mismo skin, dorso y Moneda.
- **S5 · Run nueva.** Retirarse y empezar otra: casi siempre cambian los tres.
- **S6 · Apagado.** Sin el bloque `cosmetics`, todo es como antes: favoritos del jugador y héroe base en la pantalla.
- **S7 · Run vieja.** Una run empezada antes del cambio conserva los cosméticos del jugador.

**Tablero según el jefe**

- **B1 · El tablero coincide con el jefe.**
  - Un jefe de K&C juega en Kobolds & Catacombs (61). Por ahora la variante remix.7 solo trae jefes de K&C.
  - Cuando lleguen las tandas: Naxx → Naxxramas (5), BRM → Blackrock (7), Dalaran → Dalaran (70).
  - En el log: `board: mission=… board=N`.
- **B2 · Jefe sin tema.** Un jefe sin aventura conocida juega en un tablero general, y en la misma run siempre el mismo.

**Jefes que hablan (para escuchar en vivo)**

- **V1 · K&C (ya hoy, misión 2663).** El jefe dice su línea de entrada al empezar la pelea y su línea de derrota al morir.
  Si gana, dice la de victoria. Probar 2 o 3 jefes distintos. Los 47 héroes LOOTA de la variante tienen script en el
  cliente (`LOOT_Dungeon.InstantiateLootDungeonMissionEntityForBoss`).
- **V2 · Reacciones.** Jugar una carta a la que el jefe reacciona (cada script tiene las suyas), o bajarle la vida a la
  mitad: se escucha la línea correspondiente.
- **V3 · Naxx/BRM (cuando estén en la variante).** Anub'Rekhan o Garr: en el log aparece `mission=273` o `322`, y se
  escuchan su entrada, alguna reacción y la derrota. El cartel del nombre del jefe se ve bien.
- **V4 · Dalaran (cuando esté).** Un jefe DALA_BOSS juega en la misión 3005 y habla.
- **V5 · Volver a la run.** Después de ganar o perder contra un jefe de Naxx o BRM, el juego vuelve a la pantalla de la
  Dungeon Run y no a la aventura de Naxx o BRM. Si vuelve a la otra aventura, avisar: hay que retocar el regreso.
- **V6 · Apagado.** Con `"bossVoices": false`, los jefes de Naxx, BRM y Dalaran se juegan en la misión 2663 y no hablan.

Si el paso 3 o el 4 fallan, mandar el log y una captura (a `evidence/`, ignorada) y revisar primero si
`LoadAllEntityDefs` corrió antes de que se registrara el plugin. El prototipo cubre ese caso aplicando al instante si las
definiciones ya están cargadas, y el log lo muestra.

## remix.8: el lado cliente

Todo es del cliente: sus subkeys de guardado, sus tres lugares de opción, el premium de su lista de mazo y un clon del Back
de la pantalla. No hay overlay. Las reglas sin cliente están en `plugin/RunRemixScreen.cs`, probadas en
`native-bindings-logic` (`RunRemixScreenTests`). Los hooks están en `plugin/NativeRunRemixUI.cs`. Nada se probó en el juego.

### Qué se ve y de dónde sale

- **Poder de héroe de la run.** El cliente ya tiene un lugar para el poder elegido al lado del retrato (Dalaran Heist):
  el subkey `DUNGEON_CRAWL_HERO_POWER` (376), que `AdventureDungeonCrawlDisplay.InitializeFromGameSaveData` lee y
  `SetHeroPower` muestra. Lo mandamos con la run activa cuando la definición tiene `heroPowers`: el elegido, o el de la
  clase (el del skin, si la run tiene uno) cuando no se eligió ninguno.
- **La oferta de poder de héroe** usa la pantalla de tesoro (`RunRewardKind.HeroPower`). La opción carga el actor de mano
  del poder (`ActorNames.GetHandActor`). Al elegirla, el cliente agregaría la carta a la lista del mazo
  (`AdventureDungeonCrawlDeckTray.AddCard`): un prefijo la deja afuera y `SetHeroPower` pone el poder al lado del retrato
  en el momento.
- **Anomalía.** También es del cliente: `DUNGEON_CRAWL_IS_ANOMALY_MODE` (377) en 1 y `DUNGEON_CRAWL_CURRENT_ANOMALY_MODE_CARD`
  (243) con la carta. `SetUpDeckList` la pone arriba de la lista del mazo, como en Dalaran Heist. Es la de la ronda actual
  (`RunEngine.Anomaly`, la misma que usa la pelea). En la pelea, la anomalía y las reliquias del jefe van en
  el loadout de cada lado y se ven como el resto de los efectos de Start of Game.
- **Afijos del jefe.** `CardDefOverrides` tiene una segunda tabla, solo de texto, para las cartas del lado rival
  (`SetOpponentText`). `NativeRunRemixUI.DressFight` la llena con `EncounterSpec.NpcAffixes` antes de cada pelea. Los
  números y las palabras clave de esas cartas los manda el motor.
- **Ofertas de 2 opciones (Ascension 4 y 9).** Después de `ShowTreasureOptions` / `ShowLootOptions`, las dos opciones
  van a la mitad entre los tres lugares del cliente y el lugar sobrante sale de la pantalla. No se apaga: el cliente
  espera la animación de salida de los tres lugares (`AdventureDungeonCrawlPlayMat.Update`, `OutroIsPlaying`), y uno
  apagado la colgaría.
- **Ascension.** Un clon de Back arriba de Back, con el jefe a la vista (`SHOWING_NEXT_BOSS`). Sin run activa dice el
  nivel con que empieza la próxima run, y cada clic pasa al siguiente nivel desbloqueado (después del más alto vuelve a
  0; `LocalProfile.ChooseAscension`, que guarda -1 para "el más alto"). Con nada desbloqueado, un clic muestra el popup del
  cliente con cómo desbloquear el 1. Con run activa dice el nivel de la run y está deshabilitado.
- **Afijos legendarios y míticos: qué elegimos.** El cliente tiene los looks Signature y Diamond, pero solo para las
  cartas que los traen (`HAS_SIGNATURE_QUALITY` 2589, `HAS_DIAMOND_QUALITY` 1932). En el pool clásico casi ninguna los
  trae. Por eso:
  - un mítico se ve Diamond, o si no Signature; un legendario se ve Signature. Solo si la carta lo tiene, en la pelea
    (`NativeMatch`, `entityPremiums`) y en la lista del mazo;
  - nunca Golden: el dorado quiere decir una copia del triple, que juega distinto;
  - en todas las cartas, la línea del afijo empieza con el tier en cursiva ("*Legendary:*", "*Mythic*"), en la pantalla
    de la run, en las ofertas y en la pelea. Es la alternativa nativa: el texto de la carta ya admite `<i>`.
  - Una copia dorada del triple sigue dorada aunque tenga un afijo legendario: el tier queda en el texto.
- **Dorado por triple.** El motor marca la copia con `PREMIUM = 1` y el plugin manda el valor del motor (no lo pisa nada,
  salvo la opción Show Plain Cards, que muestra todo normal). En la lista del mazo, un prefijo de `SetUpDeckList` les da
  el look dorado a las primeras N copias de cada id (`RunState.Remix.Golden`). Una elección que completa un triple
  reconstruye la lista 1,5 s después, cuando ya entraron las cartas elegidas.

### Desafíos y sets de reliquias (ítem 6, `--challenges` y `--relic-sets`)

- **Nombre de carta.** `CardDefOverride` tiene `Name` por locale. Un postfix de `CardTextBuilder.GetRawCardName(EntityDef)`
  (de donde sale todo nombre) lo usa, y como `EntityDef.GetName` guarda el nombre en `m_cachedEntityName`, escribir o
  revertir una entrada con nombre borra ese cache. Si el hook no se instala, los nombres quedan los del cliente y lo demás
  sigue andando (try propio).
- **Oferta de desafíos.** Cada opción es una carta del desafío (DAL_366t1..t4) con costo 0, nombre "Challenge: Lean Deck" /
  "Desafío: Mazo liviano" (y así las otras) y el texto de `RunChallenge.Texts(GiftTier)`. Entran por
  `NativeRunRemixUI.Extras`, que `NativeRunAffixDisplay.Refresh` junta con las entradas de afijos por id
  (`RunRemixScreen.Merge`) y suma a la firma.
- **Desafío aceptado.** La carta va al final de la lista del mazo (prefijo de `SetUpDeckList`, como el cliente agrega la
  anomalía; al final para no correr los índices de encantamientos), con el texto del desafío y "*Aceptado: en curso.*" o
  "**¡Cumplido!** El premio ya te tocó."
- **Título de la pantalla de tesoro.** Un postfix de `AdventureDungeonCrawlPlayMat.SetHeaderTextForState` cambia
  `m_headerText` solo en `SHOWING_OPTIONS` + `TREASURE` de la run: poder de héroe con el string del cliente
  (`GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_HERO_POWER`), "Choose a Challenge" / "Elige un desafío" y "Choose a Legendary Gift" /
  "Elige un regalo legendario" (el tier sale de `GiftTier`).
- **Regalo legendario.** La carta elegida ya está en el mazo: no entra una segunda copia a la bandeja y la lista se
  reconstruye 1,5 s después para mostrar el look nuevo.
- **Sets de reliquias** (se sacaron en remix 8.37; la línea ya no se escribe). Cada tesoro pasivo de un set (el que tenés y el ofrecido) lleva una línea: "**Guard set
  2/3** At 2: … *At 3: …*" / "**Set de Guardia 2/3** Con 2: …" (sets por tema, con su nombre en `RunRemixScreen.SetNames`). El escalón activo va normal y el que falta en cursiva; el ofrecido cuenta como si lo tuvieras.
  El texto de cada bonus sale de `RunRelicBonus` (`RunRemixScreen.BonusText`).
- **PrepareRunMatch.** Ahora también pide que el cliente conozca las reliquias del jefe (`NpcLoadout`), la anomalía y el
  poder de héroe elegido antes de armar la pelea.

### R7 (predicción del arrastre)

El dorado no agrega ninguna fila nueva al bloque PLAY. La copia ya nace con `PREMIUM = 1` (FULL_ENTITY al robarla). El
Battlecry y el Deathrattle dobles pasan por las reglas del motor de siempre (`DarkGifts.DoublesBattlecry`,
`DeathrattleRules.Repeats`), en bloques anidados, igual que Brann. Los looks Signature y Diamond salen por el mismo camino
que las cartas premium del jugador en la escalera. La suite `native-match` (la que corre R7) no se pudo correr acá: necesita
`data/carddb/37.0.0.254477/cards.json.gz`, exportado del cliente, y las herramientas de exportación no están en el repo
(`docs/TESTING.md`). Queda pendiente correrla donde esté el export, más la prueba en vivo arrastrando con el mouse. Lo mismo para el descuento
de apertura del set de Dalaran (3) y el +1/+1 de las doradas: el descuento cambia el costo de una carta de la mano
inicial y el +1/+1 los números de la copia dorada, y los dos llegan al cliente como tags del motor.

### Para más adelante

El cliente también tiene `DUNGEON_CRAWL_DECK_ENCHANTMENT_INDICES` / `DUNGEON_CRAWL_DECK_ENCHANTMENTS`
(`SetUpDeckList` → `CollectionDeck.AddCard_DungeonCrawlBuff`), su forma propia de mostrar buffs en cartas del mazo. Sirve
para mostrar en la lista lo que crecieron los afijos persistentes (Evolution, Soul Collector).
