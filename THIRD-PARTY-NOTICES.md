# Mitgelieferte Fremdkomponenten

Mascoro selbst steht unter der MIT-Lizenz (`LICENSE`). Die Installer enthalten außerdem folgende Komponenten anderer Autorinnen
und Autoren. Die vollständigen Lizenztexte liegen bei den jeweiligen Projekten.

| Komponente | Lizenz | Wofür |
|---|---|---|
| Tesseract OCR (nur Windows-Installer; Linux/macOS nutzen die Systeminstallation) | Apache-2.0 | Texterkennung in Scans |
| Tesseract-Sprachdaten `deu.traineddata` (tessdata) | Apache-2.0 | Deutsche Texterkennung |
| Erkennungsmodell bert-base-multilingual-cased-ner-hrl (Davlan), ONNX-Fassung von Xenova | AFL-3.0 | Namen im Text erkennen (lokal) |
| .NET Runtime | MIT | Laufzeitumgebung |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | MIT | Oberfläche |
| Schrift Inter (Avalonia.Fonts.Inter) | OFL-1.1 | Schrift der Oberfläche |
| FluentIcons.Avalonia | MIT | Symbole |
| CommunityToolkit.Mvvm | MIT | Oberflächen-Logik |
| ONNX Runtime (Microsoft.ML.OnnxRuntime) | MIT | Ausführen des Erkennungsmodells |
| Microsoft.Data.Sqlite, SQLitePCLRaw | MIT | Datenbank-Zugriff |
| SQLite | Public Domain | Datenbank |
| Sodium.Core | MIT | Anbindung an libsodium |
| libsodium | ISC | Argon2id, HKDF |
| DocumentFormat.OpenXml | MIT | Word/Excel lesen |
| PdfPig | Apache-2.0 | PDF lesen |
| PDFsharp 6.2.4 | MIT | PDF-Metadaten bereinigen |
| MimeKit | MIT | E-Mails (.eml) lesen |
| OpenMcdf | MPL-2.0 | Outlook-Dateien (.msg) lesen |
| libphonenumber-csharp | Apache-2.0 | Telefonnummern erkennen |
| Microsoft.Extensions.* | MIT | Dienste, Protokollierung |

Hinweis zu PDFsharp: Mascoro bleibt bewusst bei Version 6.2.4 (MIT); neuere Versionen stehen unter AGPL.
