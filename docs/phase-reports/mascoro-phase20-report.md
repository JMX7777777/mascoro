# Phase 20 — Organisationen vergröbern (Version 1.5.0)

Auftrag (JMX, 2026-12-14): offener Punkt P23 aus Phase 19. Entscheidung JMX: Bundesland nur, wenn es dort genug Organisationen dieser
Art gibt — wie bei Orten mindestens 5. Anmerkung JMX: Die KI kennt über die IP-Adresse ohnehin die Herkunft → Handbuch-Hinweis.
Spec `docs/superpowers/specs/2026-12-14-mascoro-organisations-design.md`, Plan `docs/superpowers/plans/2026-12-14-mascoro-20-organisationen.md`.

## 1. Was gebaut wurde

- **Arten** (`Organisations`): 17 Arten per Schlüsselwort im Namen, auch als Wortteil („Kreissparkasse“, „Universitätsklinikum“),
  Deutsch + Englisch; Vorrang in fester Reihenfolge. Kurze Wörter nur als ganzes Wort, Ortsnamen nie als Art-Wort („Bauer“ ≠ „Bau“,
  „Neumarkt“ ≠ Markt). Rechtsform ohne Art → „Unternehmen“, sonst „Organisation“.
- **Bundesland** aus einem eindeutigen Ort im Namen (Ortsliste Phase 19). Seltene Arten (Energie, Wasser, Krankenhaus, Hochschule,
  Verkehr, Flughafen, Hafen) nur mit **Beleg von mindestens 5 namentlich bekannten Einrichtungen** (`OrganisationCounts`, per Test geprüft);
  sonst „… in Deutschland“. Stadtstaaten nie.
- **Finden**: Modell-Risiko „Organisation“ + neu `OrganisationFinder` für „Art-Wort + Ort“ („Klinikum Lüneburg“, auch mit Orten aus der
  Liste, die das Modell übersieht) und „Ort + Art-Wort“ („Manchester Airport“). „Stadt Celle“, „Markt Indersdorf“ bleiben Orte.
- **Pipeline**: Organisationen vor Orten; Stufen wie Phase 19; neuer Typ `EntityType.Organisation` (15), Markierung „Organisation“.
- **Handbuch** DE/EN: Firmen und Einrichtungen im Abschnitt Vergröbern; neu „Was die KI trotzdem über dich weiß“ (IP-Adresse, Konto, Zeitpunkt).

## 2. Entscheidungen (von Claude, im Rahmen der Spec)

| Entscheidung | Begründung |
|---|---|
| Belege mit ≥ 5 Namen statt Zahlen-Tabelle | amtliche Länder-Tabellen waren online nicht sicher abrufbar; Namen sind nachprüfbar und per Test gezählt |
| „Alle Flächenländer“ am Saarland belegt | kleinstes Flächenland — reichen dort 5, reichen sie überall |
| Flughafen nur in NRW mit Land, Häfen in 8 Ländern | nur dort sind ≥ 5 sicher bekannt; sonst „in Deutschland“ |
| Rechtsform ohne Art → „Unternehmen“ | mehr Zusammenhang für die KI, gleich grob |
| Ergänzung „Art-Wort + Ort“ nach der ersten Messung | Modell sieht bei „Klinikum Lüneburg“ oft nur den Ort; Katalog unverändert |
| Keine Oberflächenänderung | die Karte „vergröbern?“ zeigt jede Art gleich |

## 3. Gemessen (Prüfkatalog V1, vor der Feinabstimmung geschrieben)

| Messung | Ergebnis | Grenze im Test |
|---|---|---|
| Deutsch (30 Organisationen) | **83,3 %** vergröbert (vor Ergänzung 66,7 %) | ≥ 80 % |
| Englisch (15) | **80 %** | ≥ 80 % |
| richtige Art (von den gefundenen) | **100 %** | ≥ 95 % |
| saubere Sätze mit Fallen (30) | **0** Fehlgriffe | 0 |
| Zusatzzeit gesamtes Vergröbern gegenüber der KI-Erkennung | **3,2 %** (Phase 19: 1,3 %) | < 5 % |

Übersehen: Namen ohne Ort und ohne Modell-Treffer („Kita Sonnenschein“, „Tischlerei Brandt“, „Apotheke am Markt“, „Oakwood Care Home“).

## 4. Ergebnisse

- **Tests: 1541 grün auf Windows und Linux** (Kern 297, Oberflächenlogik 237, Sicherheit 374, Infrastruktur 424, Integration 160,
  Oberfläche 47, Rauch- und Leser-Test 2). Vorher 1497 → 44 neue Tests.
- **Gegenproben 8/8 erkannt**: Mindestens-5-Beleg, Stadtstaaten, unbekannte Art, Ortsname kein Art-Wort, „Stadt“ vor Ort, Ergänzung
  „Art-Wort + Ort“, Modell-Organisationen (erst nach Zusatztest), Geschütztes nie anfassen.
- **Abschlussdurchsicht** fand: Ein Satzende zwischen Art-Wort und Ort („…in der Schule. Celle ist schön.“) ergab eine Organisation → behoben, Test erst rot, dann grün.

## 5. Risiken und offene Punkte

| Nr. | Punkt | Bewertung | Umgang |
|---|---|---|---|
| P23 | Organisationen vergröbern | erledigt | 1.5.0 |
| P25 | Organisationen ohne Ort im Namen und ohne Modell-Treffer bleiben stehen | gering–mittel | Prüfung meldet erkannte Organisationen weiter; Benutzer kann selbst schützen |
| P26 | Belege (`OrganisationCounts`) altern (Schließungen, Fusionen) | gering | Puffer: meist deutlich mehr als 5; bei Bedarf nachpflegen |
| P27 | Verbindungsdaten (IP, Konto) zur KI | mittel | außerhalb von Mascoro; Handbuch-Hinweis, Betreiber-Pflicht in compliance-matrix |
