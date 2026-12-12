using System.Security.Cryptography;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Semantic;

/// <summary>
/// Dateien des lokalen Erkennungsmodells, wo sie liegen und ihre festgenagelten Prüfsummen.
/// Modell: „bert-base-multilingual-cased-ner-hrl“ (Davlan, Lizenz AFL-3.0; ONNX-int8-Export von Xenova,
/// Revision 263e82c06569c8c2ac46238a7ae5107598934234). Laden: scripts/download-models.ps1 bzw. .sh.
/// </summary>
internal static class NerModelFiles
{
    public const string FolderName = "ner-mbert-hrl";
    public const string ModelFile = "model_quantized.onnx";
    public const string VocabularyFile = "vocab.txt";

    /// <summary>Jede Datei wird vor dem Laden geprüft: Ein untergeschobenes Modell könnte Namen absichtlich übersehen.</summary>
    public static readonly IReadOnlyList<(string Name, string Sha256)> Manifest =
    [
        (ModelFile, "5b65139844be260b624a2a13782b01d122e613d64ce16ed0ba4d82e0b816f1a9"),
        (VocabularyFile, "fe0fda7c425b48c516fc8f160d594c8022a0808447475c1a7c6d6479763f310c"),
        ("config.json", "7aa891abae067f95a40f5e2005b3de44824a083f256802934a993d301ec25076"),
    ];

    /// <summary>Für das Audit-Log: welches Modell genau gearbeitet hat.</summary>
    public static string Version => $"bert-base-multilingual-cased-ner-hrl int8 (sha256 {Manifest[0].Sha256[..12]})";

    /// <summary>App-Datenordner des Benutzers: Windows %LOCALAPPDATA%\Mascoro\models, macOS ~/Library/Application Support/Mascoro/models,
    /// Linux ~/.local/share/Mascoro/models.</summary>
    public static string DefaultDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Mascoro", "models", FolderName);

    /// <summary>Phase 15f: Ordner des mitgelieferten Modells neben dem Programm (Installer).</summary>
    public static string BundledDirectory(string baseDirectory) => Path.Combine(baseDirectory, "models", FolderName);

    /// <summary>Mitgeliefertes Modell zuerst, sonst der Benutzerordner (geladen mit scripts/download-models). Geprüft wird der Inhalt beim Laden.</summary>
    public static string Locate(string bundledDirectory, string userDirectory, IReadOnlyList<(string Name, string Sha256)> manifest) =>
        IsPresent(bundledDirectory, manifest) ? bundledDirectory : userDirectory;

    public static bool IsPresent(string directory, IReadOnlyList<(string Name, string Sha256)> manifest) =>
        manifest.All(f => File.Exists(Path.Combine(directory, f.Name)));

    public static void Verify(string directory, IReadOnlyList<(string Name, string Sha256)> manifest)
    {
        if (!IsPresent(directory, manifest))
            throw new AnonymizationPipelineException(
                "Die KI-Erkennung ist nicht installiert (Modelldateien fehlen). Bitte scripts/download-models ausführen.");

        foreach (var (name, expected) in manifest)
        {
            using var stream = File.OpenRead(Path.Combine(directory, name));
            var actual = SHA256.HashData(stream);
            if (!CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(expected)))
                throw new AnonymizationPipelineException(
                    $"Das KI-Erkennungsmodell wurde verändert ({name} stimmt nicht mit der Prüfsumme überein) — es wird nicht verwendet.");
        }
    }
}
