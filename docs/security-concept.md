# AI Privacy Gateway Ultra Enterprise — Sicherheitskonzept

**Version:** 1.0  
**Datum:** 2026-12-04  
**Prinzipien:** Zero Trust · Privacy by Design · Security by Design · Offline First  
**Status:** Phase 0

---

## 1. Zero Trust Architektur

### Grundsatz
> "Never trust, always verify."  
Kein Modul vertraut einem anderen blind — auch nicht innerhalb derselben Applikation.

### Umsetzung

| Prinzip | Konkrete Maßnahme |
|---|---|
| **Explizite Verifikation** | Jede Inter-Modul-Nachricht wird durch den `ZeroTrustValidator` geprüft |
| **Minimale Rechte** | Jedes Modul bekommt nur die Daten, die es für seine Aufgabe braucht |
| **Fail Closed** | Jede Unsicherheit → Abbruch, keine stille Weiterleitung von Klartextdaten |
| **Kein implizites Vertrauen** | Auch lokale Dateisystemzugriffe werden durch Policy-Engine gefiltert |

### Zero Trust Inter-Modul-Kommunikation

```
[DocumentProcessor]
       │
       │ Ruft FileEngine auf mit: Auftrag-ID + Pfad
       ▼
[ZeroTrustValidator]
   ✓ Ist DocumentProcessor berechtigt, FileEngine aufzurufen?
   ✓ Ist der Pfad innerhalb erlaubter Verzeichnisse?
   ✓ Hat der aktuelle Benutzer die nötige Rolle?
       │
       ▼
[FileEngine] → liefert nur: strukturierten Text, keine Klartextpasswörter, kein RAM-Dump
```

---

## 2. Privacy by Design (7 Grundsätze nach Ann Cavoukian)

| Grundsatz | Mascoro-Umsetzung |
|---|---|
| **1. Proaktiv, nicht reaktiv** | Tokenisierung findet VOR jeder Ausgabe statt — kein nachträgliches Filtern |
| **2. Privacy als Standard** | Default: maximale Anonymisierung. Benutzer muss aktiv Ausnahmen konfigurieren |
| **3. Privacy in das Design eingebettet** | TokenEngine ist kein optionales Plugin, sondern Pflicht-Schritt in der Pipeline |
| **4. Vollständige Funktionalität** | Anonymisierung schränkt Nützlichkeit nicht ein — KI-Antwort wird vollständig wiederhergestellt |
| **5. Ende-zu-Ende-Sicherheit** | Daten verschlüsselt von Einlesen bis Speichern im Vault |
| **6. Sichtbarkeit und Transparenz** | Audit-Log zeigt jeden Schritt; PrivacyReviewView zeigt erkannte Entitäten |
| **7. Respekt vor dem Benutzer** | RBAC: Jeder sieht nur, was er für seine Rolle braucht |

---

## 3. Kryptografische Maßnahmen

### 3.1 Vault-Verschlüsselung

```
Benutzerpasswort + Salt (16 Byte, CSPRNG)
         │
         ▼
   Argon2id (m=64 MiB, t=32, p=1)  → Wrapping-Schlüssel
         │
         ▼
   entpackt zufälligen Master Key (256 Bit, siehe §3.4)
         │
         ▼
   HKDF-SHA256("vault-enc")        → 256-Bit Vault-Schlüssel
         │
         ▼
   AES-256-GCM pro Vault-Eintrag (.NET AesGcm / Betriebssystem-Krypto; libsodium bot es nicht auf allen Geräten)
   (Nonce: 12 Byte, zufällig, pro Verschlüsselungsoperation;
    AAD = Token || Dokument-ID || Entitätstyp)
         │
         ▼
   Authentifizierter Chiffrattext + 128-Bit Auth-Tag
```

**Argon2id-Parameter-Begründung** (Entscheidung Phase 2, 2026-12-04):
- `m=64 MiB`: Brute-Force auf GPU/ASIC extrem teuer
- `t=32`: ~1 Sekunde auf dem Referenzgerät (ARM64-Laptop, gemessen 0,95 s); `t=3` lag nur bei ~0,1 s
- `p=1`: libsodium (`crypto_pwhash`) unterstützt keine Parallelität > 1
- Salt 16 Byte: fest durch libsodium (`crypto_pwhash_SALTBYTES`)
- Salt und Parameter werden im Vault (Tabelle `meta`) gespeichert → spätere Anhebung bricht alte Vaults nicht

