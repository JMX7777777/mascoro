using FluentAssertions;
using Mascoro.Application.Settings;
using Mascoro.Presentation.Theming;

namespace Mascoro.Presentation.Tests.Theming;

/// <summary>Phase 15c — drei Stile, jeder gut lesbar (WCAG AA).</summary>
public sealed class PaletteTests
{
    public static TheoryData<AppStyle> Styles => new() { AppStyle.Light, AppStyle.Dark, AppStyle.Warm };

    [Theory]
    [MemberData(nameof(Styles))]
    public void Every_palette_meets_WCAG_AA(AppStyle style)
    {
        var p = Palettes.All.Single(x => x.Style == style);
        var text = new (string Name, string Fg, string Bg)[]
        {
            ("Text/Background", p.Text, p.Background), ("Text/Card", p.Text, p.Card), ("Text/Sidebar", p.Text, p.Sidebar),
            ("MutedText/Background", p.MutedText, p.Background), ("MutedText/Card", p.MutedText, p.Card), ("MutedText/Sidebar", p.MutedText, p.Sidebar),
            ("Text/Mark", p.Text, p.Mark), ("Text/HelpBackground", p.Text, p.HelpBackground), ("Text/SuccessBackground", p.Text, p.SuccessBackground),
            ("Text/WarningBackground", p.Text, p.WarningBackground), ("OnAccent/Accent", p.OnAccent, p.Accent),
        };
        foreach (var (name, fg, bg) in text)
            Contrast.Ratio(fg, bg).Should().BeGreaterThanOrEqualTo(4.5, $"{style}: {name} ist Text");

        var controls = new (string Name, string Fg)[] { ("Accent", p.Accent), ("Success", p.Success), ("Warning", p.Warning), ("Danger", p.Danger) };
        foreach (var (name, fg) in controls)
            Contrast.Ratio(fg, p.Background).Should().BeGreaterThanOrEqualTo(3.0, $"{style}: {name} ist ein Bedienelement");
    }

    [Fact]
    public void Base_values_come_from_the_spec()
    {
        Palettes.Light.Accent.Should().Be("#2563EB");
        Palettes.Dark.Background.Should().Be("#0F1117");
        Palettes.Dark.Accent.Should().Be("#7C6CFF");
        Palettes.Warm.Background.Should().Be("#FFFAF3");
        Palettes.Warm.Accent.Should().Be("#E8590C");
        (Palettes.Light.CardRadius, Palettes.Dark.CardRadius, Palettes.Warm.CardRadius).Should().Be((12, 12, 18));
        Palettes.Warm.ButtonRadius.Should().BeGreaterThanOrEqualTo(999);
    }

    [Fact]
    public void Automatic_follows_the_system()
    {
        Palettes.For(AppStyle.Automatic, systemIsDark: false).Should().Be(Palettes.Light);
        Palettes.For(AppStyle.Automatic, systemIsDark: true).Should().Be(Palettes.Dark);
        Palettes.For(AppStyle.Warm, systemIsDark: true).Should().Be(Palettes.Warm);
        Palettes.For(AppStyle.Light, systemIsDark: true).Should().Be(Palettes.Light);
    }

    [Fact]
    public void Contrast_matches_known_values()
    {
        Contrast.Ratio("#000000", "#FFFFFF").Should().BeApproximately(21, 0.01);
        Contrast.Ratio("#FFFFFF", "#000000").Should().BeApproximately(21, 0.01);
        Contrast.Ratio("#2563EB", "#2563EB").Should().BeApproximately(1, 0.001);
        Contrast.Ratio("#777777", "#FFFFFF").Should().BeApproximately(4.48, 0.01);
    }
}
