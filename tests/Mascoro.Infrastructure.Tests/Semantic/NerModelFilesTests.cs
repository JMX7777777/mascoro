using System.Security.Cryptography;
using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

public sealed class NerModelFilesTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mascoro-model-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private (string Name, string Sha256) Write(string name, string content)
    {
        File.WriteAllText(Path.Combine(_directory, name), content, Encoding.UTF8);
        return (name, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(_directory, name)))));
    }

    [Fact]
    public void Unchanged_model_files_pass_the_check()
    {
        var manifest = new[] { Write("model.onnx", "gewichte"), Write("vocab.txt", "[PAD]") };

        var act = () => NerModelFiles.Verify(_directory, manifest);

        act.Should().NotThrow();
        NerModelFiles.IsPresent(_directory, manifest).Should().BeTrue();
    }

    [Fact]
    public void Missing_model_file_is_reported_as_not_installed()
    {
        var manifest = new[] { Write("model.onnx", "gewichte"), ("vocab.txt", new string('0', 64)) };

        var act = () => NerModelFiles.Verify(_directory, manifest);

        NerModelFiles.IsPresent(_directory, manifest).Should().BeFalse();
        act.Should().Throw<AnonymizationPipelineException>().WithMessage("*nicht installiert*");
    }

    [Fact]
    public void Exchanged_model_file_is_rejected()
    {
        // Ein untergeschobenes Modell könnte Namen absichtlich übersehen — darum wird jede Datei vor dem Laden geprüft.
        var manifest = new[] { Write("model.onnx", "gewichte") };
        File.WriteAllText(Path.Combine(_directory, "model.onnx"), "Gewichte", Encoding.UTF8);

        var act = () => NerModelFiles.Verify(_directory, manifest);

        act.Should().Throw<AnonymizationPipelineException>().WithMessage("*verändert*");
    }

    [Fact]
    public void Model_shipped_with_the_installer_is_used_first()
    {
        // Phase 15f: Der Installer legt das Modell neben das Programm — kein Download beim Start.
        var manifest = new[] { Write("model.onnx", "gewichte") };
        var user = Path.Combine(_directory, "benutzer");

        NerModelFiles.Locate(_directory, user, manifest).Should().Be(_directory);
        NerModelFiles.Locate(Path.Combine(_directory, "fehlt"), user, manifest).Should().Be(user, "ohne Installer-Modell gilt der Benutzerordner (scripts/download-models)");
        NerModelFiles.BundledDirectory("/app").Should().Be(Path.Combine("/app", "models", "ner-mbert-hrl"));
    }

    [Fact]
    public void Default_folder_is_in_the_users_application_data()
    {
        NerModelFiles.DefaultDirectory().Should().StartWith(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));
        // Phase 15: Ordner trägt den Produktnamen.
        NerModelFiles.DefaultDirectory().Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Should().Contain("Mascoro");
    }

    [Fact]
    [Trait("Category", "Model")]
    public void Downloaded_model_matches_the_pinned_checksums()
    {
        var act = () => NerModelFiles.Verify(ModelFixture.Directory, NerModelFiles.Manifest);

        act.Should().NotThrow("scripts/download-models lädt genau diese Dateien");
    }
}
