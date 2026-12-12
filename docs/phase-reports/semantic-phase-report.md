# Abschlussbericht: SemanticPrivacyEngine (KI-Erkennung + Risikoanalyse)

**Phase:** 8 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft)

Die Regeln aus Phase 5 finden Namen nur mit Hinweis („Herr“, „Kunde:“) oder aus dem Namensverzeichnis. Diese Phase
ergänzt ein lokales KI-Modell, das Namen auch ohne Hinweis erkennt, und eine Risikoanalyse, die zeigt, was nach dem
Schwärzen trotzdem noch verrät, um wen es geht. Alles läuft offline auf dem Prozessor.

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Entscheidung | Doku vorher | Begründung |
|---|---|---|
| **Erkennungsmodell + Regeln** statt Sprachmodell | ONNX Phi-3-mini | Phi-3 braucht ≈ 2,4 GB und Sekunden bis Minuten je Seite ohne Grafikkarte, kann Fundstellen erfinden oder übersehen und liefert keine exakten Positionen. Das Erkennungsmodell: ≈ 180 MB, 20 Seiten in ≈ 6 s, exakte Positionen, erfindet nichts. |
| Modell: `bert-base-multilingual-cased-ner-hrl` (Davlan, AFL-3.0), int8-ONNX von Xenova | — | Auf Deutsch (und 9 weiteren Sprachen) trainiert; fertiger ONNX-Export; kleine int8-Variante. |
| **Download einmalig, Prüfsumme im Code** | „SHA-256 beim Start“ (threat-model T-04) | Modell zu groß fürs Repo. `scripts/download-models.ps1/.sh` lädt eine **feste Revision**; jede Datei wird vor dem Laden geprüft. Die App selbst lädt nie etwas aus dem Internet. |
| Nur **Personen** werden automatisch geschwärzt | — | Orte/Organisationen würden auch „Deutschland“ oder „DVGW“ treffen. Sie erscheinen stattdessen in der Risikoanalyse als Hinweis. |
| Neue Methode `AssessRisksAsync` + Typ `PrivacyRisk` im Kern | Schnittstelle hatte nur `AnalyzeContextAsync` | Masterplan-Abnahme „Semantische Risikoanalyse verfügbar“ braucht ein Ergebnis, das nicht nur aus Fundstellen besteht. |

## 2. Was gebaut wurde (`src/Mascoro.Infrastructure/Semantic/`)

| Datei | Aufgabe |
|---|---|
| `WordPieceTokenizer` | Zerlegt Text in Modellstücke mit **exakter Position im Originaltext**. Eigener Code statt Bibliothek; per Referenzdatei (erzeugt mit der Original-Bibliothek von Hugging Face) auf exakte Übereinstimmung geprüft — inkl. Umlaute, Emojis, chinesische Zeichen, Steuerzeichen, überlange Wörter. |
| `OnnxTokenClassifier` | Modell über ONNX Runtime 1.21 (CPU; Windows/macOS/Linux, x64 + ARM64, auch Intel-Mac). Abbruch möglich. |
| `NerTagger` | Lange Texte in überlappenden Fenstern (Modell sieht max. 512 Stücke); je Stück zählt das Fenster mit dem meisten Kontext; Wörter → Fundstellen. |
| `PersonSpanFilter` | Nachfilter gegen typische Fehlgriffe (siehe §3). |
| `SemanticRiskAnalyzer` | Risikoanalyse (siehe §4). |
| `NerModelFiles` | Modellordner je System + SHA-256 jeder Datei. |
| `SemanticPrivacyEngine` | Ablauf, Fail-Closed, Modell wird einmal geladen (DI-Singleton) und beim Beenden freigegeben. |

Die KI läuft **nach** den Regeln über dieselbe Pipeline wie Phase 5: Regelwerksverweise (DVGW G 260 …) bleiben
geschützt, Fundstellen der Regeln bleiben erhalten; eine längere KI-Fundstelle („Petra Wennekamp“) ersetzt eine
kürzere („Wennekamp“) — es wird nie weniger geschützt.

**Fail-Closed:** Modell fehlt → „nicht installiert“; Modell verändert → „wird nicht verwendet“; Modellfehler →
Abbruch ohne Dokumenttext in der Meldung. Nie stillschweigend „ohne KI weiter“.

## 3. Messung

**Prüfkatalog 3** (`SemanticCatalog.cs`, 30 Texte mit 33 Namen ohne Hinweiswort + 20 Fallen wie „Pascal“, „Gauß-Krüger“,
„Bunsenbrenner“) wurde geschrieben, **bevor** die Nachfilter entstanden, und danach nicht verändert (nur drei
Markierungen vor der ersten Messung an die Katalog-Konvention „Hr. ⟦Name⟧“ angeglichen).

