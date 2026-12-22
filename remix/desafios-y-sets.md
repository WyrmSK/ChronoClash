# Desafíos opcionales y sets de reliquias (remix.8)

> **remix 8.37: los sets de reliquias se sacaron** (el usuario): sin sets, sin bonus, sin `favor`, sin la línea "set N/M"
> y sin `--relic-sets`. Lo de los sets que sigue queda como historia; los desafíos siguen igual. Ver `remix/README.md`.

**Estado:** el motor de la run está hecho (flags `--relic-sets` y `--challenges` de `make_remix.py`, apagados por
defecto y prendidos los dos en el comando de remix.8 de `remix/README.md`). Decisiones del usuario: los bonus de la tabla; primero los sets, después los desafíos con el override de texto
que ya existe; premio = el regalo legendario (1 de 3 cartas del mazo). Lo que falta del cliente está al final.

## Lo que limita el diseño

- **Pantalla.** El cliente solo sabe mostrar cartas en la pantalla de tesoros (3 lugares) y en la de botín (3 paquetes).
  Un desafío o un bonus de set que el jugador tenga que ver necesita una carta.
  - La opción es usar cartas del cliente con el texto cambiado. Eso es el override de texto que prepara
    remix-client-spike (`remix/spikes/client-card-overrides.md`).
  - Sin ese override, solo hay reglas invisibles. Para un desafío eso no sirve; para un bonus de set es aceptable.
- **Lo que la run sabe.** El motor de la run ve el mazo, los tesoros, los afijos, los dorados, los rerolls y la ronda.
  - Una pelea solo le devuelve el resultado, las cartas sumadas al mazo y el crecimiento de los afijos persistentes.
  - Un objetivo como "ganá en 6 turnos" necesita que `TrySettleFight` mande el número de turnos o la vida final. Son unos
    pocos datos más en el mismo lugar donde hoy se cosecha el crecimiento.

## Sets de reliquias

Los sets van **por tema**, no por aventura (decisión del usuario, 2026-12-05): hay muchos tesoros pasivos y un set tiene
que premiar juntar reliquias que encajan entre sí. Cada set es una lista de tesoros pasivos (`members`). Los 40 del pool
de remix.8 (sin los 10 de `--drop-passives`) están repartidos en 6 sets, cada uno en uno solo
(`remix/tools/remix8.py`, `RELIC_SETS`). Las 12 reliquias de remix 8.4 (`--remix-relics`; en cursiva) suman 52:

| Set | Tema (`favor`) | Tesoros pasivos |
|---|---|---|
| Ejército | esbirros | LOOTA_803, GILA_805, GILA_813, ULDA_208, ULDA_046, ULDA_009, DALA_744, ULDA_014, ULDA_116, *TRLA_805, DALA_720, GILA_602, DALA_702, GILA_910* |
| Arcano | hechizos | LOOTA_824, LOOTA_825, ULDA_117, ULDA_508, GILA_913, DALA_748, ULDA_007, LOOTA_833, *DALA_712* |
| Ecos | Grito de batalla o Último aliento | LOOTA_845, LOOTA_846, GILA_415, ULDA_005, DALA_728, *DALA_722, GILA_852b* |
| Poder de héroe | Inspirar o un texto que nombra el poder de héroe | LOOTA_802, DALA_736, GILA_513, ULDA_042, DALA_738, *GILA_901* |
| Tempo | coste impreso 2 o menos | LOOTA_801, LOOTA_804, DALA_733, GILA_511, ULDA_103, *DALA_701, GILA_812* |
| Guardia | Provocar, Robo de vida, armadura o sanación | LOOTA_800, GILA_506, ULDA_045, ULDA_101, LOOTA_831, GILA_814, DALA_737, GILA_607, *TRLA_803* |

Con 2 tesoros pasivos del mismo set se activa su bonus de 2. Con 3 se activa también el de 3. Los bonus son **reglas de
la run**: no hay carta nueva en la partida, así que no hace falta nada del cliente para que funcionen.

| Set | Con 2 | Con 3 |
|---|---|---|
| Ejército | favor + 1 reroll | La fusión por triple pide 2 copias, no 3 |
| Arcano | favor + 1 reroll | La próxima oferta trae un afijo legendario seguro |
| Ecos | favor + 1 reroll | Las copias doradas tienen además +1/+1 |
| Poder de héroe | favor + 5 de vida en cada pelea | La carta más cara de tu mano inicial cuesta 3 menos |
| Tempo | favor + la carta más cara de tu mano inicial cuesta 2 menos | +2 rerolls |
| Guardia | favor + 5 de vida en cada pelea | +10 de vida en cada pelea |

