using System.Buffers.Binary;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FluentAssertions;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 15f — Installer und Auslieferung (Spec §5.6). Die Installer selbst baut <c>scripts/publish</c> bzw. später GitHub Actions;
/// diese Tests wachen über die Zusagen, die in den Bauplänen stecken: ohne Admin-Rechte, Tresor bleibt beim Deinstallieren,
/// Abhängigkeiten unter Linux, eine Versionsquelle, Lizenzhinweise für alles Mitgelieferte.
/// </summary>
public sealed class PackagingTests
{
    private static readonly string Root = RepositoryRoot.Find();

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string Version()
    {
        var props = XDocument.Load(Path.Combine(Root, "Directory.Build.props"));
        // Nirgends sonst eine Versionsnummer (sonst laufen die Quellen auseinander).
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(f => XDocument.Load(f).Descendants("Version").Any()).Should().BeEmpty();
        return props.Descendants("Version").Single().Value;
    }

    [Fact]
    public void App_has_exactly_one_version_number()
    {
        Version().Should().MatchRegex(@"^\d+\.\d+\.\d+$");
        // Die Baupläne übernehmen die Nummer vom Skript — keine zweite Quelle, die auseinanderlaufen kann.
        foreach (var file in new[] { Read("installer", "windows", "Mascoro.iss"), Read("installer", "linux", "control.template"), Read("installer", "macos", "Info.plist.template") })
            file.Should().Contain("{VERSION}").And.NotContain(Version());
    }

    [Fact]
    public void Windows_installer_needs_no_admin_rights_and_keeps_the_vault()
    {
        var iss = Read("installer", "windows", "Mascoro.iss");

        iss.Should().MatchRegex(@"(?m)^PrivilegesRequired=lowest\s*$", "Installation pro Benutzer, kein UAC (Büro-PCs)");
        iss.Should().MatchRegex(@"(?m)^DefaultDirName=\{localappdata\}\\Programs\\Mascoro\s*$");
        iss.Should().Contain("[Icons]").And.Contain("{autoprograms}");
        // Deinstallieren entfernt nur Programmdateien; der Tresor wird nur nach ausdrücklicher Rückfrage gelöscht.
        iss.Should().NotContain("[UninstallDelete]");
        iss.Should().Contain("MsgBox(").And.Contain("MB_YESNO or MB_DEFBUTTON2").And.Contain("{localappdata}\\Mascoro");
        iss.Should().Contain("tesseract\\*", "Tesseract mit deutschen Sprachdaten wird mitgeliefert");
        iss.Should().Contain("models\\*", "das KI-Modell ist enthalten — kein Download beim Start");
        iss.Should().Contain("THIRD-PARTY-NOTICES.md").And.Contain("LICENSE");
    }

    [Fact]
    public void Debian_package_declares_ocr_and_desktop_libraries()
    {
        var control = Read("installer", "linux", "control.template");
        var depends = Regex.Match(control, @"(?m)^Depends:\s*(.+)$").Groups[1].Value;

        depends.Split(',', StringSplitOptions.TrimEntries).Select(d => d.Split(' ')[0])
            .Should().Contain(["tesseract-ocr", "tesseract-ocr-deu", "libice6", "libsm6", "libx11-6", "libfontconfig1"]);
        control.Should().MatchRegex(@"(?m)^Architecture:\s*\{ARCH\}\s*$");
        control.Should().MatchRegex(@"(?m)^Package:\s*mascoro\s*$");
    }

    [Fact]
    public void Linux_desktop_entry_is_valid()
    {
        var entry = Read("installer", "linux", "mascoro.desktop");

        entry.Should().StartWith("[Desktop Entry]");
        foreach (var key in new[] { "Type=Application", "Name=Mascoro", "Exec=mascoro", "Icon=mascoro", "Terminal=false", "Categories=Office;Security;" })
            entry.Should().MatchRegex($"(?m)^{Regex.Escape(key)}\\s*$");
    }

    [Fact]
    public void Mac_bundle_describes_the_app()
    {
        var plist = Read("installer", "macos", "Info.plist.template");

        foreach (var key in new[] { "CFBundleIdentifier", "CFBundleExecutable", "CFBundleIconFile", "CFBundleShortVersionString", "LSMinimumSystemVersion", "NSHighResolutionCapable" })
            plist.Should().Contain($"<key>{key}</key>");
        plist.Should().Contain("<string>Mascoro.UI</string>", "so heißt die ausführbare Datei aus dotnet publish");
    }

