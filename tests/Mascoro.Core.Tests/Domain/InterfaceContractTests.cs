using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using FluentAssertions;

namespace Mascoro.Core.Tests.Domain;

/// <summary>
/// RED: Vertrags-Tests für alle 9 Engine-Interfaces.
/// Diese Tests prüfen, dass die Interfaces existieren und die Signaturen stimmen.
/// Alle Interfaces müssen mit CancellationToken-Default-Parameter arbeiten.
/// </summary>
public class InterfaceContractTests
{
    [Fact]
    public void IFileEngine_exists_and_is_interface()
    {
        typeof(IFileEngine).IsInterface.Should().BeTrue();
    }

    [Fact]
    public void IFileEngine_has_ExtractTextAsync_method()
    {
        var method = typeof(IFileEngine).GetMethod("ExtractTextAsync");
        method.Should().NotBeNull("IFileEngine.ExtractTextAsync muss existieren");
        method!.ReturnType.Should().Be(typeof(Task<Document>));
    }

    [Fact]
    public void IMetaSanitizer_exists_and_has_SanitizeAsync()
    {
        typeof(IMetaSanitizer).IsInterface.Should().BeTrue();
        var method = typeof(IMetaSanitizer).GetMethod("SanitizeAsync");
        method.Should().NotBeNull("IMetaSanitizer.SanitizeAsync muss existieren");
    }

    [Fact]
    public void IDsgvoEngine_exists_and_has_DetectEntitiesAsync()
    {
        typeof(IDsgvoEngine).IsInterface.Should().BeTrue();
        var method = typeof(IDsgvoEngine).GetMethod("DetectEntitiesAsync");
        method.Should().NotBeNull();
    }

    [Fact]
    public void IDvgwEngine_exists_and_has_DetectDvgwEntitiesAsync()
    {
        typeof(IDvgwEngine).IsInterface.Should().BeTrue();
        var method = typeof(IDvgwEngine).GetMethod("DetectDvgwEntitiesAsync");
        method.Should().NotBeNull("DVGW-spezifische Erkennung muss vorhanden sein");
    }

    [Fact]
    public void ITokenEngine_exists_and_has_TokenizeAsync_and_DetokenizeAsync()
    {
        typeof(ITokenEngine).IsInterface.Should().BeTrue();
        typeof(ITokenEngine).GetMethod("TokenizeAsync").Should().NotBeNull();
        typeof(ITokenEngine).GetMethod("DetokenizeAsync").Should().NotBeNull();
    }

    [Fact]
    public void Detokenization_is_bound_to_a_document_and_requires_a_typed_role()
    {
        // Entscheidung JMX 2026-12-04: Platzhalter sind dokumentgebunden; Rolle als feste Auswahl statt Freitext.
        var parameters = typeof(ITokenEngine).GetMethod("DetokenizeAsync")!.GetParameters();

        parameters.Select(p => (p.Name, p.ParameterType)).Should().Equal(
            ("anonymizedText", typeof(string)),
            ("documentId", typeof(Guid)),
            ("requesterRole", typeof(UserRole)),
            ("cancellationToken", typeof(CancellationToken)));
    }

    [Fact]
    public void User_roles_are_viewer_operator_and_admin()
    {
        Enum.GetNames<UserRole>().Should().BeEquivalentTo("Viewer", "Operator", "Admin");
    }

    [Fact]
    public void IOcrEngine_exists_and_has_ExtractTextFromImageAsync()
    {
        typeof(IOcrEngine).IsInterface.Should().BeTrue();
        typeof(IOcrEngine).GetMethod("ExtractTextFromImageAsync").Should().NotBeNull();
    }

    [Fact]
    public void ISemanticPrivacyEngine_exists_and_has_AnalyzeContextAsync()
    {
        typeof(ISemanticPrivacyEngine).IsInterface.Should().BeTrue();
        typeof(ISemanticPrivacyEngine).GetMethod("AnalyzeContextAsync").Should().NotBeNull();
    }

    [Fact]
    public void ISemanticPrivacyEngine_has_AssessRisksAsync_returning_privacy_risks()
    {
        var method = typeof(ISemanticPrivacyEngine).GetMethod("AssessRisksAsync");

        method.Should().NotBeNull("Masterplan-Abnahme: semantische Risikoanalyse verfügbar");
        method!.ReturnType.Should().Be(typeof(Task<IReadOnlyList<PrivacyRisk>>));
    }

    [Fact]
    public void IAttackSimulator_exists_and_has_SimulateAsync_returning_RiskScore()
    {
        typeof(IAttackSimulator).IsInterface.Should().BeTrue();
        var method = typeof(IAttackSimulator).GetMethod("SimulateAsync");
        method.Should().NotBeNull();
        method!.ReturnType.Should().Be(typeof(Task<RiskScore>));
    }

    [Fact]
    public void IRecoveryEngine_exists_and_has_RestoreAsync()
    {
        typeof(IRecoveryEngine).IsInterface.Should().BeTrue();
        typeof(IRecoveryEngine).GetMethod("RestoreAsync").Should().NotBeNull();
    }

    [Fact]
    public void All_engine_interfaces_are_in_MASCORO_Core_Engines_namespace()
    {
        var engineAssembly = typeof(IFileEngine).Assembly;
        var engineInterfaces = new[]
        {
            typeof(IFileEngine), typeof(IMetaSanitizer), typeof(IDsgvoEngine),
            typeof(IDvgwEngine), typeof(ITokenEngine), typeof(IOcrEngine),
            typeof(ISemanticPrivacyEngine), typeof(IAttackSimulator), typeof(IRecoveryEngine)
        };

        foreach (var iface in engineInterfaces)
        {
            iface.Namespace.Should().Be("Mascoro.Core.Engines",
                $"{iface.Name} muss im Namespace Mascoro.Core.Engines liegen");
            iface.Assembly.Should().BeSameAs(engineAssembly,
                $"{iface.Name} muss in Mascoro.Core Assembly liegen");
        }
    }
}
