# Abgeschotteter Datei-Leser (Phase 18) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fremde Dateien (Text aller Formate + Seitenbilder gescannter PDFs) werden in einem kurzlebigen Kindprozess gelesen; stürzt er ab, hängt oder frisst Speicher, meldet Mascoro „Datei nicht lesbar“ und läuft weiter.

**Architecture:** Die vorhandenen Leser arbeiten künftig auf Bytes statt Pfaden. `FileReaderHost` (Infrastructure) bedient einen Auftrag über Standard-Ein-/Ausgabe; `IsolatedReader` startet dafür einen Prozess laut `ReaderCommand` — in der App Mascoro selbst mit `--mascoro-file-reader`, in Tests ein kleines Testprogramm. `IsolatedFileEngine` ersetzt `FileEngine` im DI; `TesseractOcrEngine` holt PDF-Seitenbilder über denselben Leser. Kein Rückfall aufs Lesen im Hauptprogramm.

**Tech Stack:** .NET 10, `System.Diagnostics.Process`, `BinaryReader/Writer`, xUnit 2.9.3 + FluentAssertions 7, Avalonia (nur Einstieg).

**Spec:** `docs/superpowers/specs/2026-12-13-mascoro-file-sandbox-design.md`

## Global Constraints

- Läuft auf Windows, macOS, Linux (x64 + ARM64); keine Windows-only-APIs, Pfade nur über `Path.Combine`.
- Der Kindprozess bekommt **den Dateiinhalt, nie den Pfad** (weder Befehlszeile noch Nachricht); er schreibt nichts auf die Platte.
- Standardgrenzen: Zeitlimit **2 Minuten**, verwalteter Speicher **1 GiB** (`DOTNET_GCHeapHardLimit`), Antwort höchstens **512 MiB**.
- Fail-Closed: jeder Fehler → `DocumentProcessingException`, nie Teiltext, **kein Rückfall** auf das Lesen im Hauptprogramm.
- Fehlermeldungen ohne Pfad/Dateiname/Inhalt; neue Meldungen brauchen einen Eintrag in `CoreMessages.English.cs` (Test prüft Abdeckung).
- Keine zusätzliche Programmdatei in den Installern. `TreatWarningsAsErrors`, `AnalysisModeSecurity=All` bleiben.
- Strenges TDD. Alter Name darf nirgends stehen (`PublishReadinessTests`). Kein Klarname des Eigentümers (nur „JMX“).

## Review Focus

1. **Große Datei (≈ 20 MB Text)**: Schreiben auf stdin und Lesen von stdout gleichzeitig, sonst Verklemmung → Test `Large_text_survives_the_round_trip` (Task 3).
2. **Kind schreibt viel auf stderr** (Bibliotheks-Warnungen): stderr wird geleert und verworfen, nie geloggt → Test `Noisy_reader_still_answers` (Task 3).
3. **Abbruch durch den Nutzer** während des Lesens: Kindprozess wird beendet, `OperationCanceledException` → Test `Cancelling_stops_the_reader_process` (Task 3).
4. **Umlaute/Emoji/Sonderzeichen** kommen unverändert an → Test `Unicode_text_is_unchanged` (Task 2).
5. **Zwei Dateien gleichzeitig** (Stapel): unabhängige Prozesse, keine geteilten Ströme → Test `Two_files_can_be_read_at_the_same_time` (Task 3).

---

### Task 1: Leser arbeiten auf Bytes statt Pfaden

**Files:**
- Modify: `src/Mascoro.Infrastructure/Files/Extraction/ITextExtractor.cs`, alle `*TextExtractor.cs`, `ZipGuard.cs`
- Modify: `src/Mascoro.Infrastructure/Files/FileEngine.cs`
- Modify: `src/Mascoro.Infrastructure/Ocr/PdfScanImages.cs`, `TesseractOcrEngine.cs` (nur Aufruf anpassen)
- Test: `tests/Mascoro.Infrastructure.Tests/Files/FileEngineTests.cs`, `tests/Mascoro.Infrastructure.Tests/Ocr/OcrEngineTests.cs`

