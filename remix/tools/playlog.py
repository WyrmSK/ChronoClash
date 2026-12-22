"""Historial de partidas jugadas (remix 8.12): junta las peleas y las runs del log del plugin en un archivo propio, para
balancear con partidas reales y no solo con el simulador.

El log del plugin (<root>/client/BepInEx/LogOutput.log) se pisa cada vez que se abre el juego, así que hay que cosechar
después de cada sesión. Cosechar dos veces el mismo log no duplica nada (cada pelea tiene una clave).

Lee (solo lectura; nunca escribe dentro de --root ni toca saves/):
  - las líneas RUN_FIGHT_SUMMARY y RUN_SUMMARY (plugin/Runs/RunTelemetry.cs; los campos están en log_triage.py);
  - desde 8.23, los archivos que el plugin escribe solo, <root>/playlog/fights.jsonl y runs.jsonl (una línea por pelea y por
    run, con más campos que el log: nodeKind, version, time, reliquias, turnLog; sobreviven a reiniciar el juego). Se leen
    con --root, o con --plugin-playlog <carpeta>; una pelea que ya vino del log no se duplica (se le agregan los campos);
  - la última línea "RUN_AFFIX_DISPLAY boss ..." antes de cada pelea: los afijos del jefe;
  - la versión instalada (<root>/install.json, releaseVersion) para cada pelea nueva.

Escribe en --dir (por defecto private/playlog, que git ignora: son partidas propias, no se commitean):
  - fights.jsonl: una pelea por línea, con "key", "version", "harvestedAt", "bossAffixes" y la línea del plugin;
  - runs.jsonl: una run terminada por línea;
  - logs/<sha>.log: una copia de cada log cosechado, para volver a mirarlo.

Uso:
    python remix/tools/playlog.py harvest --root C:\\Users\\<usuario>\\SoloStoneRemix
    python remix/tools/playlog.py harvest --log otro/LogOutput.log --version 0.5.0-remix.8.11
    python remix/tools/playlog.py export --out playlog.json      (todo junto, para el tablero)
    python remix/tools/playlog.py dashboard --out tablero.html   (un solo HTML, sin servidor ni red: abrilo con doble clic)
    python remix/tools/playlog.py dashboard --root C:\\Users\\<usuario>\\SoloStoneRemix --out tablero.html --last 30

dashboard junta (sin escribir en --root) el historial de --dir y los archivos del plugin de <root>/playlog, y arma tasa de
victorias por ronda, por jefe y por tipo de nodo, largo promedio de pelea (turnos y segundos) y las últimas --last peleas.
Para que se actualice solo, repetí el comando después de cada sesión (por ejemplo desde una tarea programada de Windows).
"""
import argparse
import datetime
import hashlib
import html
import json
import os
import pathlib
import re
import shutil
import sys

FIGHT = re.compile(r"RUN_FIGHT_SUMMARY (\{.*\})\s*$")
RUN = re.compile(r"RUN_SUMMARY (\{.*\})\s*$")
BOSS_AFFIXES = re.compile(r"RUN_AFFIX_DISPLAY boss (\S*)")
FIGHT_KEY = ("seed", "round", "boss", "result", "turns", "gameTurns", "hpEnd", "bossHpEnd", "seconds")
RUN_KEY = ("seed", "class", "result", "rounds", "fights", "turns", "seconds")


def key_of(record, fields):
    return "|".join(str(record.get(f)) for f in fields)


