# Phase 15b — Platzhalter-Format A (`[Person 1 · K7Q2]`): Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Die KI sieht lesbare Platzhalter wie `[Person 1 · K7Q2]`. Mascoro wandelt sie zuverlässig zurück, auch wenn die KI
sie leicht verändert, und rät nie.

**Architektur:**
- Format, Bezeichnungen und Erkennungsmuster liegen an **einer** Stelle in Core (`PlaceholderFormat`), weil Application,
  Security, Infrastructure und später die Oberfläche sie brauchen.
- Der Kurzcode (4 Zeichen, Crockford-Base32, zufällig) ist **pro Tresor eindeutig**. Eine neue Tabelle `documents(code, document_id)`
  ordnet ihn dem Dokument zu.
- Die Signatur im Text entfällt (JMX’ Entscheidung A). Integrität und Bindung bleiben über die AES-GCM-Zusatzdaten
  (Platzhalter || Dokument-ID || Typ) gesichert.

**Technik:** .NET 10, `System.Text.RegularExpressions` (mit Zeitlimit), SQLite, xUnit + FluentAssertions.

**Spec:** `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md` §5.5 und §9 (entschieden: A). Plan 2 von 7.

**Reihenfolge:** Dieser Plan kommt vor dem Design (Spec §6 Punkt 3 vorgezogen), weil der Prüf-Bildschirm die Markierungen
schon im neuen Format zeigt.

## Global Constraints

- **Format (wörtlich):** `[<Bezeichnung> <Nummer> · <Code>]`
  - Trennzeichen U+00B7 mit je einem Leerzeichen davor und danach
  - Nummer 1–99999 ohne führende Null
  - Code: genau 4 Zeichen aus `0123456789ABCDEFGHJKMNPQRSTVWXYZ` (Crockford, ohne I L O U)
- **Nummerierung:** pro Dokument und Bezeichnung in der Reihenfolge des ersten Vorkommens. Gleicher Wert + gleicher Typ im
  selben Dokument → gleicher Platzhalter (wie bisher).
- **Bezeichnungen (wörtlich):**

  | Typ | Bezeichnung | Typ | Bezeichnung |
  |---|---|---|---|
  | Person | Person | StationId | Station |
  | Email | E-Mail | NetworkSegment | Netzabschnitt |
  | Phone | Telefon | PressureValue | Druckwert |
  | Address | Adresse | LeakRate | Leckrate |
  | Iban | IBAN | GeoCoordinate | Koordinate |
  | TaxId | Steuer-ID | AssetSerial | Seriennummer |
  | SocialSecurity | SV-Nummer | OperatorId | Betreiber-ID |
  | DateOfBirth | Geburtsdatum | CadastralRef | Flurstück |
  | IpAddress | IP-Adresse | SafetyClass | Sicherheitsklasse |
  | Credential | Zugangsdaten | InspectionDate | Prüfdatum |
  | CustomerNumber | Kundennummer | Unknown | Geschützte Stelle |

- **Nie raten:**
  - Zurückgewandelt wird nur, was mit Bezeichnung + Nummer + Code exakt im Tresor steht.
  - Ohne Code nur, wenn das Dokument feststeht: übergeben, oder durch einen anderen Platzhalter mit Code in derselben Antwort.
- **Fail-Closed:**
  - Was wie ein Platzhalter aussieht, aber nicht auflösbar ist → `TokenVerificationException`, nie still im Text lassen.
  - Fehlermeldungen enthalten keine Originalwerte.
- Alle Regex mit Zeitlimit 2 s. Feindliche KI-Antworten werden in < 5 s abgelehnt (bestehende Tests bleiben).
- Kein Git: Prüfpunkte sind Testläufe. Am Ende alle Tests unter Windows und Linux, dazu Mutationsprüfung.
- `token-mac` bleibt in den Schlüsselsätzen, ist aber ungenutzt (*Ruling*: Ein Umbau der Kontoschlüssel wäre Risiko ohne
  Nutzen). Die Klasse `TokenSigner` und `SqliteVaultRepository.CreateTokenSigner` entfallen; ihre Tests werden durch Format- und
  AAD-Tests ersetzt.

## Review Focus