**Interfaces:**
- Produces: `void ITextExtractor.Extract(ReadOnlyMemory<byte> content, TextCollector text, FileEngineOptions options, CancellationToken ct)`
- Produces: `internal string FileEngine.ExtractText(string extension, ReadOnlyMemory<byte> content, CancellationToken ct)` — wirft `DocumentProcessingException` wie bisher (nicht unterstützt, leer, unlesbar); `ExtractTextAsync(path)` prüft weiter Pfad/Existenz/Größe, liest Bytes und ruft `ExtractText`.
- Produces: `internal sealed record ScanImage(string Extension, byte[] Data)` und `internal static IReadOnlyList<ScanImage> PdfScanImages.Read(ReadOnlyMemory<byte> pdf, OcrOptions options, CancellationToken ct)` (Extension `.png`/`.jpg`; dieselben Prüfungen wie bisher; schreibt keine Datei).

- [ ] **Step 1: Failing tests**
  - `FileEngineTests.Text_is_read_from_bytes_without_a_file`: `new FileEngine().ExtractText(".txt", "Grüße aus Köln"u8.ToArray(), default).Should().Be("Grüße aus Köln");`
  - `FileEngineTests.Unknown_extension_from_bytes_is_rejected`: `.xyz` → `DocumentProcessingException`.
  - `OcrEngineTests.Scan_images_are_read_from_bytes`: vorhandenes Scan-PDF aus `Ocr/Fixtures` → `PdfScanImages.Read(bytes, new OcrOptions(), default)` liefert ≥ 1 Bild mit Extension `.png` oder `.jpg` und nicht leeren Daten.
- [ ] **Step 2:** `dotnet test tests/Mascoro.Infrastructure.Tests --filter "FullyQualifiedName~from_bytes|Scan_images_are_read"` → Kompilierfehler (Methoden fehlen).
- [ ] **Step 3:** Umstellen: Office über `MemoryStream` (`WordprocessingDocument.Open(stream, false, …)`, `ZipArchive(stream)` in `ZipGuard.EnsureWithinLimits(ReadOnlyMemory<byte>, options)`), E-Mail `MimeMessage.Load(stream)`, MSG `RootStorage.Open(stream)`, PDF `PdfDocument.Open(bytes)`, Text/RTF direkt aus den Bytes. `TesseractOcrEngine.RecognizePdfAsync` schreibt die `ScanImage`s selbst in den privaten Arbeitsordner (Dateinamen `seite-NNNN.ext`) — Verhalten sonst gleich.
- [ ] **Step 4:** `dotnet test tests/Mascoro.Infrastructure.Tests` → alle grün (Leser-, Fuzz- und OCR-Tests sind das Sicherheitsnetz für den Umbau).
- [ ] **Step 5:** Commit `Phase 18 (1): readers work on bytes instead of paths`.

### Task 2: Nachrichtenformat und Leser-Gastgeber

**Files:**
- Create: `src/Mascoro.Infrastructure/Files/Isolation/ReaderProtocol.cs`, `src/Mascoro.Infrastructure/Files/Isolation/FileReaderHost.cs`
- Test: `tests/Mascoro.Infrastructure.Tests/Files/Isolation/FileReaderHostTests.cs`

**Interfaces:**
- Consumes: `FileEngine.ExtractText`, `PdfScanImages.Read`, `ScanImage` (Task 1).
- Produces:
  - `internal enum ReaderJob : byte { Text = 1, ScanImages = 2 }`
  - `internal sealed record ReaderRequest(ReaderJob Job, string Extension, ReadOnlyMemory<byte> Content, FileEngineOptions Files, OcrOptions Ocr)`
  - `internal abstract record ReaderResponse` mit `TextResult(string Text)`, `ImagesResult(IReadOnlyList<ScanImage> Images)`, `FailureResult(string Message)`
  - `internal static class ReaderProtocol { void WriteRequest(Stream, ReaderRequest); ReaderRequest ReadRequest(Stream); void WriteResponse(Stream, ReaderResponse); ReaderResponse ReadResponse(Stream, long maxBytes); }`
    Format: Kennung `"MSCR"` + Version-Byte `1`, dann Felder per `BinaryWriter` (UTF-8). Übertragene Optionen: `MaxFileSizeBytes`, `MaxUncompressedBytes`, `MaxExtractedCharacters`, `MaxPixelsPerPage`, `MaxPages`. `ReadResponse` wirft `InvalidDataException` bei falscher Kennung, unbekanntem Typ, abgeschnittenem Strom oder Überschreiten von `maxBytes`.
  - `public static class FileReaderHost { public const string Argument = "--mascoro-file-reader"; public static int Run(Stream input, Stream output); internal static int Run(Stream input, Stream output, IReadOnlyDictionary<string, Func<ReadOnlyMemory<byte>, string>>? testFormats); }`
    Liest genau einen Auftrag, antwortet, gibt 0 zurück. `DocumentProcessingException` → `FailureResult(ex.Message)`; jede andere Ausnahme → `FailureResult("Die Datei konnte nicht gelesen werden.")` (ohne `ex.Message`). Kaputter Auftrag → Rückgabe 2, keine Antwort.