| Katalog | Nur Regeln | Regeln + KI |
|---|---|---|
| Prüfkatalog 1 (DSGVO + DVGW + Negative) | 0 Fehlalarme | kein Typ schlechter, 0 Fehlalarme |
| Prüfkatalog 2 (Holdout, nie zum Anpassen genutzt) | 70,5 % (31/44) | **75,0 % (33/44)** — Personen 11/11 |
| Prüfkatalog 3 (Namen ohne Hinweis) | 69,7 % (23/33) | **100 % (33/33)** |
| Prüfkatalog 3, Fallen (20 Texte) | — | 1 Fehlalarm bei der ersten Messung („Pascal“ als Einheit) → behoben, siehe unten |

Die restlichen Lücken in Katalog 2 sind keine Namen (Datum, Station „Nord“, Leckrate in Prozent, Koordinaten in
Grad-Minuten …) — dafür ist ein Namensmodell nicht gemacht; sie bleiben Aufgabe der Regeln.

**Nachfilter** (aus Katalog 1 + Negativbeispielen abgeleitet, Fehlgriffe des rohen Modells): Abkürzungen in
Kleinbuchstaben („gez.“), Kürzel unter 3 Buchstaben („Hr“, eine Initiale allein), Teile von Bindestrich-Begriffen
(„Gauß“-Krüger, „Venturi“-Rohr), einzelne Wörter brauchen ≥ 95 % Sicherheit (sonst „Rohrbruch“), zweiteilige ≥ 70 %;
Anreden/Grüße am Rand werden abgeschnitten („Hallo Markus“ → „Markus“), Doppelnamen vervollständigt.
Hinweis zur Ehrlichkeit: Das Muster „Hr“ fiel auch in Katalog 2 auf; die Regel ist allgemein (Anrede ≠ Name), wurde
aber in Kenntnis dieses Falls gebaut.

**Fund „Pascal“:** Der Fehlalarm kam nicht von der KI, sondern von den Regeln aus Phase 5 („Pascal“ stand als
eindeutiger Vorname im Verzeichnis). Behoben (TDD): „Pascal“ ist jetzt mehrdeutig wie „Frank“ (zählt nur mit Anrede/
Nachname); zusätzlich ignoriert der KI-Nachfilter Einheiten nach Zahl oder „in“ („12 Ohm“, „in Pascal“).

**Geschwindigkeit:** 20 Seiten (≈ 57.000 Zeichen, 600 Namen) in 5,6 s auf JMX’ Laptop (Snapdragon X Plus, 4 Kerne
genutzt). Modell laden + prüfen einmalig ≈ 1 s.

## 4. Semantische Risikoanalyse (Masterplan-Abnahme)

`AssessRisksAsync(Dokument)` meldet Textstellen, die **nicht** geschwärzt sind und trotzdem Rückschlüsse erlauben.
Die Erklärung enthält nie den Text selbst (Audit-Log).

| Art | Beispiel | Wie erkannt |
|---|---|---|
| Rolle mit Ortsbezug | „der **Betriebsleiter der Station Nordtor**“, „**Bürgermeisterin von Lügde**“ | Regel: Rolle (…leiter, …meister, Mieter, Eigentümer …) + Ort im selben Satz (Modell oder Ortswort) |
| Gesundheit (Art. 9 DSGVO) | „auf ein **Dialysegerät** angewiesen“, „**pflegebedürftig**“, „**Rollstuhlfahrer**“ | Regel: Wortliste (Vorrangkunden bei Sperrungen!) |
| Organisation | „**Stadtwerke Bad Berleburg**“ | Modell; „Stadtwerke“ + Ort wird zusammengeführt; Gattungswörter („die Stadtwerke“) und öffentliche Stellen (DVGW, Feuerwehr) ausgenommen |
| Ort | „Lügde“ | Modell (≥ 80 % Sicherheit) |

Messung auf allen 70 Negativbeispielen: **1 Hinweis** („Wheatstone-Brücke“ als Ort) — ein Hinweis, keine Schwärzung.

## 5. Mutationsproben

Absichtlich eingebaute Fehler — **alle 15 werden erkannt**: Prüfsumme nicht geprüft, Steuerzeichen nicht entfernt,
nur erstes Modellfenster, Fensterrand-Regel fehlt, Anfangs-Label trennt nicht, Ein-Wort-Schwelle ignoriert,
Bindestrich-Regel fehlt, Einheiten-Regel fehlt, alle Modellarten als Person, relativer Modellordner erlaubt,
Risiko trotz Schwärzung, Gattungswort als Organisation, Rolle ohne Ortsbezug, „Pascal“ wieder eindeutig,
Fail-Closed fehlt.

