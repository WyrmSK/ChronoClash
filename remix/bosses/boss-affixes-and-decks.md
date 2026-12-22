# Afijos de jefe, mazos semi-aleatorios y jefe espejo: spec para el motor de la run

Diseño de la sesión de jefes (2026-12-05, para remix.8). Datos en esta carpeta: `boss-affixes.json` y `boss-decks.json`.
Lo implementa quien es dueño de `plugin/Runs/` (remix-card-remove). Esta sesión no toca `plugin/`.

`make_remix.py` escribe los datos con `--boss-affixes` y `--random-boss-decks`, que están apagados por defecto: sin esas
opciones, la variante sale igual que la de remix.6. El parser de hoy ignora los campos nuevos, y la suite `runs` pasa
con ellos (`PASS runs`, 2026-12-05).

## 1. Afijos de jefe

### Qué es

Las cartas del mazo del jefe reciben afijos del mismo sistema que el jugador (`remix/DISENO.md`, Afijos; el bloque
`affixes` de la definición, `RunAffixRules`). Un afijo vale por id de carta, así que lo tienen todas sus copias. La
cantidad depende de la ronda.

### Presupuesto

Cada jefe gasta un presupuesto de puntos por ronda (`budget` de `boss-affixes.json`). Cada rango cuesta puntos
(`points`): común 1, raro 2, épico 4, legendario 8.

| Ronda | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Puntos | 2 | 4 | 6 | 9 | 12 | 16 | 20 | 25 |

El sorteo:
1. Se elige un rango entre los que el resto del presupuesto puede pagar, por los pesos de la franja de la ronda
   (`weights`: la clave es la ronda en la que empieza la franja; vale hasta la siguiente, y la última para todas las
   rondas que siguen). Los pesos de hoy: rondas 1-2 común 4 / raro 1; rondas 3-4 común 3 / raro 3 / épico 1; rondas
   5-6 común 2 / raro 3 / épico 2 / legendario 1; desde la 7, común 1 / raro 2 / épico 3 / legendario 2.
2. El rango va a una carta (ver abajo). Si ninguna lo puede tomar, el rango queda afuera por el resto del sorteo.
3. Se repite hasta que no queda un rango que alcance y entre. Lo gastado nunca pasa el presupuesto, y le falta menos que
   el rango más barato salvo que ya ninguna carta lo pueda tomar.

Con el mismo poder total, un jefe sale con muchos afijos chicos y otro con pocos grandes.

- **Legendario:** es un rango solo de jefes. Una carta recibe tres afijos: uno épico y dos raros, que es el tope
  (`maxPerCard`) de una carta. Es la carta que el jugador tiene que responder. Cuesta sus 8 puntos solo si la carta
  toma los tres; si no, se prueba con otra carta del núcleo.
- **Ascension:** suma puntos. El nivel 1 suma 2 desde la ronda 4 (antes, 1 raro); mientras no existan las anomalías, el
  nivel 10 suma 4 desde la ronda 6 (antes, 1 épico). Es el campo `bossAffixes: {fromRound, points}` de
  `ascension.json`.
- **Run de 16 peleas:** se agregan las rondas 9 a 16 a `budget`, y una franja a `weights` si hace falta. No hay un 8
  en el código.

### Qué cartas reciben afijo

- **Legendario y épico:** van al núcleo del jefe (`core`, sección 2). Un jefe sin núcleo usa sus esbirros, de mayor a
  menor coste.
- **Raro y común:** van a cualquier carta del mazo.
- Nunca hay dos entradas en la misma carta, salvo la legendaria (una entrada con tres afijos).
- El afijo de cada entrada se tira con `RunAffixRules.Roll`, limitado al rango de la entrada. Valen las mismas reglas que
  para el jugador: el tope por carta, no repetir una keyword impresa y `CanTake`.
- Si una carta no puede tomar ningún afijo de ese rango, se prueba con otra. Si no queda ninguna, el rango queda afuera
  y sus puntos se gastan en otros; nunca es un error.

### Datos

- Raíz `"bossAffixes"`: `{points: {...}, budget: {...}, weights: {...}, legendary: {tiers: [...]}, targets: {...}}`.
  Va en la variante con `--boss-affixes`.
