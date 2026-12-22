# Curación del pool del remix: criterio "juice"

Entrada: `candidates/<clase>.tsv`, generado por `remix/tools/card_candidates.py`. Ya pasó el filtro técnico: el motor la
juega completa, el cliente 37.0 no le cambió el efecto, nada de Uldum ni Dragons, y sin duplicados de Core. Columnas:
`id, format (std|wild), set, type, rarity, cost, atk, hp, race, name, text`.

Salida: `picks/<clase>.json`, el pool con juice de esa lista.

## Qué tiene juice

Contexto: Dungeon Run (Kobolds & Catacombs). El mazo arranca con 10 cartas y crece con botín: 3 cartas por ronda, más
tesoros. Son 8 jefes PvE con mazos y poderes armados (la IA los juega), y la vida sube de 15 a 50. El mazo nunca es
"construido": el jugador toma lo que le ofrecen.

Entra una carta si cumple al menos una de estas, sin importar la rareza:
- **Poder hoy.** Un jugador de Standard 2026 la jugaría o se alegraría de agarrarla: buen rate, efecto fuerte, una carta
  que gana partidas.
- **Impacto o swing.** Cambia el tablero o la partida: limpieza, remoción fuerte, robo de tempo, bombas, combos explosivos.
- **Divertida y que hace cosas.** Efectos memorables (Yogg, Death Knights, Kazakus, Reno) que en una run son épicos
  aunque no fueran meta.
- **Payoff de sinergia que la run puede armar.** Solo si el pool de esa sinergia es grande en el remix (piratas, dragones,
  bestias, secretos, hechizos, deathrattle). Una sinergia que necesita 10 cartas de un arquetipo que casi no aparece, no.

Queda afuera:
- Relleno: stats vainilla bajo la curva de hoy, efectos chiquitos, "está bien" sin más.
- Condiciones que casi nunca se cumplen en una run o que dependen de un mazo construido muy específico.
- Tech contra jugadores humanos que en PvE contra la IA no hace nada útil.
- Cartas que fueron buenas solo por el meta de su época y hoy son flojas.
- Las que te hacen perder la partida o son pura trampa para el que la agarra.

Ser estricto: es preferible un pool más chico donde todo pega. Referencia aproximada: de Standard entra del 35 al 50 %
de la clase, y de Wild del 20 al 35 %. Son guías, no cuotas: si una clase tiene más o menos cartas buenas, se respeta.

## Formato de `picks/<clase>.json`

```json
{
  "class": "DRUID",
  "picks": [
    { "id": "CORE_EX1_169", "name": "Innervate", "format": "std", "tags": ["ramp", "combo"], "why": "Tempo explosivo" }
  ],
  "notableCuts": [
    { "id": "...", "name": "...", "why": "Por qué una carta conocida o tentadora quedó afuera" }
  ]
}
```

- `tags`: de 1 a 3 de esta lista, para armar los paquetes por tema:
  `aggro, tempo, burn, removal, aoe, freeze, taunt, heal, armor, lifesteal, draw, discover, generate, ramp, big, bomb,
  combo, buff, token, deathrattle, battlecry, secret, weapon, spell, rush, charge, stealth, divine-shield, overload,
  discard, sacrifice, jade, cthun, quest, beast, dragon, murloc, pirate, demon, elemental, mech, totem, undead, naga`.
  Desde remix 8.31 los tags también dicen el arquetipo de cada carta en las ofertas: su peso está en
  [archetypes.json](archetypes.json) (`tagWeights`), y `make_remix.py` se detiene si una carta tiene un tag sin peso.
- `why`: de 3 a 8 palabras, en español.
- `notableCuts`: de 10 a 25 cartas conocidas o tentadoras que quedaron afuera, con el motivo. Sirve para que el usuario
  revise el criterio.

## Segunda pasada: potencial combinatorio

> **Qué es "juice" (aclaración del usuario, manda sobre todo lo anterior):** juice es **diversión**, que las cartas
> hagan locuras, no rendimiento competitivo. Una carta divertida, rara, caótica o de build-around entra aunque sea
> débil o situacional. Los motivos para dejar una carta afuera son dos: que haya quedado desactualizada por el power
> creep (stats o efecto que hoy no aportan nada) o que sea relleno puro, sin nada interesante. Entran **todas** las
> quests de las candidatas, Standard y Wild, aunque cueste cumplirlas, con piezas para su arquetipo. El total puede
> pasar las 1.000 cartas mientras lo que entre sea divertido y no esté pasado por el power creep. Las cartas de efecto
> aleatorio o caótico llevan el tag `chaos` y cada clase tiene un paquete "Chaos".

La primera pasada quedó demasiado orientada al rendimiento individual (remoción, bombas, AoE) y dejó afuera motores de
sinergia, que en un roguelike de construcción de mazo son lo más valioso. La segunda pasada recupera cartas con este
criterio; las que entran llevan `"pass": 2` en `picks/<clase>.json`. El reporte está en [second-pass.md](second-pass.md).

**El valor principal es el potencial combinatorio.** No se descarta una carta solo porque necesita sinergia, tiene stats
bajos, es frágil, situacional, pide construir alrededor de ella o no fue competitiva. Se recuperan sobre todo:
- motores de generación y robo, y reductores de coste;
- multiplicadores de efectos y habilitadores de combo;
- cartas que escalan en combate;
- cartas que interactúan con palabras clave y tribus;
- cartas que ganan valor con afijos (Divine Shield, buffs) o con los sistemas que vienen (reliquias pasivas, crafting
  con polvo, draft adaptativo, skip);
- puentes entre arquetipos.

Sigue afuera el relleno puro (stats vainilla sin texto útil, efectos sin ninguna sinergia) y lo que en PvE contra la IA
no hace nada (tech anti-humano, castigar secretos o mazos rivales).

**Auditoría por arquetipos.** Cada clase se revisa como un conjunto de 4 a 6 ecosistemas completos: iniciador (lo que te
mete en el arquetipo), habilitador, recompensa, motor de recursos (robo, generación, reducción) y cierre. Si hay un
payoff en el pool, entran sus piezas (C'Thun y sus seguidores, Shudderwock y Grumble, Necromechanic y los Deathrattle).
Se revisa además la curva de maná de cada clase: tiene que haber cartas propias de coste 0 a 2.

**Tags de arquetipo.** A la lista de tags se suman: `enrage`, `self-damage`, `spell-damage`, `choose-one`, `bounce`,
`steal`, `cost-reduction`, `scaling`, `resurrect`, `evolve`, `end-of-turn`, `hero-power`, y para dos quests `shuffle`
(barajar en el propio mazo) y `temporary` (cartas Temporales). Desde esta pasada una carta
lleva de 1 a 4 tags, con el del arquetipo primero. Los paquetes de botín de cada clase se arman por arquetipo
(`THEMES` en `remix/tools/make_remix.py`): cada paquete toma las cartas de la clase y las neutrales con alguno de sus
tags. Toda clase suma los paquetes de apoyo Legendary, Greed, Chaos y Destruction, y Unique.

**Quests.** Una quest es un objetivo de build: entra salvo que sea casi imposible de cumplir con botín, y con ella las
piezas que la hacen cumplible (tag `quest` más el del arquetipo).
