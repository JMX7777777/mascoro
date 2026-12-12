# Phase 15c — Design: Stile, Einführung, Schützen in 3 Schritten, Zurückholen, Alltagssprache — Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Ein Mensch ohne Technikwissen öffnet Mascoro zum ersten Mal, wählt seinen Stil und schafft ohne Handbuch den Weg
Datei → geschützter Text → Antwort mit echten Namen zurück. Dabei sieht er, was geschützt wurde.

**Architektur:**
- **Alles Prüfbare liegt in Presentation**, ohne Avalonia: Paletten als C#-Daten (Kontrast per Test), Schritt-Zustände,
  Markierungs-Abschnitte, Texte. Die UI-Schicht übersetzt das nur in Ressourcen, Steuerelemente und Übergänge.
- **Stile:** `ThemeService` (UI) schreibt die Farben der gewählten Palette als Pinsel in `Application.Resources` und setzt die
  `ThemeVariant` (Hell = Light, Dunkel = Dark, Warm = eigene Variante, erbt von Light). Alle Ansichten nutzen nur
  `DynamicResource`-Schlüssel. Die Wahl liegt in `settings.json` im App-Datenordner (nicht vertraulich, vor der Anmeldung lesbar).
- **Texte:** eine Ressourcen-Datei `UiText.resx` (Deutsch, stark typisiert, öffentlich). AXAML enthält keine festen Texte mehr.
- **Sicherheitsgarantien bleiben in den ViewModels**, die schon getestet sind: Sperre nicht übergehbar, nur Operator wandelt
  zurück, vertrauliche Zwischenablage mit Leeren nach 60 s, Sperre nach 15 min. Bestehende Tests werden umbenannt und angepasst,
  keiner fällt ersatzlos weg.

**Technik:** .NET 10, Avalonia 12.2.1 (FluentTheme, Headless-Tests), CommunityToolkit.Mvvm, FluentIcons, xUnit + FluentAssertions.

**Spec:** `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md` §2, §5.2 (Design), §8. Plan 3 von 7.

## Global Constraints

- **Paletten (Grundwerte wörtlich aus der Spec):**
  - Hell: Weiß/Zink, Akzent `#2563EB`, Rundung 12
  - Dunkel: Hintergrund `#0F1117`, Akzent `#7C6CFF` (leichtes Leuchten = Schatten in Akzentfarbe), Rundung 12
  - Warm: Hintergrund `#FFFAF3`, Akzent `#E8590C`, Rundung 18, Knöpfe ganz rund
  - Benannte Farben je Palette: `Background`, `Sidebar`, `Card`, `Text`, `MutedText`, `Line`, `Accent`, `OnAccent`, `Success`,
    `Warning`, `Danger`, `Mark` (Markierungs-Hintergrund), `HelpBackground`, `CardRadius`, `ButtonRadius`
- **WCAG AA je Palette:** Text ≥ 4,5 : 1 (`Text`, `MutedText` auf `Background`/`Card`/`Sidebar`; `Text` auf `Mark` und
  `HelpBackground`; `OnAccent` auf `Accent`), Bedienelemente/große Schrift ≥ 3 : 1 (`Accent`, `Success`, `Warning`, `Danger` auf
  `Background`). Darf ein Grundwert das nicht schaffen, wird nur die *Textfarbe* angepasst, nie der Grundwert.
- **„Automatisch“** folgt dem System (hell → Hell, dunkel → Dunkel). Ohne gespeicherte Wahl gilt „Automatisch“.
- **Einstellungsdatei:** `<LocalApplicationData>/Mascoro/settings.json`, pro Benutzerkonto des Betriebssystems. Fehlt sie oder
  ist sie kaputt → Standardwerte, kein Absturz, keine Meldung.
- **Navigation (wörtlich):** Operator: Schützen · Zurückholen · Verlauf · Einstellungen. Admin: Verlauf · Einstellungen ·
  Konten · Protokoll · Sicherung.
- **Sicherheitsstufen (wörtlich):** Normal / Streng / Höchste Sicherheit (= Standard / Extended / CriticalInfrastructure).
- **Wortliste (wörtlich):** Restrisiko → „Wie leicht könnte jemand die Person erraten?“, Nachschwärzen → „auch schützen“,
  Token/Platzhalter → „Markierung“, Vault → „Tresor“ (nur in Admin-Bildschirmen), §-Verweise → nur im Handbuch.
