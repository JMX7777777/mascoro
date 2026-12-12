using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Mascoro.Presentation;

namespace Mascoro.UI.Controls;

/// <summary>
/// Phase 15c: zeigt einen geschützten Text mit farbig abgesetzten Markierungen („Person 1“). Fährt man mit der Maus über eine
/// Markierung, zeigt ein Tooltip das Original — nur auf diesem Bildschirm (die Werte kommen aus der Sitzung des Bearbeiters).
/// Keine Logik: die Abschnitte liefert <see cref="MarkedText"/>.
/// </summary>
public sealed class MarkedTextBlock : TextBlock
{
    public static readonly StyledProperty<IReadOnlyList<TextSegment>?> SegmentsProperty =
        AvaloniaProperty.Register<MarkedTextBlock, IReadOnlyList<TextSegment>?>(nameof(Segments));

    /// <summary>
    /// <c>true</c> = die Abschnitte enthalten schon die echten Angaben (Zurückholen, rechte Seite): grün abgesetzt, der Tooltip nennt die
    /// Markierung. <c>false</c> = Markierungen, der Tooltip nennt das Original.
    /// </summary>
    public static readonly StyledProperty<bool> RealValuesProperty = AvaloniaProperty.Register<MarkedTextBlock, bool>(nameof(RealValues));

    static MarkedTextBlock()
    {
        SegmentsProperty.Changed.AddClassHandler<MarkedTextBlock>((block, _) => block.Rebuild());
        RealValuesProperty.Changed.AddClassHandler<MarkedTextBlock>((block, _) => block.Rebuild());
    }

    public bool RealValues
    {
        get => GetValue(RealValuesProperty);
        set => SetValue(RealValuesProperty, value);
    }

    public MarkedTextBlock() => TextWrapping = TextWrapping.Wrap;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public IReadOnlyList<TextSegment>? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    private void Rebuild()
    {
        var inlines = new InlineCollection();
        foreach (var segment in Segments ?? [])
        {
            if (!segment.IsMark)
            {
                inlines.Add(new Run(segment.Text));
                continue;
            }
            var label = new TextBlock { Text = RealValues ? segment.Text : segment.Label, FontWeight = FontWeight.SemiBold };
            label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable("MascoroTextBrush"));
            var mark = new Border
            {
                Child = label,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 0),
                Margin = new Thickness(1, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Tag = segment.Text,
            };
            mark.Bind(Border.BackgroundProperty, mark.GetResourceObservable(RealValues ? "MascoroSuccessBackgroundBrush" : "MascoroMarkBrush"));
            if ((RealValues ? segment.Label : segment.Original) is { } tip)
                ToolTip.SetTip(mark, tip);
            inlines.Add(new InlineUIContainer(mark) { BaselineAlignment = BaselineAlignment.Center });
        }
        Inlines = inlines;
    }
}
