"""Erzeugt Bilder für README und Webseite aus den Bildschirmfotos der Handbücher (Phase 15g).

  1. docs/handbuch/bilder/ablauf.gif, docs/handbook/images/demo.gif — Vorführung je Sprache (Phase 16)
  2. docs/site/social-preview.png          — Vorschaubild 1280×640 für GitHub und soziale Netzwerke (englisch)
  3. docs/site/assets/ (+ assets/en/)      — Bilder der Webseite je Sprache
  4. llms-full.txt                         — llms.txt + README (DE/EN) + Handbücher (DE/EN) in einer Datei

Vorher die Bildschirmfotos neu erzeugen:
  MASCORO_WRITE_SCREENSHOTS=1 dotnet test tests/Mascoro.UI.Tests --filter Every_page_renders
Aufruf: python scripts/make-media.py   (braucht Pillow: pip install pillow)
"""
import shutil
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SHOTS = ROOT / "docs" / "handbuch" / "bilder"
IMAGES = ROOT / "docs" / "handbook" / "images"
SITE = ROOT / "docs" / "site"
ACCENT = (37, 99, 235)


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    candidates = (
        ["segoeuib.ttf", "DejaVuSans-Bold.ttf", "Arial Bold.ttf", "arialbd.ttf"] if bold
        else ["segoeui.ttf", "DejaVuSans.ttf", "Arial.ttf", "arial.ttf"]
    )
    for name in candidates:
        for folder in ["", "C:/Windows/Fonts/", "/usr/share/fonts/truetype/dejavu/", "/Library/Fonts/", "/System/Library/Fonts/Supplemental/"]:
            try:
                return ImageFont.truetype(folder + name, size)
            except OSError:
                continue
    return ImageFont.load_default(size)


GERMAN_STEPS = [
    ("05-schuetzen", "1  Dokument hineinziehen"),
    ("06-pruefen", "2  Prüfen: Persönliches ist markiert"),
    ("07-teilen", "3  Geschützten Text mit der KI teilen"),
    ("08-zurueckholen", "4  Antwort mit echten Angaben zurückholen"),
]
ENGLISH_STEPS = [
    ("05-protect", "1  Drop in a document"),
    ("06-check", "2  Check: personal details are marked"),
    ("07-share", "3  Share the protected text with the AI"),
    ("08-get-back", "4  Get the answer back with real details"),
]


def demo_gif(folder: Path, steps, light: str, target: str) -> None:
    frames = []
    for name, caption in steps:
        shot = Image.open(folder / f"{name}-{light}.png").convert("RGB")
        width = 880
        shot = shot.resize((width, round(shot.height * width / shot.width)), Image.LANCZOS)
        frame = Image.new("RGB", (width, shot.height + 56), "white")
        frame.paste(shot, (0, 56))
        draw = ImageDraw.Draw(frame)
        draw.rectangle([0, 0, width, 56], fill=ACCENT)
        draw.text((24, 12), caption, font=font(26, bold=True), fill="white")
        frames.append(frame.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
    frames[0].save(folder / target, save_all=True, append_images=frames[1:], duration=2600, loop=0, optimize=True)


def social_preview() -> None:
    SITE.mkdir(parents=True, exist_ok=True)
    canvas = Image.new("RGB", (1280, 640), (248, 250, 252))
    draw = ImageDraw.Draw(canvas)
    logo = Image.open(ROOT / "src" / "Mascoro.UI" / "Assets" / "mascoro-256.png").convert("RGBA").resize((150, 150), Image.LANCZOS)
    canvas.paste(logo, (80, 110), logo)
    draw.text((250, 120), "Mascoro", font=font(96, bold=True), fill=(17, 24, 39))
    draw.text((84, 300), "Share documents with AI —", font=font(46), fill=(17, 24, 39))
    draw.text((84, 360), "without sharing personal data.", font=font(46), fill=(17, 24, 39))
    draw.text((84, 470), "Offline · Free & open source (MIT)", font=font(30), fill=(75, 85, 99))
    draw.text((84, 515), "Windows · macOS · Linux", font=font(30), fill=(75, 85, 99))
    shot = Image.open(IMAGES / "06-check-light.png").convert("RGB")
    shot = shot.resize((520, round(shot.height * 520 / shot.width)), Image.LANCZOS)
    canvas.paste(shot, (740, 640 - shot.height - 40))
    draw.rectangle([740, 640 - shot.height - 40, 740 + shot.width - 1, 600 - 1], outline=(209, 213, 219), width=2)
    draw.rectangle([0, 0, 1280, 12], fill=ACCENT)
    canvas.save(SITE / "social-preview.png", optimize=True)


def site_assets() -> None:
    """Die Webseite bringt alle Bilder selbst mit (keine fremden Server)."""
    assets = SITE / "assets"
    assets.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(SHOTS / "ablauf.gif", assets / "ablauf.gif")
    shutil.copyfile(ROOT / "src" / "Mascoro.UI" / "Assets" / "mascoro-128.png", assets / "logo.png")
    shutil.copyfile(ROOT / "src" / "Mascoro.UI" / "Assets" / "mascoro-512.png", assets / "logo-512.png")
    for name in ["06-pruefen", "08-zurueckholen", "12-branchenpakete"]:
        shutil.copyfile(SHOTS / f"{name}-hell.png", assets / f"{name}.png")
    english = assets / "en"
    english.mkdir(exist_ok=True)
    shutil.copyfile(IMAGES / "demo.gif", english / "demo.gif")
    for name in ["06-check", "08-get-back", "12-industry-packages"]:
        shutil.copyfile(IMAGES / f"{name}-light.png", english / f"{name}.png")


LLMS_SOURCES = ["llms.txt", "README.md", "README.en.md", "docs/handbuch/benutzer.md", "docs/handbuch/admin.md", "docs/handbuch/installation.md",
                "docs/handbook/user.md", "docs/handbook/admin.md", "docs/handbook/installation.md"]


def llms_full() -> None:
    """llms-full.txt = llms.txt + README (EN/DE) + Handbücher, damit KI-Suchdienste alles in einer Datei finden."""
    parts = []
    for name in LLMS_SOURCES:
        text = (ROOT / name).read_text(encoding="utf-8").strip()
        parts.append(f"<!-- Quelle: {name} -->\n{text}")
    with open(ROOT / "llms-full.txt", "w", encoding="utf-8", newline="\n") as target:
        target.write("\n\n".join(parts) + "\n")


if __name__ == "__main__":
    demo_gif(SHOTS, GERMAN_STEPS, "hell", "ablauf.gif")
    demo_gif(IMAGES, ENGLISH_STEPS, "light", "demo.gif")
    social_preview()
    site_assets()
    llms_full()
    print("Fertig:", SHOTS / "ablauf.gif", SITE / "social-preview.png")