- **Verbotene Wörter in Bildschirmtexten:** `Restrisiko`, `§`, `BSIG`, `schwärz` (jede Form), `Token`, `Vault`, `Platzhalter`,
  `anonymisier` (jede Form), `Operator`*. `KRITIS` und `Tresor` nur in Texten mit Schlüssel-Präfix `Admin_`.
  (*Rollenname auf dem Bildschirm heißt „Bearbeiter“; Code und Audit behalten `Operator`.)
- **Hinweis Schritt 1 (wörtlich):** „Die Datei verlässt deinen Computer nicht.“ Anrede durchgehend „du“ (Spec-Texte duzen).
- **Ergebniskarten (wörtlich):** grün „Sicher zum Teilen · N Stellen geschützt“; gelb „Hieran könnte man die Person noch
  erkennen“, Häkchen „auch schützen“, „Eigene Stelle markieren“, Knopf „Schützen und neu prüfen“.
- **Übergänge:** 150–250 ms beim Seiten-/Schrittwechsel und beim Erscheinen der Ergebniskarte.
- **Bleibt grün:** `OfflineGuaranteeTests`, `PublishReadinessTests`, alle bestehenden Tests (umbenennen erlaubt).
  `TreatWarningsAsErrors`, `AnalysisModeSecurity=All`. Jede Aufgabe unter Windows und in WSL.
- Kein Git in diesem Ordner: „Commit“ = Ledger-Zeile in `.superpowers/sdd/2026-12-05-mascoro-15c-design/progress.md`.

## Entscheidungen, die dieser Plan trifft (Claudes Wahl, Spec §7 „dem Bauenden überlassen“ bzw. Lücken)

1. **Einführung hat in 15c drei Schritte** (Willkommen · Aussehen · Konten). Schritt „Branche“ kommt mit den Paketen in 15e
   dazu; die Schritt-Liste ist dafür eine Liste, kein fester Ablauf.
2. **Einstellungen in 15c:** Aussehen, Mein Konto, und für Bearbeiter „Mein Protokoll“ (bisher eigener Navigationspunkt; fällt
   nicht weg, zieht nur um). Branchenpakete / Eigene Begriffe / Gelernte Begriffe kommen in 15d/15e.
3. **„Text einfügen“** als eigene Anfrage-Art (`AnonymizationRequest.FromText`), ohne Temp-Datei: Klartext berührt nie die Platte.
4. **Begründung je Fund** pro Fundgruppe (Name/Kontakt/Nummer · Ort · Betrieb · Zusammenhang), ein Satz je Gruppe, über das
   Präfix der Muster-Kennung (RE-, ST-, BT-, KX-). Unbekanntes Präfix → allgemeiner Satz.
5. **Original beim Überfahren der Markierung:** Die Pipeline gibt bei Freigabe die Zuordnung Markierung → Original mit
   (nur im Speicher, nur für Bearbeiter, nie ins Log). Liest der Use Case aus dem Tresor (`RetrieveTokenAsync`).
6. **Fehler beim Zurückholen** über eine Fehlerart an der Ausnahme (`TokenVerificationException.Kind`), nicht über den
   Meldungstext. Die Oberfläche übersetzt die Art in Alltagssprache; der Ausschnitt der kaputten Stelle bleibt sichtbar.
7. **„Bewegung reduzieren“:** Avalonia 12 meldet das nicht plattformübergreifend → immer kurze Übergänge (Spec-Rückfall).
8. **App-Symbole:** Logo als Vektor (StreamGeometry). `.ico` und `.png` (16–512) erzeugt ein Werkzeug-Test aus dem Vektor;
   `.icns` folgt im Installer-Plan 15f (braucht macOS-Werkzeug).
9. **Rollenname auf dem Bildschirm:** „Bearbeiter“ statt „Operator“ (Fachwort); „Admin“ bleibt (alltäglich).

## Review Focus

1. **Stil-Wechsel während eine Seite offen ist** (z. B. mitten im Prüfen-Schritt): alle Farben wechseln sofort, nichts bleibt
   in der alten Farbe hängen (fest verdrahtete Farben). → Test in Task 1 (`Every_view_uses_only_palette_brushes`).
