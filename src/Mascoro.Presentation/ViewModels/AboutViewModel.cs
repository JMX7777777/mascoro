using System.Globalization;

namespace Mascoro.Presentation;

/// <summary>Ein mitgelieferter Baustein (Zeile der Tabelle in THIRD-PARTY-NOTICES.md).</summary>
public sealed record AboutComponent(string Name, string License, string Purpose);

/// <summary>
/// Einstellungen → Über Mascoro (Phase 15g, Spec §5.6): Version, Lizenz und alle mitgelieferten Fremdkomponenten — für alle Rollen.
/// Texte kommen aus <c>LICENSE</c> und <c>THIRD-PARTY-NOTICES.md</c> (eingebettet), damit Fenster und Repo nie auseinanderlaufen.
/// </summary>
public sealed class AboutViewModel
{
    /// <summary>Drei Stellen aus <c>Directory.Build.props</c> (alle Projekte tragen dieselbe Version).</summary>
    public string Version { get; } = typeof(AboutViewModel).Assembly.GetName().Version is { } v
        ? string.Create(CultureInfo.InvariantCulture, $"{v.Major}.{v.Minor}.{v.Build}")
        : "0.0.0";

    public string VersionText => string.Format(CultureInfo.CurrentCulture, UiText.About_Version, Version);

    public string License { get; } = Read("Mascoro.Presentation.LICENSE");

    public string Notices { get; } = Read("Mascoro.Presentation.THIRD-PARTY-NOTICES.md");

    /// <summary>
    /// Tabellenzeilen „| Name | Lizenz | Wofür | Purpose |“ ohne Kopf und Trennlinie; „Wofür“ auf Deutsch, „Purpose“ auf Englisch (Phase 16).
    /// </summary>
    public IReadOnlyList<AboutComponent> Components
    {
        get
        {
            var purpose = Localization.Current.TwoLetterISOLanguageName == "de" ? 2 : 3;
            return Notices.Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.StartsWith('|') && !line.StartsWith("|---", StringComparison.Ordinal))
                .Select(line => line.Trim('|').Split('|').Select(cell => cell.Trim().Replace("`", "", StringComparison.Ordinal)).ToArray())
                .Where(cells => cells.Length == 4 && !cells[0].StartsWith("Komponente", StringComparison.Ordinal))
                .Select(cells => new AboutComponent(cells[0], cells[1], cells[purpose]))
                .ToList();
        }
    }

    private static string Read(string name)
    {
        using var stream = typeof(AboutViewModel).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Eingebettete Datei fehlt: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