- `RunRemixOptions.BossAffixes` (`RunBossAffixRules`), con estos rechazos:
  - una clave desconocida (también el viejo `perRound`);
  - un rango que no está en `affixes.tiers` (salvo `legendary`), o un peso para un rango sin puntos;
  - puntos fuera de 1..100, un presupuesto negativo, una ronda que falta (todas las de 1 a N, N al menos las rondas de
    la run);
  - franjas que no empiezan en la ronda 1, o una franja con todos los pesos en 0.
- Necesita el bloque `affixes` de la definición, porque usa sus pools. Sin `affixes`, `bossAffixes` es un error de
  parse.

### Dónde se aplica

- **Tirada:** en `RunEngine.NextEncounter`. Va sembrada con `(run.Seed, "boss-affixes", boss.Id)`, con el mismo
  `StableSeed` que los otros sorteos. Así:
  - una pelea interrumpida o empatada contra el mismo jefe tiene los mismos afijos;
  - no hace falta guardar nada.
- **Resultado:** `RunEncounter.BossAffixes`, un mapa de id de carta a afijos, que va a `EncounterSpec.NpcAffixes`.
- **Partida:** en `NativeMatch` (línea ~837, la del jugador), el mazo del NPC pasa por `RunAffixCards.Deck(npcCards,
  setup.NpcAffixes)`. Es el mismo hook que el del jugador, con las mismas variantes. El motor ya lo resuelve: las
  variantes conservan el id y el dbf, y el cliente lee las keywords de los tags.
- **Pantalla de la run:** nada. El jugador ve los afijos en la partida, igual que la reliquia.

### Pruebas (suite `runs`)

- Con el mazo de retail de cada jefe de cada ronda: lo gastado no pasa el presupuesto, y le falta menos que el rango
  más barato salvo que ninguna carta libre lo pueda tomar.
- Cada afijo vale para su carta (`CanTake`, sobre los anteriores) y es de su rango; una entrada por carta, salvo la
  legendaria, que tiene 3 afijos y cae en el núcleo, como los épicos.
- La misma semilla da los mismos afijos; otros jefes y otras semillas gastan distinto el mismo presupuesto.
- Ascension suma puntos: 2 desde la ronda 4 en el nivel 1, 4 más desde la ronda 6 en el nivel 10 sin anomalías.
- Los rechazos de "Datos".
- La suite `remix-variant` hace el sorteo en la variante de remix.8 y muestra ejemplos de las rondas 5 y 8.

## 2. Mazos semi-aleatorios

### Qué es

Desde la ronda 5 (`fromRound`), cada jefe conserva:
- su héroe y su poder;
- un núcleo de cartas propias (`core`, con sus copias; de 9 a 12 cartas, y 17 en Brimstone Warden).

El resto del mazo, de 18 a 21 cartas, se sortea en cada run de los paquetes de botín de su tema (`poolBuckets`). Son
paquetes de cualquier clase, ya admitidos: cartas que el motor implementa y el cliente conoce.

Ejemplos:
- **Blackseed** (druida que transforma): Naturalize, Keeper, Living Mana, Spreading Plague y Doppelgangster, más los
  paquetes `druid-mana-growth`, `druid-giant-army` y `druid-chaos`.
- **The Darkness:** Mind Control, Entomb, Psychic Scream, Twisting Nether y Shadow Word: Death, más
  `priest-domination` y `priest-discipline`.

Mazos fijos: A. F. Kay, Lyris, Pathmaker Hamm rango 2 y Tad. Su mazo es el chiste (Treasure Vault salió de la variante el 13/12). La lista y los
motivos están en `boss-decks.json` (`fixed`).

### Cómo se llena (`bossDecks` en la raíz, `draw_deck` en `make_bosses.py`)

1. Se empieza con el núcleo, con las copias que tiene en `deck`.
2. Cada carta de `deck` que no es del núcleo deja un hueco con su coste y su tipo: esbirro, hechizo o arma.
3. Se llenan los huecos de menor a mayor coste, con una carta al azar del pool. El orden de búsqueda es:
   1. mismo tipo, a ±1 de coste;
   2. mismo tipo, a ±2;
   3. cualquier tipo, a ±1;
   4. cualquier tipo, a ±2;
   5. cualquier carta.
4. Como máximo 2 copias por carta, y 1 si es legendaria.
5. El pool son las cartas de los paquetes, sin quests (tag 462) y solo esbirros, hechizos y armas.