**Verschlüsselung pro Eintrag statt pro SQLite-Seite** (Entscheidung Phase 2): Seitenverschlüsselung würde SQLCipher
erfordern und nicht über libsodium laufen. Pro Eintrag ist nur der Originalwert verschlüsselt; Token-Strings,
Dokument-IDs und Entitätstypen bleiben lesbar, sind aber über die AAD mit-authentifiziert (Manipulation → Fehler).
Restrisiko: Ein Angreifer mit Dateizugriff sieht Anzahl, Typen und Dokumentzuordnung der Tokens (keine Inhalte).

### 3.2 Platzhalter-Format (seit Phase 15b: lesbar, Entscheidung JMX 2026-12-05 „Format A“)

```
Platzhalter = "[" Bezeichnung " " Nummer " · " Code "]"      z. B. [Person 1 · K7Q2], [Geschützte Stelle 3 · 0ABZ]

Bezeichnung = feste deutsche Bezeichnung je Entitätstyp (PlaceholderFormat.Label)
Nummer      = 1–99999, pro Dokument und Bezeichnung in Reihenfolge des ersten Vorkommens
Code        = 4 Zeichen Crockford-Base32 (ohne I L O U), Kryptographie-Zufall, pro Tresor eindeutig
              (Tabelle documents: code → Dokument-ID)

Eigenschaften:
- Lesbar: Mensch und KI verstehen, worum es geht → bessere KI-Antworten, weniger verstümmelte Platzhalter
- Dokumentgebunden: Code → Dokument im Tresor; ein Platzhalter eines anderen Dokuments wird abgelehnt
- Manipulation: Zurückgewandelt wird nur, was GENAU so im Tresor steht. Erfundene Nummern/Codes, übersetzte
  Bezeichnungen, Reste („[Person 1 · K7“) → Abbruch (Fail-Closed). Vertauschte Tresor-Einträge erkennt die
  AES-GCM-Verschlüsselung mit Zusatzdaten (Platzhalter || Dokument-ID || Typ).
- Keine Signatur mehr im Text (früher PV::<UUIDv7>::<HMAC>, 64 Zeichen). Der Schlüssel „token-mac“ bleibt in den
  Schlüsselsätzen, ist aber ungenutzt (kein Umbau der Konten).
- Restrisiko: Ohne Signatur kann ein Platzhalter aus Tresor A in Tresor B zufällig auf ein Dokument mit gleichem
  Code treffen (Wahrscheinlichkeit ≈ Zahl der Dokumente in B / 1 Mio.); dann setzt B dessen Original ein.
  Ausgeschlossen, wenn das Dokument beim Zurückholen gewählt ist.
- Gleicher Wert + Typ im selben Dokument → gleicher Platzhalter; in anderen Dokumenten anderer Code
- Reparatur (Phase 13): fehlende/andere Klammern, anderes Trennzeichen, Leerraum, Großschreibung, breite Zeichen,
  Markdown, fehlender Code (nur mit eindeutigem Dokument) — nie geraten
- Fail-Closed beim Zurückwandeln: unbekannter, beschädigter, manipulierter oder fremder Platzhalter → Abbruch
```

### 3.3 Audit-Log-Integrität

