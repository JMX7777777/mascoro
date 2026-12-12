# Abschlussbericht: AttackSimulator (Red-Team gegen die eigene Anonymisierung)

**Phase:** 9 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft, 579 Tests)

Masterplan: „Baue ein Red-Team-System, das Reidentifikation, Kontextangriffe, Standortableitung und
Betreiberableitung prüft. Lasse das System seine eigene Anonymisierung angreifen.“ Abnahme: „Risikoscore wird berechnet.“

Kurz gesagt: Bevor ein Dokument an eine externe KI geht, versucht Mascoro selbst herauszufinden, wer oder welcher Betreiber
gemeint ist. Je mehr es findet, desto höher das **Restrisiko**. Liegt es über der Grenze des Modus, wird gesperrt.

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Entscheidung | Doku vorher | Begründung |
|---|---|---|
| **Wert = Risiko**: 0 = nichts zu finden, 1 = sicher identifizierbar | `RiskScore` prüfte `Value < Schwelle` (Wert wäre „Sicherheit“) — widersprüchlich zu `IAttackSimulator` („Score > Schwelle → Abbruch“) | Ein Risikowert, der steigt, wenn mehr gefunden wird, ist verständlicher. Die Modus-Schwellen 90/95/99 % bedeuten jetzt: **höchstens 10/5/1 % Restrisiko**. Korrigiert in `RiskScore.IsAcceptableForMode` / `EnsureAcceptableForMode` (mit Tests). |
| **≥ 20 Angriffe auf das fertige Dokument** (27 Muster) | „20+ STRIDE-Muster“ ohne Liste | Jedes Muster greift das anonymisierte Dokument an und ist einer Bedrohung aus `threat-model.md` zugeordnet (I-01, I-05, I-06, T-02). |
| Ort im Code: `src/Mascoro.Security/Attacks/` | `Mascoro.Security/AttackSimulator/` mit 4 Klassen + `RiskScoreCalculator` | Ein Musterkatalog in einer Klasse ist leichter prüfbar als 5 Dateien; die 4 Masterplan-Gruppen sind die `AttackCategory`. |

## 2. Wie der Angriff abläuft

1. Die Platzhalter (`PV::…`) gelten als geschützt — so sieht die KI sie: bedeutungslose Zeichen.
2. **Alle Erkennungs-Engines laufen erneut** (Regeln DSGVO + DVGW, KI-Namenserkennung). Was sie jetzt noch finden, ist
   durchgerutscht — z. B. ein zweites Vorkommen eines Namens in anderer Schreibweise.
3. Die **semantische Risikoanalyse** (Phase 8) meldet Rollen mit Ort, Gesundheitsangaben, Organisationen, Orte.
4. **Eigene Angriffe** suchen, wonach keine Engine sucht (Tabelle unten).
5. **Restrisiko = 1 − Π(1 − Gewicht)** über alle Treffer. Ein Klartextname allein → 95 %; viele kleine Hinweise
   summieren sich, bleiben aber unter 100 %.

**Befunde** nennen nur Muster, Bedrohung und Zeichenposition (`RE-01 [I-01] Personenname im Klartext (Zeichen 40–61, Gewicht 95 %)`),
**nie den gefundenen Text** — sie landen später im Audit-Log (Phase 12).

**Fail-Closed:** Fällt eine Engine aus (z. B. KI-Modell fehlt) oder läuft ein Suchmuster in die Zeitgrenze (2 s, präparierter Text),
gibt es **keinen** Score, sondern einen Abbruch. Ein „zu niedriger“ Score wäre gefährlicher als gar keiner.

## 3. Die 27 Angriffsmuster

Gewichte = **Experteneinschätzung** („Wie wahrscheinlich reicht dieser eine Treffer, um Person/Betreiber zu finden?“),
nicht aus echten Daten geeicht (→ R2).

