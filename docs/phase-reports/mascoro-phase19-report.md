# Phase 19 — Vergröbern: Ort, Datum, Beruf (Version 1.4.0)

Auftrag (JMX, 2026-12-13) nach dem Artikel „Deanonymisierung mit LLMs“ (dr-dsgvo.de, Studie arXiv 2602.16800): Kombinationen aus
Ort, Beruf und Zeitpunkt verraten Personen auch ohne Namen. Entscheidung JMX: gemischtes Modell — Normal = Vorschlag,
Streng/Höchste Stufe = automatisch. Spec `docs/superpowers/specs/2026-12-13-mascoro-generalize-design.md`,
Plan `docs/superpowers/plans/2026-12-13-mascoro-19-vergroebern.md`.

## 1. Was gebaut wurde

- **Markierungsformat**: Bezeichnungen mit bis zu 5 Wörtern und Jahreszahl („[Tag im März 2026 1 · K7Q2]“); veränderte lange
  Bezeichnungen werden beim Zurückholen nie erraten.
- **Ortsliste** (`places-de.tsv.gz`, 13.685 Orte, 97 KB, GeoNames CC BY 4.0, erzeugt von `scripts/make-places.py`):
  Größenklasse (BBSR) + Bundesland; mindestens 5 Orte je Bezeichnung, sonst gröber; Stadtstaaten nie genannt; mehrdeutige Namen → „Ort“,
  außer eine Stadt ist ≥ 20× größer als der gleichnamige Weiler.
- **Datumsangaben** (`DateFinder`): deutsch/englisch, ISO; Monat + Jahr, höchste Stufe nur Jahr; „03/04/2026“ (Monat unklar) → nur Jahr;
  Normen, Monat/Jahr allein, Uhrzeiten, ungültige Daten bleiben.
- **Berufe** (`Occupations`): eigene Liste, > 300 Einträge, 12 Gruppen, Deutsch (mit weiblichen Formen) + Englisch; mehrdeutige
  Alltagswörter (Leiter, Koch, Meister) bewusst nicht.
- **Orte findet nur das KI-Modell** (Risikoanalyse, Art „Ort“); die Liste dient nur zum Benennen. Der `NerTagger` merkt sich den
  zuletzt gerechneten Text — Erkennung, Risikoanalyse und Vergröbern lassen das Modell nur einmal rechnen.
- **Pipeline**: nach Nachschwärzen; Streng/Höchste Stufe automatisch, Normal liefert `Generalizable`; Protokoll „Vergröbert=n“;
  Vergröbertes wird nicht gelernt.
- **Oberfläche**: Karte „Diese Angaben verraten zusammen viel – vergröbern?“ mit Häkchen und Knopf „Vergröbern“ (EN „Make less precise“).
- **Handbuch** DE/EN: Abschnitt „Vergröbern“ und Hinweis „Kleinigkeiten verraten zusammen viel“ (Hobbys, Haustiere, Erlebnisse).

## 2. Entscheidungen (von Claude, im Rahmen der Spec)

| Entscheidung | Begründung |
|---|---|
| Orte außerhalb Deutschlands → „Ort“ | ohne Ortsliste ist das Land nicht sicher bestimmbar |
| Vergröbern nach dem Nachschwärzen | die ausdrückliche Wahl des Benutzers geht vor |
| Gleichnamige Orte: der größte zählt bei ≥ 20-facher Größe | sonst würden Essen und Hof nie benannt |
| Stadtstaaten nie als Land | „Großstadt in Berlin“ wäre Berlin |
| Keine neue Schnittstellen-Methode für Orte | die Risikoanalyse liefert sie schon; Zwischenspeicher verhindert doppelte Rechnung |
| Schrägstrich-Daten mit unklarem Monat → nur Jahr | kein Raten zwischen deutscher und US-Reihenfolge |
| Betreiberprofil-Test (Szenario D) | wird in der höchsten Stufe nicht mehr gesperrt, weil die Region vergröbert wird; geprüft: Region und Name weg |

## 3. Gemessen (Prüfkatalog V1, vor der Feinabstimmung geschrieben)

| Messung | Ergebnis | Grenze im Test |
|---|---|---|
| Deutsch (40 Sätze, 66 Angaben) | **93,9 %** vergröbert (5 Orte übersehen) | ≥ 90 % |
| Englisch (20 Sätze) | **100 %** | ≥ 95 % |
| Saubere Sätze mit Fallen (40) | **0** Fehlgriffe | 0 |
| Zusatzzeit gegenüber der KI-Erkennung (≈ 24.000 Zeichen) | **1,3 %** | < 5 % |

## 4. Ergebnisse

(wird beim Abschluss eingetragen)

## 5. Risiken und offene Punkte

| Nr. | Punkt | Bewertung | Umgang |
|---|---|---|---|
| P21 | Hobbys, Haustiere, Erlebnisse werden nicht erkannt | mittel | Handbuch-Hinweis; Benutzer prüft |
| P22 | Übersehene Orte (Modell erkennt kleine Orte nicht immer, 5 von 40) | gering–mittel | Angriffstest bewertet Ortsnamen weiter; Benutzer kann selbst schützen |
| P23 | Organisationen werden noch nicht vergröbert („Stadtwerke X“) | mittel | möglicher Ausbau |
| P24 | Orte außerhalb Deutschlands nur „Ort“ | gering | Ortslisten weiterer Länder als Ausbau |