```
Eintrag_N enthält:
  - Zeitstempel (UTC, monoton)
  - Benutzer-ID
  - Aktion (z.B. "TOKENIZE", "DETOKENIZE", "VAULT_ACCESS")
  - Dokumenthash (SHA-256)
  - Hash des Vorgänger-Eintrags (Eintrag_N-1)
  - HMAC über alle obigen Felder

→ Tamper-Evident: Jede nachträgliche Änderung bricht Kettenintegrität
→ Append-Only: Datenbank-Trigger verhindert UPDATE/DELETE auf Audit-Tabelle

Umsetzung Phase 10 (`Mascoro.Security/Audit/SqliteAuditLog.cs`): Tabelle `audit` in der Vault-Datei; der Hash jedes
Eintrags IST der HMAC (über laufende Nummer, Kennung, Zeit, Ereignis, Dokument-ID, Vorgänger-Hash, Benutzer, Details);
Benutzer + Details zusätzlich verschlüsselt; Zeit nie rückwärts. Bekannte Grenze: Abschneiden der neuesten Einträge
und Einspielen einer alten Sicherung erkennt die Kette allein nicht (→ externer Anker, Phase 12/13).

Seit Phase 12 (`Mascoro.Application/Audit/`): **Prüfanker** = Anzahl der Einträge + Hash des letzten Eintrags im ganzen Log,
Format `MASCORO-ANKER-1-<Anzahl>-<Hash>`. Er steht in jedem KRITIS-Bericht, der außerhalb von Mascoro abgelegt wird. Beim
nächsten Bericht eingefügt, muss genau dieser Eintrag noch an derselben Stelle stehen — sonst Warnung (abgeschnitten,
umgeschrieben oder alte Sicherung). Grenze: schützt nur ab dem Zeitpunkt des abgelegten Ankers und nur, wenn ihn jemand
wieder einfügt; was zwischen zwei Berichten am Ende abgeschnitten wird, bevor ein Anker existiert, bleibt unentdeckt.
```

### 3.4 Schlüsselhierarchie

**Seit Phase 11 (Entscheidung JMX): eigene Konten mit Schlüssel-Trennung** — `src/Mascoro.Security/Vault/VaultAccounts.cs`, `VaultKeySet.cs`.

```
Einrichten: Master Key (256 Bit, zufällig) → HKDF-Unterschlüssel → Master Key wird VERGESSEN (nirgends gespeichert)

Konto (Tabelle accounts): Argon2id(eigenes Passwort, eigenes Salt) → Wrapping-Schlüssel
   verschlüsselt (AES-256-GCM, AAD = "mascoro-account-v1|name|rolle") NUR die Unterschlüssel der Rolle:

   Unterschlüssel           Zweck                         Operator  Admin  Viewer
   HKDF("vault-enc")        Originalwerte, gelernte Begriffe ✔        –      –
   HKDF("token-mac")        (seit Phase 15b ungenutzt)       ✔        –      –
   HKDF("audit-mac")        Audit-Log signieren              ✔        ✔      ✔
   HKDF("audit-enc")        Audit-Log verschlüsseln          ✔        ✔      ✔
   HKDF("history-enc")      Verlauf (anonymisierte Texte)    ✔        ✔      ✔
   HKDF("account-admin")    Nachweis „ist Admin“             –        ✔      –
   HKDF("config-mac")       Paket-Einstellungen signieren    ✔        ✔      –

Anmelden: Paket entschlüsseln + Schlüsselumfang muss genau zur Rolle passen (sonst Ablehnung).
Neuer Operator: Admin + angemeldeter Operator als Zeuge (nur er hat vault-enc/token-mac) — Vier-Augen.
Passwortwechsel: nur das eigene Paket wird neu verpackt.
Fehlversuche: ab dem 5. in Folge Wartezeit 30 s, verdoppelt, höchstens 15 min (Entscheidung JMX).
```

Die frühere Form mit **einem** Master-Passwort (unten) gibt es nur noch für Tests und Werkzeuge (`internal`):

```
Passwort: Argon2id(Passwort, Salt) → Wrapping-Schlüssel
   │        verschlüsselt (AES-256-GCM) nur den Master Key → meta.wrapped_master_key
   ▼
Ebene 0: Master Key (256 Bit, zufällig beim Anlegen, ändert sich nie)
   │
   ├── Ebene 1a: HKDF("vault-enc") → Vault Encryption Key
   ├── Ebene 1b: HKDF("token-mac") → Token MAC Key
   ├── Ebene 1c: HKDF("audit-mac") → Audit Log MAC Key
   ├── Ebene 1c': HKDF("audit-enc") → verschlüsselt Benutzer + Details im Audit-Log (Phase 10)
   └── Ebene 1d: HKDF("config-enc") → Config Encryption Key

Rotation: Passwort (und Argon2id-Kosten) können gewechselt werden ohne Vault-Neuverschlüsselung
(Wrapping-Schlüssel-Prinzip, umgesetzt in VaultKeyManager.ChangePasswordAsync, Phase 2):
neues Salt + neuer Wrapping-Schlüssel, Master Key und alle Einträge bleiben unverändert.
Nicht abgedeckt: Austausch des Master Keys selbst (z.B. nach Kompromittierung) — erfordert
Neuverschlüsselung aller Einträge und ist noch nicht umgesetzt.
```

