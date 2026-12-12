# Vorlage: Datenschutz-Folgenabschätzung (Art. 35 DSGVO) für den Einsatz von Mascoro

> **So benutzen:** Die Abschnitte mit ✎ füllt der Versorger aus. Die technischen Abschnitte sind aus der Mascoro-Dokumentation
> vorausgefüllt; der Versorger prüft sie und passt sie an. Die DSFA ist Pflicht, wenn ein hohes Risiko möglich ist. Bei
> Kundendaten von Versorgern und dem Einsatz neuer Technik (KI) ist das in der Regel anzunehmen (Art. 35 Abs. 1, Muss-Liste
> der Aufsichtsbehörden: „Einsatz von künstlicher Intelligenz“).
>
> Stand der Vorlage: 2026-12-05 (Mascoro Phase 14). Ergänzend: `compliance-matrix.md`.

---

## 1. Beschreibung der Verarbeitung

| Punkt | Inhalt |
|---|---|
| Verantwortlicher | ✎ Name des Versorgers, Anschrift |
| Datenschutz-Beauftragter | ✎ |
| Zweck | Mitarbeiter nutzen externe KI-Dienste (✎ welche: z. B. ChatGPT Enterprise, Microsoft Copilot) für Textarbeit (Zusammenfassen, Formulieren, Prüfen) an Dokumenten, **ohne** personenbezogene oder sicherheitskritische Daten weiterzugeben. |
| Werkzeug | Mascoro (lokale Desktop-Anwendung, Windows/macOS/Linux), Version ✎ |
| Betroffene Personen | Kunden, Anschlussnehmer, Mitarbeiter, Mitarbeiter von Dienstleistern, ✎ |
| Datenarten (Eingabe) | Namen, Anschriften, Telefon, E-Mail, IBAN, Kunden- und Zählernummern; Anlagen- und Netzdaten (Stationen, Drücke, Lage). ✎ besondere Kategorien (Art. 9)? Normalerweise nein; Gesundheitsangaben meldet Mascoro als Risiko-Hinweis. |
| Datenarten (Ausgabe an die KI) | anonymisierter Text, Platzhalter der Form `PV::…`, keine Originalwerte |
| Speicherort | nur das Gerät: verschlüsselte Vault-Datei im Benutzer-Datenordner, Sicherungen ✎ wo |
| Empfänger | externe KI erhält nur anonymisierten Text; ✎ Auftragsverarbeitungsvertrag mit dem KI-Anbieter? |
| Drittland | ✎ Sitz/Server des KI-Anbieters. Personenbezogene Daten gehen durch Mascoro nicht dorthin (siehe 3.1). |
| Speicherdauer | Zuordnungen (Platzhalter ↔ Original): bis zur Löschung durch den Betreiber; Verlauf: ✎ Tage (Standard 90); Audit-Log: dauerhaft (Rechenschaft); Sicherungen: ✎ |

### Ablauf

1. Der Operator wählt ein Dokument aus. Mascoro liest den Text lokal, auch Scans per OCR.
2. Mascoro erkennt personenbezogene und DVGW-Daten (Regeln plus lokales KI-Modell) und ersetzt sie durch signierte Platzhalter.
   Die Zuordnung wird verschlüsselt gespeichert.
3. Ein Angriffstest prüft den Text auf Wieder-Erkennbarkeit. Ist das Restrisiko zu hoch, wird gesperrt; dann muss nachgeschwärzt werden.
4. Erst danach kann der Text kopiert werden. Der Mitarbeiter fügt ihn in die KI ein.
5. Die KI-Antwort wird in Mascoro eingefügt. Nur ein Operator kann die Platzhalter in die Originalwerte zurückwandeln.

## 2. Notwendigkeit und Verhältnismäßigkeit