- **Favor** (`"favor": tema`): con el set prendido, las ofertas de cartas de la run (botín, elección suelta de botín,
  elección de carta y draft) se inclinan hacia el tema. Es un peso, nunca un filtro: una carta pesa 1, y 1 más por cada
  tema favorecido que cumple (`RunRelicThemes.Weight`). El sorteo sale del mismo `Random` sembrado de la oferta, así que la
  run sigue siendo determinista; sin un set prendido (o si todas las cartas pesan igual) el sorteo es el de siempre, carta
  por carta. Los tesoros, los poderes de héroe, los desafíos y quitar carta no cambian.
- Qué carta cumple cada tema (`RunRelicThemes.Fits`, con lo que el motor sabe de la carta por `IRunAffixCards`): tipo
  (esbirro, hechizo), coste impreso, palabras clave impresas (`RunAffixes.Native`: Provocar, Robo de vida, Grito de
  batalla, Último aliento) y el texto en inglés ("Hero Power" o "Inspire"; "Armor"; "Restore" o "heal", nunca "Health").
  Sin las respuestas del motor (un plugin sin `ENGINE_SOURCE`) el favor no hace nada.
- El descuento de la mano inicial es una regla de partida: `GameConfig.Player1OpeningHandDiscount`. Después de los
  mulligans y antes de las cartas de mano inicial del jefe, la carta más cara de la mano (la de más a la izquierda si
  empatan; nunca una de costo 0) cuesta eso menos (`RunProgressRules.OpeningDiscount`).
- Los "+1/+1" de Ecos van en `RunAffixes.Golden(card, bonus)`. Los bonus de 3 de Ejército y Ecos necesitan
  `tripleMerge`: sin eso, `make_remix.py` pone +5 de vida y +1 reroll. Sin tier legendario, el legendario seguro de Arcano
  pasa a +15 de chance de afijo, o a +1 reroll con la chance al 100 % en todas las rondas (`--affix-chance 100`).
- El legendario seguro sale una vez por run (`RunRemixState.SetLegendaryMet`, en el save) en la primera oferta que tira
  afijos después de prender el set.
- Varios sets activos suman: rerolls, chance, vida, descuento y bonus dorado se suman; el sesgo toma el mayor; la fusión,
  la menor cantidad de copias; los temas favorecidos se juntan.
- Dónde se ven: la carta de cada tesoro pasivo del set (en la lista del mazo y en la oferta de tesoros) lleva la línea
  del set ("Set de Guardia 2/3. Con 2: ..."), en inglés y español (`RunRemixScreen.SetLine`).
- Si un miembro de `RELIC_SETS` no está en el pool de la variante, `make_remix.py` lo saltea y lo dice; un set con menos
  de 2 en el pool no va.

Datos, en la raíz de la definición:

```json
"relicSets": [
  { "id": "guardia", "members": ["LOOTA_800", "GILA_506", "ULDA_045"], "at2": { "favor": "defense", "health": 5 }, "at3": { "health": 10 } }
]
```

Claves de `at2`/`at3`: `favor` (`minions`, `spells`, `battlecry-deathrattle`, `hero-power`, `cheap` o `defense`),
`rerolls`, `affixChance`, `health`, `openingDiscount`, `biasWeight` (más de 2), `legendaryOffer`, `mergeCopies` (2) y
`goldenBonus`, y desde remix 8.29 `spellOffer`, `echoAffixes`, `deathGuard` (booleanos), `heroPowerDiscount` y `startMana`
(el nivel 3 de arcano, ecos, guardia, poder de héroe y tempo). Es un error de parse una clave o un tema desconocido, un miembro que no es tesoro pasivo de la run, un
tesoro en dos sets o repetido, y un set con menos de 2 miembros. El motor calcula los sets activos a partir de
`state.Passives` (cuenta los miembros distintos que la run tiene).

## Desafíos opcionales

Al empezar la run, después del poder de héroe y antes del draft, la pantalla de tesoros ofrece **3 desafíos**. Se puede
saltear: es opcional. El que se acepta queda para toda la run.

- Si se cumple: **premio legendario**. Es una oferta nueva, "Regalo legendario": 3 cartas de tu mazo, cada una con un afijo
  legendario que puede tomar. Elegís una. Usa la tirada forzada que ya existe para la regla de lástima.
- Si no se cumple: no pasa nada. Sin castigo, para que aceptar siempre valga la pena.

Desafíos que solo miran el estado de la run (v1, sin tocar la partida). Se revisan con el estado al ganar, antes de las
recompensas de esa ronda:

| Id | Carta | Objetivo | Se revisa |
|---|---|---|---|
| `lean-deck` | DAL_366t1 | 20 cartas o menos en el mazo | Al ganar la ronda 5 (`atWin`) |
| `no-treasure` | DAL_366t2 | 2 tesoros pasivos o menos (con `--relic-every-round` hay uno por ronda: "ninguno" no se podía) | Al ganar la ronda 4 (`atWin`) |
| `golden-pair` | DAL_366t3 | 1 copia dorada (solo con `tripleMerge`) | Al ganar cada ronda hasta la 6 (`byWin`) |
| `affix-hoarder` | DAL_366t4 | 4 cartas del mazo con afijo; con la chance al 100 %, 7 (con draft de afijos) o 4 con un afijo raro o mejor (`affixTier`) | Al ganar cada ronda hasta la 5 (`byWin`) |