---

## 4. Fail-Closed Mechanismus

**Zentralstes Sicherheitsprinzip:** Wenn irgendetwas in der Anonymisierungspipeline fehlschlägt, wird der Vorgang **abgebrochen** — niemals wird ein unvollständig anonymisiertes Dokument ausgegeben.

```csharp
// Pseudocode: PrivacyOrchestrator.ProcessDocument()
var result = await _dsgvoEngine.DetectAsync(document);
if (!result.IsSuccess || result.ConfidenceScore < _policy.MinConfidence)
{
    _auditService.Log(AuditEvent.PrivacyCheckFailed, document.Id);
    throw new PrivacyPipelineException("Anonymisierung unvollständig — Abbruch.");
    // NIEMALS: return partiallyAnonymizedDocument;
}
```

**Fail-Closed Prüfpunkte:**
1. FileEngine: Dateiformat nicht erkannt → Abbruch
2. DsgvoEngine: Erkennungsquote < Schwellwert → Abbruch + Warnung
3. TokenEngine: kein freier Code oder Speichern fehlgeschlagen → Abbruch
4. Vault: Speicherung fehlgeschlagen → Abbruch (kein Token ohne Mapping)
5. Validierungsschritt: Post-Tokenisierungscheck findet noch PII → Abbruch
   (Phase 10: AttackSimulator auf genau den Ausgabetext; zu hohes Restrisiko → **Sperre**, Zuordnungen werden gelöscht,
   der Bediener kann nachschwärzen — eine Sperre lässt sich nicht übergehen)
6. Audit-Log: Freigabe nicht protokollierbar → keine Freigabe

---

## 5. Sicherheitsmodell nach Modus

| Modus | Zielgruppe | Anonymisierungstiefe | Fail-Closed-Schwelle |
|---|---|---|---|
| **Standard** | Allgemeine Bürodokumente | DSGVO-PII | 90% Konfidenz |
| **Erweitert** | Verträge, interne Berichte | DSGVO-PII + Betriebsdaten | 95% Konfidenz |
| **Kritische Infrastruktur** | DVGW-Betriebsdaten, KRITIS | DSGVO + DVGW + Semantisch | 99% Konfidenz + AttackSimulator Pflicht |

Im Modus "Kritische Infrastruktur" ist der AttackSimulator **keine Option**, sondern **Pflichtschritt**. Ein Dokument mit Risikoscore > Schwellwert wird **nicht freigegeben**.

**Schutztiefe (Entscheidung JMX, Phase 10):** Abweichend von der Tabelle schützt **jeder** Modus alles
(DSGVO + DVGW + KI) und der AttackSimulator läuft immer. Die Modi unterscheiden sich nur im zulässigen Restrisiko.

**Bedeutung des Scores (Entscheidung JMX, Phase 9):** Der AttackSimulator liefert das **Restrisiko** (0 = nichts zu finden,
1 = sicher identifizierbar). Die Schwelle eines Modus ist die geforderte Sicherheit; zulässig ist also höchstens
1 − Schwelle: **10 %** (Standard), **5 %** (Erweitert), **1 %** (KRITIS). Umgesetzt in `RiskScore.EnsureAcceptableForMode`.

---

## 6. Secure Coding Guidelines

### 6.1 Klartextdaten im Speicher

```csharp
// FALSCH:
string originalValue = "Max Mustermann";
// Verbleibt in GC-managed Heap, ggf. im RAM-Dump

// RICHTIG:
using var secureString = new SecureBuffer(Encoding.UTF8.GetBytes("Max Mustermann"));
// Nach Verwendung:
secureString.Clear(); // Überschreibt Speicher mit Nullen
```

### 6.2 Keine PII in Log-Ausgaben

```csharp
// FALSCH:
_logger.LogInformation("Verarbeite Dokument von {Author}", document.Author);

// RICHTIG:
_logger.LogInformation("Verarbeite Dokument {DocumentId}", document.Id.ToSafeString());
```

