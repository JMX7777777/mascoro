# Abschlussbericht: Vault-System

**Stand:** 2026-12-04 · **Code:** `src/Mascoro.Security/Vault/` · **Tests:** `tests/Mascoro.Security.Tests/Vault/` (72 Tests)

> **Phasennummer:** Im Masterplan („AI PRIVACY GATEWAY ULTRA ENTERPRISE.md“) ist das Vault-System **Phase 7**,
> in `CLAUDE.md` **Phase 2**. Auf Wunsch wurde der Vault vor der Datei-Engine (Masterplan-Phase 2) umgesetzt.

---

## 1. Lieferumfang gegen Masterplan

| Masterplan-Anforderung | Umsetzung | Nachweis (Tests) |
|---|---|---|
| SQLite | `SqliteVaultRepository` (Microsoft.Data.Sqlite) | `SqliteVaultRepositoryTests` |
| AES-256-GCM | `VaultEncryption` (seit Phase 4 .NET `AesGcm` statt libsodium — siehe file-engine-phase-report.md F1; Nonce 12 B zufällig, Tag 16 B, AAD) | `VaultEncryptionTests` (+ offizieller Prüfvektor) |
| Argon2id | `VaultKeyDerivation` (m=64 MiB, t=32, p=1; Untergrenze 19 MiB / t=3) | `VaultKeyDerivationTests` |
| Mapping | Token ↔ Originalwert, gebunden an Dokument-ID + Entitätstyp | Speichern/Laden/Löschen/Zählen |
| Schlüsselverwaltung | `VaultKeyManager`: zufälliger Master Key, Wrapping, Passwortwechsel | `VaultKeyManagerTests` |
| Backup | `VaultBackup.CreateAsync`: konsistente Kopie, sofort verifiziert | `VaultBackupTests` |
| Recovery | `VaultBackup.RestoreAsync`: nur geprüfte Backups, `.pre-restore`-Kopie | `VaultBackupTests` |
| **Abnahme: Alle Daten verschlüsselt** | Originalwerte nur als AES-256-GCM-Chiffrat; Passwort nie gespeichert | `Original_values_and_password_never_appear_in_the_database_file`, `Backup_file_contains_no_plaintext_values` |

**Ergebnis:** Abnahmekriterium erfüllt. Build: 0 Fehler, 0 Warnungen. Gesamte Suite grün
(Core 49, Security 72, Integration 4).

> Hinweis: „Recovery Engine“ in Masterplan-Phase 11 (Wiederherstellung fehlender Tokens per Embeddings) ist
> etwas anderes als die Vault-Wiederherstellung hier und noch offen.

---

## 2. Quellcode-Analyse und behobene Sicherheitslücken

Alle Fixes per TDD: Test zuerst geschrieben, Fehlschlag aus dem richtigen Grund beobachtet, dann behoben.

| # | Befund | Risiko | Behebung | Test |
|---|---|---|---|---|
| F1 | Gelöschte Einträge blieben in freien SQLite-Seiten lesbar (mit Passwort wiederherstellbar) → Verstoß gegen DSGVO Art. 17 / security-concept.md | **Hoch** | `PRAGMA secure_delete = ON` auf jeder Verbindung | `Deleted_entry_is_physically_removed_from_the_file` |
| F2 | `Open` legte bei falschem Pfad still einen neuen leeren Vault an (verletzt Fail-Closed) | Mittel | Getrennt: `Create` (verweigert vorhandene Datei, räumt bei Fehler auf) / `Open` (legt nie an) | `Opening_a_missing_vault_fails_and_creates_no_file`, `Creating_over_an_existing_file_is_refused_and_leaves_it_untouched` |
| F3 | Keine Untergrenze für Argon2id-Kosten (Vault mit Spielzeug-Parametern möglich) | Mittel | OWASP-Minimum erzwungen (≥ 19 MiB, t ≥ 3), auch bei `with`-Ausdrücken | `Argon2id_parameters_below_OWASP_minimum_are_rejected`, `Argon2id_minimum_cannot_be_bypassed_with_a_with_expression` |
| F4 | libsodium ließ sich auf ARM64 nicht laden (Sodium.Core 1.3.5 ohne win-arm64) | Hoch (Totalausfall) | Sodium.Core 1.4.1 | gesamte Suite läuft auf ARM64 |

