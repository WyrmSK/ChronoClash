# Diseño: que el remix detone

Decidido con el usuario el 2026-12-05: "sí a todo". La idea es que una run se sienta como una locura. El jugador rompe
el juego y el juego le responde. La referencia son Balatro y Slay the Spire.

## Principios

1. **Multiplicar, no sumar.** Lo que rompe una run duplica efectos; "+1/+1" no rompe nada.
2. **Que te deje romperlo y te responda.** La segunda mitad de la run escala para que un mazo absurdo apenas le gane a
   algo igual de absurdo.
3. **El espectáculo sale del cliente.** Todo lo que se ve usa lo que el juego ya tiene: cartas doradas o diamante,
   animaciones, sonidos, sus botones y su texto. Nunca un overlay de afuera.
4. **Más decisiones por recompensa.** Skip, reroll, eliminar cartas y draft adaptativo: cada pantalla de recompensa es
   una decisión de build.
5. **Caos que se elige.** Las anomalías, los paquetes Chaos y las cartas random son opciones que el jugador toma.

## Fantasías que tienen que poder pasar

Esta es la vara para medir cada pieza: si no habilita algo así, no detona.
- **Un murloc de 1 maná termina en un tablero absurdo.** Se copia, se buffea y se multiplica hasta llenar la mesa con
  bichos gigantes. Se logra con:
  - un tesoro "cuando invocás un esbirro, invocá una copia" (con tope por turno);
  - "tus buffs a un esbirro se aplican también a los de su tribu";
  - "tus esbirros de 1 maná tienen +2/+2";
  - afijos que se apilan: Reborn y "Deathrattle: invoca una copia".
- **Un hechizo de 2 maná que limpia la mesa tres veces**, con hechizos que se lanzan dos veces y Spell Damage apilado.
- **Un 9 de maná que baja a 5** y sale el turno 5 con Windfury y Divine Shield.
- **Un mazo de 12 cartas** que roba todo y cierra el combo cada partida.

## Piezas

| Pieza | Qué es | Dónde | Estado |
|---|---|---|---|
| Tesoros que duplican | Pasivas: Battlecries, Deathrattles, primer hechizo por turno y efectos de fin de turno se activan dos veces (estilo Brann o Rivendare permanentes), y otras con efecto multiplicador. | Motor (scripts de tesoro) | Encolado en remix-passives |
| Pasivas de aventuras | Dalaran Heist primero, después el resto | Motor | En curso (remix-passives) |
| Anomalías | Una regla global por run, para el jugador y el jefe (las de Dalaran, más propias). Se sortean al empezar la run o cada N rondas. | Motor y definición de la run | Encolado en remix-passives (cartas) y remix-card-remove (la run) |
| Afijos | Ver la tabla de abajo | Motor de la run y partida | Encolado en remix-card-remove |
| Afijo épico dorado | Una carta con afijo épico se ve dorada en la partida (si el cliente lo permite, diamante), y con 3 afijos también. El hit se ve antes de leer nada. | Tag de premium en la partida | Encolado en remix-card-remove |
| Skip, reroll, eliminar | Decisiones extra por recompensa | Motor de la run y botón del cliente | En curso (remix-card-remove y remix-client-spike) |
| Draft adaptativo | Las ofertas se inclinan hacia los tags que ya tiene el mazo, sin que la carta pedida salga siempre | Motor de la run | Pendiente |
| Jefes que escalan | Curva de vida; en las rondas 5 a 8, jefes con remoción o Silence que castigan al monstruo único; reliquias y anomalías para jefes | Variante y motor | Sesión de jefes |
| Niveles de dificultad (Ascension) | Cada nivel suma un modificador (más vida del jefe, una reliquia menos, ofertas de 2 opciones…). Se desbloquea al ganar. | Motor de la run y save | Sesión de jefes (diseño), después el motor |
| Cartas modificadas en el cliente | Ver afijos, mejoras y reliquias propias fuera de la partida | Plugin (Harmony) | En curso (remix-client-spike) |
| Reliquias propias | Mecánicas inventadas | Motor y cara de una carta del cliente | Después de la prueba del cliente |
| Renacer | Botón para reintentar la pelea perdida (N vidas por run) | Motor de la run y cliente | Después |

## Afijos