1. **Die KI übersetzt oder beugt die Bezeichnung** (`[Persona 1 · K7Q2]`, `[Personen 1 · K7Q2]`): keine Reparatur, sondern eine
   saubere Ablehnung mit der Meldung, welcher Platzhalter unbekannt ist (ohne Originalwerte). → Test in Task 5.
2. **Die KI entfernt alle Codes** (`[Person 1]`), und es wurde kein Dokument gewählt: verständliche Meldung „Die KI hat die
   Kennungen entfernt — bitte das Dokument auswählen.“ Weder still stehen lassen noch raten. → Test in Task 6.
3. **Platzhalter-ähnlicher normaler Text** (`[Abschnitt 2]`, `[1]`, `[Quelle 3 · Seite 4]`): bleibt unverändert und führt zu
   keinem Fehler. → Test in Task 4.
4. **Ein Kurzcode ist schon vergeben** (Zufall): Der nächste wird gezogen; zwei Dokumente teilen nie einen Code. → Test in Task 2.
5. **Gesperrtes Dokument:** Seine Zuordnungen *und* sein Code-Eintrag werden gelöscht, der Code ist danach nicht mehr
   auflösbar. → Test in Task 7.

---

### Task 1: `PlaceholderFormat` in Core

**Dateien:**
- Neu: `src/Mascoro.Core/Domain/PlaceholderFormat.cs`
- Ändern: `src/Mascoro.Core/Domain/Token.cs` (`IsValidFormat` → `PlaceholderFormat.IsCanonical`)
- Test neu: `tests/Mascoro.Core.Tests/Domain/PlaceholderFormatTests.cs`

**Schnittstellen (liefert):**
```csharp
public static class PlaceholderFormat
{
    public const string CodeAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int CodeLength = 4;
    public static string Label(EntityType type);                         // Tabelle oben
    public static string Create(string label, int number, string code);  // "[Person 1 · K7Q2]"
    public static Regex Canonical { get; }     // genau das Format; Gruppen label, number, code; nicht direkt an Buchstaben/Ziffern geklebt
    public static Regex Lookalike { get; }     // tolerante Form für Reparatur/Erkennung (siehe Task 5)
    public static bool TryParse(string text, out string label, out int number, out string code);
    public static string NewCode();            // RandomNumberGenerator, CodeLength Zeichen aus CodeAlphabet
}
```

- [ ] **Schritt 1: Tests schreiben**

  | Test | Prüft |
  |---|---|
  | `Create_writes_the_exact_format` | `Create("Person", 1, "K7Q2") == "[Person 1 · K7Q2]"` |
  | `Every_entity_type_has_a_label` | jede `EntityType` liefert eine nicht leere Bezeichnung; Stichproben `Email → "E-Mail"`, `Unknown → "Geschützte Stelle"`, `CadastralRef → "Flurstück"` |
  | `Labels_are_unique` | keine zwei Typen mit gleicher Bezeichnung |
  | `Canonical_matches_only_the_exact_format` | Theory: Treffer bei `[Person 1 · K7Q2]` und `[Geschützte Stelle 12 · 0ABZ]`; kein Treffer bei `[Person 01 · K7Q2]`, `[Person 1 · K7QI]` (I verboten), `[Person 1 - K7Q2]`, `[Person 1 · K7Q]`, `x[Person 1 · K7Q2]` |
  | `TryParse_returns_the_parts` | label/number/code |
  | `NewCode_uses_only_the_alphabet` | 1.000 Codes, alle Länge 4, nur Alphabet-Zeichen, ≥ 990 verschieden |
  | `Token_IsValidFormat_uses_the_new_format` | ersetzt den bisherigen Test in `TokenTests` |

- [ ] **Schritt 2:** Ausführen: `dotnet test tests/Mascoro.Core.Tests --filter FullyQualifiedName~PlaceholderFormat`.
  Erwartet: FAIL (Klasse fehlt).
- [ ] **Schritt 3:** `PlaceholderFormat` umsetzen.

  Canonical-Muster (wörtlich):
  ```
  (?<![\p{L}\p{N}])\[(?<label>\p{L}[\p{L}-]*(?: \p{L}[\p{L}-]*)?) (?<number>[1-9][0-9]{0,4}) · (?<code>[0-9A-HJKMNP-TV-Z]{4})\]
  ```
