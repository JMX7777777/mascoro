using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using FluentAssertions;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 14 — Architektur-Prinzip „Offline First / kein Klartext verlässt das Gerät“ als Test: Kein Mascoro-Baustein bindet eine
/// Netzwerk-Bibliothek ein. Wer später eine einbaut (Telemetrie, Update-Prüfung, Cloud-Anbindung), bekommt hier einen roten Test
/// und muss die Entscheidung bewusst treffen und dokumentieren.
/// <para>Gelesen werden die Verweise direkt aus den gebauten Dateien (ohne sie zu laden). Grenze: Fremdbibliotheken (Avalonia,
/// ONNX Runtime, PdfPig …) prüft dieser Test nicht — siehe Phase-14-Bericht.</para>
/// </summary>
public sealed class OfflineGuaranteeTests
{
    private static readonly string[] NetworkAssemblies =
        ["System.Net.Http", "System.Net.Requests", "System.Net.WebClient", "System.Net.Sockets", "System.Net.WebSockets", "System.Net.WebSockets.Client",
         "System.Net.Mail", "System.Net.NetworkInformation", "System.Net.Quic", "System.Net.Security", "System.Net.Ping", "System.Net.HttpListener"];

    public static TheoryData<string> MascoroAssemblies => new()
    {
        "Mascoro.Core", "Mascoro.Application", "Mascoro.Infrastructure", "Mascoro.Security", "Mascoro.Presentation", "Mascoro.UI",
    };

    /// <summary>Die zuletzt gebaute Datei des Bausteins unter <c>src/&lt;Name&gt;/bin</c>.</summary>
    private static string Built(string name)
    {
        return Directory.EnumerateFiles(Path.Combine(RepositoryRoot.Find(), "src", name, "bin"), name + ".dll", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc).First();
    }

    [Theory]
    [MemberData(nameof(MascoroAssemblies))]
    public void No_mascoro_assembly_references_a_network_library(string name)
    {
        using var pe = new PEReader(File.OpenRead(Built(name)));
        var metadata = pe.GetMetadataReader();
        var references = metadata.AssemblyReferences.Select(h => metadata.GetString(metadata.GetAssemblyReference(h).Name)).ToList();

        references.Should().NotBeEmpty();
        references.Should().NotIntersectWith(NetworkAssemblies, $"{name} darf kein Netzwerk benutzen (Offline First)");
    }
}