Así el mazo nuevo tiene la curva y la mezcla de hechizos del mazo de retail, que es lo que la IA ya sabe jugar.

### Datos

- Jefe: `"core": [{id, count}]` y `"poolBuckets": ["druid-chaos", ...]`. `"deck"` sigue siendo el mazo completo de
  antes: es el que se juega mientras el motor no lea `core`, y el que da la curva de los huecos.
- Raíz: `"bossDecks": {size, maxCopies, maxLegendaryCopies, costWindow, excludeTags}`.
- `RunDefinition`: `RunBoss.Core` y `RunBoss.PoolBuckets`. Rechazar:
  - un `core` con una carta que no está en `deck`;
  - un paquete desconocido;
  - un pool de menos de 20 cartas.
- Admisión: el pool de un jefe son las cartas admitidas de sus paquetes (`admission.Pool(bucket)`). Si el núcleo tiene
  una carta bloqueada, el jefe se bloquea como hoy.

### Dónde se aplica

- **Sorteo:** en `RunEngine.NextEncounter`, sembrado con `(run.Seed, "boss-deck", boss.Id)`. La misma run contra el
  mismo jefe tiene el mismo mazo, así que no hace falta guardarlo. Runs distintas tienen mazos distintos. El sorteo no
  tiene que ser idéntico bit a bit al de Python: `make_bosses.py` es solo la referencia del algoritmo y lo que genera
  los ejemplos.
- **Partida:** `RunEncounter.Boss.Deck` pasa a ser el mazo sorteado, y `ToSpec` lo usa como `NpcDeck`.
- **Afijos (sección 1):** se tiran sobre el mazo sorteado.

### Pruebas (suite `runs`)

- Para cada jefe con núcleo y 50 semillas:
  - 30 cartas, y el núcleo completo;
  - nada fuera de su pool, salvo el núcleo;
  - como máximo 2 copias, y 1 de cada legendaria;
  - curva por coste a ±1 de la del mazo fijo en cada franja.
- La misma semilla da el mismo mazo.
- La run completa por clase pasa con mazos sorteados.

Ejemplos para mirar o simular:

```powershell
python remix/tools/make_bosses.py --sample-decks <archivo.json> --sample-seeds 1,2,3
```

Escribe el mazo fijo y 3 sorteados por jefe, en el formato `[{id, variant, hero, heroPower, health, deck}]`. No
reescribe la variante.

## 3. Jefe espejo (solo diseño)

Una pelea opcional de la ronda 7: el jugador contra "su sombra".

- **Cuándo:** como un jefe más de la ronda 7, con peso 2 (sale un tercio de lo que sale un jefe común). Se puede
  desactivar desde la definición.
- **Héroe:** el de la clase del jugador (el mismo `HERO_xx`) con su poder de clase mejorado, como con Justicar's Ring.
  El jefe se ve como "vos". No hace falta un héroe nuevo en el cliente.
- **Mazo:** 30 cartas sorteadas de los paquetes de la clase del jugador, los mismos que ve en el botín. Se usa el mismo
  algoritmo de la sección 2, con un esqueleto de curva fija (2-3-3-4-4-4-3-3-2-2 por coste del 1 al 10) y sin núcleo.
  - Variante "reflejo": la mitad del mazo son cartas del mazo real del jugador en esa run.
  - Es más cruel, y premia los mazos raros porque el jugador ya sabe cómo se juegan.
- **Reliquias:** la última pasiva que eligió el jugador, copiada, sin Potion of Vitality.
- **Afijos:** los de la ronda 7. En la variante "reflejo", las cartas copiadas conservan los afijos que el jugador les
  ganó.
- **Vida:** la del jugador al empezar la pelea × 2 (45 × 2 = 90 en la ronda 7). Va con su vida y no con un número fijo,
  porque Potion of Vitality ya la duplica.
- **Datos:** un jefe con `"mirror": true` y sin `hero`, `heroPower` ni `deck`. `RunEngine` arma el resto al servirlo.
  La admisión lo valida contra los paquetes de cada clase.
- **Por qué:** el remix le da al jugador un mazo absurdo. El espejo es la forma más directa de que "el juego te
  responde": la misma clase, el mismo pool y la IA jugando tus cartas.

## 4. Cómo juega la IA estos mazos

Ver `README.md`, "Mazos semi-aleatorios: simulación".