`no-reroll` quedó afuera: termina con la run, así que su premio no puede ser una oferta.

Remix 8.5 (2026-12-05, por lo que dijo el usuario al jugar: pedían mucho para lo que daban): metas más fáciles (antes 15 cartas,
ningún tesoro, 2 dorados, 6 cartas con afijo y 10 o 6 con la chance al 100 %) y un premio mayor. Además del afijo, con la tienda
(`--shop`) el desafío cumplido paga 30 de oro de la run (`shop.gold.challenge`); sin tienda, después del afijo viene una oferta
de reliquia (un tesoro pasivo, `"relic": true`). El texto de la carta dice el premio entero.

Los de v2 necesitan que la pelea mande sus datos (`TrySettleFight`: turnos y vida final del héroe):
- Ganar una pelea en 6 turnos o menos.
- Ganar una pelea con 5 de vida o menos.
- Ganar una pelea sin que tu héroe reciba daño.

Estado y datos:
- `RunRemixState.Challenge` (el id) y `ChallengeDone` (bool), guardados en `LocalRunRemix`. Están vacíos si la run no
  tiene desafíos. El save rechaza un `ChallengeDone` sin id.
- `"challenges": { "offer": 3, "gift": "legendary", "relic": true, "list": [ { "id": "lean-deck", "card": "DAL_366t1", "atWin": 5, "deckAtMost": 20 } ] }`.
  Cada desafío lleva `atWin` o `byWin` (de 1 a la anteúltima ronda) y un solo objetivo: `deckAtMost`, `passivesAtMost`,
  `goldenAtLeast` o `affixedAtLeast`.
- `RunRewardKind.Challenge` va en la apertura, después de `HeroPower` y antes de `Draft`. Elegirlo no toca el mazo.
- `RunRewardKind.LegendaryGift` va primero en las recompensas de la ronda en que se cumple: 3 cartas distintas del mazo
  (nunca un tesoro), cada una con un afijo del tier del regalo que puede tomar (la tirada forzada de la lástima). Elegir
  una le suma el afijo; no agrega cartas. Se puede saltear.
- Las cartas de los desafíos son los 4 contratos de Unidentified Contract (hechizos sin colección que la run nunca
  ofrece). La admisión pide que el cliente las conozca (`RunAdmission.CanShow`).
- El texto de cada carta lo arma `RunChallenge.Texts(giftTier)`: `enUS`, `esES` y `esMX`, en el marcado del cliente.

## Lo que faltaba del cliente

remix-client-spike lo resolvió (sin probar en el juego; ver su checklist): texto y nombre de los desafíos
(`CardDefOverride.Name`), el desafío aceptado al final de la lista del mazo, el título de la pantalla de tesoros y la línea
del set en los tesoros pasivos. El español de las cartas usa tú, como el resto del texto del cliente (esES y esMX).
Lo que se le pidió:

1. **Conectar los desafíos.** `NativeRunAffixDisplay.Refresh` arma las entradas solo desde los afijos
   (`RunAffixDisplay.Build`). Con `run.Offer.Kind == RunRewardKind.Challenge` tiene que sumar, por cada opción, un
   `CardDefOverride { CardId = opción.Cards[0], Cost = 0, Text = RunChallenge.Texts(GiftTier) }` (el desafío sale de
   `definition.Remix.Challenges.ByCard(id)`), y meterlo en la firma para que se refresque. Sin esto, el jugador ve
   "Assassin's Contract" con el texto del hechizo.
2. **El nombre.** `CardDefOverride` no cambia el nombre (`CARDNAME`). El desafío se va a llamar "Assassin's Contract",
   "Recruitment Contract", etc. Falta un campo de nombre por idioma, para "Desafío: mazo liviano".
3. **El desafío aceptado.** Después de elegirlo, nada en el cliente lo muestra (la lista del mazo muestra el mazo y los
   tesoros pasivos). Falta un lugar: por ejemplo, la carta del desafío en la lista del mazo con su texto, o una línea en
   la pantalla de la run.
4. **El título de la pantalla.** La pantalla de tesoros dice lo de siempre ("elegí un tesoro") para el desafío y para el
   regalo.
5. **Los sets.** Nada muestra qué set está activo. Se puede escribir en la carta del tesoro pasivo con el mismo override
   ("Set de Guardia 2/3: +5 de vida"); los datos están en `RunRemixOptions.RelicSets` y `RunRelicSet.Count(passives)`.

El regalo legendario no necesita nada nuevo: es una oferta de cartas con su afijo, y `RunAffixDisplay` ya escribe el
afijo ofrecido en la carta.