- [ ] **Step 1: Failing tests** (alles im Prozess mit `MemoryStream`):
  - `Text_request_is_answered_with_the_text`: TXT-Auftrag „Hallo Welt“ → `TextResult("Hallo Welt")`.
  - `Unicode_text_is_unchanged`: „Grüße 🙂 Łódź ß ‮x“ (TXT) kommt zeichengleich zurück.
  - `Scan_image_request_returns_the_page_images`: Scan-PDF-Fixture → `ImagesResult` mit ≥ 1 Bild.
  - `Unreadable_file_is_answered_with_the_everyday_message`: kaputtes DOCX → `FailureResult`, Meldung enthält „DOCX“.
  - `Unexpected_errors_do_not_leak_their_message`: Testformat `".boom"` wirft `InvalidOperationException("geheim D:\\Akten\\Brief an Erika.docx")` → `FailureResult("Die Datei konnte nicht gelesen werden.")`.
  - `Response_larger_than_the_limit_is_rejected`: `ReadResponse(stream, maxBytes: 10)` auf eine 100-Zeichen-Antwort → `InvalidDataException`.
  - `Garbage_instead_of_a_response_is_rejected`: zufällige Bytes → `InvalidDataException`.
- [ ] **Step 2:** Tests laufen → Kompilierfehler.
- [ ] **Step 3:** Implementieren wie unter Interfaces.
- [ ] **Step 4:** `dotnet test tests/Mascoro.Infrastructure.Tests --filter "FullyQualifiedName~FileReaderHostTests"` → grün.
- [ ] **Step 5:** Commit `Phase 18 (2): message format and reader host`.

### Task 3: Kindprozess starten, überwachen, beenden

**Files:**
- Create: `src/Mascoro.Infrastructure/Files/Isolation/ReaderCommand.cs`, `ReaderLimits.cs`, `IsolatedReader.cs`
- Create: `tests/Mascoro.FileReader.TestHost/Mascoro.FileReader.TestHost.csproj` (Exe, net10.0, `IsPackable=false`), `Program.cs`, `TestReader.cs`; in `Mascoro.sln` aufnehmen
- Modify: `src/Mascoro.Infrastructure/Properties/AssemblyInfo.cs` o. ä.: `InternalsVisibleTo("Mascoro.FileReader.TestHost")`
- Test: `tests/Mascoro.Infrastructure.Tests/Files/Isolation/IsolatedReaderTests.cs` (Projekt referenziert das TestHost-Projekt)