| Parámetro | Valor |
|---|---|
| Curva de la run | "Empezar mega vainilla y terminar cósmico" (pedido del usuario): el draft inicial no trae afijos, y la chance y la rareza suben ronda a ronda |
| Chance por carta ofrecida | Ronda 1: 10 %, 2: 15 %, 3: 25 %, 4: 35 %, 5: 45 %, 6: 55 %, 7: 65 %, 8: 75 % |
| Niveles | Rondas 1 y 2: común 80, raro 18, épico 2. Rondas 7 y 8: común 30, raro 30, épico 25, legendario 12, mítico 3. En el medio, una interpolación entre los dos extremos. |
| Garantía | Si para la ronda 6 no se **ofreció** ningún legendario, la próxima oferta trae uno. Rechazarlo es válido: cuenta como ofrecido. |
| Tope por carta | 3 afijos (un mítico no cuenta para el tope) |
| Familias excluyentes | Ninguna |

Criterio: cuanto más cambia cómo se juega la carta, más raro es el afijo. Cada nivel tiene que dar una sensación distinta:
- **Común:** "qué buena mejora".
- **Raro:** "esta carta ahora me sirve mucho más".
- **Épico:** "podría armar una sinergia con esto".
- **Legendario:** "voy a cambiar mi build".
- **Mítico:** "a la mierda todo, esta run gira alrededor de esta carta".

Versión 2 (2026-12-05): se incorporó la revisión de ChatGPT, con los ajustes de rareza, los afijos propios y las reglas
de elegibilidad. Los nombres en inglés son los de diseño; el texto final sale de la prueba del cliente.

### Común

| Afijo | Efecto | Para |
|---|---|---|
| Taunt, Rush, Lifesteal | Keyword | Esbirro |
| Spell Damage +1 | Keyword | Esbirro |
| Veteran | +1/+1 | Esbirro |
| Reinforced | +2 de vida | Esbirro |
| Sharpened | +1 de ataque | Esbirro, arma |
| Fortified | Ganás 2 de armadura al jugarla | Todas |
| Last Gift | Deathrattle: restaura 2 de vida a tu héroe | Esbirro |
| +1 de durabilidad | | Arma |
| Lifesteal | | Hechizo de daño |
| Potent | +1 de daño | Hechizo de daño |
| Restoration | +2 de curación | Hechizo de curación |

### Raro

| Afijo | Efecto | Para |
|---|---|---|
| Divine Shield, Windfury, Poisonous, Stealth, Reborn, Elusive | Keyword | Esbirro |
| Cuesta 1 menos | Apilable | Esbirro |
| Scholar | Battlecry: robá una carta | Esbirro |
| Apprentice | Deathrattle: sumá una Moneda a tu mano | Esbirro |
| Empowered | Spell Damage +2 | Esbirro |
| Vengeance | Cuando recibe daño y sobrevive, +1 de ataque | Esbirro |
| Parasite | Cuando mata un esbirro, +1/+1 | Esbirro |
| Preparation | Battlecry: tu próximo hechizo cuesta 1 menos | Esbirro |
| Lifesteal, Windfury | Keyword | Arma |
| Repairing | Al matar un esbirro, recupera 1 de durabilidad | Arma |
| Soulbound | Al romperse, robá una carta | Arma |
| Twinspell | Te deja una copia sin Twinspell en la mano | Hechizo |
| Resourceful | Después de lanzarlo, robá una carta | Hechizo |
| Refund | Recuperás 1 cristal de maná | Hechizo |

### Épico

| Afijo | Efecto | Para |
|---|---|---|
| Mega-Windfury | | Esbirro |
| Cuesta 2 menos | Apilable | Esbirro, hechizo |
| Copia póstuma | Deathrattle: invoca una copia de este esbirro | Esbirro |
| Battlecry: Discover | Discover una carta | Esbirro |
| Spellforged | Cada vez que lanzás un hechizo, +1/+1 | Esbirro |
| Bloodforged | Cada vez que tu héroe recibe daño, +2 de ataque | Esbirro |
| Necromancer | Cada vez que muere otro esbirro tuyo, +1/+1 | Esbirro |
| Recycling | Deathrattle: robá 2 cartas | Esbirro |
| Accelerated | Sus efectos de fin de turno se activan dos veces | Esbirro |
| Ambush | Al ser invocado, hace daño igual a su ataque a un enemigo al azar | Esbirro |
| Poisonous | | Arma |
| Executioner | Al matar un esbirro, +1 de ataque en esta partida | Arma |
| Arcane Blade | Mientras está equipada, Spell Damage +2 | Arma |
| Cuesta 1 menos | Apilable | Hechizo |
| Se lanza dos veces | | Hechizo |
| Echo | | Hechizo |
| Replication | Después de lanzarlo, baraja una copia en tu mazo | Hechizo |
| Overcharged | Spell Damage +3 solo para este hechizo | Hechizo |
| Chain Reaction | Si mata un esbirro, se vuelve a lanzar una vez | Hechizo |

