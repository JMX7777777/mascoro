using DocumentFormat.OpenXml.Packaging;

namespace Mascoro.Infrastructure.Files.Extraction;

internal static class OpenXmlLimits
{
    /// <summary>Begrenzt die Größe jedes einzelnen XML-Teils (zweite Schutzschicht nach <see cref="ZipGuard"/>).</summary>
    public static OpenSettings Settings(FileEngineOptions options) => new()
    {
        MaxCharactersInPart = options.MaxUncompressedBytes,
    };
}
