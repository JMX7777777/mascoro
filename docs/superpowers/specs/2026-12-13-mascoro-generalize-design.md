# Phase 19 — Vergröbern (Ort, Datum, Beruf) · Design

Stand 2026-12-13 · Entscheidung JMX: gemischtes Modell (C) · Version 1.4.0

## 1. Warum

Forschung von 2026 (ETH Zürich, Anthropic, arXiv 2602.16800, zusammengefasst auf dr-dsgvo.de) zeigt: Eine KI ordnet pseudonyme Texte
in etwa 55–68 % der Fälle der richtigen Person zu – über **Kombinationen von Kleinigkeiten** wie Wohnort, Beruf, Zeitpunkt und Hobbys,
nicht über Namen. Mascoro ersetzt Namen, Anschriften und Nummern. Ort, Datum und Beruf bleiben bisher stehen oder werden bei einer
Sperre ganz ersetzt („[Geschützte Stelle 1 · K7Q2]“) – dann versteht die KI den Text nicht mehr.

**Ziel:** Mascoro ersetzt genaue Angaben durch **ungenauere Markierungen, die den Sinn behalten**:
„Visselhövede“ → „[Kleinstadt in Niedersachsen 1 · K7Q2]“, „14.03.2026“ → „[Tag im März 2026 1 · K7Q2]“,
„Elektriker“ → „[Handwerksberuf 1 · K7Q2]“. Beim Zurückholen kommt das Original zurück wie bei jeder Markierung.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Orte, Datumsangaben und Berufe vergröbern – Deutsch und Englisch, offline.
- Modi (Entscheidung JMX, Modell C): **Normal** = Vorschlag zum Anhaken beim Prüfen; **Streng** und **Höchste Stufe** = automatisch.
- Zurückholen funktioniert wie bei allen Markierungen (Original im Tresor).
- Handbuch (DE/EN): Abschnitt über KI-Angriffe durch Kombination von Angaben, mit Rat, Hobbys/Haustiere/Ereignisse selbst zu prüfen.

**Nicht-Ziele (diese Phase)**
- Organisationen vergröbern („Stadtwerke X“ → „Stadtwerk in …“) – möglicher Ausbau.
- Hobbys, Haustiere, Ereignisse, Schreibstil erkennen – nicht zuverlässig machbar; nur Handbuch-Hinweis.
- Orte außerhalb Deutschlands genauer als das Land benennen.

**Anti-Ziele (wäre ein Fehlschlag, auch wenn es technisch läuft)**
- Eine Vergröberung, die trotzdem genau einen Ort meint („Großstadt im Saarland“ = Saarbrücken).
- Normale Wörter werden zu Orten („Essen“, „Hof“, „Weil“) oder Nachnamen massenhaft zu Berufen.
- Mascoro geht dafür ins Internet oder liefert eine Datenquelle mit unklarer Lizenz aus.
- Normen und Regelwerke mit Jahreszahl („DIN 1988-300:2012-05“) werden zerstört.

## 3. Ansätze (besprochen mit JMX)

| Ansatz | Vorteil | Nachteil |
|---|---|---|
| A – immer automatisch | am sichersten | KI bekommt manchmal zu wenig |
| B – nur Vorschlag | volle Kontrolle | kann übersehen werden |
| **C – gemischt (gewählt)** | passt zu den Sicherheitsstufen | etwas mehr Oberfläche |

## 4. Was gebaut wird

### 4.1 Orte
- **Erkennen:** nur, was Mascoro schon als Ort erkennt (KI-Modell, Risikoart `Location`, Ort aus `RoleWithPlace`). Die Ortsliste
  dient **nur zum Benennen**, nie zum Finden → keine Fehlgriffe bei „Essen“.
- **Ortsliste Deutschland:** aus GeoNames (Lizenz CC BY 4.0, Nennung in `THIRD-PARTY-NOTICES.md`), von einem Entwickler-Skript einmal
  erzeugt und als kleine Datei eingebettet (Name → Bundesland, Größenklasse). Die App lädt nie etwas.
