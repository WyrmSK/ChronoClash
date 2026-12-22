"""Actualiza EN EL LUGAR la instalación de prueba del remix con una compilación nueva, sin reinstalar.

Sin avisos de Windows (no toca el firewall) y sin volver a copiar los 12 GB del cliente. Hace lo mismo que el
launcher espera encontrar después de un setup:
  1. reemplaza <root>\\app con la app nueva (conserva el marcador .solostone-app),
  2. copia al cliente (<root>\\client) los archivos del payload que cambiaron (en la práctica, el plugin y el motor),
  3. pone en install.json el payload nuevo y la versión nueva,
  4. verifica que cada archivo del payload en el cliente tenga el hash que piden install.json y app\\payload.json;
  5. (remix 8.11) deja [Diagnostics] FxTelemetry = true en client\\BepInEx\\config\\solostone.plugin.cfg, así el plugin
     escribe FX_GAP (un efecto que nunca corrió) para remix/tools/log_triage.py; --no-fx-telemetry lo deja como está.

Solo trabaja sobre una instalación de prueba del remix (releaseVersion 0.5.0-remix.*) o la ChronoClash de esta PC (0.1.x, para
ponerle una beta antes de publicarla; la versión publicada la reemplaza después desde el launcher) y se niega a tocar la
instalación normal de %LOCALAPPDATA%\\SoloStone. El juego tiene que estar cerrado.

Uso:
    python remix/tools/update_test_install.py [--root %USERPROFILE%\\SoloStoneRemix] [--build ..\\SoloStone-Remix-build]
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DEFAULT_ROOT = os.path.join(os.path.expanduser("~"), "SoloStoneRemix")
DEFAULT_BUILD = os.path.join(os.path.dirname(REPO), "SoloStone-Remix-build")
APP_MARKER = ".solostone-app"
PLUGIN_CFG = os.path.join("BepInEx", "config", "solostone.plugin.cfg")


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest().upper()


def fail(message):
    sys.exit("NO SE ACTUALIZÓ: " + message)


def game_running():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Hearthstone.exe", "/NH"], capture_output=True, text=True, errors="replace").stdout or ""
    return "Hearthstone.exe" in out


def read_json(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def with_setting(text, section, key, value):
    """El texto de un .cfg de BepInEx con `key = value` en [section]: cambia la clave si está, la agrega al final de la
    sección si no, y agrega la sección al final si falta. Conserva el resto y el fin de línea del archivo."""
    newline = "\r\n" if "\r\n" in text else "\n"
    lines = text.splitlines()
    header = "[" + section + "]"
    start = next((i for i, line in enumerate(lines) if line.strip() == header), None)
    if start is None:
        if lines and lines[-1].strip():
            lines.append("")
        lines += [header, "", key + " = " + value]
        return newline.join(lines) + newline
    end = next((i for i in range(start + 1, len(lines)) if lines[i].strip().startswith("[")), len(lines))
    for i in range(start + 1, end):
        if lines[i].split("=", 1)[0].strip() == key and not lines[i].lstrip().startswith("#"):
            lines[i] = key + " = " + value
            return newline.join(lines) + newline
    at = end
    while at > start + 1 and not lines[at - 1].strip():
        at -= 1
    lines.insert(at, key + " = " + value)
    return newline.join(lines) + newline


def enable_fx_telemetry(client):
    """[Diagnostics] FxTelemetry = true en el cfg del plugin (lo crea si falta). Devuelve lo que hizo."""
    path = os.path.join(client, PLUGIN_CFG)
    text = ""
    if os.path.isfile(path):
        with open(path, encoding="utf-8-sig", newline="") as f:
            text = f.read()
    new = with_setting(text, "Diagnostics", "FxTelemetry", "true")
    if new == text:
        return "ya estaba"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".remix-tmp"
    with open(tmp, "w", encoding="utf-8", newline="") as f:
        f.write(new)
    os.replace(tmp, path)
    return "activada"


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", default=DEFAULT_ROOT)
    parser.add_argument("--build", default=DEFAULT_BUILD, help="carpeta de salida de installer/build.ps1 (tiene app\\)")
    parser.add_argument("--no-fx-telemetry", action="store_true", help="no tocar [Diagnostics] FxTelemetry en el cfg del plugin")
    args = parser.parse_args()
    root = os.path.abspath(args.root)
    new_app = os.path.join(os.path.abspath(args.build), "app")

    normal = os.path.join(os.environ.get("LOCALAPPDATA", ""), "SoloStone")
    if os.path.normcase(root) == os.path.normcase(os.path.abspath(normal)):
        fail("esa es la instalación normal de SoloStone")
    record_path = os.path.join(root, "install.json")
    if not os.path.isfile(record_path):
        fail("no hay install.json en " + root)
    record = read_json(record_path)
    if not str(record.get("releaseVersion", "")).startswith(("0.5.0-remix.", "0.1.")):
        fail("no es una instalación de prueba del remix: " + str(record.get("releaseVersion")))
    if game_running():
        fail("el juego está abierto; cerralo y volvé a correr esto")

    release = read_json(os.path.join(new_app, "release.json"))
    payload = read_json(os.path.join(new_app, "payload.json"))
    files = payload["files"]
    for rel, digest in files.items():
        if sha256(os.path.join(new_app, "payload", *rel.split("/"))) != digest.upper():
            fail("la compilación nueva no coincide con su payload.json: " + rel)
    if files.get("BepInEx/plugins/SoloStone.Plugin.dll") != payload.get("pluginSha256") \
            or files.get("BepInEx/plugins/SabberStoneCore.dll") != payload.get("engineSha256"):
        fail("payload.json incoherente (plugin o motor)")

    client = record["clientPath"]
    app = os.path.join(root, "app")
    marker = os.path.join(app, APP_MARKER)
    with open(marker, encoding="utf-8") as f:
        if f.read().strip() != record["installId"]:
            fail("el marcador de la app no coincide con install.json")

    # 1. La app: todo lo nuevo, conservando el marcador y el desinstalador si hubiera.
    keep = {APP_MARKER}
    for name in os.listdir(app):
        if name in keep or name.lower().startswith("unins"):
            continue
        path = os.path.join(app, name)
        shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)
    for name in os.listdir(new_app):
        if name in keep:
            continue
        src, dst = os.path.join(new_app, name), os.path.join(app, name)
        shutil.copytree(src, dst) if os.path.isdir(src) else shutil.copy2(src, dst)

    # 2. El cliente: solo los archivos del payload que cambiaron.
    changed = []
    for rel, digest in sorted(files.items()):
        dst = os.path.join(client, *rel.split("/"))
        if os.path.isfile(dst) and sha256(dst) == digest.upper():
            continue
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy2(os.path.join(new_app, "payload", *rel.split("/")), dst)
        changed.append(rel)

    # 3. El registro de la instalación.
    old_version = record.get("releaseVersion")
    record["payload"] = payload
    record["releaseVersion"] = release["version"]
    tmp = record_path + ".remix-tmp"
    with open(tmp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(record, f, ensure_ascii=True, separators=(",", ":"))
    os.replace(tmp, record_path)

    # 4. Lo que el launcher comprueba al arrancar.
    for rel, digest in files.items():
        if sha256(os.path.join(client, *rel.split("/"))) != digest.upper():
            fail("después de copiar, el cliente no coincide en " + rel)
    if read_json(os.path.join(app, "payload.json"))["files"] != read_json(record_path)["payload"]["files"]:
        fail("install.json y app\\payload.json no coinciden")

    # 5. La telemetría de efectos, para que log_triage vea los efectos que nunca corrieron (FX_GAP).
    fx = "sin tocar (--no-fx-telemetry)" if args.no_fx_telemetry else enable_fx_telemetry(client)

    print("actualizado " + root + ": " + str(old_version) + " -> " + release["version"])
    print("  [Diagnostics] FxTelemetry: " + fx)
    print("  archivos del cliente cambiados: " + (", ".join(changed) if changed else "ninguno"))


if __name__ == "__main__":
    main()
