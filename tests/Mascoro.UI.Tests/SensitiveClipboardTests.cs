using Avalonia.Input;
using Avalonia.Headless.XUnit;
using FluentAssertions;

namespace Mascoro.UI.Tests;

/// <summary>
/// Phase 14 — zurückgewandelter Text (Originalwerte) trägt die Markierungen der Systeme, damit er nicht im Zwischenablage-Verlauf
/// landet und nicht in eine Cloud-Zwischenablage hochgeladen wird (offen seit Phase 11: „Win+V-Verlauf“).
/// </summary>
public sealed class SensitiveClipboardTests
{
    private static IReadOnlyList<string> Formats(DataTransfer data) => data.Formats.Select(f => f.Identifier).ToList();

    private static byte[]? Bytes(DataTransfer data, string identifier) =>
        data.TryGetValue(DataFormat.CreateBytesPlatformFormat(identifier));

    [AvaloniaFact]
    public void Windows_keeps_it_out_of_the_clipboard_history_and_the_cloud()
    {
        var data = SensitiveClipboard.Create("Antwort an Petra Wollny", SensitiveClipboard.System.Windows);

        data.TryGetText().Should().Be("Antwort an Petra Wollny");
        Formats(data).Should().Contain(["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"]);
        Bytes(data, "CanIncludeInClipboardHistory").Should().Equal(0, 0, 0, 0);   // DWORD 0 = nein
        Bytes(data, "CanUploadToCloudClipboard").Should().Equal(0, 0, 0, 0);
    }

    [AvaloniaFact]
    public void MacOS_marks_it_as_concealed_and_transient()
    {
        var data = SensitiveClipboard.Create("x", SensitiveClipboard.System.MacOS);

        Formats(data).Should().Contain(["org.nspasteboard.ConcealedType", "org.nspasteboard.TransientType"]);
    }

    [AvaloniaFact]
    public void Linux_tells_clipboard_managers_it_is_a_secret()
    {
        var data = SensitiveClipboard.Create("x", SensitiveClipboard.System.Linux);

        Bytes(data, "x-kde-passwordManagerHint").Should().Equal("secret"u8.ToArray());
    }
}