2. **Sehr langes Dokument im Prüfen-Schritt** (z. B. 200 Seiten, tausende Markierungen): die Ansicht bleibt bedienbar.
   → Test in Task 5 (`Segments_of_a_long_text_are_built_quickly`: 1 MB Text, 10.000 Markierungen, < 1 s).
3. **Text mit Markierungs-ähnlichem Inhalt, der keine ist** („[Seite 1 · Anhang]“): wird nicht als Markierung eingefärbt und
   zeigt kein Original. → Test in Task 5 (`Only_known_placeholders_are_marked`).
4. **Einstellungsdatei unbrauchbar** (leer, kaputtes JSON, unbekannter Stil, keine Schreibrechte): App startet mit
   „Automatisch“, Speichern scheitert still. → Tests in Task 1.
5. **Nach der Sperre (15 min) oder Abmelden** liegt kein Original mehr im Prüfen-Schritt oder in den Tooltips im Speicher der
   Oberfläche. → Test in Task 5 (`Signing_out_drops_the_originals`).

---

### Task 1: Stile — Paletten, Einstellungsdatei, ThemeService

**Files:**
- Create: `src/Mascoro.Presentation/Theming/AppStyle.cs`, `Theming/Palette.cs`, `Theming/Palettes.cs`, `Theming/Contrast.cs`,
  `Theming/IAppSettingsStore.cs`, `Theming/IThemeService.cs`
- Create: `src/Mascoro.Infrastructure/Settings/JsonAppSettingsStore.cs` (+ DI-Eintrag in `AddMascoroInfrastructure`)
- Create: `src/Mascoro.UI/Theming/ThemeService.cs`; Modify: `App.axaml(.cs)` (Warm-Variante, Ressourcen-Schlüssel, Start mit gespeicherter Wahl)
- Modify: alle `Views/*.axaml` — feste Farben (`#D13438`, `#33FFB900`, `#FFB900`, `SystemControl…`) → `DynamicResource Mascoro…Brush`
- Test: `tests/Mascoro.Presentation.Tests/Theming/PaletteTests.cs`, `tests/Mascoro.Infrastructure.Tests/Settings/JsonAppSettingsStoreTests.cs`,
  `tests/Mascoro.UI.Tests/ThemeServiceTests.cs`

**Interfaces:**
- Produces:
  - `public enum AppStyle { Automatic, Light, Dark, Warm }`
  - `public sealed record Palette(AppStyle Style, string Background, string Sidebar, string Card, string Text, string MutedText, string Line, string Accent, string OnAccent, string Success, string Warning, string Danger, string Mark, string HelpBackground, double CardRadius, double ButtonRadius)` — Farben als `#RRGGBB`
  - `public static class Palettes { Palette Light; Palette Dark; Palette Warm; IReadOnlyList<Palette> All; Palette For(AppStyle style, bool systemIsDark) }` — `Automatic` → Light/Dark nach `systemIsDark`
  - `public static class Contrast { double Ratio(string foreground, string background) }` — WCAG 2.x relative Luminanz
  - `public sealed record AppSettings(AppStyle Style = AppStyle.Automatic)`
  - `public interface IAppSettingsStore { AppSettings Load(); void Save(AppSettings settings); }` — `Load` wirft nie; `Save` wirft nie (Fehler werden geschluckt)
  - `public interface IThemeService { AppStyle Selected { get; } void Apply(AppStyle style); }` — `Apply` wechselt sofort und speichert
  - Ressourcen-Schlüssel: `Mascoro{Name}Brush` je Farbe, `MascoroCardRadius`, `MascoroButtonRadius` (CornerRadius)

