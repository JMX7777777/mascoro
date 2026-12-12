# Mascoro Phase 1 — Core Engine Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** .NET 9 Solution mit Clean Architecture aufsetzen — alle Projekte, DI-Container, Logging, Konfiguration. Anwendung startet fehlerfrei.

**Architecture:** Clean Architecture mit 5 Projekten (Core, Application, Infrastructure, Security, UI). Core hat keine externen Abhängigkeiten. DI über Microsoft.Extensions.DependencyInjection.

**Tech Stack:** .NET 9, WinUI 3 (WindowsAppSDK 1.6+), Serilog, CommunityToolkit.Mvvm, xUnit, FluentAssertions, Moq

**Spec:** docs/project-structure.md, docs/architecture.md

## Global Constraints

- Target Framework: `net9.0` für alle Nicht-UI-Projekte; `net9.0-windows10.0.19041.0` für Mascoro.UI
- UseWinUI: true in Mascoro.UI.csproj
- Kein Klartextdaten in Log-Ausgaben (SecureLogger Wrapper ab Tag 1)
- Alle Exceptions erben von `MascoroException` (eigene Basisklasse)
- Namespacing: `Mascoro.Core`, `Mascoro.Application`, `Mascoro.Infrastructure`, `Mascoro.Security`, `Mascoro.UI`
- Sprache: C# 13, nullable enabled, implicit usings enabled

## Review Focus

- **Null-Referenzen in DI-Auflösung:** Wenn ein Service nicht registriert ist, muss der Fehler sofort beim Start sichtbar sein, nicht erst zur Laufzeit.
- **Zirkuläre Abhängigkeiten:** Core darf Infrastructure nicht referenzieren. Test: `dotnet build` schlägt fehl bei falscher Referenz.
- **WinUI App startet auf Windows 10 (10.0.19041):** MinVersion muss korrekt gesetzt sein.
- **Serilog schreibt keine PII:** LogSanitizer muss ab erster Log-Zeile aktiv sein.
- **appsettings.json wird verschlüsselt geladen:** Klartextkonfiguration darf nicht auf Disk liegen (ab Phase 7, aber Abstraktionsinterface jetzt).

---

### Task 1: Solution und Projekte anlegen

**Files:**
- Create: `Mascoro.sln`
- Create: `src/Mascoro.Core/Mascoro.Core.csproj`
- Create: `src/Mascoro.Application/Mascoro.Application.csproj`
- Create: `src/Mascoro.Infrastructure/Mascoro.Infrastructure.csproj`
- Create: `src/Mascoro.Security/Mascoro.Security.csproj`
- Create: `src/Mascoro.UI/Mascoro.UI.csproj`
- Create: `tests/Mascoro.Core.Tests/Mascoro.Core.Tests.csproj`
- Create: `tests/Mascoro.Integration.Tests/Mascoro.Integration.Tests.csproj`

**Interfaces:**
- Produces: Solution mit korrekten Projektreferenzen (Application→Core, Infrastructure→Application, Security→Core+Application, UI→Application+Security)

- [ ] **Step 1: Solution erstellen**

```bash
dotnet new sln -n Mascoro
mkdir -p src tests
```

- [ ] **Step 2: Projekte erstellen**

```bash
dotnet new classlib -n Mascoro.Core -f net9.0 -o src/Mascoro.Core
dotnet new classlib -n Mascoro.Application -f net9.0 -o src/Mascoro.Application
dotnet new classlib -n Mascoro.Infrastructure -f net9.0 -o src/Mascoro.Infrastructure
dotnet new classlib -n Mascoro.Security -f net9.0 -o src/Mascoro.Security
dotnet new xunit -n Mascoro.Core.Tests -f net9.0 -o tests/Mascoro.Core.Tests
dotnet new xunit -n Mascoro.Integration.Tests -f net9.0 -o tests/Mascoro.Integration.Tests
```

- [ ] **Step 3: WinUI 3 Projekt erstellen**

```bash
dotnet new winui -n Mascoro.UI -o src/Mascoro.UI
```
Falls kein WinUI-Template: `dotnet new winui3` nach WindowsAppSDK-Installation.

- [ ] **Step 4: Projekte zur Solution hinzufügen**

