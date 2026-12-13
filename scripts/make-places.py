"""Erzeugt die eingebaute Ortsliste für das Vergröbern (Phase 19).

Quelle: GeoNames (https://www.geonames.org), Lizenz CC BY 4.0. Nur für Entwickler: Mascoro selbst lädt nie etwas.

    python scripts/make-places.py PFAD/ZU/DE.zip

DE.zip von https://download.geonames.org/export/dump/DE.zip. Ergebnis: src/Mascoro.Application/Generalization/places-de.tsv.gz
mit Zeilen „Name<TAB>Bundesland-Code<TAB>Einwohner“ (nur bewohnte Orte mit Einwohnerzahl), sortiert, ohne Zeitstempel.
"""
import gzip
import io
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TARGET = ROOT / "src" / "Mascoro.Application" / "Generalization" / "places-de.tsv.gz"

# GeoNames führt einige Großstädte unter dem englischen Namen; dazu die im Alltag üblichen Kurzformen.
ALIASES = {
    "Munich": ["München"],
    "Nuremberg": ["Nürnberg"],
    "Frankfurt am Main": ["Frankfurt"],
    "Halle (Saale)": ["Halle"],
    "Ludwigshafen am Rhein": ["Ludwigshafen"],
    "Freiburg": ["Freiburg im Breisgau"],
    "Offenbach": ["Offenbach am Main"],
}


def main(source: str) -> None:
    rows = set()
    with zipfile.ZipFile(source) as archive, archive.open("DE.txt") as raw:
        for line in io.TextIOWrapper(raw, encoding="utf-8"):
            cols = line.rstrip("\n").split("\t")
            # 1 name, 6 feature class, 8 country, 10 admin1, 14 population
            if len(cols) < 15 or cols[6] != "P" or cols[8] != "DE":
                continue
            name, admin1, population = cols[1].strip(), cols[10].strip(), cols[14].strip()
            if not name or not admin1.isdigit() or not population.isdigit() or int(population) <= 0:
                continue
            rows.add((name, admin1, int(population)))
            for alias in ALIASES.get(name, []):
                rows.add((alias, admin1, int(population)))
    lines = "".join(f"{n}\t{a}\t{p}\n" for n, a, p in sorted(rows))
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    with open(TARGET, "wb") as target, gzip.GzipFile(fileobj=target, mode="wb", mtime=0, filename="") as packed:
        packed.write(lines.encode("utf-8"))
    print(f"{len(rows)} Orte, {TARGET.stat().st_size} Bytes")


if __name__ == "__main__":
    main(sys.argv[1])
