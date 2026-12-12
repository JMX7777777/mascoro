using System.Text.RegularExpressions;
using FluentAssertions;
using Mascoro.Application.Packages;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 15g — Handbücher und GitHub-Auftritt. Die Doku verspricht nur, was es gibt: jeder Verweis führt zu einer Datei,
/// das Beispiel-Paket nimmt Mascoro wirklich an und steht unverändert im Admin-Handbuch.
/// </summary>
public sealed partial class DocumentationTests
{
    private static readonly string Root = RepositoryRoot.Find();

    private static readonly string[] Pages =
    [
        "README.md", "README.en.md", "CONTRIBUTING.md", "SECURITY.md",
        Path.Combine("docs", "handbuch", "benutzer.md"), Path.Combine("docs", "handbuch", "admin.md"),
        Path.Combine("docs", "handbuch", "installation.md"), Path.Combine("docs", "handbuch", "veroeffentlichen.md"),
    ];

    [Fact]
    public void Example_package_is_accepted_by_Mascoro()
    {
        var json = File.ReadAllText(Path.Combine(Root, "docs", "handbuch", "beispiel-paket.json"));

        var package = PackageValidator.Parse(json);

        package.Id.Should().Be("steuerbuero");
        package.Entries.Should().HaveCount(3);
    }

    [Fact]
    public void Admin_guide_shows_the_example_package_unchanged()
    {
        var json = File.ReadAllText(Path.Combine(Root, "docs", "handbuch", "beispiel-paket.json")).ReplaceLineEndings("\n").Trim();
        var guide = File.ReadAllText(Path.Combine(Root, "docs", "handbuch", "admin.md")).ReplaceLineEndings("\n");

        guide.Should().Contain("```json\n" + json + "\n```");
    }

    [Fact]
    public void Every_local_link_and_image_in_the_documentation_exists()
    {
        var missing = new List<string>();
        foreach (var page in Pages)
        {
            var path = Path.Combine(Root, page);
            File.Exists(path).Should().BeTrue(page);
            var folder = Path.GetDirectoryName(path)!;
            var text = File.ReadAllText(path);
            var targets = MarkdownLink().Matches(text).Select(m => m.Groups[1].Value)
                .Concat(HtmlSource().Matches(text).Select(m => m.Groups[1].Value));
            foreach (var target in targets)
            {
                if (target.Contains("://", StringComparison.Ordinal) || target.StartsWith('#') || target.StartsWith("mailto:", StringComparison.Ordinal))
                    continue;
                var file = target.Split('#')[0];
                if (!File.Exists(Path.Combine(folder, file)) && !Directory.Exists(Path.Combine(folder, file)))
                    missing.Add($"{page}: {target}");
            }
        }

        missing.Should().BeEmpty();
    }