```bash
dotnet sln add src/Mascoro.Core/Mascoro.Core.csproj
dotnet sln add src/Mascoro.Application/Mascoro.Application.csproj
dotnet sln add src/Mascoro.Infrastructure/Mascoro.Infrastructure.csproj
dotnet sln add src/Mascoro.Security/Mascoro.Security.csproj
dotnet sln add src/Mascoro.UI/Mascoro.UI.csproj
dotnet sln add tests/Mascoro.Core.Tests/Mascoro.Core.Tests.csproj
dotnet sln add tests/Mascoro.Integration.Tests/Mascoro.Integration.Tests.csproj
```

- [ ] **Step 5: Projektreferenzen setzen**

```bash
dotnet add src/Mascoro.Application reference src/Mascoro.Core
dotnet add src/Mascoro.Infrastructure reference src/Mascoro.Application
dotnet add src/Mascoro.Security reference src/Mascoro.Core
dotnet add src/Mascoro.Security reference src/Mascoro.Application
dotnet add src/Mascoro.UI reference src/Mascoro.Application
dotnet add src/Mascoro.UI reference src/Mascoro.Security
dotnet add tests/Mascoro.Core.Tests reference src/Mascoro.Core
dotnet add tests/Mascoro.Integration.Tests reference src/Mascoro.Application
dotnet add tests/Mascoro.Integration.Tests reference src/Mascoro.Infrastructure
```

- [ ] **Step 6: Build prüfen**

```bash
dotnet build Mascoro.sln
```
Erwartetes Ergebnis: `Build succeeded. 0 Error(s)`

- [ ] **Step 7: Commit**

```bash
git init && git add .
git commit -m "feat: solution scaffolding with 5 projects and test projects"
```

---

### Task 2: Core — Basisexceptions und Domain-Modelle

**Files:**
- Create: `src/Mascoro.Core/Exceptions/MascoroException.cs`
- Create: `src/Mascoro.Core/Exceptions/PrivacyPipelineException.cs`
- Create: `src/Mascoro.Core/Exceptions/TokenVerificationException.cs`
- Create: `src/Mascoro.Core/Exceptions/VaultException.cs`
- Create: `src/Mascoro.Core/Models/Entity.cs`
- Create: `src/Mascoro.Core/Models/Document.cs`
- Create: `src/Mascoro.Core/Models/Token.cs`
- Create: `src/Mascoro.Core/Models/ProcessingResult.cs`
- Create: `src/Mascoro.Core/Models/RiskScore.cs`
- Test: `tests/Mascoro.Core.Tests/Models/EntityTests.cs`

**Interfaces:**
- Produces: `Entity(EntityType Type, int StartIndex, int EndIndex, string OriginalValue)` — record
- Produces: `Document(Guid Id, string FilePath, string RawText, IReadOnlyList<Entity> Entities)`
- Produces: `Token(string Value, Guid DocumentId, EntityType EntityType)` — `Value` = "PV::uuid::hash"
- Produces: `ProcessingResult(bool IsSuccess, Document? Document, IReadOnlyList<string> Errors)`
- Produces: `RiskScore(double Value, IReadOnlyList<string> Findings)` — Value zwischen 0.0 und 1.0

- [ ] **Step 1: Failing Test schreiben**

```csharp
// EntityTests.cs
[Fact]
public void Entity_WithValidData_HasCorrectProperties()
{
    var entity = new Entity(EntityType.Name, 0, 10, "Max Muster");
    Assert.Equal(EntityType.Name, entity.Type);
    Assert.Equal("Max Muster", entity.OriginalValue);
    Assert.Equal(10, entity.Length); // EndIndex - StartIndex
}
```

- [ ] **Step 2: Test zum Scheitern bringen**

```bash
dotnet test tests/Mascoro.Core.Tests --filter "EntityTests"
```
Erwartetes Ergebnis: FAIL — `Entity` nicht definiert

- [ ] **Step 3: `EntityType` Enum und `Entity` Record implementieren**

`EntityType`: `Name, Address, Email, Phone, Iban, CustomerNumber, DvgwRuleset, OperatingPressure, TestPressure, LeakRate, StationData, NetworkData`

`Entity`: record mit `Length` berechnet als `EndIndex - StartIndex`

- [ ] **Step 4: Alle weiteren Models implementieren**

Implementiere `Document`, `Token`, `ProcessingResult`, `RiskScore` und alle Exceptions. `MascoroException : Exception` als Basis.

- [ ] **Step 5: Tests grün**

