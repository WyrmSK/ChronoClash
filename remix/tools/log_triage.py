"""Triage de logs de una instalación de SoloStone: agrupa errores, excepciones y advertencias por firma y escribe un
informe corto en markdown.

Lee (solo lectura; nunca escribe dentro de --root ni toca saves/):
  - <root>/client/BepInEx/LogOutput.log (y LogOutput.log.N): el log del plugin;
  - <root>/client/Logs/Hearthstone_*/Hearthstone.log y los demás *.log de cada sesión del cliente (ExceptionReporter.log
    trae las excepciones que el cliente registró);
  - cualquier otro *.log / *.log.N bajo --root (p. ej. reports/Unity.log), salvo saves/.

Firma: nivel + origen + mensaje normalizado (ids de carta, números, direcciones, GUIDs, hashes y offsets IL reemplazados)
y, para una excepción, su tipo y el primer marco de la pila. Cada grupo guarda la cantidad, la primera y la última vez,
los archivos y una muestra. Orden: cuelgues y crashes primero, después excepción > error > advertencia; dentro de cada
nivel, lo conocido como ruido del cliente offline va al final, en su propia sección.

Runs (remix.8.3, balance y ritmo): el plugin escribe en LogOutput.log una línea por pelea de run y una al terminar la run,
cada una un objeto JSON en una sola línea (plugin/Runs/RunTelemetry.cs):
  - RUN_FIGHT_SUMMARY {"mode","seed","class","round","boss","bossName","asc","result" (win, loss, concede, tie),
    "turns" (turnos propios), "gameTurns" (los de ambos), "hpStart","armorStart","hpEnd","armorEnd","bossHpStart",
    "bossHpEnd","damageTaken" (armadura y vida perdidas en la partida),"healed" (vida curada),"armorGained","hpLow" (la vida
    más baja; estos cuatro desde la 8.19),"deck","relics","affixed","golden" (el mazo al entrar), "anomaly","seconds" (tiempo real)};
  - RUN_SUMMARY {"mode","seed","class","result" (won, lost, abandoned),"rounds" (ronda alcanzada),"bossesDefeated","asc",
    "fights","turns","seconds" (lo que esta sesión registró de la run),"deck","relics"}.
La sección "Runs" del informe muestra cada run con una fila por pelea y estas marcas: "paseo" (ganada recibiendo menos del
10 % de la vida y armadura de arranque), "muro" (perdida o concedida antes del turno 8, o ganada habiendo bajado a 5 de vida
o menos) y "larga" (más de 20 turnos). Una línea anterior a la 8.19, sin daño recibido, se marca por la vida al final.

Posibles bugs (remix 8.11): una sección propia, antes de Runs, con lo que delata un bug aunque no sea un error:
  - cada marca de bug (BUG_MARK, la tecla F10 del plugin: plugin/NativeBugMark.cs) con su bloque entero y las líneas
    del log de antes;
  - el poder de héroe trabado o el vigía de hechizos (HERO_POWER_INPUT_RELEASE, HERO_POWER_WATCHDOG_FAILED,
    STALL_DETECTED, STALL_RECOVERY, STALL_WATCHDOG_FAILED);
  - las líneas RESYNC (el motor y el cliente no coinciden en las estadísticas de una carta), agrupadas por carta;
  - los turnos con input posiblemente trabado: PLAYER_TURN_END con maná y opciones del motor sin usar, y 20 s o más sin
    que el jugador mandara nada antes de terminar el turno;
  - las excepciones (los mismos grupos del resumen);
  - los efectos que nunca corrieron (FX_GAP, con [Diagnostics] FxTelemetry = true);
  - los assets que faltan ("missing from asset bundles") en los Asset.log del cliente: los que haya bajo --root y, con
    --client-logs, los de esa carpeta (la carpeta Logs del cliente).

Uso:
    python remix/tools/log_triage.py --root C:\\Users\\<usuario>\\SoloStoneRemix --out remix-log-triage.md
    python remix/tools/log_triage.py --root ... --out ... --client-logs C:\\Users\\<usuario>\\SoloStoneRemix\\client\\Logs
"""
import argparse
import datetime
import json
import os
import pathlib
import re
import sys
from collections import OrderedDict

SEVERITY = {"crash": 0, "hang": 0, "exception": 1, "error": 2, "warning": 3}
LABEL = {"crash": "CRASH", "hang": "HANG", "exception": "EXCEPTION", "error": "ERROR", "warning": "WARNING"}

# Señales de crash o cuelgue (se buscan en cualquier nivel, también en líneas de info).
CRASH = re.compile(r"\b(crash(ed)?|unhandled exception|stackoverflow|access violation|segmentation fault|fatal error|"
                   r"Isolation guard rejected|exiting before hooks|NullReferenceException in Update)\b", re.I)
# Palabras sueltas, no claves de métricas (idle-timeout=1500, freeze=0.00, idleTimeouts=1 del LOCAL_AI son normales).
HANG = re.compile(r"(?<![\w-])(hang|hung|hangs|stuck|deadlock|timed out|time ?out|not responding|freezes|froze|watchdog)(?![\w=-])"
                  r"|Invalid number of card choices", re.I)
SUSPECT = re.compile(r"no admitted|\bblocked by\b|\brefus|cannot start|run is not ready|unknown (card|affix)|ambiguous|"
                     r"\bfalls? back\b|\bmismatch", re.I)
