"""remix 8.7: eventos aleatorios entre peleas (plugin/Runs/RunEvents.cs).

apply_events agrega el bloque "events" a la variante: después de cada pelea ganada (nunca la última), con la chance dada,
aparece un personaje del cliente con 2 o 3 opciones. Los personajes son cartas del cliente (su arte y, si el cliente la
tiene, su voz); el jefe usa el héroe del jefe vencido. Los números de partida están en RunEventOptions.
"""

ALL = ["innkeeper", "boss", "devil", "gambler", "alchemist", "smith", "thief", "mirror", "fountain"]


def apply_events(run, chance=33, only=None, retired=False):
    if chance < 0 or chance > 100:
        raise SystemExit("--events-chance va de 0 a 100")
    events = ALL if not only else [e.strip() for e in only.split(",") if e.strip()]
    bad = [e for e in events if e not in ALL]
    if bad:
        raise SystemExit("--events-list: no conozco " + ", ".join(bad) + " (hay: " + ", ".join(ALL) + ")")
    run["events"] = {"chance": chance, "list": events}
    if retired:
        # remix 8.17: las runs nuevas no tienen eventos; una run guardada con eventos los sigue viendo y sirviendo.
        run["events"]["newRuns"] = False
    return events