**Interfaces:**
- Consumes: `ReaderProtocol`, `FileReaderHost` (Task 2).
- Produces:
  - `public sealed record ReaderCommand(string FileName, IReadOnlyList<string> Arguments) { public static ReaderCommand ForCurrentProcess(); }` — `Environment.ProcessPath` + `[FileReaderHost.Argument]`; wirft `InvalidOperationException`, wenn `ProcessPath` fehlt.
  - `public sealed class ReaderLimits { TimeSpan Timeout = 2 min; long MemoryLimitBytes = 1 GiB; long MaxResponseBytes = 512 MiB; }` (init-Eigenschaften, Werte ≤ 0 abgelehnt wie `FileEngineOptions`).
  - `public sealed class IsolatedReader { public IsolatedReader(ReaderCommand command, ReaderLimits? limits = null); internal Task<ReaderResponse> RunAsync(ReaderRequest request, CancellationToken ct); }`
    Start: `UseShellExecute=false`, `CreateNoWindow=true`, stdin/stdout/stderr umgeleitet, `Environment["DOTNET_GCHeapHardLimit"] = "0x" + MemoryLimitBytes.ToString("X")`. Auftrag schreiben und Antwort lesen **gleichzeitig**; stderr in einen verworfenen Puffer leeren. Zeitlimit/Abbruch → `Kill(entireProcessTree: true)`. Nicht-null-Rückgabe, abgeschnittene oder ungültige Antwort, Start schlägt fehl → `DocumentProcessingException(IsolatedReader.Stopped)` mit `public const string Stopped = "Die Datei konnte nicht gelesen werden – das Lesen wurde abgebrochen, um Mascoro zu schützen."`; Zeitlimit → `"Die Datei konnte nicht rechtzeitig gelesen werden."`. `FailureResult` → `DocumentProcessingException(message)`, aber nur wenn ≤ 300 Zeichen und ohne Steuerzeichen, sonst `Stopped`. Abbruch durch den Nutzer → `OperationCanceledException`.
  - TestHost `Program.Main(args)`: `args[0] == FileReaderHost.Argument` → `FileReaderHost.Run(stdin, stdout, testFormats)` mit Testformaten:
    `.crash` → `Environment.FailFast("test")`; `.overflow` → echte Endlosrekursion (Stapelüberlauf); `.hang` → `Thread.Sleep(Infinite)`; `.hog` → Speicher in 64-MiB-Blöcken anfordern und behalten; `.noisy` → 10 MB auf stderr, dann Text „ok“; `.garbage` → Zufallsbytes auf stdout, Ende.
  - `TestReader.Command` (öffentlich, statisch): `dotnet`-Programm (`DOTNET_HOST_PATH`, sonst `"dotnet"`) + `[Pfad der TestHost.dll, FileReaderHost.Argument]`.

- [ ] **Step 1: Failing tests** (`IsolatedReaderTests`, Grenzen in Tests: Zeitlimit 10 s, Speicher 256 MiB):
  - `Text_is_read_in_another_process`: TXT „Hallo“ → `TextResult("Hallo")`.
  - `Crashing_reader_is_reported_as_unreadable` (`.crash`), `Stack_overflow_is_reported_as_unreadable` (`.overflow`): `DocumentProcessingException` mit Meldung `IsolatedReader.Stopped`; der Testprozess läuft weiter.
  - `Hanging_reader_is_stopped_after_the_time_limit` (`.hang`, Zeitlimit 2 s): Ausnahme mit „nicht rechtzeitig“, Dauer < 10 s.
  - `Memory_hungry_reader_is_stopped` (`.hog`, 256 MiB): `DocumentProcessingException`; Arbeitsspeicher des Testprozesses wächst um < 100 MB.
  - `Garbage_answer_is_rejected` (`.garbage`) → `Stopped`.
  - `Noisy_reader_still_answers` (`.noisy`) → `TextResult("ok")`.
  - `Large_text_survives_the_round_trip`: 20 MB TXT → identischer Text.
  - `Cancelling_stops_the_reader_process` (`.hang`, Abbruch nach 500 ms) → `OperationCanceledException`; kein Prozess mit der TestHost-DLL in der Befehlszeile bleibt übrig (über die zurückgegebene Prozess-Id prüfen: `IsolatedReader` stellt dafür `internal int? LastProcessId` bereit).
  - `Two_files_can_be_read_at_the_same_time`: zwei Aufträge parallel → beide Texte korrekt.
  - `The_path_is_never_passed_to_the_reader`: `ReaderCommand.ForCurrentProcess().Arguments` ist genau `[FileReaderHost.Argument]`.
- [ ] **Step 2:** Tests laufen → Kompilierfehler.
- [ ] **Step 3:** Implementieren wie unter Interfaces.
- [ ] **Step 4:** `dotnet test tests/Mascoro.Infrastructure.Tests --filter "FullyQualifiedName~IsolatedReaderTests"` → grün; dann ganzes Projekt grün.
- [ ] **Step 5:** Neue Meldungen in `src/Mascoro.Presentation/ViewModels/CoreMessages.English.cs` übersetzen; `dotnet test tests/Mascoro.Presentation.Tests` grün.
- [ ] **Step 6:** Commit `Phase 18 (3): reader process with time, memory and output limits`.

