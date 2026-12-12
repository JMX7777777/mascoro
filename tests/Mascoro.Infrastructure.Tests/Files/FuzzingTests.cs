using System.IO.Compression;
using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;
using MimeKit;
using Xunit.Abstractions;
using static Mascoro.Infrastructure.Tests.Files.OfficeFixtures;
using Email = MsgKit.Email;
using Sender = MsgKit.Sender;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// Phase 14 — Fuzzing (Masterplan „Sicherheitstests: Fuzzing, Input Manipulation“): Tausende kaputte und bösartig veränderte
/// Dateien in allen acht Formaten. Erlaubt sind genau zwei Ausgänge: Text gelesen, oder <see cref="DocumentProcessingException"/>
/// (Fail-Closed mit sauberer Meldung). Jede andere Ausnahme, ein Hänger oder ein Absturz des Prozesses ist ein Befund.
/// <para>Zufall mit festem Startwert: Ein Befund lässt sich mit Format + Nummer genau wiederholen.</para>
/// </summary>
[Trait("Category", "Fuzz")]
public sealed class FuzzingTests(ITestOutputHelper output) : IDisposable
{
    private const int CasesPerFormat = 500;
    private static readonly TimeSpan PerFile = TimeSpan.FromSeconds(20);

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    // ── Gültige Ausgangsdateien ──────────────────────────────────────────────────────────────────────────

