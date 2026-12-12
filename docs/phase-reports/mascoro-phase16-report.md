# Phase 16 – Mascoro auf Deutsch und Englisch (Version 1.1.0)

Auftrag (JMX, 2026-12-12): „Mache danach alles in Deutsch und Englisch!“ – vorher entschieden: **Deutsch bleibt Hauptsprache**.

## 1. Was Phase 16 gebracht hat

| Bereich | Ergebnis |
|---|---|
| Sprachwahl | Willkommensseite und Einstellungen → Aussehen: Automatisch (wie das System) / Deutsch / English; wirkt sofort, ohne Abmelden; gespeichert in `settings.json` (`Language`) |
| Oberfläche | `UiText.en.resx` mit allen Texten; ein Test verlangt zu jedem deutschen Text einen englischen |
| Meldungen | Kern-Meldungen bleiben deutsch im Code; `CoreMessages` übersetzt sie (167 Vorlagen, Werte und Teilsätze rekursiv). Ein Test durchsucht den Quelltext: jede sichtbare Meldung braucht eine englische Fassung |
| Zahlen, Daten | folgen der Sprache (`Localization.Current`) |
| Markierungen | `[Email 1 · K7Q2]` auf englischer, `[E-Mail 1 · K7Q2]` auf deutscher Oberfläche; das Zurückholen versteht beide |
| Branchenpakete | Namen und eingebaute Bezeichnungen zweisprachig (`PackageEntry.EnglishLabel`); eigene Pakete/Begriffe heißen, wie man sie nennt |
| Protokoll | Details bleiben deutsch gespeichert (Nachweis, KRITIS-Bericht liest sie) und werden nur für die Anzeige übersetzt (`AuditDetails`) |
| Lizenzliste | `THIRD-PARTY-NOTICES.md` zweisprachig, „Über Mascoro“ zeigt die passende Spalte |
| Bilder | 102 Bildschirmfotos (17 Seiten × 3 Stile × 2 Sprachen), englische in `docs/handbook/images/`; Vorführ-GIF je Sprache |
| Handbücher | `docs/handbook/user.md`, `admin.md`, `installation.md`, `example-package.json` |
| Auftritt | README.en.md, englische Webseite und `llms.txt` zeigen englische Bilder und nennen beide Sprachen; Vorschaubild englisch mit englischem Bild |

## 2. Entscheidungen (von Claude, im Rahmen des Auftrags)

- **Deutsch bleibt Standard** beim ersten Start, bis man wählt; „Automatisch“ richtet sich nach der Systemsprache beim Start.
- **Gespeichertes bleibt, wie es ist**: Protokoll-Details, Kern-Ausnahmen und der KRITIS-Bericht bleiben deutsch. Übersetzt wird nur, was
  auf dem Bildschirm erscheint. So ändert sich kein Nachweis und kein Format, das andere Teile lesen.
- **Markierungen in der Sprache der Oberfläche**, weil sie in den Text gehen, den man der KI gibt. Beide Formen werden immer erkannt –
  wer die Sprache wechselt, kann alte Antworten weiter zurückholen.
- **Erkennung unverändert**: Phase 16 übersetzt die Bedienung, nicht die Erkennung (siehe P12).

## 3. Prüfung

- Tests: siehe Abschnitt 5 (Windows inkl. Rauchtest, Linux/WSL).
- Fenster-Rundgang auf Englisch für Admin, Bearbeiter und Ersteinrichtung: keine deutschen Wörter, keine verbotenen Begriffe.
- Bilder stichprobenartig selbst angesehen (Prüfen, Willkommen, Branchenpakete, Protokoll, Verlauf).
- Gezielte Fehlerprobe: Weitergabe der Sprache an die Branchenpakete entfernt → Test schlägt fehl.

## 4. Risiken und offene Punkte

| Nr. | Punkt | Einschätzung | Umgang |
|---|---|---|---|
| P12 | **Erkennung ist auf deutsche Texte abgestimmt** (Hinweiswörter, Adressen, deutsche Nummern). In englischen Texten findet das mehrsprachige KI-Modell Namen, Regeln finden E-Mail, Telefon, IBAN – gemessen ist das nicht | mittel | offen benannt in Handbuch, README, Webseite; nächster Schritt: englischer Prüfkatalog + englische Hinweiswörter |
| P13 | Neue Kern-Meldungen ohne englische Vorlage fallen auf die deutsche Alltagsfassung zurück | gering | Quelltext-Test verhindert das für alle heutigen Meldungen |
| P14 | KRITIS-Bericht und Prüf-Unterlagen nur deutsch | gering | KRITIS ist ein deutscher Rechtsbegriff; im Handbuch erwähnt |
| P15 | Texterkennung für Scans nur mit deutschen Sprachdaten | gering | englische Buchstaben werden trotzdem gelesen; `eng.traineddata` wäre eine spätere Ergänzung |

## 5. Abschluss-Prüfung

- **Windows:** 1347 Tests grün inkl. Rauchtest. Im ersten Gesamtlauf überschritten drei Zeitmessungen (KI 20 Seiten, große Dokumente,
  feindliche KI-Antwort) auf dem ausgelasteten Laptop ihr Limit knapp (67 s / 86 s statt 60 s); einzeln wiederholt grün. Phase 16 berührt diese Teile nicht.
- **Linux (WSL Ubuntu 24.04, ARM64):** 1347 Tests grün inkl. Rauchtest.
- **Mutationsprüfung:** 10 Fehler in den neuen Teilen eingebaut. Erst 7/10 bemerkt: ein Test prüfte englische Bezeichnungen nur unter einer
  Bedingung, die nie eintraf; „Email“ und die englische Protokoll-Anzeige hatten keinen direkten Test. Tests verschärft bzw. ergänzt
  (`AuditViewModelLanguageTests`) → **10/10 bemerkt**. Danach 1349 Tests.
- Erster gemeinsamer Lauf Windows + Linux gleichzeitig wurde wegen Speichermangel abgebrochen → künftig nacheinander.