- [ ] **Schritt 4:** Ausführen. Erwartet: PASS. Danach den ganzen Core-Testlauf grün.

### Task 2: Tresor — Dokument-Codes

**Dateien:**
- Ändern:
  - `src/Mascoro.Application/Repositories/IVaultRepository.cs`
  - `src/Mascoro.Security/Vault/SqliteVaultRepository.cs` (Schema-Version +1, Tabelle `documents`)
  - `tests/Mascoro.Core.Tests/…/InMemoryVault` (Test-Fake, wo vorhanden)
- Test: `tests/Mascoro.Security.Tests/Vault/VaultDocumentCodeTests.cs`

**Schnittstellen (liefert):**
```csharp
Task<bool> IsDocumentCodeTakenAsync(string code, CancellationToken ct = default);
Task<Guid?> FindDocumentByCodeAsync(string code, CancellationToken ct = default);
Task DeleteDocumentAsync(Guid documentId, CancellationToken ct = default);   // alle Zuordnungen + Code, eine Transaktion
```
- `StoreTokensAsync` legt den Code-Eintrag (aus den Platzhaltern gelesen) in **derselben** Transaktion an. Bei einem
  `UNIQUE`-Verstoß wird alles zurückgerollt und eine `VaultException` geworfen.
- `FindTokenValueAsync(Guid)` entfällt.

- [ ] **Schritt 1: Tests schreiben**

  | Test | Prüft |
  |---|---|
  | `Stored_tokens_register_their_document_code` | danach `FindDocumentByCodeAsync("K7Q2") == docId`, `IsDocumentCodeTakenAsync("K7Q2")` true |
  | `Unknown_code_is_not_found` | → null / false |
  | `A_code_cannot_belong_to_two_documents` | zweites Dokument mit gleichem Code → `VaultException`, von Dokument 2 bleibt keine Zuordnung zurück |
  | `Deleting_a_document_removes_its_tokens_and_code` | danach `RetrieveTokenAsync` null und Code nicht mehr vergeben |
  | `Codes_survive_reopening` | schließen/öffnen → Code wird weiter gefunden |
  | `Document_codes_need_the_originals_key` | Rolle ohne `Originals` → `UnauthorizedAccessException` wie bei `RetrieveTokenAsync` |

- [ ] **Schritt 2:** Ausführen → FAIL.
- [ ] **Schritt 3:** Umsetzen. Tabelle `documents(code TEXT PRIMARY KEY, document_id TEXT NOT NULL)` mit Index auf `document_id`;
  der Code ist kein Geheimnis und darum unverschlüsselt. Das Löschen läuft mit `secure_delete` wie bisher.
- [ ] **Schritt 4:** Ausführen → PASS, `Mascoro.Security.Tests` ganz grün (bestehende Vault-Tests mit neuem Format angepasst).

### Task 3: Tokenisieren im Format A

**Dateien:**
- Ändern: `src/Mascoro.Security/Tokens/TokenEngine.cs`. Konstruktor `TokenEngine(IVaultRepository vault)`, der Signierer
  entfällt.
- Entfernen: `src/Mascoro.Security/Tokens/TokenSigner.cs` und `TokenFormat.cs`; Aufrufer nutzen `PlaceholderFormat`.
- Ändern: `src/Mascoro.Security/Sessions/VaultAuthenticationService.cs` (`UserSession` baut `TokenEngine(vault)`),
  `SqliteVaultRepository.CreateTokenSigner` entfernen.
- Tests: `tests/Mascoro.Security.Tests/Tokens/TokenEngineTests.cs` (anpassen), `TokenSignerTests.cs` (entfällt, ersetzt durch Tests unten)