Im ersten Durchgang rutschten 3 durch bzw. waren fehlerhaft gebaut — ehrlich festgehalten:
- *Risiko trotz Schwärzung*: Der Test nutzte einen Satz, in dem das Modell die Organisation gar nicht sicher erkennt
  → Test prüfte nichts. Jetzt: erst Nachweis „ohne Schwärzung ein Risiko“, dann „mit Schwärzung keins“.
- *Gattungswort als Organisation*: Das echte Modell markiert „Stadtwerke“ allein nie → Regel jetzt mit festgelegten
  Modellantworten geprüft (`SemanticRiskRuleTests`).
- *„Pascal“* und *„nur erstes Fenster“*: Probe falsch gebaut (entfernte den Namen ganz bzw. kompilierte nicht) → neu
  gebaut, beide erkannt.

## 6. Verbleibende Risiken

| # | Risiko | Bewertung | Gegenmaßnahme |
|---|---|---|---|
| R1 | Modell auf **Zeitungstexten** trainiert; Betriebsdeutsch, Tabellen, OCR-Text, Namen in Kleinschreibung („anna schmidt“) sind schwerer | mittel | Kataloge 1–3; echte (geschwärzte) Dokumente von JMX als Katalog 4 |
| R2 | Einzelne, seltene Namen unter 95 % Sicherheit werden nicht von der KI geschützt (Regeln greifen nur mit Hinweis/Verzeichnis) | mittel | Schwelle ist einstellbar; Vorschau vor Versand (Phase 10) |
| R3 | **Modell muss heruntergeladen sein**; ohne Modell bricht die KI-Stufe ab | mittel (Bedienbarkeit) | Installer (Phase 15) liefert das Modell mit; bis dahin klare Meldung |
| R4 | Rollen-/Gesundheitsregeln sind Wortlisten — „Schichtführer“ ja, „der Neue aus Halle“ nein | mittel | Hinweis-Charakter; AttackSimulator (Phase 9) greift zusätzlich an |
| R5 | Orte/Organisationen werden nur gemeldet, nicht geschwärzt | bewusst | Entscheidung in Phase 10 (UI: „Hinweis übernehmen → schwärzen“) |
| R6 | ONNX Runtime läuft im App-Prozess (anders als Tesseract) | niedrig | Eingabe sind nur Zahlen; Modell per Prüfsumme festgenagelt |
| R7 | Modell-Lizenz AFL-3.0 (Academic Free License) — erlaubt kommerzielle Nutzung mit Hinweis | niedrig | Lizenzhinweis im Installer (Phase 15) |
| R8 | ONNX Runtime 1.21 statt neuester Version (neuere ohne Intel-Mac) | niedrig | bei Sicherheitsmeldungen aktualisieren |

## 7. Verbesserungsvorschläge

1. Phase 9 (AttackSimulator): Risikoanalyse als Eingabe nutzen und daraus den Risikoscore berechnen.
2. Phase 10: Risiken in der Vorschau farbig zeigen, mit „schwärzen“-Knopf.
3. Prüfkatalog 4 aus echten, geschwärzten Dokumenten (gemeinsam mit R1 aus Phase 7).
4. Phase 15: Modell + Lizenztext im Installer.

## 8. Prüfnachweis

| Testprojekt | Tests | Windows | Linux (WSL, ARM64) |
|---|---|---|---|
| Mascoro.Core.Tests (neu: `PrivacyRisk`, Vertrag `AssessRisksAsync`) | 57 | ✅ | ✅ |
| Mascoro.Security.Tests | 119 | ✅ | ✅ |
| Mascoro.Infrastructure.Tests (neu: 72 KI + 4 Katalog-KI + 2 „Pascal“) | 303 | ✅ | ✅ |
| Mascoro.Presentation.Tests | 13 | ✅ | ✅ |
| Mascoro.UI.Tests | 8 | ✅ | ✅ |
| Mascoro.Integration.Tests (neu: KI im DI, Freigabe beim Beenden) | 9 | ✅ | ✅ |
| Mascoro.UI.SmokeTests | 1 | ✅ | ✅ |
| **Summe** | **510** | ✅ | ✅ |

Build: 0 Fehler, 0 Warnungen. `scripts/download-models.sh` unter Linux mit echtem Download getestet (Prüfsummen ok),
`download-models.ps1` unter Windows. `scripts/test-linux.sh` bricht mit Hinweis ab, wenn das Modell fehlt.

**Masterplan-Abnahme „Semantische Risikoanalyse verfügbar“: erfüllt** — `AssessRisksAsync` meldet Rolle mit
Ortsbezug, Gesundheitsangaben, Organisationen und Orte im Klartext (§4).

Nebenbei behoben: Python schrieb beim Bearbeiten unter Windows Windows-Zeilenenden in `test-linux.sh` → Bash unter
Linux brach ab. Skripte wieder mit Linux-Zeilenenden; künftig mit `newline=''` bearbeiten.