| Frage | Antwort |
|---|---|
| Rechtsgrundlage der Ausgangsverarbeitung | ✎ (z. B. Art. 6 Abs. 1 b Vertrag, c rechtliche Pflicht, f berechtigtes Interesse) |
| Ist die Weitergabe an die KI nötig? | Personenbezogene Daten werden **nicht** weitergegeben (Datenminimierung durch Pseudonymisierung, Art. 4 Nr. 5, Art. 25). |
| Zweckbindung | Mascoro speichert nur, was für das Zurückwandeln nötig ist; der Verlauf enthält keine Originalwerte und keine Dateinamen. |
| Betroffenenrechte (Auskunft, Löschung) | ✎ Ablauf festlegen. Technisch: Zuordnungen pro Dokument; Löschen überschreibt die Daten (`secure_delete`). |

## 3. Risiken für die Betroffenen und Maßnahmen

### 3.1 Risikobewertung

Eintritt und Schwere: gering / mittel / hoch. Die Werte sind ein Vorschlag; ✎ an den eigenen Einsatz anpassen.

| Nr. | Risiko | Ohne Mascoro | Maßnahmen in Mascoro | Rest-risiko |
|---|---|---|---|---|
| R1 | Personendaten gelangen zum KI-Anbieter (Drittland, Training) | hoch | Erkennung und Platzhalter vor dem Kopieren; Angriffstest mit Sperre; keine Netzwerkfunktion in Mascoro | gering–mittel (Erkennung nie 100 %) |
| R2 | Wieder-Erkennung über Zusammenhang (Rolle + Ort, seltene Werte) | hoch | 27 Angriffsmuster, Schwelle je Modus (max. 10/5/1 % Restrisiko) | gering–mittel |
| R3 | Unbefugte sehen Originalwerte auf dem Gerät | mittel | AES-256-GCM pro Eintrag; nur der Operator besitzt den Schlüssel; automatische Sperre nach 15 min | gering |
| R4 | Gestohlene Vault-Datei wird geknackt | mittel | Argon2id (64 MiB, t=32) ≈ 1 s pro Rateversuch; manipulierte Parameter werden abgelehnt | gering (bei gutem Passwort) |
| R5 | Originalwerte bleiben in der Zwischenablage oder im Zwischenablage-Verlauf | mittel | Markierung „vertraulich“ (Windows: kein Verlauf, keine Cloud; macOS/Linux entsprechend); Leeren nach 60 s | gering |
| R6 | Manipulation der KI-Antwort (falsche Werte zurückgewandelt) | mittel | signierte Platzhalter; fremde oder gefälschte führen zum Abbruch und werden protokolliert | gering |
| R7 | Verlust aller Zuordnungen (Defekt, vergessenes Passwort) | mittel | Sicherung, Vier-Augen-Einspielen, Notfallschlüssel | gering (bei gelebtem Sicherungskonzept) |
| R8 | Fehlende Nachvollziehbarkeit | mittel | manipulationssicheres Audit-Log ohne Inhalte, KRITIS-Bericht mit Prüfanker | gering |
| R9 | Präparierte Datei greift das Gerät an | mittel | Wächter gegen ZIP-/PDF-Bomben und DTD; Fuzzing ohne Befund | gering–mittel (keine Sandbox) |
| ✎ | eigene Risiken | | | |

### 3.2 Organisatorische Maßnahmen des Verantwortlichen ✎

Siehe `compliance-matrix.md` §5 (Checkliste) – dort die erledigten Punkte abhaken und Verantwortliche eintragen.

## 4. Ergebnis

| Punkt | ✎ |
|---|---|
| Restrisiko vertretbar? | ✎ ja / nein, Begründung |
| Konsultation der Aufsichtsbehörde (Art. 36) nötig? | ✎ (nur wenn ein hohes Restrisiko bleibt) |
| Stellungnahme DSB | ✎ |
| Nächste Überprüfung | ✎ Datum (spätestens bei neuer Mascoro-Hauptversion oder neuem KI-Dienst) |
| Freigabe | ✎ Name, Funktion, Datum |
