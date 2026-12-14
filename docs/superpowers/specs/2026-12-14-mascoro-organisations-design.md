# Phase 20 — Organisationen vergröbern (Version 1.5.0)

## Warum

Phase 19 vergröbert Ort, Datum und Beruf. Offen blieb P23: Der Name eines Arbeitgebers oder Betreibers („Stadtwerke Celle“,
„Klinikum Lüneburg“, „Elektro Hansen GmbH“) verrät zusammen mit dem Rest oft, wer gemeint ist. Heute meldet die Prüfung ihn als
Risiko, und der Benutzer kann ihn nur ganz schützen („auch schützen“) – dann weiß die KI nicht mehr, worum es geht.

## Ziel

Organisationsnamen werden zu „Art + Bundesland“: „Stadtwerke Celle“ → „Energieversorger in Niedersachsen“,
„Elektro Hansen GmbH“ → „Handwerksbetrieb“. Beim Zurückholen kommt der echte Name wieder.

## Nicht-Ziele

- Keine Firmengröße (kein Firmenregister offline).
- Keine Organisationen außerhalb Deutschlands mit Land („Energieversorger“ ohne Land, wenn kein deutscher Ort im Namen steht).
- Öffentliche Stellen und Regelwerksgeber (DVGW, DIN, TÜV, Feuerwehr …) und Gattungswörter allein („die Stadtwerke“) bleiben stehen –
  wie heute in der Prüfung.

## Anti-Ziele

- Eine Bezeichnung, die nur auf eine einzige Organisation passt („Flughafen im Saarland“).
- Raten: unbekannte Art → „Organisation“; unbekannte Zahl → kein Bundesland.

## Ansätze (besprochen mit JMX, 2026-12-14)

1. **Art aus dem Namen ablesen** (eigene Wortliste) + Bundesland aus einem Ort im Namen — **gewählt**.
2. Immer nur „Organisation“ – einfach, aber die KI verliert den Zusammenhang.
3. Firmengröße – unmöglich offline.

**Entscheidung JMX zum Bundesland:** Es bleibt nur stehen, wenn es in diesem Land **mindestens 5** Organisationen dieser Art gibt
(dieselbe Regel wie bei Orten). Gilt in allen Stufen.

## Regeln

- **Gefunden** werden nur Organisationen, die das KI-Modell erkennt (Risiko „Organisation“, wie in der Prüfung heute: ohne öffentliche
  Stellen, Gattungswörter, Fachkürzel). „Stadtwerke“ + Ort direkt dahinter zählt als ein Name (schon heute so).
- **Art**: eigene Liste von Schlüsselwörtern, auch als Wortteil („Stadtwerke“, „Klinikum“, „Bäckerei“, „Elektro-“, „Sparkasse“).
  Etwa 15 Arten, Deutsch + Englisch:
  Energieversorger, Wasserversorger, Krankenhaus, Pflegeeinrichtung, Arztpraxis, Hochschule, Schule, Kindertagesstätte,
  Handwerksbetrieb, Geschäft, Bank, Versicherung, Behörde, Verein, Flughafen, Hafen, Verkehrsbetrieb.
  Keine Art erkannt → „Organisation“.
- **Bundesland**: aus einem eindeutigen deutschen Ort im Namen (Ortsliste aus Phase 19).
  - Häufige Arten (Handwerksbetrieb, Geschäft, Arztpraxis, Schule, Kindertagesstätte, Bank, Versicherung, Behörde, Verein,
    Pflegeeinrichtung): in jedem Flächenland weit über 5 → Land bleibt.
  - Seltene Arten (Energieversorger, Wasserversorger, Krankenhaus, Hochschule, Flughafen, Hafen, Verkehrsbetrieb): Land nur, wenn
    eine eingebaute Zähltabelle (öffentliche Statistik, Quelle + Stand je Zeile) ≥ 5 sagt; sonst „<Art> in Deutschland“.
  - Berlin, Hamburg, Bremen nie („<Art> in Deutschland“).
  - Kein Ort im Namen → nur „<Art>“.
- **Vorrang**: Organisation vor Ort (der Ort im Namen wird mit dem Namen vergröbert, nicht getrennt).
- **Stufen** wie Phase 19: Normal = Vorschlag auf der Karte „vergröbern?“, Streng/Höchste = automatisch.
- **Markierung**: neuer Typ `Organisation`, Bezeichnung höchstens 5 Wörter (Format aus Phase 19).

## Messen

Prüfkatalog (vor der Feinabstimmung geschrieben): Sätze mit Organisationen (Deutsch, Englisch) und saubere Sätze mit Fallen
(„bei der Bank“, „im Krankenhaus“, „die Stadtwerke“, DVGW, TÜV). Gemessen werden Anteil vergröbert, richtige Art, Fehlgriffe,
Zusatzzeit; Grenzen = gemessener Wert.

## Dem Bauenden überlassen

Genaue Schlüsselwörter je Art, Form der Zähltabelle, Satzbau des Prüfkatalogs.

## Entscheidungen von Claude

- Zahlen nur für seltene Arten recherchieren; häufige Arten ohne Tabelle (in jedem Flächenland Hunderte).
- Englische Arten-Namen in Alltagssprache („Energy supplier in Lower Saxony“).
