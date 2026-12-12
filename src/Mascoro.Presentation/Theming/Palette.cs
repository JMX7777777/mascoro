using System.Globalization;
using Mascoro.Application.Settings;

namespace Mascoro.Presentation.Theming;

/// <summary>Phase 15c: benannte Farben (<c>#RRGGBB</c>) und Rundungen eines Stils. Die Oberfläche macht daraus Pinsel.</summary>
public sealed record Palette(
    AppStyle Style,
    string Background, string Sidebar, string Card, string Text, string MutedText, string Line,
    string Accent, string OnAccent, string Success, string Warning, string Danger, string Mark, string HelpBackground,
    string SuccessBackground, string WarningBackground,
    double CardRadius, double ButtonRadius)
{
    /// <summary>Name und Wert jeder Farbe (für die Ressourcen-Schlüssel <c>Mascoro{Name}Brush</c>).</summary>
    public IReadOnlyList<(string Name, string Value)> Colors =>
    [
        (nameof(Background), Background), (nameof(Sidebar), Sidebar), (nameof(Card), Card), (nameof(Text), Text),
        (nameof(MutedText), MutedText), (nameof(Line), Line), (nameof(Accent), Accent), (nameof(OnAccent), OnAccent),
        (nameof(Success), Success), (nameof(Warning), Warning), (nameof(Danger), Danger), (nameof(Mark), Mark),
        (nameof(HelpBackground), HelpBackground), (nameof(SuccessBackground), SuccessBackground),
        (nameof(WarningBackground), WarningBackground),
    ];
}

/// <summary>Die drei Stile (Spec §5.2). Grundwerte aus dem Entwurf; alle übrigen so gewählt, dass WCAG AA erfüllt ist.</summary>
public static class Palettes
{
    /// <summary>Hell — ruhig &amp; klar.</summary>
    public static Palette Light { get; } = new(AppStyle.Light,
        Background: "#FAFAFA", Sidebar: "#F4F4F5", Card: "#FFFFFF", Text: "#18181B", MutedText: "#52525B", Line: "#E4E4E7",
        Accent: "#2563EB", OnAccent: "#FFFFFF", Success: "#15803D", Warning: "#B45309", Danger: "#DC2626", Mark: "#DBEAFE",
        HelpBackground: "#EFF6FF", SuccessBackground: "#DCFCE7", WarningBackground: "#FEF3C7",
        CardRadius: 12, ButtonRadius: 8);

    /// <summary>
    /// Dunkel — modern &amp; augenschonend. Weiß auf dem Violett erreicht nur 3,9 : 1, darum ist die Schrift auf Akzent-Flächen
    /// dunkel (die Spec erlaubt nur Textfarben anzupassen, nie den Grundwert).
    /// </summary>
    public static Palette Dark { get; } = new(AppStyle.Dark,
        Background: "#0F1117", Sidebar: "#161922", Card: "#1A1D27", Text: "#ECEDF3", MutedText: "#A1A5B7", Line: "#2A2E3B",
        Accent: "#7C6CFF", OnAccent: "#0B0B12", Success: "#4ADE80", Warning: "#FBBF24", Danger: "#F87171", Mark: "#2E2A5C",
        HelpBackground: "#1B2340", SuccessBackground: "#12301F", WarningBackground: "#3A2E10",
        CardRadius: 12, ButtonRadius: 8);

    /// <summary>Warm — freundlich &amp; persönlich; Knöpfe ganz rund. Schrift auf Orange dunkel (Weiß nur 3,6 : 1).</summary>
    public static Palette Warm { get; } = new(AppStyle.Warm,
        Background: "#FFFAF3", Sidebar: "#FBF1E4", Card: "#FFFFFF", Text: "#2B1D12", MutedText: "#6B5444", Line: "#EADCCB",
        Accent: "#E8590C", OnAccent: "#1F1309", Success: "#2F7D32", Warning: "#B45309", Danger: "#B91C1C", Mark: "#FFE4CC",
        HelpBackground: "#FFF1E0", SuccessBackground: "#E6F4E3", WarningBackground: "#FFEBC2",
        CardRadius: 18, ButtonRadius: 999);

    public static IReadOnlyList<Palette> All { get; } = [Light, Dark, Warm];

    /// <summary>Palette für eine Wahl. <see cref="AppStyle.Automatic"/> folgt dem System.</summary>
    public static Palette For(AppStyle style, bool systemIsDark) => style switch
    {
        AppStyle.Light => Light,
        AppStyle.Dark => Dark,
        AppStyle.Warm => Warm,
        _ => systemIsDark ? Dark : Light,
    };
}

/// <summary>Kontrastverhältnis nach WCAG 2.x (relative Luminanz, 1 : 1 bis 21 : 1).</summary>
public static class Contrast
{
    public static double Ratio(string foreground, string background)
    {
        var a = Luminance(foreground);
        var b = Luminance(background);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string hex)
    {
        var value = hex.TrimStart('#');
        if (value.Length != 6)
            throw new FormatException($"Farbe „{hex}“ ist nicht im Format #RRGGBB.");
        double Channel(int offset)
        {
            var c = int.Parse(value.AsSpan(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }
}