# Ruido conocido del cliente sin servidores (no son bugs del remix). Se listan aparte.
NOISE = [re.compile(p) for p in (
    r"Attempting to get subkey .* key not received by client yet",
    r"DBF Asset has 0 records",
    r"Caller should check for Battle\.net connection",
    r"No guest heroes were found for adventure",
    r"InitButtonAchievements\(\) - preconDeckID = 0",
    r"PresenceUpdate failed",
    r"Failed to find any Virtual Currency products",
    r"webview\.json is not valid JSON",
    r"Unable to send error report",
    r"UberText LoadCachedData\(\) failed",
    r"Tracert: failed",
    r"Missing Player-prev\.log",
    r"BuildFsmStateMap\(\) - SpellStateType .* is missing a SpellStateAction",
    r"GetPortraitTexture Null asset path",
)]

HS_LINE = re.compile(r"^([DIWEF]) (\d{1,2}:\d{2}:\d{2}(?:\.\d+)?) (.*)$")
BEPINEX_LINE = re.compile(r"^\[(Fatal|Error|Warning|Message|Info|Debug)\s*:\s*([^\]]*?)\s*\] ?(.*)$")
EXC_HEAD = re.compile(r"^(?:[\w.]+\.)?(\w*Exception|\w*Error)(?: \(.*?\))?: ?(.*)$")
FRAME = re.compile(r"^\s*(?:at )?((?:\(wrapper [^)]*\) )?[\w.<>`+\[\],]+?)\s*\(")
SESSION_DIR = re.compile(r"(\d{4})_(\d{2})_(\d{2})_(\d{2})_(\d{2})_(\d{2})")

CARD_ID = re.compile(r"\b(?:[A-Z][A-Z0-9]{1,9}_)+(?:[A-Za-z]+_)?[0-9A-Za-z]*\d[0-9A-Za-z]*\b")

# Las líneas de balance de las runs (plugin/Runs/RunTelemetry.cs): la etiqueta y un objeto JSON en la misma línea.
FIGHT_TAG, RUN_TAG = "RUN_FIGHT_SUMMARY", "RUN_SUMMARY"
RUN_LINE = re.compile(r"^(RUN_FIGHT_SUMMARY|RUN_SUMMARY) (\{.*?)\s*$")
# Las marcas de una pelea: ganada con más de esta parte de la vida, perdida antes de este turno, ganada con esta vida o
# menos, más turnos que estos.
EASY_HP_SHARE, WALL_TURN, CLOSE_HP, LONG_TURNS = 0.9, 8, 5, 20
FIGHT_RESULT = {"win": "victoria", "loss": "derrota", "concede": "concedida", "tie": "empate"}
RUN_RESULT = {"won": "ganada", "lost": "perdida", "abandoned": "abandonada", "active": "en curso"}

# Posibles bugs (plugin/BugMarkRules.cs escribe estas líneas).
BUG_HEAD = re.compile(r"^BUG_MARK #(\d+)(?: (.*))?$")
BUG_END = re.compile(r"^BUG_MARK end #(\d+)")
TURN_END = re.compile(r"^PLAYER_TURN_END match=(\S+) turn=(\d+) mana=(\d+)/(\d+) options=(\d+) idle=([\d.]+)s turnTime=([\d.]+)s")
RESYNC = re.compile(r"^MATCH_EVENT m=(\S+) t=(\d+) .*?\bRESYNC target=([^#\s]+)#(\d+)\((.*?)\) tracked=(\S+) engine=(\S+)")
FX_GAP = re.compile(r"^FX_GAP match=(\S+) stage=(\S+) card=(\S+) prefab=(.*?) why=(.*?)(?: stack=(.*))?$")
WATCHDOG = ("HERO_POWER_INPUT_RELEASE", "HERO_POWER_WATCHDOG_FAILED", "STALL_DETECTED", "STALL_RECOVERY", "STALL_WATCHDOG_FAILED")
MISSING_ASSET = re.compile(r"missing from asset bundles", re.I)
# Un turno con maná y opciones sin usar y esta espera sin input antes de terminarlo: input posiblemente trabado.
STUCK_SECONDS = 20.0
# Las líneas del log que se muestran antes de una marca de bug.
CONTEXT_LINES = 12


def normalize(text):
    t = text.strip()
    t = re.sub(r"\[0x[0-9a-fA-F]+\]", "[IL]", t)
    t = re.sub(r"<[0-9a-f]{16,}>", "<asm>", t)
    t = re.sub(r"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", "<guid>", t)
    t = re.sub(r"\b0x[0-9a-fA-F]+\b", "<addr>", t)
    t = re.sub(r"\b[0-9a-fA-F]{24,}\b", "<hash>", t)
    t = re.sub(r"[A-Za-z]:\\[^\s'\"|]*", "<path>", t)
    t = CARD_ID.sub("<card>", t)
    t = re.sub(r"\b\d+(?:[.,]\d+)?\b", "<n>", t)
    t = re.sub(r"\s+", " ", t)
    return t[:300]


def is_noise(text):
    return any(p.search(text) for p in NOISE)