- [ ] **Schritt 1: Tests anpassen bzw. neu**

  | Test | Prüft |
  |---|---|
  | `Every_finding_is_replaced_by_a_readable_placeholder_and_no_original_remains` | Text enthält `[Person 1 · ` + Code + `]` und kein Original |
  | `Numbers_count_per_label_in_order_of_appearance` | zwei Personen + eine E-Mail → `[Person 1 · C]`, `[Person 2 · C]`, `[E-Mail 1 · C]`, alle mit demselben Code |
  | `Same_value_in_one_document_gets_the_same_placeholder_but_not_across_documents` | (bestehend) gleiche Werte in Dokument 1 → identisch; Dokument 2 → anderer Code |
  | `A_taken_code_is_never_reused` | Fake-Tresor meldet die ersten 3 gezogenen Codes als vergeben → der 4. wird genommen. Dafür bekommt `TokenEngine` einen internen Konstruktor `TokenEngine(IVaultRepository, Func<string> newCode)` (InternalsVisibleTo besteht) |
  | `Gives_up_after_100_taken_codes` | nur vergebene Codes → `AnonymizationPipelineException`, nichts gespeichert |
  | `Source_text_that_already_contains_placeholders_is_rejected` | (bestehend, neues Format im Ausgangstext) |
  | `Swapped_vault_entry_is_detected` | (umbenannt aus `…_by_the_signature`) Zeilen vertauscht → Rückwandeln wirft `TokenVerificationException` (AAD) |

- [ ] **Schritt 2:** Ausführen → FAIL.
- [ ] **Schritt 3:** Umsetzen. `TokenizeAsync` zieht `NewCode()`, bis `IsDocumentCodeTakenAsync` false liefert (höchstens 100
  Versuche), nummeriert pro Bezeichnung und speichert alles in einem Schritt (`StoreTokensAsync`).
- [ ] **Schritt 4:** Ausführen → PASS.

### Task 4: Zurückwandeln im Format A

**Dateien:**
- Ändern: `TokenEngine.DetokenizeAsync`
- Tests: `TokenEngineTests.cs`, `TokenEngineVaultTests.cs`

**Regeln:**
- Jeder `Canonical`-Treffer wird im Tresor nachgeschlagen.
  - Unbekannt oder zu einem anderen Dokument → `TokenVerificationException("Unbekannter Platzhalter …")`.
- Danach `Lookalike`-Treffer, die übrig sind (also nicht repariert wurden):
  - mit Code → Ausnahme
  - ohne Code → nur, wenn die Bezeichnung eine bekannte aus der Tabelle ist (siehe Task 5)
- Normaler Text in eckigen Klammern bleibt stehen.

- [ ] **Schritt 1: Tests**

  | Test | Prüft |
  |---|---|
  | `Operator_gets_the_original_text_back` | (bestehend) |
  | `Placeholder_from_another_document_is_rejected` | (bestehend) |
  | `Placeholders_of_one_vault_are_not_accepted_by_another_vault` | (bestehend) |
  | `Forged_placeholder_that_is_not_in_the_vault_is_rejected` | `[Person 9 · <echter Code>]` → Ausnahme |
  | `Ordinary_bracket_text_is_left_alone` | Theory: `[Abschnitt 2]`, `[1]`, `[Quelle 3 · Seite 4]`, `[siehe Anhang]` bleiben unverändert, keine Ausnahme |
  | `Error_messages_never_contain_original_values` | (bestehend) |
  | `Hostile_ai_answers_are_refused_quickly_and_cleanly` | (bestehend, Daten neu): `string.Concat(Enumerable.Repeat("[Person 1 · ", 200_000))`, `"[" + new string(' ', 2_000_000) + "Person 1 · K7Q2]"`, `string.Concat(Enumerable.Repeat("[Person 1 · K7", 100_000))` → `TokenVerificationException` oder unverändert, in < 5 s, keine `RegexMatchTimeoutException` |

- [ ] **Schritt 2:** Ausführen → FAIL. **Schritt 3:** Umsetzen. **Schritt 4:** Ausführen → PASS.

### Task 5: Reparatur veränderter Platzhalter

**Dateien:**
- Neu schreiben: `src/Mascoro.Security/Tokens/TokenRepair.cs`
- Ändern: `ITokenEngine.RepairPlaceholdersAsync(string text, Guid? documentId = null, CancellationToken ct = default)` (Core)
  und die Umsetzung
- Test: `tests/Mascoro.Security.Tests/Tokens/PlaceholderRepairTests.cs` (Katalog neu)