- [ ] **Step 1: Tests schreiben**
  - `PaletteTests.Every_palette_meets_WCAG_AA` (Theory über `Palettes.All`, Paare und Grenzen wie in Global Constraints; Meldung nennt Palette + Paar)
  - `PaletteTests.Base_values_come_from_the_spec` (`Light.Accent == "#2563EB"`, `Dark.Background == "#0F1117"`, `Dark.Accent == "#7C6CFF"`, `Warm.Background == "#FFFAF3"`, `Warm.Accent == "#E8590C"`, Rundungen 12/12/18, `Warm.ButtonRadius >= 999`)
  - `PaletteTests.Automatic_follows_the_system` (`For(Automatic, false) == Light`, `For(Automatic, true) == Dark`, `For(Warm, true) == Warm`)
  - `PaletteTests.Contrast_matches_known_values` (Schwarz/Weiß = 21, gleiche Farbe = 1, `#777777` auf Weiß ≈ 4,48 ± 0,01)
  - `JsonAppSettingsStoreTests`: `Missing_file_gives_automatic`, `Saved_style_is_loaded_again`, `Broken_or_empty_file_gives_automatic` (Theory: `""`, `"{"`, `"{\"Style\":\"Neon\"}"`, `"null"`), `Saving_into_a_read_only_place_does_not_throw`, `File_lives_in_the_mascoro_app_data_folder` (Standard-Pfad endet auf `Mascoro/settings.json`)
  - `ThemeServiceTests` (Headless): `Applying_a_style_changes_the_brushes_at_once` (Akzent-Pinsel = Palette), `Warm_is_its_own_variant_based_on_light`, `Applied_style_is_saved`, `Every_view_uses_only_palette_brushes` (liest alle `src/Mascoro.UI/**/*.axaml`, findet kein `#[0-9A-Fa-f]{6,8}` und kein `SystemControl`; Ausnahme nur `Assets/`)
- [ ] **Step 2: Tests laufen lassen** — Run: `dotnet test tests/Mascoro.Presentation.Tests tests/Mascoro.Infrastructure.Tests tests/Mascoro.UI.Tests --filter "FullyQualifiedName~Palette|FullyQualifiedName~AppSettings|FullyQualifiedName~ThemeService"` — Expected: FAIL (Typen fehlen)
- [ ] **Step 3: Umsetzen.** Paletten-Werte, die nicht in der Spec stehen, frei wählen (Zink-Töne für Hell, kühles Grau für Dunkel, Braun-Töne für Warm), bis der WCAG-Test grün ist. `JsonAppSettingsStore(string? path = null)` mit `System.Text.Json`, Enum als Text. `ThemeService` hört bei „Automatisch“ auf `PlatformSettings.ColorValuesChanged`.
- [ ] **Step 4: Tests laufen lassen** — Expected: PASS; danach `dotnet test Mascoro.sln --filter "Category!=Smoke"` grün
- [ ] **Step 5: Ledger** `Task 1: complete (…)`

### Task 2: Texte zentral + Wortprüfung

**Files:**
- Create: `src/Mascoro.Presentation/Resources/UiText.resx` (`<EmbeddedResource Update=… StronglyTypedLanguage="CSharp" StronglyTypedClassName="UiText" StronglyTypedNamespace="Mascoro.Presentation" PublicClass="true" />`)
- Modify: `UserMessages.cs` — Stufen-Namen und Ereignis-Titel aus `UiText`
- Test: `tests/Mascoro.Presentation.Tests/UiTextTests.cs`

**Interfaces:**
- Produces: `UiText.<Schlüssel>` (öffentliche statische Eigenschaften). Schlüssel-Präfix je Bildschirm (`Protect_`, `Retrieve_`, `Onboarding_`, `Settings_`, `Nav_`, `Help_`, `Reason_`, `Error_`); Admin-Bildschirme `Admin_`.
- Produces: `UserMessages.ModeTitle(ProcessingMode)` → „Normal“ / „Streng“ / „Höchste Sicherheit“

- [ ] **Step 1: Tests schreiben**
  - `UiTextTests.Screen_texts_avoid_technical_words` — liest die resx (XML), prüft alle Werte gegen die verbotenen Wörter (Global Constraints, ohne Groß-/Kleinschreibung); `KRITIS`/`Tresor` nur bei `Admin_`-Schlüsseln. Meldung nennt Schlüssel und Wort.
  - `UiTextTests.Every_text_is_present_and_not_empty`
  - `UiTextTests.Modes_have_everyday_names` (`ModeTitle` → die drei wörtlichen Namen)
  - `UiTextTests.Event_titles_avoid_technical_words` (alle `AuditEventType`-Werte durch `EventTitle`, außer im Admin-Protokoll erlaubte `KRITIS`/`Tresor`; „Platzhalter erstellt“ → „Markierungen erstellt“ usw.)
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen** (resx anlegen; Texte der Bildschirme werden in Tasks 3–7 hineingezogen, hier nur Grundgerüst + bestehende `UserMessages`)
- [ ] **Step 4: Laufen lassen** — Expected: PASS; bestehende Tests mit alten Titeln anpassen (umbenennen, nicht löschen)
- [ ] **Step 5: Ledger**