Bereits während der Entwicklung abgesichert: Manipulation (vertauschte Chiffrate, geänderte Dokument-ID oder
Entitätstyp) wird erkannt; falsches Passwort, beschädigte Datei und manipulierte Backups führen zum Abbruch,
ohne den bestehenden Vault zu verändern.

---

## 3. Verbleibende Risiken (dokumentiert, nicht in dieser Phase behebbar)

| # | Risiko | Bewertung | Wo es gelöst wird |
|---|---|---|---|
| R1 | **Keine Rollenprüfung**: Löschen, Backup und Restore prüfen keine Rolle (laut CLAUDE.md nur Admin; Restore Vier-Augen) | Hoch | RBAC (Masterplan-Phase 14 / CLAUDE.md-Phase 11), `IRecoveryEngine` (Vier-Augen) |
| R2 | **Kein Schutz gegen Passwort-Raten** (threat-model S-01 fordert Sperre nach 5 Versuchen); Argon2id bremst nur auf ~1 s/Versuch | Mittel | Anwendungsschicht/Login |
| R3 | **Backups enthalten gelöschte Einträge weiter** — Konflikt mit Art. 17, solange alte Backups existieren | Mittel | Aufbewahrungsrichtlinie für Backups (Enterprise-Phase) |
| R4 | **Metadaten sichtbar**: Anzahl, Typen und Dokumentzuordnung der Tokens sind ohne Passwort lesbar (keine Inhalte) | Niedrig | bewusst akzeptiert (Entscheidung „pro Eintrag statt SQLCipher“) |
| R5 | Originalwerte liegen als .NET-`string` im Speicher und können nicht sicher überschrieben werden | Niedrig | `SecureBuffer` (laut project-structure.md vorgesehen) |
| R6 | Kein Austausch des Master Keys selbst (nach Kompromittierung) — erfordert Neuverschlüsselung aller Einträge | Niedrig | spätere Phase |
| R7 | Dateirechte (ACL) der Vault-Datei werden nicht eingeschränkt | Niedrig | Installer/Deployment |
| R8 | Gleichzeitiger Zugriff mehrerer Prozesse: SQLite-Sperrfehler werden nicht in `VaultException` übersetzt | Niedrig | bei Bedarf |
| R9 | `schema_version` wird beim Öffnen noch nicht geprüft (relevant ab dem ersten Formatwechsel) | Niedrig | erste Migration |

---

## 4. Verbesserungsvorschläge

1. Vault in DI registrieren, sobald es einen Login gibt (Passwort ist erst zur Laufzeit bekannt) — z.B. eine `IVaultSession`, die nach dem Login den geöffneten Vault bereitstellt.
2. Automatische Backups mit Aufbewahrungsfrist (löst teilweise R3) — gehört zur App-Steuerung.
3. Audit-Einträge für Vault-Zugriffe (`VAULT_ACCESS`, Löschung, Backup, Restore), sobald das Audit-Repository existiert.
4. Brute-Force-Zähler (R2) gemeinsam mit dem Login umsetzen.

---

## 5. Offene Punkte aus anderen Phasen (beim Abschluss aufgefallen)

- ~~Masterplan-Phase 1 — Abnahme „Anwendung startet fehlerfrei“ nicht erfüllt~~ → **erledigt in Phase 3**
  (startbare WinUI-App + automatischer Rauchtest, siehe `ui-foundation-phase-report.md`).
- `RiskScore.IsAcceptableForMode` wirkt invertiert (Risiko **über** der Schwelle gilt als akzeptabel) — Klärung offen.
- `dotnet test Mascoro.sln` scheitert auf ARM64 (Projektmappe ist x64); Tests pro Projekt starten (siehe CLAUDE.md).