    [Fact]
    public void Website_loads_nothing_from_other_servers_and_every_local_target_exists()
    {
        var problems = new List<string>();
        foreach (var page in Directory.EnumerateFiles(Path.Combine(Root, "docs", "site"), "*.html", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(Root, page);
            var html = File.ReadAllText(page);
            // Geladen wird nur, was die Seite selbst mitbringt (Datenschutz: kein Abruf bei Dritten).
            foreach (Match m in LoadedResource().Matches(html))
            {
                var target = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                if (target.Contains("://", StringComparison.Ordinal) || target.StartsWith("//", StringComparison.Ordinal))
                    problems.Add($"{name}: lädt fremd {target}");
                else if (!File.Exists(Path.Combine(Path.GetDirectoryName(page)!, target)))
                    problems.Add($"{name}: fehlt {target}");
            }
            foreach (Match m in LocalAnchor().Matches(html))
            {
                var target = m.Groups[1].Value.Split('#')[0];
                if (target.Length == 0 || target.Contains("://", StringComparison.Ordinal))
                    continue;
                var path = Path.Combine(Path.GetDirectoryName(page)!, target);
                if (!File.Exists(path) && !File.Exists(Path.Combine(path, "index.html")))
                    problems.Add($"{name}: Verweis fehlt {target}");
            }
        }

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Website_describes_the_current_version_in_valid_structured_data()
    {
        var version = System.Xml.Linq.XDocument.Load(Path.Combine(Root, "Directory.Build.props")).Descendants("Version").Single().Value;
        var pages = Directory.EnumerateFiles(Path.Combine(Root, "docs", "site"), "*.html", SearchOption.AllDirectories).ToList();
        pages.Should().HaveCount(2, "eine englische und eine deutsche Seite");

        foreach (var page in pages)
        {
            var blocks = StructuredData().Matches(File.ReadAllText(page)).Select(m => System.Text.Json.JsonDocument.Parse(m.Groups[1].Value)).ToList();
            var app = blocks.Single(b => b.RootElement.GetProperty("@type").GetString() == "SoftwareApplication").RootElement;
            app.GetProperty("softwareVersion").GetString().Should().Be(version, page);
            blocks.Should().Contain(b => b.RootElement.GetProperty("@type").GetString() == "FAQPage", page);
        }
        File.ReadAllText(Path.Combine(Root, "CITATION.cff")).Should().Contain($"version: {version}");
        File.ReadAllText(Path.Combine(Root, "CHANGELOG.md")).Should().Contain($"## [{version}]");
    }

    [Fact]
    public void German_comes_first_because_the_program_speaks_German()
    {
        // Oberfläche und alle Bildschirmfotos sind deutsch — eine englische Startseite mit deutschen Bildern wirkt widersprüchlich (JMX, v1.0.1).
        var site = Path.Combine(Root, "docs", "site");

        File.ReadAllText(Path.Combine(Root, "README.md")).Should().Contain("Dokumente mit KI teilen").And.Contain("README.en.md");
        File.ReadAllText(Path.Combine(site, "index.html")).Should().Contain("<html lang=\"de\">").And.Contain("href=\"en/\"");
        Directory.Exists(Path.Combine(site, "de")).Should().BeFalse("die deutsche Seite ist jetzt die Hauptseite");

        foreach (var english in new[] { Path.Combine(Root, "README.en.md"), Path.Combine(site, "en", "index.html") })
            File.ReadAllText(english).Should().MatchRegex("(?i)user interface is (currently )?German", $"{english} muss offen sagen, dass Mascoro deutsch spricht");
    }

    [Fact]
    public void Installer_file_names_in_the_documentation_match_the_current_version()
    {
        // Wer „Mascoro-1.0.0-…“ abtippt, während die neueste Version 1.0.1 heißt, findet die Datei nicht.
        var version = System.Xml.Linq.XDocument.Load(Path.Combine(Root, "Directory.Build.props")).Descendants("Version").Single().Value;
        var files = new[] { "README.md", "README.en.md", "llms.txt" }.Select(f => Path.Combine(Root, f))
            .Concat(Directory.EnumerateFiles(Path.Combine(Root, "docs", "handbuch"), "*.md"))
            .Concat(Directory.EnumerateFiles(Path.Combine(Root, "docs", "site"), "*.html", SearchOption.AllDirectories));

        var stale = files.SelectMany(f => VersionedInstallerName().Matches(File.ReadAllText(f))
                .Where(m => m.Groups[1].Value != version)
                .Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .ToList();

        stale.Should().BeEmpty($"Dateinamen müssen zur Version {version} passen");
    }

    [GeneratedRegex(@"(?:Mascoro-|mascoro_)(\d+\.\d+\.\d+)[-_]")]
    private static partial Regex VersionedInstallerName();

    [Fact]
    public void Full_text_for_language_models_is_up_to_date()
    {
        var full = File.ReadAllText(Path.Combine(Root, "llms-full.txt")).ReplaceLineEndings("\n");
        string[] sources = ["llms.txt", "README.md", "README.en.md", "docs/handbuch/benutzer.md", "docs/handbuch/admin.md", "docs/handbuch/installation.md"];

        foreach (var source in sources)
        {
            var text = File.ReadAllText(Path.Combine([Root, .. source.Split('/')])).ReplaceLineEndings("\n").Trim();
            full.Should().Contain($"<!-- Quelle: {source} -->\n{text}",$"{source} geändert? python scripts/make-media.py");
        }
    }

    [Fact]
    public void Handbook_images_exist_in_every_style()
    {
        var folder = Path.Combine(Root, "docs", "handbuch", "bilder");
        var pngs = Directory.EnumerateFiles(folder, "*.png").Select(Path.GetFileNameWithoutExtension).ToList();

        pngs.Should().HaveCount(51);
        foreach (var light in pngs.Where(n => n!.EndsWith("-hell", StringComparison.Ordinal)))
        {
            var page = light![..^"-hell".Length];
            pngs.Should().Contain([page + "-dunkel", page + "-warm"]);
        }
    }

    [GeneratedRegex(@"\]\(([^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex("<(?:img|a)\\s[^>]*(?:src|href)=\"([^\"]+)\"")]
    private static partial Regex HtmlSource();

    // Was der Browser wirklich lädt: Bilder, Skripte, Rahmen und Stylesheets/Symbole (nicht canonical/alternate — reine Hinweise).
    [GeneratedRegex("<(?:img|script|source|iframe)\\s[^>]*?src=\"([^\"]+)\"|<link\\s+rel=\"(?:stylesheet|icon|preload|apple-touch-icon)\"[^>]*?href=\"([^\"]+)\"")]
    private static partial Regex LoadedResource();

    [GeneratedRegex("<a\\s[^>]*href=\"([^\"]+)\"")]
    private static partial Regex LocalAnchor();

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex StructuredData();
}
