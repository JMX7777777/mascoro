# Phase 21 — Hobbys und Haustiere vergröbern (Version 1.6.0)

Auftrag (JMX, 2026-12-14): offener Punkt P21. Entscheidung JMX: Mascoro ändert selbst (nicht nur Hinweis) — Haustiernamen immer,
seltene Hobbys zur Gruppe, häufige bleiben. Spec `docs/superpowers/specs/2026-12-14-mascoro-hobbies-pets-design.md`,
Plan `docs/superpowers/plans/2026-12-14-mascoro-21-hobbys-haustiere.md`.

## 1. Was gebaut wurde

- **Haustiere** (`Pets`): Besitzwort („mein/unser/meinem …“, „my/our …“) oder Nennwort („heißt/namens“, „called/named“) + Tierwort
  (auch Zusammensetzungen wie „Schäferhund“) + Name aus 1–2 großgeschriebenen Wörtern. Ersetzt wird nur der Name, die Tierart bleibt.
  Funktionswörter und typische Hauptwörter („Futter“, „Gassi“) zählen nicht als Name; ein Satzende sperrt.
- **Hobbys** (`Hobbies`): eigene Liste seltener Hobbys in 9 Gruppen (Sport, Tiere, Handwerk, Musik, Sammeln, Natur, Technik, Kunst,
  Spiele), Deutsch + Englisch. Häufige Hobbys (≥ 1 % der Bevölkerung ≈ 800 000) stehen nicht in der Liste; die geprüften mit Beleg
  (DOSB-Bestandserhebung 2024: Fußball, Turnen, Tennis). Mehrdeutige Wörter fehlen bewusst.
- **Pipeline**: Vorrang Organisation, Haustier, Ort, Datum, Beruf, Hobby; Stufen wie Phase 19; neue Typen `Pet` (16), `Hobby` (17).
- **Handbuch** DE/EN, README, CHANGELOG, Version 1.6.0.

## 2. Entscheidungen (von Claude, im Rahmen der Spec)

| Entscheidung | Begründung |
|---|---|
| Deutsch: Name nur mit Besitz- oder Nennwort | mit Artikel allein ist ein großes Wort meist ein Hauptwort („dem Hund Futter“, „den Hund Gassi“) |
| Tiername, den das Modell schon als Person schützt, zählt als erledigt | für die KI unsichtbar; nur die Bezeichnung heißt „Person“ statt „Haustier“ |
| Belege nur für die ausgeschlossenen häufigen Hobbys | Alltägliches (Lesen, Wandern) steht gar nicht in der Liste; ohne Beleg gilt ein Hobby als selten |
| Mehrdeutige Wörter gestrichen (Schach, Polo, fencing, caving, curling, rowing, harp, Rugby, Baseball) | Abschlussdurchsicht: Fehlgriffe in Alltagssätzen |
| Erlebnisse ohne eigene Erkennung | ihr verräterischer Teil (Ort, Datum) wird schon vergröbert |
| Keine Oberflächenänderung | die Karte „vergröbern?“ zeigt jede Art gleich |

## 3. Gemessen (Prüfkatalog V1, vor der Messung geschrieben)

| Messung | Ergebnis | Grenze im Test |
|---|---|---|
| Deutsch (20 Haustiere/Hobbys) | **100 %** (14 vergröbert, 6 Tiernamen schon als Person geschützt) | 100 % |
| Englisch (10) | **100 %** (7 vergröbert, 3 schon als Person geschützt) | 100 % |
| richtige Bezeichnung | **100 %** | 100 % |
| saubere Sätze mit Fallen (30) | **0** Fehlgriffe | 0 |
| Zusatzzeit gesamtes Vergröbern | **1,6 %** | < 5 % |

## 4. Ergebnisse

- **Tests: 1601 grün auf Windows und Linux** (Kern 302, Oberflächenlogik 237, Sicherheit 374, Infrastruktur 424, Integration 215,
  Oberfläche 47, Rauch- und Leser-Test 2). Vorher 1541 → 60 neue Tests.
- **Gegenproben 7/7 erkannt**: Funktionswort-Sperre, Satzende, Besitzwort nötig, häufige Hobbys ausgeschlossen, Vorrang Haustier vor Ort,
  Verdrahtung Hobbys, Geschütztes nie anfassen.
- **Abschlussdurchsicht** fand: englische Alltagswörter („fencing“ = Zaun, „caving in“ = einstürzen, „polo shirt“, Stadt „Rugby“) und
  „Polo“ (Auto) wurden als Hobby vergröbert → gestrichen, Test erst rot (6), dann grün.

## 5. Risiken und offene Punkte

| Nr. | Punkt | Bewertung | Umgang |
|---|---|---|---|
| P21 | Hobbys, Haustiere | erledigt bis auf Erlebnisse | 1.6.0; Erlebnisse nur über Ort/Datum, Handbuch-Hinweis |
| P28 | Tiername nur mit Artikel („Die Katze Miezi“) wird nicht erkannt | gering | bewusst (Fehlgriffe); Benutzer kann selbst schützen |
| P29 | Hobby-Liste ist handgeschrieben; seltene Hobbys außerhalb der Liste bleiben stehen | gering–mittel | Liste bei Bedarf erweitern; gelernte Begriffe |
| P30 | „meine Maus Lisa“ (Kosewort) → Name wird als Haustier bezeichnet | gering | wird trotzdem ersetzt, nur die Bezeichnung stimmt nicht |
