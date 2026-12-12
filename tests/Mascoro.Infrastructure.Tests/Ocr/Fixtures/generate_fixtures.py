"""
Erzeugt die OCR-Testbilder ("künstliche Scans") mit bekanntem Text.
Einmalig ausgeführt (Windows, Python + Pillow, Windows-Schriften); die Bilder liegen im Repo,
damit die Tests auf jedem System ohne Pillow/Schriften laufen.
    python generate_fixtures.py
Alle Namen, Nummern und Adressen sind erfunden.
"""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).parent
FONTS = Path("C:/Windows/Fonts")
random.seed(7)

SAMPLES = {
    "pruefprotokoll_300dpi": dict(font="arial.ttf", pt=11, dpi=300, rotate=0.0, noise=0, blur=0, fmt="png", lines=[
        "Prüfprotokoll Gas-Druckregelanlage nach DVGW G 495",
        "Station: GDRM Nordtor, Netzabschnitt HD-07",
        "Prüfer: Jonas Wennekamp, Stadtwerke Musterstadt GmbH",
        "Eingangsdruck: 4,2 bar   Ausgangsdruck: 23 mbar",
        "Sicherheitsabsperrventil (SAV) Ansprechdruck: 45 mbar",
        "Dichtheitsprüfung bestanden, Leckrate 0,3 l/h",
        "Nächste Prüfung: 14.08.2027",
    ]),
    "kundenbrief_scan": dict(font="times.ttf", pt=12, dpi=300, rotate=0.8, noise=18, blur=0, fmt="jpg", lines=[
        "Sehr geehrte Frau Petra Lindqvist,",
        "wir bestätigen den Eingang Ihrer Zählerstandsmeldung.",
        "Kundennummer: 4711-0815, Zählernummer 1ESY1160012345",
        "Bitte überweisen Sie den Betrag von 128,40 Euro auf",
        "IBAN DE89 3704 0044 0532 0130 00 bis zum 31.01.2027.",
        "Mit freundlichen Grüßen",
        "Ihre Kundenbetreuung",
    ]),
    "stoerungsmeldung_schreibmaschine": dict(font="cour.ttf", pt=12, dpi=200, rotate=-0.5, noise=8, blur=0.6, fmt="png", lines=[
        "STOERUNGSMELDUNG 2026-0412",
        "Melder: Herr Erik Hansen, Tel. 0201 1234567",
        "Ort: Zechenstrasse 9, 44575 Castrop-Rauxel",
        "Gasgeruch im Keller, Hauptabsperreinrichtung geschlossen.",
        "Ankunft Bereitschaft 14:32 Uhr, Messung 0 % UEG.",
    ]),
    "formular": dict(font="verdana.ttf", pt=10, dpi=200, rotate=0.3, noise=6, blur=0, fmt="bmp", lines=[
        "Antrag auf Netzanschluss Trinkwasser",
        "Antragsteller: Familie Okonkwo",
        "Anschrift: Bergstraße 14, 45127 Essen",
        "Gemarkung Bövinghausen, Flur 4, Flurstück 77",
        "Gewünschter Anschluss: DN 32, Betriebsdruck 6 bar",
        "E-Mail: okonkwo.familie@example.org",
    ]),
}

TIFF_PAGES = [
    ["Wartungsbericht Seite 1",
     "Anlage: Pumpwerk Ruhrwiesen",
     "Durchfluss gemessen: 120 m³/h, Druck 5,5 bar",
     "Befund: Rückschlagklappe undicht, Austausch erforderlich."],
    ["Wartungsbericht Seite 2",
     "Verantwortlich: Dipl.-Ing. Ulrike Sandmann",
     "Freigabe erteilt am 03.02.2026",
     "Unterschrift liegt im Original vor."],
]


def render(lines, font, pt, dpi, rotate=0.0, noise=0, blur=0.0, mode="L"):
    face = ImageFont.truetype(str(FONTS / font), round(pt * dpi / 72))
    margin = dpi // 2
    line_height = round(pt * dpi / 72 * 1.6)
    width = round(8.27 * dpi)  # A4-Breite
    height = margin * 2 + line_height * len(lines)
    img = Image.new("L", (width, height), 255)
    draw = ImageDraw.Draw(img)
    for i, line in enumerate(lines):
        draw.text((margin, margin + i * line_height), line, font=face, fill=0)
    if rotate:
        img = img.rotate(rotate, resample=Image.BICUBIC, expand=False, fillcolor=255)
    if blur:
        img = img.filter(ImageFilter.GaussianBlur(blur))
    if noise:
        px = img.load()
        for _ in range(width * height // 40):
            x, y = random.randrange(width), random.randrange(height)
            px[x, y] = max(0, min(255, px[x, y] + random.randint(-noise * 4, noise * 4)))
        img = img.point(lambda v: min(255, v + 12))  # leicht grauer Papierton
    return img.convert(mode)


for name, s in SAMPLES.items():
    img = render(s["lines"], s["font"], s["pt"], s["dpi"], s["rotate"], s["noise"], s["blur"],
                 "RGB" if s["fmt"] == "jpg" else "L")
    path = HERE / f"{name}.{s['fmt']}"
    if s["fmt"] == "jpg":
        img.save(path, quality=55, dpi=(s["dpi"], s["dpi"]))
    else:
        img.save(path, dpi=(s["dpi"], s["dpi"]))
    (HERE / f"{name}.txt").write_text("\n".join(s["lines"]) + "\n", encoding="utf-8")

# Mehrseitiges TIFF, 1 Bit, CCITT Group 4 — wie ein Fax oder Büro-Scanner
pages = [render(p, "arial.ttf", 11, 300, 0.4, 0, 0).convert("1") for p in TIFF_PAGES]
pages[0].save(HERE / "wartungsbericht_2seiten.tif", save_all=True, append_images=pages[1:],
              compression="group4", dpi=(300, 300))
(HERE / "wartungsbericht_2seiten.txt").write_text(
    "\n".join(line for page in TIFF_PAGES for line in page) + "\n", encoding="utf-8")
print("ok")