    private byte[] Seed(string extension)
    {
        const string text = "Prüfbericht Station Nord: Herr Hans Müller, hans.mueller@stadtwerke.de, IBAN DE89 3704 0044 0532 0130 00.";
        var path = _dir.File("seed" + extension);
        switch (extension)
        {
            case ".txt":
                return Encoding.UTF8.GetBytes(text + "\nZweite Zeile äöü ß.");
            case ".csv":
                return Encoding.UTF8.GetBytes("Name;E-Mail;Druck\nHans Müller;hans.mueller@stadtwerke.de;4,5 bar\n\"Erika; Weber\";e@x.de;16 bar\n");
            case ".rtf":
                return Encoding.ASCII.GetBytes(@"{\rtf1\ansi\deff0{\fonttbl{\f0 Arial;}}{\info{\author Hans}}\f0\fs24 Pr\'fcfbericht {\b Station} Nord\par Herr Hans M\'fcller\par{\*\hidden versteckt}荤? Ende}");
            case ".docx":
                Docx(path, [Para(Run(text)), Para(HiddenRun("versteckt"), Run(" sichtbar"))], d => AddHeaderAndFooter(d, "Kopf", "Fuß"));
                return File.ReadAllBytes(path);
            case ".xlsx":
                Xlsx(path, (_, wb, sheets) =>
                {
                    AddSharedStrings(wb, "Hans Müller", "Station Nord");
                    AddSheet(wb, sheets, "Daten", [XRow(Shared(0), Number("4.5")), XRow(InlineText(text), Shared(1))]);
                });
                return File.ReadAllBytes(path);
            case ".pdf":
                // Die Schrift der Vorlage kennt nur ASCII.
                PdfFixtures.WithPages(path, ["Pruefbericht Station Nord: Herr Hans Mueller, hans.mueller@stadtwerke.de", "Seite zwei: Leckrate 0,5 l/h"]);
                return File.ReadAllBytes(path);
            case ".eml":
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("Hans Müller", "hans.mueller@stadtwerke.de"));
                message.To.Add(new MailboxAddress("Erika Weber", "erika.weber@example.de"));
                message.Subject = "Prüfbericht Station Nord";
                var body = new BodyBuilder { TextBody = text, HtmlBody = "<p>" + text + "</p>" };
                body.Attachments.Add("anhang.txt", Encoding.UTF8.GetBytes("Anhang"));
                message.Body = body.ToMessageBody();
                message.WriteTo(path);
                return File.ReadAllBytes(path);
            }
            case ".msg":
            {
                using (var email = new Email(new Sender("hans.mueller@stadtwerke.de", "Hans Müller"), "Prüfbericht Station Nord"))
                {
                    email.Recipients.AddTo("erika.weber@example.de", "Erika Weber");
                    email.BodyText = text;
                    email.Save(path);
                }
                return File.ReadAllBytes(path);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(extension));
        }
    }

    // ── Veränderungen ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Byte-Ebene: einzelne Bits kippen, abschneiden, Zufallsblöcke einfügen, Bereiche doppeln, „große Zahlen“.</summary>
    private static byte[] MutateBytes(byte[] data, Random random)
    {
        var bytes = new List<byte>(data);
        var steps = random.Next(1, 6);
        for (var s = 0; s < steps && bytes.Count > 0; s++)
        {
            var at = random.Next(bytes.Count);
            switch (random.Next(7))
            {
                case 0: bytes[at] ^= (byte)(1 << random.Next(8)); break;
                case 1: bytes[at] = (byte)random.Next(256); break;
                case 2: bytes.RemoveRange(at, bytes.Count - at); break;
                case 3:
                    var chunk = new byte[random.Next(1, 64)];
                    random.NextBytes(chunk);
                    bytes.InsertRange(at, chunk);
                    break;
                case 4:
                    var length = Math.Min(random.Next(1, 256), bytes.Count - at);
                    bytes.InsertRange(at, bytes.GetRange(at, length));
                    break;
                case 5: bytes.InsertRange(at, Encoding.ASCII.GetBytes(Interesting[random.Next(Interesting.Length)])); break;
                default: bytes.RemoveRange(at, Math.Min(random.Next(1, 32), bytes.Count - at)); break;
            }
        }
        return [.. bytes];
    }

    /// <summary>Werte, an denen Leser erfahrungsgemäß scheitern: riesige/negative Zahlen, Steuerzeichen, verschachtelte Klammern.</summary>
    private static readonly string[] Interesting =
    [
        "999999999999", "-1", "2147483648", "0", "NaN", "\0", "\r\n", "<<<<", ">>>>", "{{{{{{{{", "}}}}", "((((((((", "]]]]",
        "<!DOCTYPE x [<!ENTITY a \"aaaa\">]>", "&a;", "\\u-1?", "\\bin999999 ", "obj", "endobj", "stream", "/Length 99999999",
        "xref", "trailer", "%%EOF", "=?utf-8?B?////?=", "Content-Transfer-Encoding: base64\r\n", "﻿", "￿",
    ];

    /// <summary>ZIP-Formate: einen Eintrag (meist XML) im Inneren verändern und das ZIP gültig neu packen — trifft den Leser selbst.</summary>
    private static byte[] MutateInsideZip(byte[] data, Random random)
    {
        using var input = new MemoryStream(data);
        using var output = new MemoryStream();
        using (var source = new ZipArchive(input, ZipArchiveMode.Read))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var victim = random.Next(source.Entries.Count);
            for (var i = 0; i < source.Entries.Count; i++)
            {
                var entry = source.Entries[i];
                using var buffer = new MemoryStream();
                using (var stream = entry.Open())
                    stream.CopyTo(buffer);
                var content = i != victim ? buffer.ToArray()
                    : random.Next(2) == 0 ? MutateBytes(buffer.ToArray(), random) : MutateXmlValues(buffer.ToArray(), random);
                using var write = target.CreateEntry(entry.FullName).Open();
                write.Write(content);
            }
        }
        return output.ToArray();
    }

    /// <summary>
    /// XML bleibt wohlgeformt, aber Werte werden bösartig: riesige/negative Zahlen in Attributen (Zeilen-/Spaltennummern, Indizes,
    /// Verweise), sehr lange Werte, fremde Verweis-Kennungen. Trifft die Auswertung hinter dem XML-Leser.
    /// </summary>
    private static byte[] MutateXmlValues(byte[] data, Random random)
    {
        var xml = Encoding.UTF8.GetString(data);
        var body = xml.IndexOf("?>", StringComparison.Ordinal) + 2;   // Kopfzeile <?xml version=… ?> bleibt unverändert
        var values = System.Text.RegularExpressions.Regex.Matches(xml[body..], "(?<!xmlns(:[A-Za-z0-9]+)?)=\"([^\"<&]*)\"");
        if (values.Count == 0)
            return MutateBytes(data, random);
        string[] evil = ["999999999999", "-1", "2147483647", "-2147483648", "0", "1E308", "NaN", "rId999", "XFD1048577", "A0", "",
                         new string('9', 400), new string('A', 70_000), "../../../../etc/passwd", "file:///C:/Windows/win.ini"];
        var builder = new StringBuilder(xml);
        foreach (var match in values.Cast<System.Text.RegularExpressions.Match>().OrderBy(_ => random.Next()).Take(random.Next(1, 4))
                     .OrderByDescending(m => m.Index))
        {
            var group = match.Groups[2];
            builder.Remove(body + group.Index, group.Length).Insert(body + group.Index, evil[random.Next(evil.Length)]);
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static byte[] Mutate(string extension, byte[] seed, Random random) =>
        extension is ".docx" or ".xlsx" && random.Next(3) > 0 ? MutateInsideZip(seed, random) : MutateBytes(seed, random);

    // ── Prüfung ──────────────────────────────────────────────────────────────────────────────────────────

    public static TheoryData<string> Formats => new() { ".txt", ".csv", ".rtf", ".docx", ".xlsx", ".pdf", ".eml", ".msg" };

    /// <summary>Mit MASCORO_FUZZ_TRACE=<Ordner> liegt vor jedem Versuch eine Kopie der Datei dort („current.<Endung>“). Stürzt der
    /// Testprozess ab (nicht abfangbar, z. B. Stapelüberlauf in einem Leser), ist die schuldige Datei damit greifbar — CI lädt sie hoch.</summary>
    private static void Trace(string path)
    {
        var folder = Environment.GetEnvironmentVariable("MASCORO_FUZZ_TRACE");
        if (string.IsNullOrEmpty(folder))
            return;
        Directory.CreateDirectory(folder);
        File.Copy(path, Path.Combine(folder, "current" + Path.GetExtension(path)), overwrite: true);
    }

    private async Task<List<string>> Fuzz(string extension, Func<string, Task> act, int seedOffset)
    {
        var seed = Seed(extension);
        var findings = new List<string>();
        var original = _dir.Write("original" + extension, seed);
        await act(original);   // die unveränderte Datei muss gehen — sonst prüft der Test nichts
        int read = 0, refused = 0;
        var reasons = new Dictionary<string, int>();
        for (var n = 0; n < CasesPerFormat; n++)
        {
            var random = new Random(seedOffset + n);
            var path = _dir.Write($"fuzz-{n}{extension}", Mutate(extension, seed, random));
            try
            {
                Trace(path);
                await act(path).WaitAsync(PerFile);
                read++;
            }
            catch (DocumentProcessingException ex)
            {
                refused++;
                reasons[ex.Message] = reasons.GetValueOrDefault(ex.Message) + 1;
            }
            catch (TimeoutException)
            {
                findings.Add($"{extension} Nr. {n}: hängt länger als {PerFile.TotalSeconds} s");
            }
            catch (Exception ex)
            {
                findings.Add($"{extension} Nr. {n}: {ex.GetType().FullName}");
            }
            finally
            {
                File.Delete(path);
            }
        }
        output.WriteLine($"{extension}: {read} gelesen, {refused} sauber abgelehnt, {findings.Count} Befunde");
        foreach (var (reason, count) in reasons.OrderByDescending(r => r.Value).Take(4))
            output.WriteLine($"    {count,4}× {reason}");
        return findings;
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public async Task Broken_files_are_either_read_or_cleanly_refused(string extension)
    {
        var engine = new FileEngine();

        var findings = await Fuzz(extension, async path => await engine.ExtractTextAsync(path), seedOffset: 1_000);

        findings.Should().BeEmpty("nur gelesen oder DocumentProcessingException ist erlaubt");
    }

    /// <summary>Bereinigen: .msg lehnt Mascoro grundsätzlich ab (Phase 4, Hinweis auf .eml) — dort gibt es nichts zu prüfen.</summary>
    public static TheoryData<string> SanitizableFormats => new() { ".txt", ".csv", ".rtf", ".docx", ".xlsx", ".pdf", ".eml" };

    [Fact]
    public async Task Repacking_the_zip_without_changes_still_reads()
    {
        // Selbstprüfung des Fuzzers: Läge die Ablehnung schon am Neu-Packen, würde der XML-Teil nichts prüfen.
        foreach (var extension in new[] { ".docx", ".xlsx" })
        {
            var repacked = Repack(Seed(extension));
            (await new FileEngine().ExtractTextAsync(_dir.Write("neu" + extension, repacked))).RawText.Should().NotBeEmpty();
        }
    }

    private static byte[] Repack(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var output = new MemoryStream();
        using (var source = new ZipArchive(input, ZipArchiveMode.Read))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var read = entry.Open();
                using var write = target.CreateEntry(entry.FullName).Open();
                read.CopyTo(write);
            }
        }
        return output.ToArray();
    }

    [Theory]
    [MemberData(nameof(SanitizableFormats))]
    public async Task Sanitizing_broken_files_is_either_done_or_cleanly_refused(string extension)
    {
        var sanitizer = new MetaSanitizer();
        var target = _dir.File("bereinigt" + extension);

        var findings = await Fuzz(extension, async path =>
        {
            File.Delete(target);
            await sanitizer.SanitizeAsync(path, target);
        }, seedOffset: 50_000);

        findings.Should().BeEmpty("nur bereinigt oder DocumentProcessingException ist erlaubt");
    }
}
