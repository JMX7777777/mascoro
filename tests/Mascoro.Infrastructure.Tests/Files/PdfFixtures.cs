using PdfSharp.Pdf;
using PdfSharp.Pdf.Security;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>Erzeugt echte PDF-Dateien für Tests (Text mit PdfPig, Verschlüsselung mit PDFsharp).</summary>
internal static class PdfFixtures
{
    /// <summary>PDF mit einer Seite pro Eintrag; optional mit Dokumentinfo (Autor usw.).</summary>
    public static string WithPages(string path, string[] pages, Action<PdfDocumentBuilder.DocumentInformationBuilder>? info = null)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var pageText in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            var y = 750d;
            foreach (var line in pageText.Split('\n'))
            {
                if (line.Length > 0)
                    page.AddText(line, 12, new PdfPoint(50, y), font);
                y -= 20;
            }
        }
        info?.Invoke(builder.DocumentInformation);
        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    /// <summary>PDF ohne jeden Text (wie ein Scan ohne OCR-Ebene).</summary>
    public static string WithoutText(string path)
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4);
        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    /// <summary>Mit Öffnungspasswort verschlüsselte PDF.</summary>
    public static string PasswordProtected(string path)
    {
        using var doc = new PdfDocument();
        doc.AddPage();
        doc.SecuritySettings.UserPassword = "geheim";
        doc.SecuritySettings.OwnerPassword = "auchgeheim";
        doc.Save(path);
        return path;
    }
}

internal static class HostilePdf
{
    /// <summary>
    /// Präparierte PDF: Seite mit Text, deren Seitenobjekt ein extrem tief verschachteltes Array enthält
    /// (Angriff auf rekursive Parser → Stapelüberlauf). Querverweistabelle wird korrekt berechnet.
    /// </summary>
    public static string DeeplyNested(string path, int depth) =>
        Build(path, pageExtra: " /Evil " + Nested(depth), content: "BT /F1 12 Tf 50 750 Td (tief) Tj ET");

    /// <summary>Verschachtelung im komprimierten Seiteninhalt (FlateDecode) — von außen unsichtbar.</summary>
    public static string DeeplyNestedInCompressedContent(string path, int depth) =>
        Build(path, pageExtra: "", content: "BT /F1 12 Tf 50 750 Td " + Nested(depth) + " TJ (tief) Tj ET", compress: true);

    private static string Nested(int depth) => new string('[', depth) + new string(']', depth);

    private static string Build(string path, string pageExtra, string content, bool compress = false)
    {
        string stream;
        if (compress)
        {
            using var buffer = new MemoryStream();
            using (var zlib = new System.IO.Compression.ZLibStream(buffer, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
                zlib.Write(System.Text.Encoding.Latin1.GetBytes(content));
            var packed = System.Text.Encoding.Latin1.GetString(buffer.ToArray());
            stream = $"<< /Length {packed.Length} /Filter /FlateDecode >>\nstream\n{packed}\nendstream";
        }
        else
        {
            stream = $"<< /Length {content.Length} >>\nstream\n{content}\nendstream";
        }

        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R " +
                "/Resources << /Font << /F1 5 0 R >> >>" + pageExtra + " >>",
            stream,
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        ];

        var pdf = new System.Text.StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");

        File.WriteAllBytes(path, System.Text.Encoding.Latin1.GetBytes(pdf.ToString()));
        return path;
    }
}
