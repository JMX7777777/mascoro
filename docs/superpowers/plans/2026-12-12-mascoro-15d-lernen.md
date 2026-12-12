# Phase 15d — Selbstlernend: übersehene Werte merken — Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (keine Subagents, Entscheidung JMX). Steps use checkbox (`- [ ]`) syntax.

**Ziel:** Markiert der Bearbeiter beim Schützen einen übersehenen Wert („auch schützen“) und wird der Text freigegeben, erkennt
Mascoro diesen Wert künftig von selbst — auch als „Müllers“ oder „müller“. Der Schutz wird dadurch nur stärker, nie schwächer.

**Spec:** `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md` §5.3. Plan 4 von 7.

**Architektur:**
- **Speicher** `Mascoro.Security/Learning/SqliteLearnedTerms.cs`, Tabelle `learned_terms` in der Vault-Datei:
  `id TEXT PK, learned INTEGER, last_seen INTEGER, payload BLOB`. Payload = JSON {Value, Type}, verschlüsselt mit dem
  Schlüssel der Originalwerte (`VaultCapability.Originals` = „vault-enc“), AAD = `mascoro-learned-v1|id|learned`.
  Nur Operatoren haben den Schlüssel → Admin/Viewer: `UnauthorizedAccessException` beim Lesen/Schreiben.
  `last_seen` liegt im Klartext (nur ein Datum), damit das Vergessen bei **jeder** Anmeldung (auch Admin) ohne Schlüssel läuft.
- **Schnittstelle** `Mascoro.Application/Repositories/ILearnedTermsRepository.cs`, erreichbar als `IUserSession.LearnedTerms`.
- **Erkennen** `Mascoro.Application/Learning/LearnedTermMatcher.cs` (rein, ohne Datenbank, linear, ohne Regex):
  ganzes Wort, Groß/klein egal, Endungen `s`, `es`, `'`, `’`; Mindestlänge 3; zerschneidet nie bestehende Fundstellen.
- **Pipeline** (`AnonymizeDocumentUseCase`): nach KI-Erkennung, vor Nachschwärzen → gelernte Werte als Fundstellen mit ihrem Typ.
  **Nach** erfolgreicher Freigabe (nach `DocumentProcessed`): Nachgeschwärztes lernen, Treffer „zuletzt gesehen“ setzen,
  Audit `TermLearned` (nur Anzahl). Scheitert das → wie jeder Fehler: kein Text, Verlauf/Zuordnungen zurück (Fail-Closed).
  Bei Sperre wird nichts gelernt und nichts als harmlos gemerkt.
- **Vergessen** `Mascoro.Application/Learning/LearnedTermsUseCase.cs`: `ForgetUnseenAsync` (365 Tage ohne Treffer, bei jeder
  Anmeldung neben der Verlauf-Frist), `ListAsync`/`RemoveAsync` (nur Operator; Löschen → Audit `TermForgotten`, ohne Wert).
- **Oberfläche**: Einstellungen → Reiter „Gelernte Begriffe“ (nur Bearbeiter): Liste (Wert, gelernt am, zuletzt gesehen) + Löschen.
  Nach Freigabe mit neu Gelerntem zeigt „Prüfen“ einen Satz („Mascoro erkennt 2 neue Begriffe künftig von selbst.“).

## Global Constraints

- Strenges TDD (RED → GREEN → REFACTOR), TreatWarningsAsErrors, Security-Analyse an.
- **Typ beim Lernen:** alles Nachgeschwärzte wird als `EntityType.Unknown` („Geschützte Stelle“) gelernt. Abweichung von der Spec
  („Typ des Vorschlags“): Vorschläge tragen nur eine Muster-Kennung, keinen Typ — raten wäre schlechter als neutral (*Claudes Wahl*).
- Werte unter 3 Zeichen (nach Trim) werden nicht gelernt. Doppelte (Groß/klein egal) nicht doppelt gespeichert.
- Kein Wert in Audit, Ausnahme, Log. Audit-Details: `Anzahl=<n>` bzw. `Anzahl=<n>; Grund=<abgelaufen|gelöscht>`.
- Audit-Ereignisse: `TermLearned = 56`, `TermForgotten = 57` (+ `UiText.Event_TermLearned/Event_TermForgotten`).
- Bildschirmtexte nur in `UiText.resx`, verbotene Wörter beachten (kein „Token“, „Vault“, „schwärz“ …).
- Alle Test-Doppel von `IUserSession` bekommen `LearnedTerms`.

## Aufgaben

