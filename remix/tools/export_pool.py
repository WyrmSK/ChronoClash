"""Exporta todas las candidatas (Standard + Wild que pasan el filtro técnico) con la decisión de la curación, en un CSV
para revisar afuera (Excel, otra IA).

Columnas: clase, formato, set, tipo, rareza, costo, ataque, vida, raza, nombre, texto, curada (si/no), tags, motivo
(el "why" de la pick, o el del corte si figura en notableCuts), id.

Escribe también afuera.csv (mismas columnas, solo las que no entraron) al lado de --out.

Uso (desde la raíz del repo):
    python remix/tools/export_pool.py [--out remix/pool/export/pool-completo.csv]
"""
import argparse
import csv
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
POOL = ROOT / "remix" / "pool"
FILES = ["druid", "hunter", "mage", "paladin", "priest", "rogue", "shaman", "warlock", "warrior", "neutral"]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", default=str(POOL / "export" / "pool-completo.csv"))
    args = parser.parse_args()

    picks, cuts = {}, {}
    for path in (POOL / "picks").glob("*.json"):
        data = json.load(open(path, encoding="utf-8"))
        for p in data["picks"]:
            picks[p["id"]] = p
        for c in data.get("notableCuts", []):
            cuts[c["id"]] = c

    out = pathlib.Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    rows = 0
    # utf-8-sig: Excel lo abre con acentos bien.
    with open(out, "w", encoding="utf-8-sig", newline="") as f, \
            open(out.parent / "afuera.csv", "w", encoding="utf-8-sig", newline="") as g:
        w = csv.writer(f)
        wa = csv.writer(g)
        header = ["clase", "formato", "set", "tipo", "rareza", "costo", "ataque", "vida", "raza", "nombre", "texto",
                    "curada", "tags", "motivo", "id"]
        w.writerow(header)
        wa.writerow(header)
        for name in FILES:
            with open(POOL / "candidates" / (name + ".tsv"), encoding="utf-8") as t:
                for r in csv.DictReader(t, delimiter="\t", quoting=csv.QUOTE_NONE):
                    p = picks.get(r["id"])
                    c = cuts.get(r["id"])
                    row = [name.upper(), "Standard" if r["format"] == "std" else "Wild", r["set"], r["type"], r["rarity"],
                                r["cost"], r["atk"], r["hp"], r["race"], r["name"], r["text"],
                                "si" if p else "no", " ".join(p.get("tags", [])) if p else "",
                                (p or c or {}).get("why", ""), r["id"]]
                    w.writerow(row)
                    if not p:
                        wa.writerow(row)
                    rows += 1
    print(str(rows) + " cartas -> " + str(out) + " (curadas " + str(sum(1 for i in picks)) + ", y afuera.csv)")


if __name__ == "__main__":
    main()
