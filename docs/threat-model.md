# AI Privacy Gateway Ultra Enterprise — Bedrohungsmodell (STRIDE)

**Version:** 1.0  
**Datum:** 2026-12-04  
**Methode:** STRIDE + DREAD-Risikobewertung  
**Status:** Phase 0

---

## 1. Systemgrenze und Vertrauenszonen

```
┌─────────────────────────────────────────────────────────────────┐
│  VERTRAUENSZONE 1: Lokaler Rechner (vollständig kontrolliert)   │
│                                                                 │
│  ┌──────────────┐   ┌──────────────┐   ┌──────────────────┐   │
│  │ Mascoro App     │   │ Vault        │   │ ONNX-Modelle     │   │
│  │ (Avalonia)   │   │ (SQLite AES) │   │ (lokal)          │   │
│  └──────────────┘   └──────────────┘   └──────────────────┘   │
│                                                                 │
│  Datenspeicher: Token-Mapping, Schlüssel, Audit-Log, Config    │
└─────────────────────────────────────┬───────────────────────────┘
                                      │ Ausgehend: Tokenisiertes Dokument
                                      │ Eingehend: KI-Antwort (mit Tokens)
┌─────────────────────────────────────▼───────────────────────────┐
│  VERTRAUENSZONE 2: Netzwerk / Internet (nicht vertraut)         │
│                                                                 │
│  Externe KI-APIs: ChatGPT, Claude, Gemini, ...                 │
└─────────────────────────────────────────────────────────────────┘
```

**Assets (zu schützende Werte):**
1. Original-Dokumente mit Klartextdaten
2. Token-Mapping im Vault (Tokens ↔ Originalwerte)
3. Verschlüsselungsschlüssel (Vault Key)
4. Audit-Log (Nachweis der DSGVO-Konformität)
5. DVGW-Betriebsdaten (Betriebsdruck, Stationsdaten, Netzdaten)
6. Benutzeranmeldedaten

---

## 2. STRIDE-Bedrohungsanalyse

### 2.1 Spoofing (Identitätsfälschung)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| S-01 | Gefälschter Benutzer öffnet Mascoro | Passwort-Brute-Force | Argon2id-gehärtetes Passwort je Konto (~1 s/Versuch); seit Phase 11 ab dem 5. Fehlversuch wachsende Wartezeit (30 s … 15 min, Entscheidung JMX statt harter Sperre — sonst könnte jeder einen Operator aussperren); Fehlversuche werden bei der nächsten Anmeldung angezeigt + protokolliert | HOCH |
| S-02 | Kompromittierter Admin ersetzt Richtlinien | Physischer Zugriff auf Admin-Konto | RBAC + separater Policy-Signing-Key Stand Phase 14: zentrale Richtlinien (PolicyService) noch nicht gebaut — Einstellungen nur pro Vault (Lücke O3 im Phase-14-Bericht). | MITTEL |
| S-03 | KI-Antwort-Spoofing (gefälschte De-Token-Anfrage) | Netzwerk-MITM zwischen Mascoro und KI-API | TLS-Zertifikats-Pinning; Zurückwandeln nur, was exakt im Tresor steht (seit 15b; vorher HMAC) | MITTEL |

### 2.2 Tampering (Manipulation)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| T-01 | Vault-Manipulation (Token-Mapping geändert) | Direkter Dateizugriff auf SQLite | AES-256-GCM: Jede Manipulation bricht Authentifizierung | KRITISCH |
| T-02 | Token-Manipulation in ausgehendem Dokument | Proxy/Schadsoftware auf lokalem Rechner | Seit Phase 15b: Code → Dokument im Tresor, nur exakt gespeicherte Platzhalter werden zurückgewandelt, Reste brechen ab; AAD gegen vertauschte Einträge (vorher HMAC-Signatur pro Token) | HOCH |
| T-03 | Audit-Log-Manipulation | Admin-Zugriffsrechte auf Log-Datei | Append-Only + Chained-Hash (jeder Eintrag referenziert Vorgänger); seit Phase 10 jeder Eintrag HMAC-signiert (Schlüssel aus Vault-Passwort) — Ändern/Entfernen/Einfügen/Vertauschen fällt auf; Abschneiden der neuesten Einträge seit Phase 12 über den Prüfanker im KRITIS-Bericht (außerhalb von Mascoro abgelegt) erkennbar — Test mit direktem Dateizugriff Seit Phase 14: ein geleertes laufendes Log eines Konten-Vaults gilt als nicht intakt (R3 aus Phase 13). | HOCH |
| T-04 | ONNX-Modell-Austausch (Trojanisches Modell) | Schreibzugriff auf models/ Verzeichnis | SHA-256-Prüfsumme aller Modelldateien vor dem Laden (umgesetzt Phase 8, `NerModelFiles`); bei Abweichung Abbruch | HOCH |
| T-05 | Konfigurations-Manipulation | Direkter Dateizugriff | Verschlüsselte + signierte Konfigurationsdateien Stand Phase 14: keine Konfigurationsdatei vorhanden — Einstellungen liegen verschlüsselt/signiert im Vault oder fest im Code; zentrale Richtlinien offen (O3). | MITTEL |