class Group:
    def __init__(self, kind, source, signature):
        self.kind, self.source, self.signature = kind, source, signature
        self.first = self.last = None
        self.files = OrderedDict()
        self.sample = None
        self.noise = False
        # Para contar una vez una línea que el cliente escribe en dos archivos (Hearthstone.log y Adventures.log, o
        # LogOutput.log y Unity.log): por hora, el máximo entre archivos; sin hora propia, el máximo por archivo.
        self.timed = {}
        self.untimed = {}

    @property
    def count(self):
        return (sum(max(per.values()) for per in self.timed.values())
                + (max(self.untimed.values()) if self.untimed else 0))

    def add(self, when, where, sample, timed=True):
        if timed and when is not None:
            per = self.timed.setdefault(when, {})
            per[where] = per.get(where, 0) + 1
        else:
            self.untimed[where] = self.untimed.get(where, 0) + 1
        if when is not None:
            if self.first is None or when < self.first:
                self.first = when
            if self.last is None or when > self.last:
                self.last = when
        self.files[where] = self.files.get(where, 0) + 1
        if self.sample is None:
            self.sample = sample


class Entry:
    """Una entrada de log: cabecera más líneas de continuación (pila de una excepción)."""

    def __init__(self, level, source, when, first, lineno):
        self.level, self.source, self.when, self.lines, self.lineno = level, source, when, [first], lineno


def session_date(path):
    for part in reversed(path.parts):
        m = SESSION_DIR.search(part)
        if m:
            y, mo, d = (int(x) for x in m.groups()[:3])
            return datetime.date(y, mo, d)
    try:
        return datetime.date.fromtimestamp(path.stat().st_mtime)
    except OSError:
        return None


def parse_time(date, text):
    if date is None:
        return None
    try:
        h, m, s = text.split(":")
        sec = float(s)
        return datetime.datetime(date.year, date.month, date.day, int(h), int(m), int(sec), int((sec % 1) * 1e6))
    except ValueError:
        return None


def read_lines(path):
    # Lectura compartida: el juego puede tener el archivo abierto. Nunca se escribe.
    with open(path, "r", encoding="utf-8", errors="replace", newline=None) as f:
        return f.read().splitlines()


def entries_hs(lines, date):
    """Formato del cliente (Hearthstone.log, ExceptionReporter.log, ...): 'L HH:MM:SS.fffffff mensaje'."""
    out, cur = [], None
    for i, line in enumerate(lines, 1):
        m = HS_LINE.match(line)
        if m:
            lvl = {"E": "error", "W": "warning", "F": "error"}.get(m.group(1), "info")
            cur = Entry(lvl, "client", parse_time(date, m.group(2)), m.group(3), i)
            out.append(cur)
        elif cur is not None and line.strip():
            cur.lines.append(line)
    return out


def entries_bepinex(lines, mtime):
    """Formato de BepInEx (LogOutput.log): '[Nivel : Origen] mensaje'. Sin hora: se usa la del archivo."""
    out, cur = [], None
    for i, line in enumerate(lines, 1):
        m = BEPINEX_LINE.match(line)
        if m:
            lvl = {"Fatal": "crash", "Error": "error", "Warning": "warning"}.get(m.group(1), "info")
            cur = Entry(lvl, m.group(2) or "BepInEx", mtime, m.group(3), i)
            out.append(cur)
        elif cur is not None and line.strip():
            cur.lines.append(line)
    return out


def entries_unity(lines, mtime):
    """Un log de Unity sin cabeceras (reports/Unity.log): una excepción y su pila, o una línea con BepInEx."""
    out, cur = [], None
    for i, line in enumerate(lines, 1):
        m = BEPINEX_LINE.match(line)
        if m:
            lvl = {"Fatal": "crash", "Error": "error", "Warning": "warning"}.get(m.group(1), "info")
            cur = Entry(lvl, m.group(2) or "BepInEx", mtime, m.group(3), i)
            out.append(cur)
        elif EXC_HEAD.match(line.strip()) and "Exception" in line:
            cur = Entry("exception", "unity", mtime, line.strip(), i)
            out.append(cur)
        elif cur is not None and line.startswith((" ", "\t")) or (cur is not None and FRAME.match(line) and "(" in line):
            cur.lines.append(line)
        else:
            cur = Entry("info", "unity", mtime, line, i) if line.strip() else None
            if cur:
                out.append(cur)
    return out


def classify(entry):
    """El tipo de la entrada (crash, hang, exception, error, warning) o None si no interesa."""
    head = entry.lines[0]
    body = "\n".join(entry.lines)
    if entry.level == "crash" or CRASH.search(head):
        return "crash"
    if HANG.search(head):
        return "hang"
    if "Exception" in head and (EXC_HEAD.search(head) or len(entry.lines) > 1):
        return "exception"
    if entry.level == "error" and "Exception" in body and len(entry.lines) > 1:
        return "exception"
    if entry.level in ("error", "warning"):
        return entry.level
    # Líneas de info del plugin que delatan un problema de la run (un modo oculto, algo bloqueado o rechazado).
    if entry.source == "SoloStone" and SUSPECT.search(head):
        return "warning"
    return None