### Legendario

| Afijo | Efecto | Para |
|---|---|---|
| Eco infinito | Al jugarlo, vuelve a tu mano costando 1 más | Esbirro |
| Multiplicador | Al atacar, invoca una copia de sí mismo | Esbirro |
| Doble efecto | Su Battlecry y su Deathrattle se activan dos veces | Esbirro |
| Contagioso | Sus afijos pasan a los esbirros que invocás mientras está en la mesa. No se transmite a sí mismo ni pasa copias. | Esbirro |
| Herencia | Al morir, baraja 3 copias doradas en tu mazo | Esbirro |
| Evolution | Si termina la partida vivo en la mesa, +1/+1 permanente para la run | Esbirro |
| Soul Collector | Por cada enemigo que mata, +1 de ataque permanente para la run | Esbirro |
| Domination | Los esbirros enemigos que mata vuelven de tu lado con 1 de vida | Esbirro |
| Resonance | Cuando jugás otro esbirro de su tribu, se activa su Battlecry | Esbirro |
| Immortal Soul | La primera vez que muere en cada partida, vuelve a tu mano costando 0 | Esbirro |
| Spell Engine | Tu primer hechizo de cada turno cuesta 2 menos | Esbirro |
| Eterna | No pierde durabilidad | Arma |
| Robo de alma | Cada esbirro que mata le da +1/+1 permanente | Arma |
| Inmune al atacar | | Arma |
| Devourer | Absorbe el ataque del primer esbirro que mata cada turno | Arma |
| Relanzable | Se puede volver a lanzar en el turno mientras tengas maná | Hechizo |
| En cadena | Al lanzarlo, se lanza una copia sobre un objetivo al azar | Hechizo |
| Primero gratis | El primero de cada partida cuesta 0 | Hechizo |
| Eternal Knowledge | Cada vez que lo lanzás, cuesta 1 menos para el resto de la run | Hechizo |
| Arcane Mastery | Después de lanzarlo, sumá a tu mano una copia de un hechizo al azar de tu mazo | Hechizo |
| Spellstorm | Se lanza una vez más por cada otro hechizo jugado este turno (máximo 5) | Hechizo |

### Mítico

| Afijo | Efecto | Para |
|---|---|---|
| Cuesta 0 | | Todas |
| Reborn eterno | Reborn que se renueva cada vez que vuelve | Esbirro |
| Enjambre | Al final de tu turno, llena tu tablero con copias de este esbirro | Esbirro |
| Mente maestra | Tus otras cartas ganan los afijos de esta | Esbirro |
| Bumerán | Vuelve a tu mano al final de cada turno | Esbirro |
| Genesis | Al jugarlo, invoca una copia de cada esbirro distinto de tu mazo hasta llenar la mesa | Esbirro |
| Ascension | Cada buff de stats que recibe se duplica | Esbirro |
| Hive Mind | Los esbirros de su tribu comparten sus afijos compatibles mientras está en la mesa | Esbirro |
| Timeless | Empieza cada partida en tu mano costando 0 | Esbirro |
| Reincarnation | Al morir, invoca dos copias de sí mismo sin este afijo | Esbirro |
| Worldbreaker | Cuando tu héroe ataca, todos tus esbirros atacan a un enemigo al azar | Arma |
| Golpe total | Tu héroe ataca a todos los enemigos | Arma |
| Tormenta | Se lanza una vez por cada esbirro que tengas | Hechizo |
| Singularity | Se lanza dos veces por cada hechizo distinto que jugaste antes en el turno (máximo 10) | Hechizo |
| Forbidden Knowledge | Después de lanzarlo, Discover un hechizo de cualquier clase que cuesta 0 | Hechizo |
| Transcendence | Gana 3 afijos legendarios compatibles más | Todas |

**Para más adelante:**
- **Arcane Harvest** (da polvo arcano): no existe un sistema de polvo.
- **Afijos malditos:** beneficio grande con un costo, fuera del sorteo del 35 %, para eventos, tiendas o recompensas
  opcionales. Ejemplos: Glass Cannon (doble ataque, 1 de vida máxima); Blood Pact (cuesta 3 menos y te hace 5 de daño);
  Unstable (Battlecry doble, muere al final del turno); Forbidden Magic (el hechizo se lanza tres veces y descartás 2).