### Task 3: Logo, App-Symbole, Navigation und Einstellungen

**Files:**
- Create: `src/Mascoro.UI/Assets/Logo.axaml` (StreamGeometry `MascoroLogo`: Stellwand mit drei Flügeln), `Assets/mascoro.ico`, `Assets/mascoro-{16,32,48,64,128,256,512}.png`
- Create: `tests/Mascoro.UI.Tests/IconExportTests.cs` (Werkzeug-Test: rendert das Logo headless, vergleicht mit den Dateien; `MASCORO_WRITE_ICONS=1` schreibt sie neu)
- Create: `src/Mascoro.Presentation/ViewModels/SettingsViewModel.cs`, `AppearanceViewModel.cs`; `src/Mascoro.UI/Views/SettingsView.axaml`
- Modify: `ShellViewModel.cs` (`AppSection` + `Settings`; Titel aus `UiText`; Bearbeiter-Protokoll unter Einstellungen), `ShellView.axaml` (Logo, Seitenleiste in Palette), `MainWindow.axaml(.cs)` (Fenster-Symbol), `SectionIconConverter.cs`
- Test: `ShellViewModelTests.cs`, `SettingsViewModelTests.cs` (neu), `MainWindowTests.cs`

**Interfaces:**
- Consumes: `IThemeService`, `AppStyle` (Task 1), `UiText` (Task 2)
- Produces:
  - `AppSection { Protect, Retrieve, History, Settings, Accounts, Audit, Backup }` (umbenannt aus Anonymize/Detokenize/Account/Recovery)
  - `public sealed record StyleChoice(AppStyle Style, string Title, string Description)`; `AppearanceViewModel(IThemeService theme)` mit `IReadOnlyList<StyleChoice> Choices` (Hell „ruhig & klar“, Dunkel „modern & augenschonend“, Warm „freundlich & persönlich“, Automatisch „wie dein System“) und `StyleChoice Selected` (Setzen → `theme.Apply` sofort)
  - `SettingsViewModel(IUserSession, WorkspaceServices, AppearanceViewModel)` mit `IReadOnlyList<SettingsTab> Tabs` und `SettingsTab Selected`; Tabs: Aussehen, Mein Konto, (Bearbeiter) Mein Protokoll
  - `WorkspaceServices` bekommt `IThemeService Theme`

- [ ] **Step 1: Tests schreiben**
  - `ShellViewModelTests.Operator_sees_protect_retrieve_history_settings` (genau diese Reihenfolge und Titel „Schützen“, „Zurückholen“, „Verlauf“, „Einstellungen“)
  - `ShellViewModelTests.Admin_sees_history_settings_accounts_audit_backup` („Verlauf“, „Einstellungen“, „Konten“, „Protokoll“, „Sicherung“)
  - `ShellViewModelTests.Admin_never_gets_protect_or_retrieve` (bestehender Rollen-Test, umbenannt)
  - `SettingsViewModelTests.Operator_finds_own_protocol_in_settings`, `Admin_has_no_own_protocol_tab`, `Choosing_a_style_applies_it_at_once` (Fake-`IThemeService` zählt `Apply`), `Current_style_is_preselected`
  - `ShellViewModelTests.User_summary_says_bearbeiter_not_operator`
  - `MainWindowTests.Sidebar_shows_logo_and_window_has_icon`
  - `IconExportTests.Icons_match_the_logo` (Größen 16…512 vorhanden, `.ico` enthält 16/32/48/256)
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen** (Symbole einmal mit `MASCORO_WRITE_ICONS=1` erzeugen, Datei ansehen)
- [ ] **Step 4: Laufen lassen** — Expected: PASS; ganze Suite ohne Rauchtest grün
- [ ] **Step 5: Ledger**

### Task 4: Einführung beim ersten Start

**Files:**
- Create: `src/Mascoro.Presentation/ViewModels/OnboardingViewModel.cs`, `src/Mascoro.UI/Views/OnboardingView.axaml`
- Modify: `AppViewModel.cs` (nicht eingerichtet → Einführung statt `SetUpViewModel`; danach Anmeldung wie bisher), `SetUpView.axaml` (neue Gestalt, Texte aus `UiText`, Knopf „Konten anlegen“)
- Test: `tests/Mascoro.Presentation.Tests/OnboardingViewModelTests.cs`, `AppViewModelTests.cs`, `MainWindowTests.cs`