def frame_of(line):
    """El método de un marco de pila, igual en los tres formatos: '  at X.Y (args) [0x..] in <..>:0' (ExceptionReporter),
    'X.Y (args) (at <..>:0)' (Hearthstone.log) y '(wrapper dynamic-method) X.DMD<X::Y>(...)' (un método parcheado)."""
    s = line.strip()
    if not s or s.startswith(("At:", "Loading", "Instantiating", "UnityEngine.Debug", "Blizzard.", "UnityEngine.DebugLogHandler")):
        return None
    if s.startswith("at "):
        s = s[3:]
    s = re.sub(r"^\(wrapper [^)]*\)\s*", "", s)
    dmd = re.match(r"[\w.+<>`]*DMD<([\w.+`]+)::([\w.+`<>]+)>", s)
    if dmd:
        return dmd.group(1) + "." + dmd.group(2)
    m = re.match(r"([\w.+<>`\[\],|]+?)\s*\(", s)
    return m.group(1) if m else None


def signature(kind, entry):
    # El cliente escribe la misma línea en Hearthstone.log con "[Categoría] " y en <Categoría>.log sin ella.
    head = re.sub(r"^\[[A-Za-z]+\] ", "", entry.lines[0])
    if kind == "exception":
        m = re.search(r"(\w*Exception)(?: \(.*?\))?:? ?(.*)", head)
        etype, msg = (m.group(1), m.group(2)) if m else ("Exception", head)
        frame = next((f for f in (frame_of(line) for line in entry.lines[1:]) if f), "?")
        return "{}: {} @ {}".format(etype, normalize(msg.rstrip(":. ")), frame)
    return normalize(head)


def exception_blocks(lines, date):
    """ExceptionReporter.log: 'Record an exception ...' seguido de 'Tipo: mensaje', 'At:' y la pila."""
    out = []
    i = 0
    while i < len(lines):
        m = HS_LINE.match(lines[i])
        if m and "Record an exception" in m.group(3) and i + 1 < len(lines):
            e = Entry("exception", "client", parse_time(date, m.group(2)), lines[i + 1].strip(), i + 2)
            j = i + 2
            while j < len(lines) and not HS_LINE.match(lines[j]):
                if lines[j].strip() and lines[j].strip() != "At:":
                    e.lines.append(lines[j])
                j += 1
            out.append(e)
            i = j
            continue
        i += 1
    return out


class Runs:
    """Las runs que el log registra (RUN_FIGHT_SUMMARY, RUN_SUMMARY), por modo y semilla, en el orden en que aparecen."""

    def __init__(self):
        self.runs = OrderedDict()
        self.seen = set()
        self.bad = []

    def add(self, tag, payload, where):
        # La misma línea copiada en otro log (o en una rotación) cuenta una vez.
        if (tag, payload) in self.seen:
            return
        self.seen.add((tag, payload))
        try:
            data = json.loads(payload)
        except ValueError:
            data = None
        if not isinstance(data, dict):
            self.bad.append(where)
            return
        key = (str(data.get("mode") or "?"), str(data.get("seed") if data.get("seed") is not None else "?"))
        run = self.runs.setdefault(key, {"fights": [], "summary": None})
        if tag == FIGHT_TAG:
            run["fights"].append(data)
        else:
            run["summary"] = data

    def scan(self, entries, rel):
        """Toma las líneas de run de las entradas y devuelve las demás."""
        rest = []
        for e in entries:
            m = RUN_LINE.match(e.lines[0].strip())
            if m:
                self.add(m.group(1), m.group(2), "{}:{}".format(rel, e.lineno))
            else:
                rest.append(e)
        return rest


def number(value, default=0):
    return value if isinstance(value, (int, float)) and not isinstance(value, bool) else default


def has_damage(fight):
    """Si la línea trae el daño recibido (el plugin lo escribe desde la 8.19); antes, solo la vida al final."""
    return isinstance(fight.get("damageTaken"), (int, float)) and not isinstance(fight.get("damageTaken"), bool)


def fight_flags(fight):
    """Las marcas de una pelea: paseo (demasiado fácil), muro (demasiado difícil o justa) y larga.

    Desde la 8.19 se miran el daño recibido y la vida más baja, no la vida al final: el jugador se cura, así que terminar con
    mucha vida no dice que la pelea fue fácil. Una línea vieja (sin "damageTaken") se marca como antes, por la vida al final."""
    flags = []
    result, turns = fight.get("result"), number(fight.get("turns"))
    hp_start, hp_end = number(fight.get("hpStart")), number(fight.get("hpEnd"))
    if has_damage(fight):
        pool = hp_start + number(fight.get("armorStart"))
        easy = result == "win" and pool > 0 and number(fight.get("damageTaken")) < (1 - EASY_HP_SHARE) * pool
        close = result == "win" and number(fight.get("hpLow"), hp_end) <= CLOSE_HP
    else:
        easy = result == "win" and hp_start > 0 and hp_end > EASY_HP_SHARE * hp_start
        close = result == "win" and hp_end <= CLOSE_HP
    if easy:
        flags.append("paseo")
    if (result in ("loss", "concede") and turns < WALL_TURN) or close:
        flags.append("muro")
    if turns > LONG_TURNS:
        flags.append("larga")
    return flags


def cell(value):
    return str(value).replace("|", "\\|") if value is not None else "-"


def minutes(seconds):
    return "{:.1f} min".format(number(seconds) / 60.0)


