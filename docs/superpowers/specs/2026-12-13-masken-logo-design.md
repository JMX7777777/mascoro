# Masken-Logo (Version 1.2.1) — Design

## Warum
Das Logo zeigt noch die Stellwand aus der Zeit, als das Programm „Paravent“ hieß. Der Name Mascoro kommt von *maschera*/*mask* —
das Logo soll dazu passen: eine Maske = unerkannt bleiben.

## Ziele
- Neues Logo **Augenmaske** (Entwurf A aus der Auswahl vom 2026-12-13, von JMX gewählt): einfarbig in der Akzentfarbe des Stils,
  zwei durchsichtige Augenlöcher, im 64×64-Raster wie bisher.
- Überall ersetzt, wo das Logo erscheint: Programm (Kopfzeile, Einführung, „Über Mascoro“), App-Symbole (.png, .ico, .icns),
  Bildschirmfotos der Handbücher (DE/EN), Webseite, Vorschaubild für GitHub/soziale Netzwerke.
- Ausgeliefert als **Version 1.2.1**, damit installierte Programme das neue Symbol bekommen.

## Nicht-Ziele
- Keine neue Farbe, keine Schrift-/Wortmarke, keine Änderung an Bedienung oder Erkennung.
- Keine Markenanmeldung (eigener Schritt).

## Ansätze
1. **Vektor-Zeichnung in `LogoMark` ersetzen** (gewählt): Ein Ort, aus dem schon heute alle Symbole und Bilder entstehen
   (`AppIcons`, `make-media.py`). Bleibt scharf in jeder Größe und folgt den drei Stilen.
2. Fertige Bilddatei (SVG/PNG) einbinden: bräuchte eine zweite Quelle neben dem Code, Stilfarben nicht mehr automatisch.
3. Bilder von Hand in einem Grafikprogramm: nicht reproduzierbar, widerspricht dem bisherigen Ablauf.

## Umsetzung (vereinbart)
- Erst ein fehlschlagender Test: gerendertes Logo ist an den Augenmitten durchsichtig, am Maskenkörper (Mitte zwischen den Augen,
  äußere Ränder) gefärbt, oben/unten außerhalb der Maske leer.
- Geometrie wie Entwurf A: Außenform
  `M4,28 C4,19 14,17 22,19 C27,20 29,23 32,23 C35,23 37,20 42,19 C50,17 60,19 60,28 C60,39 50,47 42,45 C37,44 35,39 32,39 C29,39 27,44 22,45 C14,47 4,39 4,28 Z`,
  Augen Ellipsen bei (19,30) und (45,30), 7 × 4,5, Füllregel EvenOdd.
- Symbole (`MASCORO_WRITE_ICONS=1`), Bildschirmfotos (`MASCORO_WRITE_SCREENSHOTS=1`), `make-media.py` neu erzeugen.
- Texte: Kommentar in `LogoMark.cs`, `docs/architecture.md` („Augenmaske“ statt „Stellwand“).
- Version 1.2.1 an allen von `DocumentationTests` geprüften Stellen, CHANGELOG DE/EN-Eintrag.
- Tests Windows, danach Linux (nacheinander), Mutationsprobe am Logo-Test; dann Commit, push, Tag `v1.2.1`, CI abwarten,
  JMX veröffentlicht den Entwurf; neues Vorschaubild über Chrome hochladen.

## Dem Umsetzenden überlassen
- Genaue Prüfpunkte im Test, Feinschliff der Kurven, falls die Maske bei 16 px schlecht wirkt (dann Rückmeldung mit Bild).