def read_jsonl(path):
    if not path.exists():
        return []
    out = []
    with path.open(encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line:
                out.append(json.loads(line))
    return out


def append_jsonl(path, records):
    with path.open("a", encoding="utf-8", newline="\n") as f:
        for r in records:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")


def parse_log(text):
    """Las peleas y runs de un log, en orden, con los afijos del jefe de cada pelea."""
    fights, runs = [], []
    boss_affixes = None
    for line in text.splitlines():
        m = BOSS_AFFIXES.search(line)
        if m:
            boss_affixes = [a for a in m.group(1).split(";") if a]
            continue
        m = FIGHT.search(line)
        if m:
            try:
                record = json.loads(m.group(1))
            except ValueError:
                continue
            record["bossAffixes"] = boss_affixes or []
            boss_affixes = None
            fights.append(record)
            continue
        m = RUN.search(line)
        if m:
            try:
                runs.append(json.loads(m.group(1)))
            except ValueError:
                continue
    return fights, runs


def installed_version(root):
    try:
        with (root / "install.json").open(encoding="utf-8-sig") as f:
            return json.load(f).get("releaseVersion")
    except (OSError, ValueError):
        return None


def merge_plugin_files(out, folder, version, now):
    """Suma lo que el plugin escribió solo (fights.jsonl y runs.jsonl de <root>/playlog). Misma clave que las líneas del log:
    una pelea ya cosechada del log no se duplica; si le faltan los campos del archivo (turnLog...), se le agregan."""
    added = {"fights": 0, "runs": 0}
    for name, fields in (("fights", FIGHT_KEY), ("runs", RUN_KEY)):
        records = read_jsonl(out / (name + ".jsonl"))
        by_key = {r["key"]: r for r in records}
        changed, new = False, []
        for r in read_jsonl(folder / (name + ".jsonl")):
            k = key_of(r, fields)
            old = by_key.get(k)
            if old is not None:
                extra = {f: v for f, v in r.items() if f not in old}
                if extra:
                    old.update(extra)
                    changed = True
                continue
            rec = dict(r, key=k, version=r.get("version") or version, harvestedAt=now, log="plugin-file")
            if name == "fights":
                rec.setdefault("bossAffixes", [])
            by_key[k] = rec
            new.append(rec)
        if changed:
            path = out / (name + ".jsonl")
            path.write_text("".join(json.dumps(x, ensure_ascii=False) + "\n" for x in records + new), encoding="utf-8", newline="\n")
        else:
            append_jsonl(out / (name + ".jsonl"), new)
        added[name] = len(new)
    return added


def harvest(args):
    out = pathlib.Path(args.dir)
    plugin_dir = pathlib.Path(args.plugin_playlog) if args.plugin_playlog else None
    if args.root:
        root = pathlib.Path(args.root).resolve()
        if out.resolve() == root or root in out.resolve().parents:
            sys.exit("--dir no puede estar dentro de --root")
        log = root / "client" / "BepInEx" / "LogOutput.log"
        version = args.version or installed_version(root)
        plugin_dir = plugin_dir or root / "playlog"
    else:
        log = pathlib.Path(args.log)
        version = args.version
    if not log.exists() and not (plugin_dir and plugin_dir.is_dir()):
        sys.exit("no existe " + str(log))
    if not log.exists():
        # Solo los archivos del plugin: el log ya se pisó.
        (out / "logs").mkdir(parents=True, exist_ok=True)
        now = datetime.datetime.now().isoformat(timespec="seconds")
        added = merge_plugin_files(out, plugin_dir, version, now)
        print("playlog: {} pelea(s) y {} run(s) nuevas de {} (sin log)".format(added["fights"], added["runs"], plugin_dir))
        return
    data = log.read_bytes()
    text = data.decode("utf-8", errors="replace")
    (out / "logs").mkdir(parents=True, exist_ok=True)
    sha = hashlib.sha256(data).hexdigest()[:16]
    copy = out / "logs" / (sha + ".log")
    if not copy.exists():
        shutil.copyfile(log, copy)

    fights, runs = parse_log(text)
    now = datetime.datetime.now().isoformat(timespec="seconds")
    known = {r["key"] for r in read_jsonl(out / "fights.jsonl")}
    new_fights = []
    for f in fights:
        k = key_of(f, FIGHT_KEY)
        if k in known:
            continue
        known.add(k)
        new_fights.append(dict(f, key=k, version=version, harvestedAt=now, log=sha))
    append_jsonl(out / "fights.jsonl", new_fights)

    known_runs = {r["key"] for r in read_jsonl(out / "runs.jsonl")}
    new_runs = []
    for r in runs:
        k = key_of(r, RUN_KEY)
        if k in known_runs:
            continue
        known_runs.add(k)
        new_runs.append(dict(r, key=k, version=version, harvestedAt=now, log=sha))
    append_jsonl(out / "runs.jsonl", new_runs)
    from_files = merge_plugin_files(out, plugin_dir, version, now) if plugin_dir and plugin_dir.is_dir() else {"fights": 0, "runs": 0}
    print("playlog: {} pelea(s) y {} run(s) nuevas de {} ({}); total {} peleas".format(
        len(new_fights), len(new_runs), log, version or "versión desconocida", len(known) + from_files["fights"]))
    if plugin_dir and plugin_dir.is_dir():
        print("playlog: {} pelea(s) y {} run(s) nuevas solo en los archivos del plugin ({})".format(from_files["fights"], from_files["runs"], plugin_dir))


def export(args):
    d = pathlib.Path(args.dir)
    payload = {"generatedAt": datetime.datetime.now().isoformat(timespec="seconds"),
               "fights": read_jsonl(d / "fights.jsonl"), "runs": read_jsonl(d / "runs.jsonl")}
    pathlib.Path(args.out).write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
    print("playlog: {} peleas, {} runs -> {}".format(len(payload["fights"]), len(payload["runs"]), args.out))


def dashboard_data(fights, last):
    """Cuentas del tablero: una lista de filas (clave, peleas, victorias) por ronda, jefe y tipo de nodo, y los promedios."""
    def group(field):
        rows = {}
        for f in fights:
            k = f.get(field)
            k = "?" if k is None or k == "" else k
            row = rows.setdefault(k, [0, 0])
            row[0] += 1
            row[1] += 1 if f.get("result") == "win" else 0
        keys = sorted(rows, key=lambda k: (0, k) if isinstance(k, int) else (1, str(k)))
        return [{"key": str(k), "fights": rows[k][0], "wins": rows[k][1]} for k in keys]

    def avg(field):
        vals = [f[field] for f in fights if isinstance(f.get(field), (int, float))]
        return sum(vals) / len(vals) if vals else None

    ordered = sorted(fights, key=lambda f: str(f.get("time") or f.get("harvestedAt") or ""))
    return {"total": len(fights), "wins": sum(1 for f in fights if f.get("result") == "win"),
            "avgTurns": avg("turns"), "avgSeconds": avg("seconds"),
            "rounds": group("round"), "bosses": group("bossName") if any(f.get("bossName") for f in fights) else group("boss"),
            "nodes": group("nodeKind"),
            "last": [{k: f.get(k) for k in ("time", "round", "bossName", "boss", "class", "result", "turns", "seconds", "hpEnd", "nodeKind", "version")}
                     for f in ordered[-last:][::-1]]}


def dashboard_html(data, generated):
    def pct(wins, n):
        return "{:.0f}%".format(100.0 * wins / n) if n else "-"

    def esc(v):
        return "-" if v is None else html.escape(str(v))

    def table(title, rows):
        body = "".join("<tr><td>{}</td><td>{}</td><td>{}</td><td>{}</td><td><div class=bar style='width:{}px'></div></td></tr>".format(
            esc(r["key"]), r["fights"], r["wins"], pct(r["wins"], r["fights"]), int(100.0 * r["wins"] / r["fights"]) if r["fights"] else 0)
            for r in rows)
        return "<h2>{}</h2><table><tr><th></th><th>peleas</th><th>victorias</th><th>tasa</th><th></th></tr>{}</table>".format(esc(title), body)

    def num(v, nd=1):
        return "-" if v is None else "{:.{}f}".format(v, nd)

    last = "".join("<tr>{}</tr>".format("".join("<td>{}</td>".format(esc(r.get(k) if k != "bossName" else r.get("bossName") or r.get("boss")))
                                                  for k in ("time", "round", "bossName", "class", "nodeKind", "result", "turns", "seconds", "hpEnd")))
                   for r in data["last"])
    return ("<!doctype html><html lang=es><meta charset=utf-8><title>SoloStone Remix: tablero</title><style>"
            "body{{font:14px sans-serif;margin:24px;background:#1b1b1f;color:#e8e8ea}}h2{{margin-top:28px}}"
            "table{{border-collapse:collapse}}td,th{{padding:3px 10px;border-bottom:1px solid #3a3a42;text-align:left}}"
            ".bar{{height:10px;background:#6aa84f}}</style><h1>Tablero de peleas</h1><p>Generado {gen}. {total} peleas, {wins} victorias ({rate}). "
            "Promedio: {turns} turnos del jugador, {secs} s por pelea.</p>{r}{b}{n}<h2>Ultimas peleas</h2><table><tr><th>hora</th><th>ronda</th>"
            "<th>jefe</th><th>clase</th><th>nodo</th><th>resultado</th><th>turnos</th><th>segundos</th><th>vida final</th></tr>{last}</table></html>\n").format(
        gen=esc(generated), total=data["total"], wins=data["wins"], rate=pct(data["wins"], data["total"]), turns=num(data["avgTurns"]),
        secs=num(data["avgSeconds"], 0), r=table("Por ronda", data["rounds"]), b=table("Por jefe", data["bosses"]),
        n=table("Por tipo de nodo", data["nodes"]), last=last)


def dashboard(args):
    d = pathlib.Path(args.dir)
    fights = read_jsonl(d / "fights.jsonl")
    if args.root:
        # Solo lectura: los archivos del plugin que todavia no se cosecharon, sin duplicar los ya conocidos.
        known = {key_of(f, FIGHT_KEY) for f in fights}
        for f in read_jsonl(pathlib.Path(args.root) / "playlog" / "fights.jsonl"):
            if key_of(f, FIGHT_KEY) not in known:
                fights.append(f)
    out = pathlib.Path(args.out)
    out.write_text(dashboard_html(dashboard_data(fights, args.last), datetime.datetime.now().isoformat(timespec="seconds")), encoding="utf-8", newline="\n")
    print("playlog: tablero de {} peleas -> {}".format(len(fights), out))


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    h = sub.add_parser("harvest", help="suma las peleas de un log al historial")
    src = h.add_mutually_exclusive_group(required=True)
    src.add_argument("--root", help="la instalación (lee client/BepInEx/LogOutput.log e install.json)")
    src.add_argument("--log", help="un log suelto (una copia guardada)")
    h.add_argument("--version", help="versión del remix de ese log (por defecto, la de install.json)")
    h.add_argument("--plugin-playlog", help="la carpeta playlog que escribe el plugin (por defecto con --root: <root>/playlog)")
    h.add_argument("--dir", default=os.path.join("private", "playlog"))
    e = sub.add_parser("export", help="todo el historial en un JSON")
    e.add_argument("--dir", default=os.path.join("private", "playlog"))
    e.add_argument("--out", required=True)
    t = sub.add_parser("dashboard", help="un HTML autocontenido con las cuentas de las peleas")
    t.add_argument("--dir", default=os.path.join("private", "playlog"))
    t.add_argument("--root", help="la instalacion: suma <root>/playlog/fights.jsonl (solo lectura)")
    t.add_argument("--out", required=True)
    t.add_argument("--last", type=int, default=20, help="cuantas ultimas peleas listar")
    args = p.parse_args(argv)
    {"harvest": harvest, "export": export, "dashboard": dashboard}[args.cmd](args)


if __name__ == "__main__":
    main()