**Erlaubte Veränderungen (`Lookalike`):**
- eckige Klammern fehlen, oder `(…)`, `{…}`, `【…】`, `\[…\]`
- Trennzeichen `·`, `•`, `-`, `–`, `—`, `|`, `:`, `/`, `,` oder nur Leerraum
- beliebiger Leerraum, Zeilenumbrüche, Null-Breite- und weiche Trennzeichen
- breite Zeichen (NFKC)
- Groß-/Kleinschreibung von Bezeichnung und Code
- kein Leerzeichen zwischen Bezeichnung und Nummer (`Person1`)
- Markdown (`**…**`, Backticks)

**Repariert wird** nur, wenn die gefaltete Bezeichnung (Groß/klein egal) **genau** eine aus der Tabelle ist, die Nummer gültig
ist und `[Label N · CODE]` im Tresor existiert.

**Fehlt der Code**, gilt der Code des übergebenen Dokuments oder des einzigen anderen Codes derselben Antwort. Stehen
**mehrere verschiedene** Codes in der Antwort → keine Reparatur ohne Code.

- [ ] **Schritt 1: Tests**

  Katalog `Catalog` (Name, Information erhalten?, Änderung). Wie bisher: unabhängig von der Umsetzung, vor ihr geschrieben,
  danach nicht an sie angepasst.
  - erhalten (`true`): Klammern weg · Bindestrich statt Punkt · Leerzeichen weg (`Person1·K7Q2`) · Code klein · Bezeichnung
    groß · breite Zeichen · Null-Breite eingestreut · Zeilenumbruch nach `·` · in Backticks · fett · Markdown-Escape `\[…\]` ·
    runde Klammern · Code fehlt, aber anderer Platzhalter mit Code in der Antwort · in Anführungszeichen mit Punkt
  - verloren (`false`): Bezeichnung übersetzt (`Persona`) · Bezeichnung gebeugt (`Personen`) · Nummer weg (`[Person · K7Q2]`) ·
    Code verstümmelt (`K7`)

  | Test | Prüft |
  |---|---|
  | `Recovery_rate_on_the_catalog` | alle `true`-Fälle repariert und richtig zurückgewandelt, alle `false`-Fälle **nicht** repariert. Ausgabe der Quote über alle Fälle (ehrlich, für den Bericht) |
  | `Nothing_is_guessed_when_several_codes_are_present` | `[Person 1]` neben zwei verschiedenen Codes → nicht repariert |
  | `A_known_label_with_an_unknown_number_is_not_repaired` | `person 7 k7q2` → nicht repariert |
  | `Translated_label_is_refused_with_a_clear_message` | (Review Focus 1) Rückwandeln von `[Persona 1 · K7Q2]` → `TokenVerificationException`, Meldung nennt „Persona 1“, kein Original |
  | `Only_operators_may_repair` | (bestehend) |
  | `Repairs_are_counted` | (bestehend) |
  | `Hostile_input_stays_fast` | (bestehend, neue Daten) 2 MB aus Zeichen des Alphabets `[]·•-Person0123456789K7Q2 \n​` → < 5 s |

- [ ] **Schritt 2:** Ausführen → FAIL. **Schritt 3:** Umsetzen (Normalisieren auf eine gefaltete Kopie mit Positionstabelle, wie
  bisher in `TokenRepair`). **Schritt 4:** Ausführen → PASS.

### Task 6: Anwendungsfall Zurückwandeln

**Dateien:**
- Ändern: `src/Mascoro.Application/Anonymization/DetokenizeUseCase.cs`. Die eigenen Regex entfallen; es nutzt
  `PlaceholderFormat`.
- Test: `tests/Mascoro.Core.Tests/Application/DetokenizeUseCaseTests.cs`

**Regeln:**
- Das Dokument wird über den Code des ersten Platzhalters bestimmt (`FindDocumentByCodeAsync`).
- `RepairPlaceholdersAsync(text, documentId)`.
- **Codelose Platzhalter** mit bekannter Bezeichnung und ohne bestimmbares Dokument →
  `TokenVerificationException("Die KI hat die Kennungen entfernt — bitte das Dokument auswählen.")` plus Audit-Eintrag
  `TokenVerificationFailed` mit `Grund=Kennungen fehlen`.
