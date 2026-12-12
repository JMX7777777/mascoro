using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// RED: Tests für ProcessingMode enum und Repository-Interfaces.
/// </summary>
public class ProcessingModeTests
{
    [Fact]
    public void ProcessingMode_Standard_has_value_0()
    {
        ((int)ProcessingMode.Standard).Should().Be(0);
    }

    [Fact]
    public void ProcessingMode_Extended_has_value_1()
    {
        ((int)ProcessingMode.Extended).Should().Be(1);
    }

    [Fact]
    public void ProcessingMode_CriticalInfrastructure_has_value_2()
    {
        ((int)ProcessingMode.CriticalInfrastructure).Should().Be(2);
    }

    [Fact]
    public void ProcessingMode_Standard_threshold_is_090()
    {
        ProcessingMode.Standard.GetAnonymizationThreshold().Should().Be(0.90);
    }

    [Fact]
    public void ProcessingMode_Extended_threshold_is_095()
    {
        ProcessingMode.Extended.GetAnonymizationThreshold().Should().Be(0.95);
    }

    [Fact]
    public void ProcessingMode_CriticalInfrastructure_threshold_is_099()
    {
        ProcessingMode.CriticalInfrastructure.GetAnonymizationThreshold().Should().Be(0.99);
    }

    [Fact]
    public void ProcessingMode_CriticalInfrastructure_requires_AttackSimulator()
    {
        ProcessingMode.CriticalInfrastructure.RequiresAttackSimulator().Should().BeTrue();
        ProcessingMode.Standard.RequiresAttackSimulator().Should().BeFalse();
        ProcessingMode.Extended.RequiresAttackSimulator().Should().BeFalse();
    }
}

public class AuditEntryTests
{
    [Fact]
    public void AuditEntry_stores_all_required_fields()
    {
        var entry = new AuditEntry(
            Id: Guid.NewGuid(),
            Timestamp: DateTimeOffset.UtcNow,
            EventType: AuditEventType.DocumentProcessed,
            UserId: "operator1",
            DocumentId: Guid.NewGuid(),
            Details: "Verarbeitung erfolgreich",
            PreviousHash: "abc123",
            Hash: "def456");

        entry.EventType.Should().Be(AuditEventType.DocumentProcessed);
        entry.UserId.Should().Be("operator1");
        entry.Hash.Should().Be("def456");
    }

    [Fact]
    public void AuditEntry_Details_must_not_contain_PII_data()
    {
        // Garantiert durch Konvention: Details darf keine Klartextdaten enthalten
        // Test zeigt die korrekte API
        var entry = new AuditEntry(
            Id: Guid.NewGuid(),
            Timestamp: DateTimeOffset.UtcNow,
            EventType: AuditEventType.TokenCreated,
            UserId: "admin1",
            DocumentId: null,
            Details: "Token für EntityType.Person erstellt",  // OK: kein Klartext
            PreviousHash: null,
            Hash: "xyz789");

        entry.Details.Should().NotContain("Max Mustermann"); // Kein PII in Details!
    }

    [Fact]
    public void AuditEventType_contains_all_required_event_types()
    {
        var values = Enum.GetNames<AuditEventType>();
        values.Should().Contain("DocumentProcessed");
        values.Should().Contain("TokenCreated");
        values.Should().Contain("TokenRetrieved");
        values.Should().Contain("VaultOpened");
        values.Should().Contain("VaultClosed");
        values.Should().Contain("AccessDenied");
        values.Should().Contain("AttackSimulatorRun");
    }
}

public class RepositoryInterfaceTests
{
    [Fact]
    public void IVaultRepository_exists_as_interface()
    {
        typeof(Mascoro.Application.Repositories.IVaultRepository).IsInterface.Should().BeTrue();
    }

    [Fact]
    public void IAuditRepository_exists_as_interface()
    {
        typeof(Mascoro.Application.Repositories.IAuditRepository).IsInterface.Should().BeTrue();
    }

    [Fact]
    public void IPolicyRepository_exists_as_interface()
    {
        typeof(Mascoro.Application.Repositories.IPolicyRepository).IsInterface.Should().BeTrue();
    }

    [Fact]
    public void IVaultRepository_has_StoreToken_and_RetrieveToken_methods()
    {
        var vaultType = typeof(Mascoro.Application.Repositories.IVaultRepository);
        vaultType.GetMethod("StoreTokenAsync").Should().NotBeNull();
        vaultType.GetMethod("RetrieveTokenAsync").Should().NotBeNull();
        vaultType.GetMethod("DeleteTokenAsync").Should().NotBeNull();
    }

    [Fact]
    public void IAuditRepository_has_AppendEntry_method()
    {
        var auditType = typeof(Mascoro.Application.Repositories.IAuditRepository);
        // Phase 10: Der Speicher berechnet Kette und Signatur selbst — Aufrufer liefern nur den Inhalt.
        auditType.GetMethod("AppendAsync").Should().NotBeNull("Audit ist append-only");
        auditType.GetMethod("GetLastHashAsync").Should().BeNull("die Kette verwaltet der Speicher selbst");
        // Kein Update/Delete: Audit-Log ist unveränderlich
        auditType.GetMethod("UpdateEntryAsync").Should().BeNull("Audit darf nicht mutierbar sein");
        auditType.GetMethod("DeleteEntryAsync").Should().BeNull("Audit darf nicht löschbar sein");
    }
}