def runs_section(runs):
    out = ["## Runs", ""]
    if not runs.runs:
        out.append("Sin líneas {} ni {} en los logs del plugin.".format(FIGHT_TAG, RUN_TAG))
        if runs.bad:
            out.append("")
            out.append("Líneas de run ilegibles: " + ", ".join("`{}`".format(w) for w in runs.bad[:10]))
        out.append("")
        return out
    out.append("Marcas: **paseo** = ganada recibiendo menos del {:.0f} % de la vida y armadura de arranque; **muro** = perdida o "
               "concedida antes del turno {}, o ganada habiendo bajado a {} de vida o menos; **larga** = más de {} turnos. Turnos: los "
               "del jugador. La vida al final no mide la pelea (el jugador se cura): cuentan el daño recibido (armadura y vida "
               "perdidas), lo curado y la vida más baja. Las peleas de antes de la 8.19 no traen esos datos y se marcan por la vida "
               "al final.".format((1 - EASY_HP_SHARE) * 100, WALL_TURN, CLOSE_HP, LONG_TURNS))
    out.append("")
    for (mode, seed), run in runs.runs.items():
        fights, summary = run["fights"], run["summary"]
        first = summary or (fights[0] if fights else {})
        asc = first.get("asc")
        out.append("### Run {} (semilla {}): {}{}".format(mode, seed, first.get("class") or "?",
                                                         ", Ascensión {}".format(asc) if asc else ""))
        out.append("")
        if fights:
            out.append("| Ronda | Jefe | Resultado | Turnos | Vida inicio→fin | Daño recibido | Curado | Armadura ganada | Vida mínima "
                       "| Vida del jefe | Mazo | Reliquias | Marcas |")
            out.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
            for f in fights:
                boss = f.get("bossName") or f.get("boss")
                if f.get("bossName") and f.get("boss"):
                    boss = "{} (`{}`)".format(f.get("bossName"), f.get("boss"))
                hp = "{}{}→{}{}".format(number(f.get("hpStart")), "+{}".format(f.get("armorStart")) if number(f.get("armorStart")) else "",
                                        number(f.get("hpEnd")), "+{}".format(f.get("armorEnd")) if number(f.get("armorEnd")) else "")
                boss_hp = "{}/{}".format(number(f.get("bossHpEnd")), number(f.get("bossHpStart")))
                result = FIGHT_RESULT.get(f.get("result"), f.get("result"))
                if f.get("anomaly"):
                    result = "{} (anomalía `{}`)".format(result, f.get("anomaly"))
                taken = [cell(f.get(k)) if has_damage(f) else "-" for k in ("damageTaken", "healed", "armorGained", "hpLow")]
                out.append("| {} | {} | {} | {} | {} | {} | {} | {} | {} | {} | {} | {} | {} |".format(
                    cell(f.get("round")), cell(boss), cell(result), cell(f.get("turns")), hp, taken[0], taken[1], taken[2], taken[3],
                    boss_hp, cell(f.get("deck")), cell(f.get("relics")), ", ".join(fight_flags(f)) or "-"))
            out.append("")
            counts = OrderedDict()
            for f in fights:
                for flag in fight_flags(f):
                    counts[flag] = counts.get(flag, 0) + 1
            out.append("- En el log: {} pelea(s), {} turnos, {}; marcas: {}.".format(
                len(fights), sum(number(f.get("turns")) for f in fights), minutes(sum(number(f.get("seconds")) for f in fights)),
                ", ".join("{} x{}".format(k, v) for k, v in counts.items()) or "ninguna"))
        if summary:
            out.append("- Resumen de la run: {} en la ronda {} ({} jefe(s) vencido(s)), {} turnos y {} en {} pelea(s) de la "
                       "sesión, mazo final {}, reliquias {}, Ascensión {}.".format(
                           RUN_RESULT.get(summary.get("result"), summary.get("result")), cell(summary.get("rounds")),
                           cell(summary.get("bossesDefeated")), number(summary.get("turns")), minutes(summary.get("seconds")),
                           number(summary.get("fights")), cell(summary.get("deck")), cell(summary.get("relics")),
                           number(summary.get("asc"))))
        else:
            out.append("- Sin {}: la run sigue en curso, o el log se cortó antes de que terminara.".format(RUN_TAG))
        out.append("")
    if runs.bad:
        out.append("Líneas de run ilegibles: " + ", ".join("`{}`".format(w) for w in runs.bad[:10]))
        out.append("")
    return out


