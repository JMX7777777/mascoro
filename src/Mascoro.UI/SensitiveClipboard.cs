using Avalonia.Input;

namespace Mascoro.UI;

/// <summary>
/// Phase 14: Zwischenablage-Inhalt mit Originalwerten. Jedes System kennt eine eigene Markierung, die Verlauf und Abgleich abschaltet:
/// <list type="bullet">
/// <item>Windows: <c>ExcludeClipboardContentFromMonitorProcessing</c>, <c>CanIncludeInClipboardHistory</c> = 0 und
///       <c>CanUploadToCloudClipboard</c> = 0 (offiziell dokumentiert für den Verlauf Win+V und die Cloud-Zwischenablage).</item>
/// <item>macOS: <c>org.nspasteboard.ConcealedType</c> + <c>TransientType</c> (nspasteboard.org, beachtet von Verlaufs-Werkzeugen).</item>
/// <item>Linux: <c>x-kde-passwordManagerHint</c> = <c>secret</c> (Klipper und andere Verlaufs-Werkzeuge).</item>
/// </list>
/// Die Markierungen sind Bitten an Verlaufs-Werkzeuge, kein Zwang — darum leert Mascoro die Zwischenablage zusätzlich nach 60 s.
/// </summary>
public static class SensitiveClipboard
{
    public enum System { Windows, MacOS, Linux }

    public static System Current =>
        OperatingSystem.IsWindows() ? System.Windows : OperatingSystem.IsMacOS() ? System.MacOS : System.Linux;

    private static readonly byte[] No = [0, 0, 0, 0];   // DWORD 0

    public static DataTransfer Create(string text, System system)
    {
        var item = new DataTransferItem();
        item.SetText(text);
        switch (system)
        {
            case System.Windows:
                Mark(item, "ExcludeClipboardContentFromMonitorProcessing", No);
                Mark(item, "CanIncludeInClipboardHistory", No);
                Mark(item, "CanUploadToCloudClipboard", No);
                break;
            case System.MacOS:
                Mark(item, "org.nspasteboard.ConcealedType", []);
                Mark(item, "org.nspasteboard.TransientType", []);
                break;
            default:
                Mark(item, "x-kde-passwordManagerHint", "secret"u8.ToArray());
                break;
        }
        var data = new DataTransfer();
        data.Add(item);
        return data;
    }

    private static void Mark(DataTransferItem item, string identifier, byte[] value) =>
        item.Set(DataFormat.CreateBytesPlatformFormat(identifier), value);
}
