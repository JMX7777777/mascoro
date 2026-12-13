# Mitgelieferte Fremdkomponenten · Bundled third-party components

Mascoro selbst steht unter der MIT-Lizenz (`LICENSE`). Die Installer enthalten außerdem folgende Komponenten anderer Autorinnen
und Autoren. Die vollständigen Lizenztexte liegen bei den jeweiligen Projekten.

Mascoro itself is licensed under the MIT licence (`LICENSE`). The installers also contain the following components by other
authors. The full licence texts are available from the respective projects.

| Komponente / Component | Lizenz / Licence | Wofür | Purpose |
|---|---|---|---|
| Tesseract OCR | Apache-2.0 | Texterkennung in Scans (nur im Windows-Installer; Linux/macOS nutzen die Systeminstallation) | Text recognition in scans (Windows installer only; Linux/macOS use the system installation) |
| Tesseract `deu.traineddata` (tessdata) | Apache-2.0 | Deutsche Texterkennung | German text recognition |
| bert-base-multilingual-cased-ner-hrl (Davlan), ONNX (Xenova) | AFL-3.0 | Namen im Text erkennen (lokal) | Recognising names in text (locally) |
| .NET Runtime | MIT | Laufzeitumgebung | Runtime |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | MIT | Oberfläche | User interface |
| Inter (Avalonia.Fonts.Inter) | OFL-1.1 | Schrift der Oberfläche | Interface font |
| FluentIcons.Avalonia | MIT | Symbole | Icons |
| CommunityToolkit.Mvvm | MIT | Oberflächen-Logik | Interface logic |
| ONNX Runtime (Microsoft.ML.OnnxRuntime) | MIT | Ausführen des Erkennungsmodells | Running the recognition model |
| Microsoft.Data.Sqlite, SQLitePCLRaw | MIT | Datenbank-Zugriff | Database access |
| SQLite | Public Domain | Datenbank | Database |
| Sodium.Core | MIT | Anbindung an libsodium | Binding to libsodium |
| libsodium | ISC | Argon2id, HKDF | Argon2id, HKDF |
| DocumentFormat.OpenXml | MIT | Word/Excel lesen | Reading Word/Excel |
| PdfPig | Apache-2.0 | PDF lesen | Reading PDF |
| PDFsharp 6.2.4 | MIT | PDF-Metadaten bereinigen | Cleaning PDF metadata |
| MimeKit | MIT | E-Mails (.eml) lesen | Reading e-mails (.eml) |
| OpenMcdf | MPL-2.0 | Outlook-Dateien (.msg) lesen | Reading Outlook files (.msg) |
| libphonenumber-csharp | Apache-2.0 | Telefonnummern erkennen | Recognising phone numbers |
| Microsoft.Extensions.* | MIT | Dienste, Protokollierung | Services, logging |
| GeoNames-Ortsliste Deutschland (geonames.org, Auszug: Name, Bundesland, Einwohner) | CC BY 4.0 | Orte grob benennen (Vergröbern) | Naming places coarsely (generalising) |

Hinweis zu PDFsharp: Mascoro bleibt bewusst bei Version 6.2.4 (MIT); neuere Versionen stehen unter AGPL.
Note on PDFsharp: Mascoro deliberately stays on version 6.2.4 (MIT); newer versions are licensed under the AGPL.