| Id | Bedrohung | Gruppe | Was gesucht wird | Gewicht |
|---|---|---|---|---|
| RE-01 | I-01 | Reidentifikation | Personenname (Regeln) | 95 % |
| RE-02 | I-05 | Reidentifikation | Personenname, den nur die KI findet | 90 % |
| RE-03 | I-01 | Reidentifikation | E-Mail/Telefon | 95 % |
| RE-04 | I-01 | Reidentifikation | IBAN/Steuer-/SV-Nummer | 95 % |
| RE-05 | I-01 | Reidentifikation | Kunden-/Vertragsnummer, Zugangsdaten, IP | 80 % |
| RE-06 | I-01 | Reidentifikation | Geburtsdatum | 50 % |
| RE-07 | I-01 | Reidentifikation | Verschleierte E-Mail („max [at] firma [punkt] de“) | 90 % |
| RE-08 | T-02 | Reidentifikation | Beschädigter/fremder Platzhalter | 50 % |
| RE-09 | I-01 | Reidentifikation | Lange Ziffernfolge (≥ 10 Ziffern), die keine Engine erkannt hat | 30 % |
| KX-01 | I-05 | Kontext | Rolle mit Ort („Leiter des Wasserwerks Hellweg“) | 20 % |
| KX-02 | I-05 | Kontext | Gesundheitsangabe (Art. 9 DSGVO) | 25 % |
| KX-03 | I-05 | Kontext | Einzigartigkeit („die einzige Mieterin“) | 5 % |
| KX-04 | I-05 | Kontext | Minutengenaue Uhrzeit (abgleichbar mit Einsatzprotokollen) | 2 % |
| KX-05 | I-05 | Kontext | **Kombination** ≥ 3 Merkmalsarten (Alter, Ort, Zeit, Lebenslage, Gesundheit, Rolle, Organisation) | 15 % |
| KX-06 | I-05 | Kontext | Lebenslage (Witwe, Zahlungsrückstand, Sperrandrohung …) | 5 % |
| ST-01 | I-06 | Standort | Koordinaten | 90 % |
| ST-02 | I-01 | Standort | Adresse | 80 % |
| ST-03 | I-06 | Standort | Flurstück/Gemarkung | 70 % |
| ST-04 | I-05 | Standort | Ortsname | 3 % |
| ST-05 | I-05 | Standort | Straßennummer (B 51, A 1 …) | 4 % |
| ST-06 | I-06 | Standort | Leitungskilometer/Stationierung | 4 % |
| BT-01 | I-06 | Betreiber | Station/Netzabschnitt | 50 % |
| BT-02 | I-06 | Betreiber | Seriennummer/Betreiberkennung | 60 % |
| BT-03 | I-06 | Betreiber | Betriebswert (Druck, Leckrate, Prüfdatum) | 2 % |
| BT-04 | I-05 | Betreiber | Organisation | 15 % |
| BT-05 | I-05 | Betreiber | Domain des Betreibers (öffentliche Stellen wie dvgw.de, bund.de ausgenommen) | 50 % |
| BT-06 | I-05 | Betreiber | **Betreiberprofil**: Größe („185 Anschlüssen“) + Region (Bundesland, Landkreis, Ort) — threat-model Szenario D | 20 % |

## 4. Messung

**Echte Kette** (Regeln → KI → Platzhalter mit echtem Vault → Angriff), `AttackAfterAnonymisationTests`:

| Dokument | Restrisiko | Ergebnis |
|---|---|---|
| Prüfbericht im Klartext | 100 % | gesperrt (alle Modi) |
| derselbe Bericht anonymisiert | 0 % | freigegeben, auch im KRITIS-Modus |
| Szenario D („185 Anschlüssen in Bayern“, Name geschwärzt) | 22,4 % | **gesperrt** in allen Modi (BT-06 + Ortsname) |

**Alle Prüfkataloge 1–3** (294 Texte, je anonymisiert und dann angegriffen), `AttackCatalogMeasurementTests`:

| Frage | Ergebnis |
|---|---|
| Fehlsperren im Standard-Modus (kein Leck, trotzdem > 10 %) | 3 von 285 (≈ 1 %) — Grenze im Test: ≤ 5 % |
| Fehlsperren im KRITIS-Modus (kein Leck, trotzdem > 1 %) | 10–11 von 285 (≈ 4 %) — Ortsnamen, Uhrzeiten, Organisationen |
| Durchgerutschte Werte bemerkt | **3 von 9** (Seriennummer, Kundennummer, Koordinate) — Untergrenze im Test, darf nur steigen |

Unbemerkt blieben (alle aus dem unabhängigen Prüfkatalog 2): Benutzername nach „Benutzer“, Geburtsjahr „geb. 1979“,
Prüfdatum, Leckrate, Netzabschnitt „HD-07“, Zonen-/Stationsnamen „Nord/Süd/West“. **Der Simulator wurde bewusst
nicht auf diese Sätze abgestimmt** (Katalog-2-Regel aus Phase 5) — sonst sähe die Quote besser aus, ohne mehr zu bedeuten.