class Bugs:
    """Lo que delata un bug en el log del plugin y en los Asset.log del cliente (la sección "Posibles bugs")."""

    def __init__(self):
        self.marks = []        # (archivo:línea, número, resumen, líneas del bloque, contexto)
        self.watchdog = []     # (archivo:línea, línea)
        self.resync = OrderedDict()  # carta -> {"name", "count", "samples"}
        self.turns = []        # dict de cada PLAYER_TURN_END con input posiblemente trabado
        self.turn_ends = 0
        self.fx = OrderedDict()  # (etapa, carta, prefab, motivo) -> veces
        self.assets = OrderedDict()  # mensaje -> {"count", "where"}
        self.asset_files = []

    @staticmethod
    def message(line):
        m = BEPINEX_LINE.match(line)
        return m.group(3) if m else line

    def scan_plugin(self, lines, rel):
        i = 0
        while i < len(lines):
            text = self.message(lines[i]).strip()
            head = BUG_HEAD.match(text)
            if head:
                block = [text]
                j = i + 1
                while j < len(lines) and j - i < 80:
                    nxt = lines[j]
                    if BUG_END.match(nxt.strip()):
                        j += 1
                        break
                    if BEPINEX_LINE.match(nxt):
                        break
                    block.append(nxt.rstrip())
                    j += 1
                context = [line.rstrip() for line in lines[max(0, i - CONTEXT_LINES):i]]
                self.marks.append(("{}:{}".format(rel, i + 1), int(head.group(1)), head.group(2) or "", block, context))
                i = j
                continue
            if text.startswith(WATCHDOG):
                self.watchdog.append(("{}:{}".format(rel, i + 1), text))
            m = RESYNC.match(text)
            if m:
                card = m.group(3)
                entry = self.resync.setdefault(card, {"name": m.group(5), "count": 0, "samples": []})
                entry["count"] += 1
                if len(entry["samples"]) < 3:
                    entry["samples"].append("{} turno {}: registrado {}, motor {}".format(m.group(1), m.group(2), m.group(6), m.group(7)))
            m = TURN_END.match(text)
            if m:
                self.turn_ends += 1
                turn = {"match": m.group(1), "turn": int(m.group(2)), "mana": int(m.group(3)), "max": int(m.group(4)),
                        "options": int(m.group(5)), "idle": float(m.group(6)), "time": float(m.group(7)),
                        "where": "{}:{}".format(rel, i + 1)}
                if stuck_turn(turn):
                    self.turns.append(turn)
            m = FX_GAP.match(text)
            if m:
                key = (m.group(2), m.group(3), m.group(4), m.group(5))
                self.fx[key] = self.fx.get(key, 0) + 1
            i += 1

    def scan_assets(self, path, label):
        try:
            lines = read_lines(path)
        except OSError as e:
            self.asset_files.append((label, "no se pudo leer: " + str(e)))
            return
        self.asset_files.append((label, "{} líneas".format(len(lines))))
        for n, line in enumerate(lines, 1):
            if not MISSING_ASSET.search(line):
                continue
            m = HS_LINE.match(line)
            text = re.sub(r"^\[[A-Za-z]+\] ", "", (m.group(3) if m else line).strip())
            entry = self.assets.setdefault(text, {"count": 0, "where": "{}:{}".format(label, n)})
            entry["count"] += 1


def stuck_turn(turn):
    """Maná y opciones del motor sin usar, y STUCK_SECONDS o más sin input antes de End Turn."""
    return turn["mana"] > 0 and turn["options"] > 0 and turn["idle"] >= STUCK_SECONDS


def asset_logs(folder):
    """Los Asset.log (y Asset.log.N) bajo una carpeta, sin entrar en saves/."""
    found = []
    for dirpath, dirnames, filenames in os.walk(folder):
        dirnames[:] = [d for d in dirnames if d.lower() != "saves"]
        for name in filenames:
            if re.match(r"asset\.log(\.\d+)?$", name, re.I):
                found.append(pathlib.Path(dirpath) / name)
    return sorted(found)


def bugs_section(bugs, groups):
    out = ["## Posibles bugs", ""]
    out.append("### Marcas de bug (F10)")
    out.append("")
    if not bugs.marks:
        out.append("Ninguna marca BUG_MARK en el log del plugin.")
        out.append("")
    for where, number, summary, block, context in bugs.marks:
        out.append("#### Marca #{}: {} (`{}`)".format(number, summary or "-", where))
        out.append("")
        if context:
            out.append("Antes de la marca:")
            out.append("")
            out.append("```text")
            out.extend(context)
            out.append("```")
            out.append("")
        out.append("```text")
        out.extend(block)
        out.append("```")
        out.append("")
    out.append("### Poder de héroe trabado y vigía de hechizos")
    out.append("")
    if bugs.watchdog:
        for where, text in bugs.watchdog:
            out.append("- `{}`: `{}`".format(where, text[:300].replace("`", "'")))
    else:
        out.append("Ninguna línea {}.".format(", ".join(WATCHDOG)))
    out.append("")
    out.append("### RESYNC (motor y cliente no coinciden), por carta")
    out.append("")
    if bugs.resync:
        out.append("| Carta | Nombre | Veces | Ejemplos |")
        out.append("|---|---|---|---|")
        for card, entry in sorted(bugs.resync.items(), key=lambda kv: -kv[1]["count"]):
            out.append("| `{}` | {} | {} | {} |".format(card, cell(entry["name"]), entry["count"], cell("; ".join(entry["samples"]))))
    else:
        out.append("Ninguna línea RESYNC.")
    out.append("")
    out.append("### Turnos con input posiblemente trabado")
    out.append("")
    if bugs.turns:
        out.append("Maná y opciones del motor sin usar, y {:.0f} s o más sin input antes de terminar el turno.".format(STUCK_SECONDS))
        out.append("")
        out.append("| Partida | Turno | Maná | Opciones | Sin input | Duración del turno | Dónde |")
        out.append("|---|---|---|---|---|---|---|")
        for t in bugs.turns:
            out.append("| {} | {} | {}/{} | {} | {:.1f} s | {:.1f} s | `{}` |".format(
                t["match"], t["turn"], t["mana"], t["max"], t["options"], t["idle"], t["time"], t["where"]))
    elif bugs.turn_ends:
        out.append("Ninguno en {} fin(es) de turno (PLAYER_TURN_END).".format(bugs.turn_ends))
    else:
        out.append("Sin líneas PLAYER_TURN_END (el plugin las escribe desde la 8.11).")
    out.append("")
    out.append("### Excepciones")
    out.append("")
    exceptions = sorted((g for g in groups.values() if g.kind in ("exception", "crash") and not g.noise),
                        key=lambda g: (SEVERITY[g.kind], -g.count))
    if exceptions:
        for g in exceptions:
            out.append("- {} x{}: `{}` (primera en `{}`)".format(LABEL[g.kind], g.count, g.signature[:200].replace("`", "'"),
                                                              getattr(g, "where_first", "?")))
    else:
        out.append("Ninguna excepción fuera del ruido conocido.")
    out.append("")
    out.append("### Efectos que nunca corrieron (FX_GAP)")
    out.append("")
    if bugs.fx:
        out.append("| Etapa | Carta | Prefab | Motivo | Veces |")
        out.append("|---|---|---|---|---|")
        for (stage, card, prefab, why), count in bugs.fx.items():
            out.append("| {} | `{}` | {} | {} | {} |".format(cell(stage), card, cell(prefab), cell(why), count))
    else:
        out.append("Ninguna línea FX_GAP (se escriben con `[Diagnostics] FxTelemetry = true`).")
    out.append("")
    out.append("### Assets que faltan (Asset.log del cliente)")
    out.append("")
    if bugs.assets:
        for text, entry in bugs.assets.items():
            out.append("- x{}: `{}` (`{}`)".format(entry["count"], text[:250].replace("`", "'"), entry["where"]))
    elif bugs.asset_files:
        out.append("Ningún \"missing from asset bundles\" en {} Asset.log.".format(len(bugs.asset_files)))
    else:
        out.append("No se leyó ningún Asset.log (pasá --client-logs con la carpeta Logs del cliente).")
    out.append("")
    return out