### Task 4: Abgeschotteter Leser in App-Diensten und Texterkennung

**Files:**
- Create: `src/Mascoro.Infrastructure/Files/IsolatedFileEngine.cs`
- Modify: `src/Mascoro.Infrastructure/Extensions/ServiceCollectionExtensions.cs`, `src/Mascoro.Infrastructure/Ocr/TesseractOcrEngine.cs`
- Modify (Tests, die über DI oder OCR echte PDFs lesen): `tests/Mascoro.Integration.Tests/PipelineEndToEndTests.cs`, `EvasionTests.cs`, `DiContainerTests.cs`, `tests/Mascoro.Infrastructure.Tests/Ocr/*` — registrieren bzw. übergeben `TestReader.Command`
- Test: `tests/Mascoro.Infrastructure.Tests/Files/Isolation/IsolatedFileEngineTests.cs`, `tests/Mascoro.Integration.Tests/DiContainerTests.cs`

**Interfaces:**
- Consumes: `IsolatedReader`, `ReaderCommand`, `ReaderLimits` (Task 3), `FileEngine.SupportedExtensions`.
- Produces:
  - `public sealed class IsolatedFileEngine : IFileEngine { public IsolatedFileEngine(IsolatedReader reader, FileEngineOptions? options = null); }` — prüft im Hauptprozess wie bisher (absoluter Pfad, Endung, Existenz, Größe), liest die Bytes, schickt `ReaderJob.Text`; leerer Text → bisherige Meldung „enthält keinen lesbaren Text“ (damit die OCR-Weiche in `AnonymizeDocumentUseCase` gleich bleibt).
  - `TesseractOcrEngine(OcrOptions? options = null, IsolatedReader? reader = null)`; `reader` fehlt → `new IsolatedReader(ReaderCommand.ForCurrentProcess())`. PDF-Seitenbilder nur noch über `ReaderJob.ScanImages`.
  - DI: `TryAddSingleton(new ReaderLimits())`, `TryAddSingleton(_ => ReaderCommand.ForCurrentProcess())`, `TryAddSingleton<IsolatedReader>`, `IFileEngine` → `IsolatedFileEngine`; `IOcrEngine` bekommt den `IsolatedReader`.

- [ ] **Step 1: Failing tests**
  - `IsolatedFileEngineTests.Docx_is_read_through_the_reader_process`: vorhandenes DOCX-Fixture → gleicher Text wie `new FileEngine().ExtractTextAsync`.
  - `IsolatedFileEngineTests.Crashing_reader_ends_in_an_everyday_message`: Datei `x.crash` mit `IsolatedFileEngine(new IsolatedReader(TestReader.Command))` — dafür nimmt `IsolatedFileEngine` Testformate an, wenn `internal IsolatedFileEngine(IsolatedReader, FileEngineOptions?, IReadOnlyList<string> extraExtensions)` → `DocumentProcessingException(IsolatedReader.Stopped)`.
  - `IsolatedFileEngineTests.Missing_file_is_reported_without_starting_a_process`: `LastProcessId` bleibt `null`.
  - `DiContainerTests.File_engine_is_the_isolated_reader`: `GetRequiredService<IFileEngine>().Should().BeOfType<IsolatedFileEngine>()`.
  - `DiContainerTests.No_in_process_file_engine_is_registered`: keine Registrierung mit `ImplementationType == typeof(FileEngine)`.
  - `OcrEngineTests`: bestehender Scan-PDF-Test läuft mit `TestReader.Command` grün.
- [ ] **Step 2:** Tests laufen → rot.
- [ ] **Step 3:** Implementieren; betroffene Integrationstests registrieren `services.AddSingleton(TestReader.Command)` **vor** `AddMascoroInfrastructure()` (Projekt-Verweis auf das TestHost-Projekt ergänzen).
- [ ] **Step 4:** `dotnet test Mascoro.sln --filter "Category!=Smoke"` → alles grün.
- [ ] **Step 5:** Commit `Phase 18 (4): app reads files only through the reader process`.