### 1. Schnittstelle + Ereignisse
- [ ] Test (Application.Tests): `AuditEventType.TermLearned == 56`, `TermForgotten == 57`; UiTextTests: jedes Ereignis hat einen Text (vorhandener Test wird rot).
- [ ] `LearnedTerm(Guid Id, string Value, EntityType Type, DateTimeOffset Learned, DateTimeOffset LastSeen)` + `ILearnedTermsRepository`:
  `ListAsync`, `AddAsync(IReadOnlyCollection<string> values, EntityType type) → int neu`, `TouchAsync(IReadOnlyCollection<Guid> ids)`,
  `RemoveAsync(Guid id) → bool`, `RemoveUnseenBeforeAsync(DateTimeOffset cutoff) → int`.
- [ ] `IUserSession.LearnedTerms`; alle Test-Doppel ergänzen (Build grün).

### 2. Speicher `SqliteLearnedTerms` (Security.Tests/Learning)
- [ ] `Add_then_list_returns_value_type_and_dates`
- [ ] `Add_ignores_duplicates_case_insensitively_and_short_values`
- [ ] `Value_is_not_stored_in_plain_text` (Datei-Bytes durchsuchen, UTF-8 und UTF-16)
- [ ] `Swapped_payload_is_detected` (Payload zweier Zeilen tauschen → `VaultException`)
- [ ] `Admin_and_viewer_cannot_read_or_add` (echte Konten über `VaultAccounts`)
- [ ] `Touch_updates_last_seen`, `RemoveUnseenBefore_removes_only_old_entries` (FakeTimeProvider), `Remove_deletes_entry`
- [ ] `RemoveUnseenBefore_works_without_originals_key` (Admin-Sitzung)
- [ ] `VaultAccess.CreateLearnedTerms(clock)`, `UserSession.LearnedTerms`; `PRAGMA secure_delete = ON` wie Verlauf.

### 3. Erkennen `LearnedTermMatcher` (Application.Tests/Learning)
- [ ] `Finds_whole_word_case_insensitive` („Huber“ findet „huber“, nicht „Huberstraße“, nicht „Schuhuber“)
- [ ] `Finds_german_endings` („Hubers“, „Huber'“, „Huber’“, „Hubermanns“ nicht)
- [ ] `Never_cuts_existing_entities` (vorhandene Fundstelle überlappt → kein neuer Treffer)
- [ ] `Multi_word_terms_match` („Gasthof Linde“)
- [ ] `Returns_hit_ids` (für „zuletzt gesehen“)
- [ ] `Long_text_runs_linear` (1 MB Text, 500 Begriffe, < 2 s)

### 4. Pipeline (Application.Tests/Anonymization)
- [ ] `Learned_term_is_protected_in_next_document`
- [ ] `Additional_redactions_are_learned_only_on_release` (gesperrt → nichts gelernt)
- [ ] `Learning_is_audited_with_count_only` (Details ohne Wert)
- [ ] `Hits_update_last_seen`
- [ ] `Failure_while_learning_returns_no_text_and_removes_history` (Fail-Closed)
- [ ] `AnonymizationReleased.LearnedCount` gesetzt.

### 5. Vergessen + Liste (Application.Tests/Learning)
- [ ] `ForgetUnseen_removes_after_365_days_and_audits_count`
- [ ] `Sign_in_forgets_unseen_terms` (Security.Tests, über `VaultAuthenticationService`, auch als Admin)
- [ ] `Only_operator_lists_and_removes` (Admin/Viewer → `UnauthorizedAccessException` + `AccessDenied`)
- [ ] `Remove_audits_TermForgotten_without_value`

### 6. Oberfläche (Presentation.Tests + UI.Tests)
- [ ] `LearnedTermsViewModel`: lädt, löscht, Fehler als sichere Meldung; Settings-Reiter nur für Operator (`SettingsViewModelTests`)
- [ ] `ProtectViewModel`: Hinweis bei `LearnedCount > 0`
- [ ] `LearnedTermsView.axaml` mit `HelpText`, nur `DynamicResource`-Farben; Fenster-Rundgang je Rolle + Bildschirmfoto `docs/screenshots/15d/`

### 7. Abschluss
- [ ] Doku: `docs/architecture.md` (Lernen), `security-concept.md` (Tabelle, Schlüssel, Speicherbegrenzung), Compliance-Matrix
  (DSGVO Art. 5 (1) e → `ForgetUnseen_removes_after_365_days_and_audits_count`), CLAUDE.md Phasenzeile + Entscheidungen
- [ ] Alle Tests Windows (Rauchtest vorher ankündigen); Linux sobald WSL wieder läuft
- [ ] Mutationsprüfung des Matchers und des Lernens (Helfer neu schreiben, Ergebnis in den Ledger)
- [ ] `.superpowers/WEITER.md` aktualisieren