### 6.3 Zufallszahlenerzeugung

```csharp
// IMMER: Kryptografisch sichere Zufallszahlen
var nonce = new byte[12];
RandomNumberGenerator.Fill(nonce); // System.Security.Cryptography

// NIEMALS: Random, Math.Random, Environment.TickCount
```

---

## 7. RBAC-Modell

| Rolle | Darf | Darf nicht |
|---|---|---|
| **Admin** | Richtlinien verwalten, Benutzer verwalten, Vault-Backup, Audit-Log lesen | Tokens de-tokenisieren (Trennung von Zuständigkeiten) |
| **Operator** | Dokumente anonymisieren, De-Tokenisieren, eigene Audit-Einträge lesen | Andere Benutzer verwalten, Richtlinien ändern |
| **Viewer** | Tokenisierte Dokumente lesen | Originalwerte sehen, De-Tokenisieren |

**Implementierung (Phase 11):** RBAC auf drei Ebenen:
1. UI-Ebene: Die Navigation zeigt nur die Bereiche der Rolle (Operator: Anonymisieren, Zurückwandeln, Verlauf, Mein Konto;
   Admin: Verlauf, Konten; Viewer: Verlauf, Mein Konto)
2. Application-Ebene: Anonymisieren und Zurückwandeln prüfen die Rolle der angemeldeten Sitzung; Ablehnung → `AccessDenied` im Audit-Log
3. **Schlüssel-Ebene** (statt „Row-Level Security über Views“ — SQLite kennt keine Benutzerrechte): Jede Rolle besitzt nur ihre
   Unterschlüssel (§3.4). Ohne Schlüssel hilft weder Dateizugriff noch ein verändertes Programm.

Zusätzlich: Viewer sehen den **Verlauf** der freigegebenen, anonymisierten Texte (verschlüsselt im Vault, ohne Dateinamen).
Automatische Sperre nach 15 Minuten ohne Eingabe (Schlüssel werden überschrieben). Zurückgewandelter Text wird nach dem Kopieren
nach 60 s aus der Zwischenablage entfernt, falls er dort noch steht.
Seit Phase 12: **Audit-Log in der Oberfläche** — Admin sieht alle Einträge, exportiert CSV (mit Benutzernamen, nur intern;
Formel-Anfänge entschärft gegen CSV-Injection) und erstellt den **KRITIS-Bericht** (HTML, nur Kennzahlen, mit Prüfanker);
Operator sieht und exportiert nur die eigenen Einträge („Mein Protokoll“); Viewer: kein Zugriff (wird protokolliert).
Lesen, Export und Bericht stehen selbst im Audit-Log.
Seit Phase 13: **Sicherung** nur durch Admin (Passwort erneut eingeben; Datei bleibt verschlüsselt, Unix-Rechte 600);
**Wiederherstellung** nur zu zweit — ein Admin und ein Operator, angemeldet an der Sicherung —, nach Prüfung von Originalen,
Audit-Kette und Verlauf; zwei `VaultRestored`-Einträge. **Notfallschlüssel**: verpackt die Operator-Schlüssel, zwei Teile
(XOR-geteilt) für zwei Personen; nur Admin + beide Teile legen einen neuen Operator an. **Verlauf**: Aufbewahrungsfrist
(Standard 90 Tage, nur Admin änderbar), Löschen bei jeder Anmeldung, protokolliert (`HistoryPurged`); das Audit-Log wird nie gelöscht.
Seit Phase 15d: **Gelernte Begriffe** (Tabelle `learned_terms`): vom Operator zusätzlich markierte Werte, beim Freigeben gemerkt,
verschlüsselt mit `vault-enc` (AAD = `mascoro-learned-v1|id|gelernt`) — nur Operatoren sehen, löschen oder nutzen sie; der
Angriffstest kennt sie nicht als Klartext. Nur hinzufügen (keine Ausnahmeliste), nie bei Sperre. „Zuletzt gesehen“ liegt offen,
damit das **Vergessen nach 365 Tagen ohne Treffer** bei jeder Anmeldung läuft (alle Rollen, ohne Schlüssel). Audit `TermLearned`/
`TermForgotten` nur mit Anzahl und Grund.
Seit Phase 15g: **Obergrenzen** gegen Fluten der Liste — höchstens 10.000 Begriffe, je 3–200 Zeichen. Darüber merkt Mascoro sich nichts
Neues (nie schwächer als vorher; das Freigeben läuft weiter). Das Erkennen bleibt auch mit 10.000 Begriffen schnell (Test: 1 MB Text < 2 s).
Seit Phase 15e: **Branchenpakete und eigene Begriffe** (Meta-Schlüssel `detection_config` + `detection_config_mac`): Paketwahl,
eingespielte Pakete und eigene Begriffe als JSON, signiert mit HMAC-SHA256(`config-mac`, „mascoro-config-v1|“ + JSON). Die Einrichtung
schreibt immer einen Eintrag — fehlt er später oder stimmt die Signatur nicht, bricht das Schützen ab (Fail-Closed, „verändert“).
Nicht verschlüsselt: Pakete sind Branchenwissen, keine Personendaten. Muster nur mit `RegexOptions.NonBacktracking` (lineare Laufzeit,
keine Rückverweise/Vor-/Rückschau) plus Zeitlimit; Muster, die leeren Text treffen, werden abgewiesen; Paketdatei ≤ 1 MB, ≤ 500 Muster.
Pakete schalten und einspielen nur Admin, eigene Begriffe Admin und Operator; Audit `ConfigurationChanged` nur mit Paketkennung bzw.
Anzahl. **Grenze:** Eine ältere, gültig signierte Fassung zurückzuspielen erkennt die Signatur nicht (wie bei jeder Sicherung).
Paket-Bezeichnungen erscheinen in Markierungen (`[Aktenzeichen 1 · K7Q2]`); verändert die KI eine solche Markierung so, dass sie nicht mehr
sicher erkannt wird, bricht das Zurückholen ab, sobald der Code des Dokuments außerhalb einer erkannten Markierung steht.