- **Größenklassen** (BBSR): Großstadt ≥ 100.000, Mittelstadt ≥ 20.000, Kleinstadt ≥ 5.000, sonst Landgemeinde.
- **Mindestens 5 Orte pro Bezeichnung:** Deckt „Größenklasse in Bundesland“ weniger als 5 Orte der Liste ab, wird gröber:
  „Großstadt in Deutschland“, dann „Ort in Deutschland“.
- Name mehrdeutig (in mehreren Bundesländern) oder nicht in der Liste → „Ort“ (kein Raten). Orte außerhalb Deutschlands → „Ort“
  (ohne Ortsliste lässt sich das Land nicht sicher bestimmen; Änderung beim Planen, Claude).

### 4.2 Datumsangaben
- Tagesgenaue Daten (deutsch und englisch, alle Formen, die die Erkennung schon kennt) → **Monat und Jahr**; in **Höchste Stufe** → **nur Jahr**.
- Nicht angefasst: Monat/Jahr allein, Jahreszahlen allein, Normen/Regelwerke (`DvgwEngine.FindRulesetReferences`), schon markierte Stellen.

### 4.3 Berufe
- Eigene, handgeschriebene Liste (~300 Berufe und Funktionen, Deutsch + Englisch, weibliche Formen) → ~12 Berufsgruppen
  (z. B. Handwerksberuf, Gesundheitsberuf, Leitungsfunktion). Keine fremde Liste (Lizenz).
- Nur ganze Wörter; Groß/klein wie in der Liste (Substantive). Ein gleichnamiger Nachname wird mit vergröbert – bewusst in Kauf genommen
  (schützt eher mehr).

### 4.4 Markierung und Zurückholen
- Format bleibt `[<Bezeichnung> <Nummer> · <Code>]`; die Bezeichnung trägt die grobe Angabe, die Nummer unterscheidet verschiedene Werte
  mit gleicher Bezeichnung. Bezeichnungen auch englisch („[Small town in Lower Saxony 1 · K7Q2]“).
- Bezeichnungen mit Jahreszahl müssen vom Scanner sicher erkannt werden (Test Pflicht); Zurückholen über den Code wie bei Paket-Bezeichnungen.
- Neue Typen in `EntityType` für Ort, Datum, Beruf (Werte frei wählbar, nicht kollidierend).

### 4.5 Ablauf und Oberfläche
- Pipeline: nach KI-Erkennung, gelernten Begriffen und Nachschwärzen (die ausdrückliche Wahl des Benutzers geht vor; Änderung beim Planen, Claude). Streng/Höchste Stufe: vergröbert direkt.
- Normal: Ergebnis enthält **Vorschläge** (Original → grobe Angabe). Beim Prüfen erscheint eine Karte
  „Diese Angaben verraten zusammen viel – vergröbern?“ mit Häkchen; „Vergröbern“ läuft erneut mit den gewählten Werten
  (wie Nachschwärzen: neues Feld in `AnonymizationRequest`).
- Angriffstest: vergröberte Stellen zählen als geschützt.
- Protokoll: nur Anzahlen („Vergröbert=n“). Vergröbertes wird **nicht gelernt**.

## 5. Messen
- Neuer Prüfkatalog (DE + EN) mit Orten, Daten, Berufen in Fließtext und sauberen Gegenbeispielen („Essen kochen“, „Hof fegen“, Normen):
  Anteil vergröbert, Fehlgriffe auf sauberen Texten. Untergrenzen werden im Test festgeschrieben.
- Zeit je Dokument darf nicht merklich steigen (< 5 %).

## 6. Dem Erbauer überlassen
Dateiformat der Ortsliste, genaue Berufsgruppen-Namen, Werte der neuen `EntityType`, Aufteilung in Aufgaben.

## 7. Von Claude entschieden (JMX kann widersprechen)
GeoNames statt Destatis (einfachere Lizenz, enthält Einwohnerzahlen) · Mindestgröße 5 · Höchste Stufe nur Jahr · eigene Berufsliste ·
Erkennung nur über vorhandene Ortserkennung · Bezeichnung mit Jahreszahl statt eigenem Format.
