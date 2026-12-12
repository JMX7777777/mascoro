using DocumentFormat.OpenXml.Packaging;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>Metadaten, die DOCX und XLSX gemeinsam haben (Paket-Ebene).</summary>
internal static class OpenXmlPackageMetadata
{
    public static void Strip(OpenXmlPackage package, ISet<string> removed)
    {
        StripCoreProperties(package, removed);

        foreach (var part in package.Parts.Select(p => p.OpenXmlPart).ToList())
        {
            switch (part)
            {
                case ExtendedFilePropertiesPart app:
                    foreach (var element in app.Properties?.ChildElements ?? [])
                        if (!string.IsNullOrWhiteSpace(element.InnerText))
                            removed.Add("app:" + element.LocalName);
                    package.DeletePart(app);
                    break;
                case CustomFilePropertiesPart custom:
                    removed.Add("custom-properties");
                    package.DeletePart(custom);
                    break;
                case ThumbnailPart thumbnail:
                    removed.Add("thumbnail");
                    package.DeletePart(thumbnail);
                    break;
            }
        }
    }

    /// <summary>Eigene XML-Daten (z. B. SharePoint-Metadaten) an Hauptdokument oder Arbeitsmappe.</summary>
    public static void StripCustomXml(OpenXmlPart owner, ISet<string> removed)
    {
        var parts = owner.Parts.Select(p => p.OpenXmlPart).OfType<CustomXmlPart>().ToList();
        if (parts.Count == 0)
            return;
        removed.Add("custom-xml");
        foreach (var part in parts)
            owner.DeletePart(part);
    }

    private static void StripCoreProperties(OpenXmlPackage package, ISet<string> removed)
    {
        var core = package.PackageProperties;
        void Clear(string name, object? value, Action reset)
        {
            if (value is null || value is string s && s.Length == 0)
                return;
            removed.Add("core:" + name);
            reset();
        }

        Clear("creator", core.Creator, () => core.Creator = null);
        Clear("lastModifiedBy", core.LastModifiedBy, () => core.LastModifiedBy = null);
        Clear("title", core.Title, () => core.Title = null);
        Clear("subject", core.Subject, () => core.Subject = null);
        Clear("keywords", core.Keywords, () => core.Keywords = null);
        Clear("description", core.Description, () => core.Description = null);
        Clear("category", core.Category, () => core.Category = null);
        Clear("contentStatus", core.ContentStatus, () => core.ContentStatus = null);
        Clear("contentType", core.ContentType, () => core.ContentType = null);
        Clear("identifier", core.Identifier, () => core.Identifier = null);
        Clear("language", core.Language, () => core.Language = null);
        Clear("version", core.Version, () => core.Version = null);
        Clear("revision", core.Revision, () => core.Revision = null);
        Clear("created", core.Created, () => core.Created = null);
        Clear("modified", core.Modified, () => core.Modified = null);
        Clear("lastPrinted", core.LastPrinted, () => core.LastPrinted = null);
    }
}