### 2.3 Repudiation (Abstreitbarkeit)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| R-01 | Benutzer streitet Anonymisierungsvorgang ab | Fehlender Nachweis | Tamper-evident Audit-Log mit Zeitstempel + Benutzer-ID | HOCH |
| R-02 | Admin bestreitet Richtlinienänderung | Fehlende Rückverfolgbarkeit | Jede Policy-Änderung signiert + geloggt | MITTEL |

### 2.4 Information Disclosure (Datenleck)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| I-01 | Klartextdaten verlassen Netzwerk | Fehler in Token-Pipeline | Fail-Closed: Wenn TokenEngine Fehler → Abbruch, kein Versand Seit Phase 14: unsichtbare Formatzeichen werden gleich nach dem Lesen entfernt (getarnte Werte, Trojan Source); kein Mascoro-Baustein darf eine Netzwerk-Bibliothek einbinden (Test `OfflineGuaranteeTests`). | KRITISCH |
| I-02 | Vault-Datei wird kopiert/exfiltriert | Physischer oder Remote-Zugriff auf Disk | AES-256-GCM: Datei ohne Schlüssel wertlos | KRITISCH |
| I-03 | Klartextleak in Logs | Falsche Log-Konfiguration | Logging-Interceptor: Keine PII in Logs; Logs verschlüsselt | HOCH |
| I-04 | Speicher-Dump (RAM-Analyse) | Admin-/Kernel-Zugriff | SecureString für Klartextwerte; Speicher nach Verwendung löschen | HOCH |
| I-05 | Implizite Re-Identifikation durch Kontext | Kontext-Kombination in KI-Prompt | SemanticPrivacyEngine + AttackSimulator erkennen Risiko | HOCH |
| I-06 | DVGW-Daten erkennbar durch Muster | Strukturierte Betriebsdaten mit typischen Wertebereichen | DvgwEngine tokenisiert Betriebsdrücke, Leckraten etc. | HOCH |
| I-07 | Klartextdaten in Temp-Dateien | Betriebssystem-Paging / Temp | Verarbeitung nur im RAM; keine Temp-Dateien | MITTEL |

### 2.5 Denial of Service (Verfügbarkeitsangriffe)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| D-01 | Vault-Korruption (kein Recovery) | Disk-Fehler / Schadsoftware | Seit Phase 13: verschlüsselte Sicherung durch Admin (offline ablegen, Prüfsumme), Wiederherstellung nur zu zweit (Admin + Operator) nach voller Prüfung (Originale, Audit-Kette, Log nicht leer); alter Vault bleibt als Kopie; auch vom Anmeldebildschirm aus. Rest-Risiko: Sicherung nur mit Operator-Passwort der Sicherung nutzbar (Bericht R1) Seit Phase 14: beschädigte Datei → verständliche Meldung mit Hinweis auf Wiederherstellung statt Absturz (500 Zufalls-Schäden ohne Befund). | HOCH |
| D-02 | Riesige Dokumente überlasten OCR/NER | Speziell präparierte Dateien | Dateigrößen-Limit; Chunk-basierte Verarbeitung; Timeout Seit Phase 14: Fuzzing aller Datei-Leser ohne Befund; Obergrenzen für Argon2id-Parameter (manipulierte Vault-Datei kann die Anmeldung nicht mehr lahmlegen); feindliche KI-Antworten werden in Millisekunden abgelehnt. | MITTEL |
| D-03 | Vault-Schlüssel vergessen (Ausfall) | Benutzer verliert Passwort | Seit Phase 11 eigene Konten: ein vergessenes Passwort betrifft nur ein Konto; der letzte Operator ist nicht löschbar. **Alle** Operator-Passwörter weg: seit Phase 13 **Notfallschlüssel** in zwei Teilen für zwei Personen (Erstellen mit Operator-Zeugen; Benutzen = Admin + beide Teile → neues Operator-Konto; ein Teil allein nutzlos, Prüfsumme gegen Tippfehler, protokolliert) | MITTEL |

### 2.6 Elevation of Privilege (Rechteausweitung)

| ID | Bedrohung | Angriffspfad | Gegenmaßnahme | Risiko |
|---|---|---|---|---|
| E-01 | Viewer-Rolle liest Klartextdaten | Rolle falsch konfiguriert | Seit Phase 11 Schlüssel-Trennung: Viewer und Admin besitzen den Schlüssel für Originalwerte gar nicht; Rolle + Name sind im Konto mitauthentifiziert; ein selbstgebautes Admin-/Operator-Konto scheitert am fehlenden Schlüssel (Tests mit Dateizugriff) | HOCH |
| E-02 | Schadsoftware übernimmt Mascoro-Prozess | DLL-Injection / Memory-Exploit | Prozess-Isolation; Code-Signing; .NET Trimming | MITTEL |
| E-03 | Manipuliertes Dokument löst Code-Ausführung aus | Präparierte DOCX/PDF | Sanitization vor Parsing; keine Makros; keine aktiven Inhalte | HOCH |