    [Fact]
    public void Mac_icon_contains_all_sizes()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "src", "Mascoro.UI", "Assets", "mascoro.icns"));

        System.Text.Encoding.ASCII.GetString(bytes, 0, 4).Should().Be("icns");
        BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(4)).Should().Be(bytes.Length);
        var types = new List<string>();
        for (var at = 8; at < bytes.Length; at += BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at + 4)))
        {
            types.Add(System.Text.Encoding.ASCII.GetString(bytes, at, 4));
            bytes.AsSpan(at + 8, 4).ToArray().Should().Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], "jede Größe ist ein PNG");
        }
        types.Should().Contain(["icp4", "icp5", "icp6", "ic07", "ic08", "ic09", "ic10"]);
    }

    [Fact]
    public void Publish_scripts_build_every_platform_self_contained()
    {
        var runtimes = new[] { "win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64" };
        foreach (var script in new[] { Read("scripts", "publish.ps1"), Read("scripts", "publish.sh") })
        {
            script.Should().Contain("--self-contained");
            script.Should().Contain("-getProperty:Version", "die Version kommt aus Directory.Build.props");
        }
        var workflow = Read(".github", "workflows", "release.yml");
        foreach (var runtime in runtimes)
            workflow.Should().Contain(runtime);
        workflow.Should().Contain("sha256sum", "Releases tragen Prüfsummen");
        workflow.Should().Contain("tags:", "gebaut wird bei einem Versions-Tag");
    }

    [Fact]
    public void Everything_shipped_is_licensed_and_named()
    {
        Read("LICENSE").Should().StartWith("MIT License");
        var notices = Read("THIRD-PARTY-NOTICES.md");
        foreach (var (component, license) in new[]
                 {
                     ("Tesseract", "Apache-2.0"), ("bert-base-multilingual-cased-ner-hrl", "AFL-3.0"), ("Avalonia", "MIT"),
                     ("PDFsharp", "MIT"), ("OpenMcdf", "MPL-2.0"), ("libsodium", "ISC"), ("Inter", "OFL-1.1"), ("ONNX Runtime", "MIT"),
                 })
            notices.Should().MatchRegex($"{Regex.Escape(component)}[^\\n]*{Regex.Escape(license)}", $"{component} wird mitgeliefert");
    }

    [Fact]
    public void Mac_menu_bar_shows_Mascoro_and_not_the_framework_name()
    {
        // Gesehen auf GitHub-Macs (v1.0.0): ohne Name zeigt die Menüleiste „Avalonia Application“.
        var app = Read("src", "Mascoro.UI", "App.axaml");

        app.Should().MatchRegex(@"<Application\b[^>]*\bName=""Mascoro""", "macOS nimmt den Namen der Menüleiste aus Application.Name");
    }

    [Fact]
    public void Mac_disk_image_is_retried_when_macOS_reports_the_device_busy()
    {
        // GitHubs Mac-Rechner melden bei hdiutil gelegentlich „Resource busy“ (Virenscanner/Spotlight) — ein Fehlversuch darf den Release nicht stoppen.
        var script = Read("installer", "macos", "build-dmg.sh");

        script.Should().MatchRegex("for attempt in [^;]*; do", "mehrere Versuche");
        script.Should().Contain("hdiutil create");
        script.Should().MatchRegex("sleep [0-9]+", "zwischen den Versuchen kurz warten");
        script.Should().Contain("exit 1", "nach dem letzten Fehlversuch klar scheitern");
    }

    [Fact]
    public void Published_mac_installers_are_opened_and_started_on_real_macs()
    {
        // Ohne eigenen Mac: GitHub-Macs (Apple-Chip und Intel) laden die veröffentlichte .dmg, hängen sie ein und starten Mascoro.app.
        var workflow = Read(".github", "workflows", "mac-check.yml");

        workflow.Should().Contain("workflow_dispatch", "von Hand startbar");
        workflow.Should().Contain("gh release download", "genau die veröffentlichte Datei, nicht ein neuer Bau");
        workflow.Should().Contain("hdiutil attach");
        workflow.Should().Contain("Mascoro.app/Contents/MacOS/Mascoro.UI");
        workflow.Should().Contain("macos-latest").And.Contain("intel", "beide Mac-Fassungen");
        workflow.Should().Contain("kill -0", "das Programm muss nach dem Start noch laufen");
        workflow.Should().Contain("screencapture", "ein Bildschirmfoto als Beleg");
    }
}