---

## 8. Secure Development Lifecycle

| Phase | Maßnahme |
|---|---|
| **Design** | Threat Model (dieses Dokument) vor Implementierung |
| **Entwicklung** | Secure Coding Guidelines; Code-Reviews mit Sicherheitsfokus |
| **Testing** | Automatisierte Sicherheitstests (umgesetzt in Phase 14): Fuzzing aller Datei-Leser, getarnte Eingaben, feindliche KI-Antworten, manipulierte und beschädigte Vault-Dateien, Offline-Garantie — `docs/phase-reports/security-tests-phase-report.md` |
| **Build** (seit Phase 14) | Alle Sicherheitsregeln der .NET-Codeanalyse (`AnalysisModeSecurity=All`) + `TreatWarningsAsErrors` → unsichere Muster brechen den Build ab |
| **Build** | Code-Signing aller Assemblies; NuGet-Package-Hashing |
| **Release** | Installer signiert; Checksumme veröffentlicht |
| **Betrieb** | Automatisches Backup; Audit-Log-Überwachung; Schlüsselrotation |

---

## 9. DSGVO-Compliance-Nachweise

Ausführliche Nachweis-Matrix (DSGVO, NIS2/BSIG, ISO 27001/27019, B3S WA / W 1060) mit Testnachweisen und Betreiber-Pflichten:
`docs/compliance/compliance-matrix.md`; DSFA-Vorlage: `docs/compliance/dsfa-vorlage.md` (Phase 14).

| Anforderung | Nachweis durch Mascoro |
|---|---|
| Art. 5(1)(f) — Integrität und Vertraulichkeit | AES-256-GCM Vault, Fail-Closed Pipeline |
| Art. 5(2) — Rechenschaftspflicht | Tamper-Evident Audit-Log |
| Art. 17 — Recht auf Löschung | Vault-Delete-API löscht Token-Mapping (Originalwert nicht mehr wiederherstellbar) |
| Art. 25 — Privacy by Design | Tokenisierung als Pflichtschritt, Default-Maximum-Anonymisierung |
| Art. 32 — Technische Maßnahmen | AES-256-GCM, Argon2id, HMAC-SHA256, RBAC |
| Art. 44 — Drittlandübermittlung | Kein Klartextdaten verlassen Netzwerk (Fail-Closed) |