**Interfaces:**
- Consumes: `AppearanceViewModel` (Task 3), `SetUpViewModel` (bestehend)
- Produces: `public enum OnboardingStep { Welcome, Appearance, Accounts }`; `OnboardingViewModel(AppearanceViewModel appearance, SetUpViewModel setUp)` mit `IReadOnlyList<OnboardingStep> Steps`, `OnboardingStep Current`, `int CurrentIndex`, `NextCommand`, `BackCommand`, `object CurrentPage` (Welcome → sich selbst, Appearance → `appearance`, Accounts → `setUp`)

- [ ] **Step 1: Tests schreiben**
  - `OnboardingViewModelTests.Starts_with_welcome_and_walks_forward_and_back` (Weiter/Zurück, Zurück auf Schritt 1 nicht möglich, Weiter auf letztem Schritt nicht möglich)
  - `OnboardingViewModelTests.Style_chosen_in_onboarding_is_applied_at_once`
  - `OnboardingViewModelTests.Restore_link_is_reachable_from_every_step`
  - `AppViewModelTests.First_start_shows_onboarding_then_sign_in` (nach erfolgreicher Einrichtung → Anmeldung mit Hinweis)
  - `AppViewModelTests.Set_up_vault_skips_onboarding`
  - `MainWindowTests.Onboarding_dots_show_progress` (Headless: 3 Punkte, der aktuelle hervorgehoben)
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Laufen lassen** — Expected: PASS; bestehende Einrichtungs-Fenstertests auf den Weg über die Einführung umstellen
- [ ] **Step 5: Ledger**

### Task 5: Schützen in 3 Schritten

**Files:**
- Modify: `src/Mascoro.Application/Anonymization/AnonymizationRequest.cs` (`FromText`), `AnonymizationResult.cs`, `AnonymizeDocumentUseCase.cs`
- Rename/Modify: `AnonymizeViewModel.cs` → `ProtectViewModel.cs`, `AnonymizeView.axaml` → `ProtectView.axaml`
- Create: `src/Mascoro.Presentation/ViewModels/MarkedText.cs`, `src/Mascoro.UI/Controls/MarkedTextBlock.cs` (rendert Abschnitte als Inlines; Markierung = abgesetzter Hintergrund `MascoroMarkBrush`, Tooltip = Original)
- Test: `AnonymizeDocumentUseCaseTests.cs`, `ProtectViewModelTests.cs` (aus `AnonymizeViewModelTests.cs`), `MarkedTextTests.cs` (neu), `MainWindowTests.cs`

**Interfaces:**
- Produces (Application):
  - `AnonymizationRequest.FromText(string text, ProcessingMode mode)` — kein Dateipfad (`FilePath = "Eingefügter Text"`, `PastedText` gesetzt); Use Case baut das Dokument direkt (gleiche Bereinigung unsichtbarer Zeichen, gleiche Prüfung „kein Text“), nichts auf der Platte
  - `AnonymizationReleased(..., IReadOnlyDictionary<string, string> Originals)` — Markierung → Original, aus `session.Vault.RetrieveTokenAsync`
  - `public sealed record RedactionSuggestion(string Value, string PatternId)`; `AnonymizationBlocked.SuggestedRedactions` wird `IReadOnlyList<RedactionSuggestion>`
- Produces (Presentation):
  - `public sealed record TextSegment(string Text, string? Label, string? Original)` — `Label` = „Person 1“ (ohne Code), `null` = normaler Text
  - `public static class MarkedText { IReadOnlyList<TextSegment> Split(string text, IReadOnlyDictionary<string, string> originals) }` — nur Treffer von `PlaceholderFormat.Canonical`, die in `originals` stehen, werden Markierungen
  - `public enum ProtectStep { File, Check, Share }`; `ProtectViewModel` mit `ProtectStep Step`, `ChooseFileCommand`, `PasteTextCommand`, `DropFileAsync(string path)`, `Segments`, `IsSafe`, `SafeSummary` („Sicher zum Teilen · N Stellen geschützt“), `IsBlocked`, `Findings` (`FindingViewModel(Value, Reason) { IsSelected = true }`), `ExtraRedaction` + `AddRedactionCommand` („Eigene Stelle markieren“), `RedactAndRunCommand` („Schützen und neu prüfen“), `Modes` + `ShowMoreOptions`, `CopyCommand`, `GoToRetrieveCommand`, `StartOverCommand`
  - Begründungen: `UiText.Reason_RE`, `Reason_ST`, `Reason_BT`, `Reason_KX`, `Reason_Other`