---

## 3. Kritischste Bedrohungen (Top 5)

| Rang | Bedrohung | Begründung |
|---|---|---|
| 1 | **I-01 — Fail-Open** | Wenn Tokenisierung fehlschlägt und Klartext rausgeht: sofortiger DSGVO-Verstoß |
| 2 | **T-01 — Vault-Manipulation** | Kompromittierter Vault = alle historischen Originaldaten exponiert |
| 3 | **I-02 — Vault-Exfiltration** | Physischer Zugriff auf Disk = alle Token-Mappings kompromittiert |
| 4 | **I-05 — Re-Identifikation** | Auch ohne direkte PII kann KI Betreiber/Person ableiten |
| 5 | **S-01 — Passwort-Brute-Force** | Einziges Tor zum Vault bei lokalem Zugriff |

---

## 4. Angriffsszenarien (konkret)

### Szenario A: "Der neugierige KI-Anbieter"
Ein Benutzer schickt einen Prüfbericht über eine Gasdruckregleranlage an ChatGPT. Ohne Mascoro enthält dieser: Stationsname, GPS-Koordinaten, Betriebsdruck 4,0 bar, Prüfdruck 6,0 bar, letzter Prüfungsdatum, Prüfer-Name.  
**Mascoro-Schutz:** DvgwEngine tokenisiert Betriebsdruck, Stationsname, Netzdaten. DsgvoEngine tokenisiert Prüfer-Name. MetaSanitizer entfernt Datei-Metadaten. AttackSimulator prüft ob GPS noch ableitbar.

### Szenario B: "Der gestohlene Laptop"
Laptop eines Operators wird gestohlen. Mascoro-Vault liegt auf Disk.  
**Mascoro-Schutz:** Vault ist AES-256-GCM verschlüsselt. Ohne Argon2id-Passwort ist der Inhalt wertlos. Brute-Force durch Argon2id extrem langsam (>1 Sekunde/Versuch).

### Szenario C: "Die manipulierte KI-Antwort"
Ein MITM-Angriff ersetzt Tokens in der KI-Antwort, um falsche Originaldaten einzuschleusen.  
**Mascoro-Schutz:** Zurückgewandelt wird nur, was genau so im Tresor steht und zum Dokument gehört; erfundene oder veränderte Platzhalter brechen ab → Fehler, kein stiller Datenfehler. Restrisiko seit Phase 15b (lesbares Format ohne Signatur): Ein Angreifer kann einen *anderen gültigen* Platzhalter desselben Dokuments einsetzen (z. B. „Person 2“ statt „Person 1“) — falsch zugeordnet, aber kein Leck fremder Daten.

### Szenario D: "Kontext-Reidentifikation"
Benutzer anonymisiert Namen und Adressen, schickt aber "Betreiber einer Gasdruckreglerstation mit 185 Anschlüssen in Bayern, Leckrate 0,003%". Wenige Betreiber passen auf dieses Profil.  
**Mascoro-Schutz:** SemanticPrivacyEngine erkennt implizite Identifikatoren. AttackSimulator versucht aktiv Betreiberableitung (Muster BT-06 „Größe + Region“, Phase 9: dieses Beispiel ergibt nach dem Schwärzen 22 % Restrisiko → gesperrt). Risikoscore wird angezeigt.

---

## 5. Externe Abhängigkeiten und deren Risiken

| Abhängigkeit | Risiko | Mitigierung |
|---|---|---|
| TasmanianDevil NuGet | Supply-Chain-Angriff | NuGet-Paket-Signing prüfen; Hash-Pinning |
| Tesseract OCR | Kompromittiertes Binär | Prüfsumme beim Build |
| ONNX-Modell (BERT-NER, Xenova/Davlan) | Trojanisches Modell | SHA-256 + feste Revision von Hugging Face, im Code festgenagelt |
| SQLitePCL.raw | Veraltete Version mit CVE | Dependabot / NuGet-Audit |
| libsodium-net | Kryptobibliothek mit Bug | Nur verifizierte Versionen; HSM-Option für Zukunft |

---

## 6. DSGVO-spezifische Risiken

| Risiko | Art. DSGVO | Mitigierung |
|---|---|---|
| Klartextübermittlung an KI-Anbieter | Art. 44 (Drittlandübermittlung) | Fail-Closed Token-Pipeline |
| Fehlende Löschbarkeit von Token-Mappings | Art. 17 (Recht auf Vergessen) | Vault-Delete-API pro Benutzer/Dokument |
| Fehlender Nachweis der Anonymisierung | Art. 5(2) (Rechenschaftspflicht) | Tamper-evident Audit-Log |
| Re-Identifikation durch KI-Anbieter | Art. 4(1) (Definition PBD) | AttackSimulator + SemanticEngine |