```bash
dotnet test tests/Mascoro.Core.Tests
```
Erwartetes Ergebnis: PASS

- [ ] **Step 6: Commit**

```bash
git add src/Mascoro.Core/ tests/Mascoro.Core.Tests/
git commit -m "feat: core domain models and exceptions"
```

---

### Task 3: Core — Abstractions (Interfaces für alle Engines)

**Files:**
- Create: `src/Mascoro.Core/Abstractions/IFileEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/IMetaSanitizer.cs`
- Create: `src/Mascoro.Core/Abstractions/IDsgvoEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/IDvgwEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/ITokenEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/IOcrEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/ISemanticPrivacyEngine.cs`
- Create: `src/Mascoro.Core/Abstractions/IAttackSimulator.cs`
- Create: `src/Mascoro.Core/Abstractions/IRecoveryEngine.cs`

**Interfaces:**
- Produces: `IFileEngine.ExtractAsync(string filePath) → Task<Document>`
- Produces: `IFileEngine.WriteAsync(Document doc, string outputPath) → Task`
- Produces: `IMetaSanitizer.SanitizeAsync(Document doc) → Task<Document>`
- Produces: `IDsgvoEngine.DetectAsync(Document doc) → Task<IReadOnlyList<Entity>>`
- Produces: `IDvgwEngine.DetectAsync(Document doc) → Task<IReadOnlyList<Entity>>`
- Produces: `ITokenEngine.TokenizeAsync(Document doc, IReadOnlyList<Entity> entities) → Task<Document>`
- Produces: `ITokenEngine.VerifyTokenAsync(string token) → Task<bool>`
- Produces: `ISemanticPrivacyEngine.AnalyzeAsync(Document doc) → Task<RiskScore>`
- Produces: `IAttackSimulator.SimulateAsync(Document tokenizedDoc) → Task<RiskScore>`
- Produces: `IRecoveryEngine.RecoverAsync(string tokenizedText, Guid documentId) → Task<string>`

- [ ] **Step 1: Interfaces implementieren**

Alle Interfaces als `public interface` mit `CancellationToken cancellationToken = default` als letztem Parameter.

- [ ] **Step 2: Build prüfen**

```bash
dotnet build src/Mascoro.Core
```
Erwartetes Ergebnis: `0 Errors`

- [ ] **Step 3: Commit**

```bash
git add src/Mascoro.Core/Abstractions/
git commit -m "feat: engine abstractions (interfaces for all 9 engines)"
```

---

### Task 4: Application — Enums und DI-Erweiterungen

**Files:**
- Create: `src/Mascoro.Application/Enums/ProcessingMode.cs`
- Create: `src/Mascoro.Application/Abstractions/IVaultRepository.cs`
- Create: `src/Mascoro.Application/Abstractions/IAuditRepository.cs`
- Create: `src/Mascoro.Application/Abstractions/IPolicyRepository.cs`
- Create: `src/Mascoro.Application/DependencyInjection/ApplicationExtensions.cs`

**Interfaces:**
- Produces: `ProcessingMode` Enum: `Standard = 0, Extended = 1, CriticalInfrastructure = 2`
- Produces: `IVaultRepository.StoreAsync(Token token) → Task`, `.RetrieveAsync(string tokenValue) → Task<string?>`, `.DeleteAsync(string tokenValue) → Task`
- Produces: `IAuditRepository.AppendAsync(AuditEntry entry) → Task`, `.GetEntriesAsync(Guid documentId) → Task<IReadOnlyList<AuditEntry>>`
- Produces: `ApplicationExtensions.AddMascoroApplication(this IServiceCollection services) → IServiceCollection`

- [ ] **Step 1: Enums und Repository-Interfaces schreiben**

`AuditEntry`: record mit `Guid Id, DateTime TimestampUtc, string UserId, string Action, Guid DocumentId, string PreviousEntryHash`

- [ ] **Step 2: `AddMascoroApplication()` implementieren**

Registriert alle Application-Services als Scoped. Noch ohne konkrete Implementierungen — nur Platzhalter-Interface-Registrierungen.

- [ ] **Step 3: Build**

```bash
dotnet build src/Mascoro.Application
```

- [ ] **Step 4: Commit**

```bash
git commit -m "feat: application enums, repository interfaces, DI extension"
```

---

### Task 5: Infrastructure — Logging (SecureLogger)