- [ ] **Step 1: Tests schreiben**
  - `AnonymizeDocumentUseCaseTests.Pasted_text_is_protected_without_touching_the_disk` (Fake-Dateimaschine meldet jeden Aufruf → keiner)
  - `AnonymizeDocumentUseCaseTests.Released_result_carries_the_originals` / `Blocked_result_carries_no_originals_and_names_the_pattern`
  - `MarkedTextTests.Placeholders_become_marks_with_label_and_original`, `Only_known_placeholders_are_marked` („[Seite 1 · ANHG]“ bleibt Text), `Segments_join_back_to_the_text`, `Segments_of_a_long_text_are_built_quickly` (1 MB, 10.000 Markierungen, < 1 s)
  - `ProtectViewModelTests.Walks_file_check_share` (Datei → Prüfen nach Lauf → Teilen per Weiter; Teilen nur wenn sicher)
  - `ProtectViewModelTests.Blocked_text_can_never_reach_share_or_clipboard` (bestehender Sperr-Test, umbenannt; `CopyCommand.CanExecute == false`, `Step` bleibt `Check`)
  - `ProtectViewModelTests.Findings_explain_why_in_everyday_words` (RE-01 → `Reason_RE`, ZZ-99 → `Reason_Other`)
  - `ProtectViewModelTests.Own_marked_value_is_protected_on_recheck` (bestehender Nachschwärz-Test, umbenannt)
  - `ProtectViewModelTests.Modes_are_normal_strict_highest_and_hidden_by_default`
  - `ProtectViewModelTests.Signing_out_drops_the_originals` (nach `StartOver`/Abmelden sind `Segments` leer und keine `Original`-Werte mehr erreichbar)
  - `MainWindowTests.Protect_page_shows_drop_zone_and_hint` („Die Datei verlässt deinen Computer nicht.“ sichtbar; Ablagefläche nimmt Dateien an)
  - `MainWindowTests.Mark_tooltip_shows_the_original`
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen.** Drag & Drop über `DragDrop.Drop` in der Ansicht → `DropFileAsync` (nur der erste lokale Dateipfad). Ergebniskarte erscheint mit Übergang (Opacity/Translate, 200 ms).
- [ ] **Step 4: Laufen lassen** — Expected: PASS; ganze Suite ohne Rauchtest grün
- [ ] **Step 5: Ledger**

### Task 6: Zurückholen

**Files:**
- Modify: `src/Mascoro.Core/Exceptions/*.cs` (`TokenVerificationException.Kind`, `Excerpt`), `TokenEngine.cs`, `DetokenizeUseCase.cs` (Art setzen, Meldungstexte bleiben für Log/Tests)
- Rename/Modify: `DetokenizeViewModel.cs` → `RetrieveViewModel.cs`, `DetokenizeView.axaml` → `RetrieveView.axaml`
- Test: `TokenEngineTests.cs`, `DetokenizeUseCaseTests.cs`, `RetrieveViewModelTests.cs` (aus `DetokenizeViewModelTests.cs`)

**Interfaces:**
- Produces: `public enum VerificationFailure { Damaged, Unknown, OtherDocument, CodesMissing }`; `TokenVerificationException(string message, VerificationFailure kind = Damaged, string? excerpt = null)`, Eigenschaften `Kind`, `Excerpt`
- Produces: `RetrieveViewModel` wie bisher plus `IReadOnlyList<TextSegment> AnswerSegments` (links, Markierungen) und `IReadOnlyList<TextSegment> ResultSegments` (rechts, echte Werte grün), `RepairNotice` („Die KI hat eine Markierung verändert. Mascoro hat sie repariert.“ / „… N Markierungen …“)
- Fehlertexte (`UiText.Error_*`): OtherDocument „Diese Antwort gehört zu einem anderen Dokument.“; Unknown/Damaged „Die KI hat eine Markierung so verändert, dass Mascoro sie nicht sicher zuordnen kann: „{Ausschnitt}“. Bitte die KI bitten, die Markierungen unverändert zu lassen.“; CodesMissing „Die KI hat die Kennungen entfernt — bitte das Dokument oben auswählen.“