- Die Audit-Details bleiben im Format „Platzhalter=N; Repariert=M“ (der KRITIS-Bericht liest es).

- [ ] **Schritt 1: Tests**

  | Test | Prüft |
  |---|---|
  | `Document_is_found_from_the_code_if_not_given` | (angepasst) |
  | `Answer_without_codes_asks_for_the_document` | Review Focus 2 |
  | `Answer_without_codes_works_when_the_document_is_given` | `[Person 1]` + documentId → Original |
  | `Damaged_placeholders_without_document_are_refused` | Theory neu: `Antwort mit [Person 1 · K7`, `Antwort mit [Person 1 · ZZZZ]` (unbekannt) |
  | weitere bestehende Tests | bleiben grün |

- [ ] **Schritt 2–4:** FAIL → umsetzen → PASS.

### Task 7: Angriffstest, Pipeline, Log-Bereinigung

**Dateien:**
- Ändern:
  - `src/Mascoro.Security/Attacks/AttackSimulator.cs`: Platzhalter = `Canonical`; das Wort „Platzhalter“ bleibt für das
    KI-Modell; RE-08 „beschädigter Platzhalter“ = `Lookalike` ohne Auflösung
  - `src/Mascoro.Application/Anonymization/AnonymizeDocumentUseCase.cs`: Sperre → `DeleteDocumentAsync(document.Id)` statt
    Einzel-Löschen; Vorschläge ohne Platzhalter-Berührung über `Canonical`
  - `src/Mascoro.Infrastructure/Logging/LogSanitizer.cs`: `Canonical` → `[TOKEN]`
- Tests: `AttackSimulatorTests` (RE-08-Daten `Siehe [Person 1 · K7` …), `AnonymizeDocumentUseCaseTests`, `LogSanitizerTests`,
  `PipelineEndToEndTests`

- [ ] **Schritt 1: Tests**

  | Test | Prüft |
  |---|---|
  | `Blocked_document_leaves_no_mappings_and_no_code` | Review Focus 5 |
  | `Own_attacks_find_what_the_detection_engines_do_not_look_for` | (bestehend, RE-08 mit neuem Beinahe-Format) |
  | `Readable_placeholders_do_not_raise_the_risk` | ein Text nur mit `[Person 1 · K7Q2]`-Platzhaltern → Restrisiko 0 in allen Modi |
  | `Placeholders_are_masked_in_logs` | (angepasst) |
  | `PipelineEndToEndTests` | (bestehend) Hin- und Rückweg mit echtem Modell grün |

- [ ] **Schritt 2–4:** FAIL → umsetzen → PASS. `Readable_placeholders_do_not_raise_the_risk` darf auch gleich grün sein,
  wenn das Ersetzen durch „Platzhalter“ schon greift. Dann gilt es als Absicherung und wird im Ledger vermerkt.

### Task 8: Abschluss

- [ ] **Schritt 1: Mutationsprüfung.** Mindestens 10 Mutanten müssen von den Tests erkannt werden:
  - Code-Alphabet mit I
  - Nummer mit führender Null erlaubt
  - Eindeutigkeitsprüfung des Codes aus
  - Löschen des Code-Eintrags aus
  - Reparatur ohne Bezeichnungs-Abgleich
  - Reparatur bei mehreren Codes
  - Fremd-Dokument-Prüfung aus
  - Lookalike-Rest still stehen lassen
  - Hinweis „Kennungen fehlen“ aus
  - Log-Maske aus

  Skript `mutate15b.py` im Scratchpad nach dem Muster von `mutate14.py`.
- [ ] **Schritt 2:** Doku anpassen:
  - `CLAUDE.md` Abschnitt „Token-Format“ auf Format A, `token-mac` als ungenutzt
  - `docs/security-concept.md` §3 (Token)
  - `docs/threat-model.md` T-02/S-03 (Signatur → Tresor-Bindung + Code + nie raten)
  - `docs/architecture.md` (Token-Zeile)
- [ ] **Schritt 3:** Alle Tests unter Windows (`dotnet test Mascoro.sln`, Rauchtest vorher ankündigen) und Linux
  (`scripts/test-linux.sh`). Erwartet: alle grün. Die Zahl steigt, weil `TokenSignerTests` ersetzt werden.