def find_logs(root):
    files = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d.lower() != "saves"]
        for name in filenames:
            if re.search(r"\.log(\.\d+)?$", name, re.I):
                files.append(pathlib.Path(dirpath) / name)
    return sorted(files)


def collect(root, runs=None, bugs=None, client_logs=None):
    """Los grupos de problemas y los archivos leídos. runs (un Runs): recibe las líneas de run del log del plugin. bugs
    (un Bugs): recibe lo de "Posibles bugs" del log del plugin y de los Asset.log (los de --root y los de client_logs)."""
    groups, scanned = OrderedDict(), []
    runs = runs if runs is not None else Runs()
    bugs = bugs if bugs is not None else Bugs()
    seen_assets = set()
    for path in find_logs(root):
        try:
            lines = read_lines(path)
            mtime = datetime.datetime.fromtimestamp(path.stat().st_mtime)
        except OSError as e:
            scanned.append((path, "no se pudo leer: " + str(e)))
            continue
        rel = str(path.relative_to(root))
        name = path.name.lower()
        # BepInEx y Unity.log no tienen hora por línea: first/last es la hora del archivo y se cuentan aparte.
        timed = not (name.startswith("logoutput.log") or name == "unity.log")
        if re.match(r"asset\.log(\.\d+)?$", name):
            seen_assets.add(path.resolve())
            bugs.scan_assets(path, rel)
        if name.startswith("logoutput.log"):
            bugs.scan_plugin(lines, rel)
            # Las líneas de balance de las runs van a su sección, no a los grupos de problemas; una marca de bug, a la suya.
            entries = [e for e in runs.scan(entries_bepinex(lines, mtime), rel) if not BUG_HEAD.match(e.lines[0].strip())]
        elif name == "unity.log":
            entries = entries_unity(lines, mtime)
        elif name == "exceptionreporter.log":
            date = session_date(path)
            entries = [e for e in entries_hs(lines, date) if "Record an exception" not in e.lines[0]]
            entries = [Entry(e.level, e.source, e.when, e.lines[0], e.lineno) for e in entries]  # sin el volcado de assets
            entries += exception_blocks(lines, date)
        else:
            entries = entries_hs(lines, session_date(path))
            if not entries:
                entries, timed = entries_unity(lines, mtime), False
        scanned.append((path, "{} líneas".format(len(lines))))
        for e in entries:
            kind = classify(e)
            if kind is None:
                continue
            sig = signature(kind, e)
            key = (kind, e.source if kind != "exception" else "", sig)
            g = groups.get(key)
            if g is None:
                g = groups[key] = Group(kind, e.source, sig)
                g.noise = is_noise(e.lines[0])
            if g.sample is None:
                g.where_first = "{}:{}".format(rel, e.lineno)
            g.add(e.when, rel, "\n".join(e.lines[:8]), timed)
    if client_logs is not None:
        for path in asset_logs(client_logs):
            if path.resolve() not in seen_assets:
                bugs.scan_assets(path, str(path))
                scanned.append((path, "Asset.log de --client-logs"))
    return groups, scanned


def fmt_time(t):
    return t.strftime("%Y-%m-%d %H:%M:%S") if t else "?"