- [ ] **Step 1: Tests schreiben**
  - `TokenEngineTests.Failures_name_their_kind` (Theory: fremdes Dokument → OtherDocument, unbekannter Code → Unknown, Rest „[Person 1 · K7“ → Damaged; `Excerpt` gesetzt, ohne Original)
  - `DetokenizeUseCaseTests.Missing_codes_are_reported_as_their_own_kind`
  - `RetrieveViewModelTests.Errors_are_explained_in_everyday_words` (je Art der Text oben; nie „Platzhalter“/„Token“)
  - `RetrieveViewModelTests.Repaired_marks_are_announced`
  - `RetrieveViewModelTests.Answer_and_result_are_shown_side_by_side` (Segmente links mit Label, rechts mit Original)
  - bestehende Garantien umbenannt behalten: nur Bearbeiter, vertrauliches Kopieren, Leeren nach 60 s
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Laufen lassen** — Expected: PASS
- [ ] **Step 5: Ledger**

### Task 7: Restliche Bildschirme, Hilfe, Übergänge, Schlussprüfung

**Files:**
- Modify: `SignInView`, `HistoryView`, `AuditView`, `AccountView`, `RecoveryView`, `RestoreView` (Gestalt, Texte aus `UiText`, Hilfetext blau abgesetzt, Tooltips), `ShellView` (Seitenwechsel-Übergang 200 ms), ViewModels mit festen Bildschirmtexten (`AppViewModel.Title` „Mascoro“, Status-/Hinweistexte)
- Modify: `CLAUDE.md` (Phase-15-Zeile, Abschnitt Oberfläche), `docs/architecture.md` (Presentation/UI: Theming, UiText), Ledger
- Test: `tests/Mascoro.UI.Tests/ScreenTextTests.cs` (neu), bestehende Fenstertests

- [ ] **Step 1: Tests schreiben**
  - `ScreenTextTests.Views_contain_no_fixed_text` — alle `*.axaml`: `Text=`, `Content=`, `PlaceholderText=`, `ToolTip.Tip=`, `Title=`, `Header=` nur mit `{Binding …}` oder `{x:Static …}`; Ausnahme Ziffern/Satzzeichen
  - `ScreenTextTests.View_model_texts_avoid_technical_words` — Headless: jede Seite je Rolle öffnen, alle sichtbaren `TextBlock`/`Button`-Texte gegen die verbotenen Wörter prüfen (Admin-Ausnahmen wie Task 2). Fehlermeldungen aus `UserMessages.For` mit dabei (Ausnahmen der Kerne werden auf `UiText.Error_*` übersetzt, wo sie Fachwörter enthalten)
  - `ScreenTextTests.Every_page_has_a_help_text` (je Seite ein Element `HelpText`, nicht leer)
  - `MainWindowTests.Page_change_fades` (Übergang am `ContentControl` gesetzt, Dauer 150–250 ms)
- [ ] **Step 2: Laufen lassen** — Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Prüfen**
  - Mutationsprüfung ≥ 10 Mutanten (`mutate15c.py`): WCAG-Grenze 4,5 → 3; Automatisch ignoriert System; kaputte Datei wirft; Wortliste ohne „Platzhalter“; Sperre erlaubt Teilen-Schritt; Markierung ohne Eintrag in `originals` eingefärbt; Originale bleiben nach Abmelden; Bearbeiter-Protokoll fehlt; Fehlerart OtherDocument → allgemeiner Text; eingefügter Text über Temp-Datei; Stil wird nicht gespeichert
  - Rauchtest ankündigen, dann `dotnet test Mascoro.sln` (Windows) und `scripts/test-linux.sh` (WSL; offener Linux-Rauchtest aus 15b mit)
  - Bildschirmfotos aller Seiten in drei Stilen (Headless-Render nach `docs/screenshots/15c/`) — Grundlage für die Handbücher in 15g und für JMX’ Durchsicht
- [ ] **Step 5: Ledger, Selbstprüfung, Bericht an JMX** (mit Bildschirmfotos und allen Entscheidungen)