**Files:**
- Create: `src/Mascoro.Infrastructure/Logging/SecureLogger.cs`
- Create: `src/Mascoro.Infrastructure/Logging/LogSanitizer.cs`
- Test: `tests/Mascoro.Core.Tests/Logging/LogSanitizerTests.cs`

**Interfaces:**
- Consumes: `Microsoft.Extensions.Logging.ILogger<T>`
- Produces: `SecureLogger<T>` — wrapper um `ILogger<T>`, ruft `LogSanitizer.Sanitize()` vor jeder Log-Ausgabe

- [ ] **Step 1: Failing Test**

```csharp
[Fact]
public void LogSanitizer_RemovesEmailFromMessage()
{
    var sanitized = LogSanitizer.Sanitize("Verarbeite max@example.com");
    Assert.DoesNotContain("max@example.com", sanitized);
    Assert.Contains("[EMAIL_REDACTED]", sanitized);
}

[Fact]
public void LogSanitizer_RemovesIbanFromMessage()
{
    var sanitized = LogSanitizer.Sanitize("IBAN: DE89370400440532013000");
    Assert.DoesNotContain("DE89370400440532013000", sanitized);
}
```

- [ ] **Step 2: Test zum Scheitern bringen**

```bash
dotnet test tests/Mascoro.Core.Tests --filter "LogSanitizerTests"
```

- [ ] **Step 3: `LogSanitizer.Sanitize(string message) → string` implementieren**

Regex-basierte Ersetzung: E-Mail → `[EMAIL_REDACTED]`, IBAN → `[IBAN_REDACTED]`, Tel → `[PHONE_REDACTED]`. Statische Methode, da im Hot-Path.

- [ ] **Step 4: Tests grün**

```bash
dotnet test tests/Mascoro.Core.Tests --filter "LogSanitizerTests"
```

- [ ] **Step 5: `SecureLogger<T>` implementieren**

Wrapper der alle `ILogger.Log*` Methoden durch `LogSanitizer.Sanitize()` leitet.

- [ ] **Step 6: Commit**

```bash
git commit -m "feat: SecureLogger and LogSanitizer — PII never reaches log output"
```

---

### Task 6: Infrastructure — DI-Gesamtregistrierung + Startup-Test

**Files:**
- Create: `src/Mascoro.Infrastructure/DependencyInjection/InfrastructureExtensions.cs`
- Create: `src/Mascoro.Security/DependencyInjection/SecurityExtensions.cs`
- Test: `tests/Mascoro.Integration.Tests/Startup/DiContainerTests.cs`

**Interfaces:**
- Consumes: `ApplicationExtensions.AddMascoroApplication()`
- Produces: `InfrastructureExtensions.AddMascoroInfrastructure(this IServiceCollection services, IConfiguration config) → IServiceCollection`
- Produces: `SecurityExtensions.AddMascoroSecurity(this IServiceCollection services) → IServiceCollection`

- [ ] **Step 1: Failing Integration Test**

```csharp
[Fact]
public void DiContainer_ResolvesAllRegisteredServices_WithoutException()
{
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddMascoroApplication();
    // Infrastructure und Security ohne echten Vault (InMemory-Stubs)
    services.AddMascoroInfrastructureTesting(); // Test-Override

    var provider = services.BuildServiceProvider(validateOnBuild: true);
    // Wenn kein Fehler → Test grün
    Assert.NotNull(provider);
}
```

- [ ] **Step 2: `AddMascoroInfrastructure()` implementieren**

Registriert Serilog als `ILogger`, `SecureLogger` als Decorator, Null-Implementierungen der Repository-Interfaces (InMemory für Tests).

- [ ] **Step 3: Tests grün**

```bash
dotnet test tests/Mascoro.Integration.Tests --filter "DiContainerTests"
```

- [ ] **Step 4: `dotnet build Mascoro.sln` — Solution-weit sauber**

```bash
dotnet build Mascoro.sln
```
Erwartetes Ergebnis: `0 Errors`

- [ ] **Step 5: Commit**

```bash
git commit -m "feat: full DI wiring — application starts without errors (Phase 1 complete)"
```

---

## Abnahmekriterium Phase 1

```bash
dotnet build Mascoro.sln          # 0 Errors
dotnet test Mascoro.sln           # Alle Tests grün
```

Die WinUI 3 App startet auf Windows (Phase 1 UI ist leeres Fenster mit Titel "AI Privacy Gateway").
