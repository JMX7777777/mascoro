using System.Text;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>Zugriff auf alte Windows-Codepages — in .NET auf allen Systemen enthalten, aber registrierungspflichtig.</summary>
internal static class CodePages
{
    static CodePages() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static Encoding Windows1252 { get; } = Get(1252);

    public static Encoding? TryGet(int codepage)
    {
        try
        {
            return Encoding.GetEncoding(codepage);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static Encoding Get(int codepage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codepage);
    }
}
