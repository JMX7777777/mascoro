using System.Text;
using Mascoro.Infrastructure.Ocr;

namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>Was der abgeschottete Leser tun soll.</summary>
internal enum ReaderJob : byte
{
    /// <summary>Text der Datei lesen (<see cref="FileEngine.ExtractText"/>).</summary>
    Text = 1,

    /// <summary>Seitenbilder eines gescannten PDFs holen (<see cref="PdfScanImages.Read"/>).</summary>
    ScanImages = 2,
}

/// <summary>Ein Auftrag an den Leser: nur Formatkennung, Inhalt und Grenzen — nie ein Pfad oder Dateiname.</summary>
internal sealed record ReaderRequest(ReaderJob Job, string Extension, byte[] Content, FileEngineOptions Files, OcrOptions Ocr);

/// <summary>Antwort des Lesers.</summary>
internal abstract record ReaderResponse;

internal sealed record TextResult(string Text) : ReaderResponse;

internal sealed record ImagesResult(IReadOnlyList<ScanImage> Images) : ReaderResponse;

internal sealed record FailureResult(string Message) : ReaderResponse;

/// <summary>
/// Nachrichtenformat zwischen Mascoro und dem abgeschotteten Leser (Phase 18): Kennung „MSCR“, Version, dann Felder mit
/// Längenangabe. Die Antwort kommt aus einem Prozess, der eine fremde Datei verarbeitet hat — sie wird darum wie eine
/// fremde Eingabe gelesen: jede Länge wird vor dem Anlegen von Speicher gegen die Obergrenze geprüft, alles Unerwartete
/// wird zur <see cref="InvalidDataException"/>.
/// </summary>
internal static class ReaderProtocol
{
    private static readonly byte[] Magic = "MSCR"u8.ToArray();
    private const byte Version = 1;
    private const int MaxExtensionLength = 16;

    private enum ResponseKind : byte { Text = 1, Images = 2, Failure = 3 }

    public static void WriteRequest(Stream stream, ReaderRequest request)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(request);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        WriteHeader(writer);
        writer.Write((byte)request.Job);
        WriteString(writer, request.Extension);
        writer.Write(request.Files.MaxFileSizeBytes);
        writer.Write(request.Files.MaxUncompressedBytes);
        writer.Write(request.Files.MaxExtractedCharacters);
        writer.Write(request.Ocr.MaxFileSizeBytes);
        writer.Write(request.Ocr.MaxPixelsPerPage);
        writer.Write(request.Ocr.MaxPages);
        writer.Write(request.Content.Length);
        writer.Write(request.Content);
    }

    public static ReaderRequest ReadRequest(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var reader = new LimitedReader(stream, long.MaxValue);
        reader.ExpectHeader();
        var job = (ReaderJob)reader.Byte();
        if (job is not (ReaderJob.Text or ReaderJob.ScanImages))
            throw new InvalidDataException("Unbekannter Auftrag.");
        var extension = reader.String(MaxExtensionLength);
        try
        {
            var files = new FileEngineOptions
            {
                MaxFileSizeBytes = reader.Long(),
                MaxUncompressedBytes = reader.Long(),
                MaxExtractedCharacters = reader.Int(),
            };
            var ocr = new OcrOptions
            {
                MaxFileSizeBytes = reader.Long(),
                MaxPixelsPerPage = reader.Long(),
                MaxPages = reader.Int(),
            };
            var content = reader.Bytes(Math.Max(files.MaxFileSizeBytes, ocr.MaxFileSizeBytes));
            return new ReaderRequest(job, extension, content, files, ocr);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new InvalidDataException("Ungültige Grenzwerte.");
        }
    }

    public static void WriteResponse(Stream stream, ReaderResponse response)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        WriteHeader(writer);
        switch (response)
        {
            case TextResult text:
                writer.Write((byte)ResponseKind.Text);
                WriteString(writer, text.Text);
                break;
            case ImagesResult images:
                writer.Write((byte)ResponseKind.Images);
                writer.Write(images.Images.Count);
                foreach (var image in images.Images)
                {
                    WriteString(writer, image.Extension);
                    writer.Write(image.Data.Length);
                    writer.Write(image.Data);
                }
                break;
            case FailureResult failure:
                writer.Write((byte)ResponseKind.Failure);
                WriteString(writer, failure.Message);
                break;
            default:
                throw new ArgumentException("Unbekannte Antwort.", nameof(response));
        }
    }

    /// <summary>Liest eine Antwort; mehr als <paramref name="maxBytes"/> Bytes, Abbruch oder Unsinn → <see cref="InvalidDataException"/>.</summary>
    public static ReaderResponse ReadResponse(Stream stream, long maxBytes)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var reader = new LimitedReader(stream, maxBytes);
        reader.ExpectHeader();
        switch ((ResponseKind)reader.Byte())
        {
            case ResponseKind.Text:
                return new TextResult(reader.String(int.MaxValue));
            case ResponseKind.Images:
                var count = reader.Int();
                if (count < 0)
                    throw new InvalidDataException("Ungültige Bildanzahl.");
                var images = new List<ScanImage>();
                for (var i = 0; i < count; i++)
                    images.Add(new ScanImage(reader.String(MaxExtensionLength), reader.Bytes(long.MaxValue)));
                return new ImagesResult(images);
            case ResponseKind.Failure:
                return new FailureResult(reader.String(int.MaxValue));
            default:
                throw new InvalidDataException("Unbekannte Antwort.");
        }
    }

    private static void WriteHeader(BinaryWriter writer)
    {
        writer.Write(Magic);
        writer.Write(Version);
    }

    private static void WriteString(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>Liest genau so viele Bytes wie angegeben und nie mehr als das Budget; ein vorzeitiges Ende ist ein Fehler.</summary>
    private sealed class LimitedReader(Stream stream, long budget)
    {
        private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        private long _remaining = budget;

        public void ExpectHeader()
        {
            if (!Exact(Magic.Length + 1).AsSpan().SequenceEqual([.. Magic, Version]))
                throw new InvalidDataException("Keine Leser-Nachricht.");
        }

        public byte Byte() => Exact(1)[0];

        public int Int() => BitConverter.ToInt32(Exact(sizeof(int)));

        public long Long() => BitConverter.ToInt64(Exact(sizeof(long)));

        public byte[] Bytes(long maxLength)
        {
            var length = Int();
            if (length < 0 || length > maxLength)
                throw new InvalidDataException("Ungültige Länge.");
            return Exact(length);
        }

        public string String(int maxBytes)
        {
            try
            {
                return StrictUtf8.GetString(Bytes(maxBytes));
            }
            catch (DecoderFallbackException)
            {
                throw new InvalidDataException("Ungültiger Text.");
            }
        }

        private byte[] Exact(int count)
        {
            if (count > _remaining)
                throw new InvalidDataException("Nachricht ist zu groß.");
            _remaining -= count;
            var buffer = new byte[count];
            try
            {
                stream.ReadExactly(buffer);
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException("Nachricht ist unvollständig.");
            }
            return buffer;
        }
    }
}