### Elegibilidad: tres chequeos antes de ofrecer un afijo

1. **Compatible:** el afijo aplica a la carta. Algunos ejemplos que no:
   - Lifesteal en un hechizo que no hace daño;
   - "Battlecry y Deathrattle dobles" en una carta sin ninguno de los dos;
   - Windfury en un esbirro de 0 de ataque;
   - "cuesta 2 menos" en una carta de 1;
   - una keyword que la carta ya tiene.
2. **Útil:** la carta gana algo de verdad con el afijo.
3. **Seguro:** la combinación no puede producir un bucle infinito ni romper el motor. Algunos casos:
   - Echo en un hechizo de costo 0;
   - copias que se copian (Enjambre, Multiplicador o Reincarnation con "Deathrattle: invoca una copia");
   - Contagioso o Hive Mind que pasan efectos de replicación.

   Los efectos de copia llevan topes por turno, y las copias nacen sin los afijos de replicación.

No se eliminan las combinaciones exageradamente poderosas; solo las que hacen que el juego deje de funcionar.

**Afijos que persisten entre partidas** (Evolution, Soul Collector, Eternal Knowledge, Robo de alma): el estado de la run
guarda por id de carta lo que fue ganando, y el motor lo aplica al empezar cada partida. Es el sistema que hace que una
carta de la ronda 1 se vuelva tu favorita porque la fuiste construyendo vos.

Los niveles premium del cliente marcan el hit:
- **Dorado:** queda para la fusión por triple (ver abajo).
- **Firma o diamante:** para los afijos legendarios y míticos, según qué soporte el cliente por entidad en la partida.
- **Épico:** el brillo que permita el cliente, sin confundirse con el dorado.

**Dorado por triple (como Battlegrounds):** tres copias de la misma carta en el mazo se fusionan en una dorada. La dorada
tiene el doble de ataque y vida, y su Battlecry y su Deathrattle se activan dos veces. El mazo queda más flaco y el combo
sale más seguido. Como los afijos van por id, las tres copias comparten los mismos y la dorada los conserva todos.

Cuentas aproximadas, con unas 70 cartas ofrecidas por run (unas 25 con afijo):
- **Épico:** 3 o 4 por run.
- **Legendario:** al menos 1 por run, por la garantía.
- **Mítico:** 1 cada 8 runs, más o menos. Los niveles de dificultad altos o un tesoro pueden subir esa chance.

El usuario pidió que no se diluya (2026-12-05): solo el mítico tiene que ser raro de verdad. Los demás niveles tienen
que aparecer seguido, para que la run se arme con ellos.

Reglas:
- Un afijo vale por id de carta, así que lo reciben todas las copias, y los afijos se acumulan.
- Los afijos numéricos se apilan: cuesta 1 o 2 menos, Spell Damage y durabilidad. El costo nunca baja de 0.
- Las keywords no se repiten en una misma carta.
- El sorteo se inclina hacia las keywords que pegan con el mazo.

Todo esto es configurable en la definición de la run.

## Etapas (cada una se prueba en el juego antes de la siguiente)

| Versión | Qué entra |
|---|---|
| remix.6 | Pool curado (con las quests de Un'Goro), pasivas de aventuras y eliminar cartas |
| remix.6 → pasivas | El remix.6 suma además 36 pasivas de aventuras: Dalaran 14, Monster Hunt 9, Tombs 13 |
| remix.7 | Skip y reroll con botones nativos; afijos común, raro y épico con elegibilidad; texto de los afijos en la carta (también en la partida); **draft inicial de 10 cartas por clase**; **jefes de aventuras prendidos** (Naxx y Blackrock, y los de Dalaran que estén listos), con vida en el rango de su ronda; la curva de 160 sigue para el remix.8. **Jefes que hablan** (obligatorio para el usuario): las frases del propio cliente, como mínimo la entrada y la derrota. Cosmética aleatoria por run: skin de héroe, dorso y moneda; tablero temático según el jefe. Es la versión que el usuario juega mientras el resto sigue trabajando. |
| remix.8 | Elección de 1 de 3 poderes de héroe al arrancar; **sets de reliquias** (2 o 3 tesoros de la misma aventura activan un bonus); **desafíos opcionales por run** (un objetivo con premio legendario); afijos legendarios, míticos y persistentes; dorado por triple; tesoros que duplican; anomalías; jefes que escalan; niveles de dificultad |
| Después | Renacer, reliquias propias, afijos malditos, draft adaptativo |