def report(groups, scanned, root, runs=None, bugs=None):
    ordered = sorted(groups.values(), key=lambda g: (g.noise, SEVERITY[g.kind], -g.count, g.signature))
    real = [g for g in ordered if not g.noise]
    noise = [g for g in ordered if g.noise]
    out = ["# Triage de logs de SoloStone", "",
           "Raíz: `{}`. Generado: {}. Solo lectura.".format(root, datetime.datetime.now().strftime("%Y-%m-%d %H:%M")), ""]
    counts = OrderedDict((LABEL[k], 0) for k in ("crash", "hang", "exception", "error", "warning"))
    for g in real:
        counts[LABEL[g.kind]] += g.count
    out.append("Grupos: {} ({} de ruido conocido del cliente offline). Ocurrencias fuera del ruido: {}.".format(
        len(ordered), len(noise), ", ".join("{} {}".format(k, v) for k, v in counts.items())))
    out.append("")
    out.append("## Resumen")
    out.append("")
    out.append("| # | Tipo | Veces | Primera | Última | Firma |")
    out.append("|---|---|---|---|---|---|")
    for i, g in enumerate(real, 1):
        out.append("| {} | {} | {} | {} | {} | `{}` |".format(i, LABEL[g.kind], g.count, fmt_time(g.first), fmt_time(g.last),
                                                         g.signature.replace("|", "\\|")[:160]))
    out.append("")
    out.extend(bugs_section(bugs if bugs is not None else Bugs(), groups))
    out.extend(runs_section(runs if runs is not None else Runs()))
    out.append("## Detalle")
    for i, g in enumerate(real, 1):
        out.append("")
        out.append("### {}. {} x{}: {}".format(i, LABEL[g.kind], g.count, g.signature[:120]))
        out.append("")
        out.append("- Origen: {}; primera: {}; última: {}".format(g.source or "client", fmt_time(g.first), fmt_time(g.last)))
        out.append("- Archivos: " + ", ".join("`{}` ({})".format(f, n) for f, n in g.files.items()))
        out.append("- Primera muestra en `{}`:".format(g.where_first))
        out.append("")
        out.append("```text")
        out.append(g.sample.rstrip()[:1500])
        out.append("```")
    if noise:
        out.append("")
        out.append("## Ruido conocido del cliente offline")
        out.append("")
        out.append("| Tipo | Veces | Primera | Última | Firma |")
        out.append("|---|---|---|---|---|")
        for g in noise:
            out.append("| {} | {} | {} | {} | `{}` |".format(LABEL[g.kind], g.count, fmt_time(g.first), fmt_time(g.last),
                                                         g.signature.replace("|", "\\|")[:160]))
    out.append("")
    out.append("## Archivos leídos")
    out.append("")
    for path, note in scanned:
        out.append("- `{}`: {}".format(path, note))
    out.append("")
    return "\n".join(out)


def inside(path, root):
    try:
        path.resolve().relative_to(root.resolve())
        return True
    except ValueError:
        return False


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", required=True, help="carpeta de la instalación (p. ej. C:\\Users\\<usuario>\\SoloStoneRemix)")
    parser.add_argument("--out", default="log-triage.md", help="informe markdown a escribir (fuera de --root)")
    parser.add_argument("--client-logs", help="la carpeta Logs del cliente (client\\Logs): sus Asset.log van a Posibles bugs")
    args = parser.parse_args()
    root = pathlib.Path(args.root)
    if not root.is_dir():
        sys.exit("--root no es una carpeta: " + str(root))
    client_logs = pathlib.Path(args.client_logs) if args.client_logs else None
    if client_logs is not None and not client_logs.is_dir():
        sys.exit("--client-logs no es una carpeta: " + str(client_logs))
    out = pathlib.Path(args.out)
    if inside(out, root):
        sys.exit("--out no puede estar dentro de --root: el triage nunca escribe en la instalación")
    if client_logs is not None and inside(out, client_logs):
        sys.exit("--out no puede estar dentro de --client-logs: el triage nunca escribe en los logs del cliente")
    runs, bugs = Runs(), Bugs()
    groups, scanned = collect(root, runs, bugs, client_logs)
    text = report(groups, scanned, root, runs, bugs)
    out.parent.mkdir(parents=True, exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    real = [g for g in groups.values() if not g.noise]
    print("{} grupos ({} fuera del ruido) en {} archivos -> {}".format(len(groups), len(real), len(scanned), out))
    for g in sorted(real, key=lambda g: (SEVERITY[g.kind], -g.count))[:10]:
        print("  {:9} x{:<4} {}".format(LABEL[g.kind], g.count, g.signature[:110]))
    print("posibles bugs: {} marca(s), {} RESYNC en {} carta(s), {} turno(s) con input posiblemente trabado, {} línea(s) del vigía, "
          "{} efecto(s) sin correr, {} asset(s) faltante(s)".format(
              len(bugs.marks), sum(e["count"] for e in bugs.resync.values()), len(bugs.resync), len(bugs.turns), len(bugs.watchdog),
              len(bugs.fx), len(bugs.assets)))
    fights = sum(len(run["fights"]) for run in runs.runs.values())
    print("runs: {} ({} pelea(s), {} terminada(s)){}".format(
        len(runs.runs), fights, sum(1 for run in runs.runs.values() if run["summary"]),
        "; {} línea(s) de run ilegibles".format(len(runs.bad)) if runs.bad else ""))


if __name__ == "__main__":
    main()