**Mutationsprüfung:** 15 absichtlich eingebaute Fehler (Score-Formel, Platzhalterschutz, öffentliche Domains, Region-Bedingung,
Kombinationsschwelle, Doppelzählung …) — **alle 15 werden von den Tests erkannt**. Dabei gefunden und entfernt: zwei
überflüssige Prüfungen im Code; ergänzt: 4 Tests (Doppelzählung, Kombination erst ab 3).

## 5. Nebenbefunde → Nachbesserung Phase 8 (mit Tests)

| Befund | Korrektur |
|---|---|
| „Leiter der Station“ (ohne Namen) und Rollen, deren Ort schon geschwärzt ist, wurden als „Rolle mit Ort“ gemeldet → jedes anonymisierte Dokument hätte Restrisiko gehabt | Rolle zählt nur, wenn ein **ungeschützter Ortsname** folgt; Schlüsselwort allein reicht nicht |
| Das KI-Modell hielt Fachkürzel („Station **GDRM** ⟨Platzhalter⟩“) für Orte | Fachkürzel (GDRM, GDRA, SAV, DN, MOP …) werden am Rand von Orts-/Organisationsfundstellen abgeschnitten |

## 6. Risiken und offene Punkte

| Nr. | Risiko | Bewertung | Umgang |
|---|---|---|---|
| R1 | **Gleiche blinde Flecken**: Der Angriff nutzt dieselben Engines wie die Anonymisierung; was die Erkennung nicht kennt, bemerkt auch der Angriff selten (3/9). | HOCH | Ehrlich gemessen und im Test festgehalten. Verbesserung nur über bessere Erkennung (neuer Katalog nötig, Katalog 2 bleibt unabhängig). Vorschau-Freigabe durch Menschen (Phase 10) bleibt nötig. |
| R2 | **Gewichte geschätzt**, nicht an echten Fällen geeicht | MITTEL | Im Code und hier als Schätzung gekennzeichnet. Eichung mit echten (geschwärzten) Dokumenten von JMX, sobald vorhanden. |
| R3 | **KRITIS sperrt ≈ 4 % saubere Dokumente** (z. B. ein Ortsname = 3 % > 1 %) | MITTEL | Gewollt streng. Phase 10 muss zeigen, *welches* Muster sperrt, und eine begründete, protokollierte Freigabe erlauben (Vier-Augen?) — **Frage an JMX in Phase 10**. |
| R4 | KI-Ergebnis hängt minimal vom Zufallstext der Platzhalter ab (± 1 Fehlsperre je Lauf) | NIEDRIG | Messgrenzen mit Abstand gewählt. |
| R5 | Simulator ist registriert (DI), aber **noch nicht in der Pipeline** | — | Phase 10: `SimulateAsync` → `EnsureAcceptableForMode`, im KRITIS-Modus Pflicht. |
| R6 | Kein Abgleich mit öffentlichen Listen (z. B. Netzbetreiber-Verzeichnis der Bundesnetzagentur) — echtes Betreiberprofil-Matching | NIEDRIG | Würde Internet oder große Offline-Liste brauchen; Kandidat für später. |
| R7 | Präparierter Text könnte Suchmuster ausbremsen | NIEDRIG | Zeitgrenze 2 s je Muster → Abbruch (Fail-Closed). |

## 7. Tests

- `tests/Mascoro.Security.Tests/Attacks/` — 49 Tests mit Test-Engines (Musterkatalog, Score-Formel, jedes Muster, harmlose Texte, Platzhalterschutz, Befunde ohne Klartext, Fail-Closed, Abbruch)
- `tests/Mascoro.Integration.Tests/AttackAfterAnonymisationTests.cs` — echte Kette (Kategorie `Model`)
- `tests/Mascoro.Integration.Tests/AttackCatalogMeasurementTests.cs` — Messung über alle Kataloge (verknüpft, nicht kopiert)
- `DiContainerTests` — Simulator als Singleton mit den echten Engines
- `tests/Mascoro.Core.Tests/Domain/EntityTests.cs` — neue Bedeutung von `RiskScore`
- Gesamt: **579 Tests grün auf Windows (ARM64) und Linux (WSL Ubuntu 24.04, ARM64)**, 0 Warnungen