### Task 5: Mascoro als eigener Leser starten

**Files:**
- Modify: `src/Mascoro.UI/Program.cs`
- Create: `tests/Mascoro.UI.SmokeTests/ReaderProcessTests.cs` (`[Trait("Category", "Reader")]` — läuft in CI auf allen drei Systemen, braucht keinen Bildschirm)

**Interfaces:**
- Consumes: `FileReaderHost.Argument`, `FileReaderHost.Run(Stream, Stream)`, `IsolatedReader`, `ReaderCommand`.
- Produces: `public static int Main(string[] args)` — bei `args is [FileReaderHost.Argument]` sofort `FileReaderHost.Run(Console.OpenStandardInput(), Console.OpenStandardOutput())` zurückgeben, **bevor** Avalonia startet; sonst wie bisher (Rückgabe 0).

- [ ] **Step 1: Failing test** `ReaderProcessTests.Built_app_reads_a_file_as_its_own_reader`: baut die App wie der Rauchtest (gemeinsamen Bau-Helfer aus dem Rauchtest herausziehen), dann `new IsolatedReader(new ReaderCommand(<gebaute Mascoro-Programmdatei>, [FileReaderHost.Argument]))` liest ein TXT „Hallo aus dem Leser“ → `TextResult` mit genau diesem Text; Dauer wird ausgegeben (Messung der Mehrkosten). Zweiter Test `Built_app_without_reader_argument_does_not_answer_on_stdout` entfällt — der Rauchtest deckt den normalen Start ab.
- [ ] **Step 2:** Test läuft → rot (App startet Oberfläche statt zu antworten → Zeitlimit).
- [ ] **Step 3:** `Program.Main` umstellen.
- [ ] **Step 4:** `dotnet test tests/Mascoro.UI.SmokeTests --filter Category=Reader` → grün; Rauchtest `--filter Category=Smoke` (öffnet kurz ein Fenster — JMX vorher Bescheid geben) → grün.
- [ ] **Step 5:** `.github/workflows/release.yml` und CI-Filter prüfen: `Category!=Smoke&Category!=Model` schließt `Reader` ein — so bestätigt jeder Release-Lauf den echten Leser auf Windows, macOS und Linux.
- [ ] **Step 6:** Commit `Phase 18 (5): Mascoro starts itself as the file reader`.

### Task 6: Abschluss — Unterlagen, Version 1.3.0, Prüfung

**Files:**
- Modify: `Directory.Build.props` (1.3.0), `CHANGELOG.md`, `CITATION.cff`, Webseite-Versionsangaben (wie `DocumentationTests` verlangen), `docs/architecture.md` (Lesen im Kindprozess), `docs/threat-model.md` / `docs/compliance/compliance-matrix.md` (O2/P5/P11 → erledigt, Testnamen müssen existieren), `README.md`/`README.de.md` Abschnitt Sicherheit (ein Satz), `llms-full.txt` neu erzeugen, `CLAUDE.md` (Phase-18-Entscheidungen + Phasentabelle)
- Create: `docs/phase-reports/mascoro-phase18-report.md` (Was gebaut, Entscheidungen, gemessene Mehrkosten je Datei, Risiken: keine OS-Sperren, Testformate nur im TestHost)

- [ ] **Step 1:** Volle Tests Windows: `dotnet test Mascoro.sln` (inkl. Rauchtest, vorher ankündigen) → grün; Log in Datei.
- [ ] **Step 2:** Danach (nicht parallel!) Linux: `scripts/test-linux.sh` → grün.
- [ ] **Step 3:** Mutationsproben (je Probe Datei zurücksetzen + `os.utime`): Zeitlimit-Kill entfernen, stderr nicht leeren, `FailureResult`-Längenprüfung entfernen, `DOTNET_GCHeapHardLimit` weglassen, `IFileEngine` wieder auf `FileEngine` registrieren, Leser-Argument in `Main` entfernen → je mindestens ein Test rot.
- [ ] **Step 4:** Unterlagen + Bericht schreiben, `DocumentationTests` grün.
- [ ] **Step 5:** Commit `Phase 18 (6): version 1.3.0 – report, documents`. Push, Tag und Veröffentlichen nur nach Rückfrage bei JMX.
