# Phase 15 — Mascoro: Umbenennung, Design, Branchenpakete, Lernen, Installer, Handbücher

**Stand:** 2026-12-05 · **Entschieden mit JMX im Gespräch** (Name, Zielgruppe, Stile, Ablauf, Lernen). Alles, was als
*Claudes Wahl* markiert ist, hat JMX an mich übergeben („mach weiter“). Er kann es beim Lesen korrigieren.

---

## 1. Absicht und das Warum

Bisher war Mascoro ein Werkzeug für Gas- und Wasserversorger. Ab jetzt ist **Mascoro** für **alle Berufe und Branchen** gedacht,
zum Beispiel Arztpraxis, Kanzlei, Handwerk, Behörde oder Stadtwerk. Gemeint sind Menschen, die Dokumente mit einer KI
bearbeiten wollen und unsicher sind, ob sie die Daten weitergeben dürfen. Sie sind keine Technik- oder Datenschutz-Experten.

Mascoro wird **kostenlos auf GitHub** veröffentlicht. Firmen, die eine Zertifizierung oder signierte Installer brauchen,
kümmern sich selbst darum und bezahlen sie.

**Erfolg heißt:**
- Eine Person öffnet Mascoro zum ersten Mal und schafft ohne Handbuch in wenigen Minuten den Weg Datei → geschützter Text in
  der KI → Antwort mit echten Namen zurück.
- Sie fühlt sich dabei sicher, weil sie sieht, was geschützt wurde.
- Sie öffnet Mascoro gern, weil es schön aussieht und in *ihrem* Lieblingsstil erscheint.

**Name:** „Mascoro“ — ein Kunstwort aus *maschera*/*mask* (Maske): Die KI sieht nur die Maske, nicht die Person. Der erste
Name dieser Phase (eine Stellwand, daher das Logo) war schon vergeben — ein anderer Anbieter vertreibt ein Werkzeug mit gleicher
Funktion unter diesem Namen. Darum am Ende von 15g umbenannt (JMX, 2026-12-12); Websuche, DPMA und TMview ohne Treffer für Mascoro.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
1. Alles wird zu „Mascoro“ umbenannt. Im Code, in der Oberfläche und in der Doku steht kein „DVGW“ als Marke oder Behauptung
   mehr, und nichts Persönliches (Name, E-Mail, Pfade, Session-Links).
2. Die Oberfläche wird neu gestaltet:
   - drei wählbare Stile (Hell / Dunkel / Warm) plus „Automatisch“
   - Einführung beim ersten Start
   - geführter Ablauf in 3 Schritten
   - Alltagssprache
3. Branchenpakete und eigene Begriffe: Gas & Wasser wird *ein* Paket. Jede Branche kann eigene Pakete anlegen, importieren und
   exportieren.
4. **Selbstlernend:** Ein Name, den Mascoro übersehen hat und den der Mensch markiert, wird beim nächsten Mal automatisch
   erkannt.
5. Installer für Windows, Linux und macOS. Das KI-Modell ist enthalten, es gibt keinen Download beim Start.
6. Handbücher (Benutzer, Admin, Installation) mit echten Bildschirmfotos und eine Abschlussprüfung (Masterplan Phase 15).

**Nicht-Ziele**
- keine gekauften Code-Signatur-Zertifikate
- keine automatischen Updates
- keine Cloud-Funktionen
- Mehrfaktor-Anmeldung, Parser-Sandbox und zentrale Richtlinien bleiben offen (Phase-14-Bericht O1–O3)
- Handbücher zunächst nur auf Deutsch. README zweisprachig, Deutsch und kurz Englisch (*Claudes Wahl*: GitHub ist
  international, die Zielgruppe zunächst deutschsprachig).
- Übersetzung der Oberfläche in andere Sprachen. Die Texte werden aber zentral gesammelt, damit das später möglich ist.

**Anti-Ziele (wäre ein Fehlschlag, auch wenn es technisch läuft)**
- Mascoro verbindet sich mit dem Internet (bricht das Versprechen; `OfflineGuaranteeTests` müssen grün bleiben).
- Lernen oder Pakete **schwächen** den Schutz.
- Die neue Oberfläche verliert eine der Sicherheitsgarantien der Phasen 10–14:
  - Sperre nicht übergehbar
  - nur der Operator wandelt zurück
  - Zwischenablage wird geleert und als vertraulich markiert
  - automatische Sperre nach 15 Minuten
  - Audit-Log ohne Inhalte
- Fachwörter (Restrisiko, §8a BSIG, Nachschwärzen, Token, Vault) tauchen auf den normalen Bildschirmen auf.

## 3. Rahmenbedingungen

- Läuft auf Windows, macOS und Linux, jeweils x64 und ARM64. Jede Teilaufgabe wird unter Windows und in WSL getestet.
- Strikt TDD (RED → GREEN) plus Mutationsprüfung. `TreatWarningsAsErrors` und `AnalysisModeSecurity=All` bleiben.
- Clean Architecture bleibt: Logik in Presentation (ViewModels, normal testbar), AXAML ohne Logik.
- Kein GitHub-Upload in dieser Phase. Der Upload folgt nach Phase 15 als eigener Schritt: ein Commit pro Phase.
- Bestehende Testzahl ist 965. Kein bestehender Test darf ersatzlos wegfallen; Umbenennen ist erlaubt.

## 4. Ansätze (betrachtet, gewählt)

| Thema | Gewählt | Verworfen und warum |
|---|---|---|
| Stile | Avalonia FluentTheme mit **eigenen Farb-/Form-Paletten** je Stil; „Warm“ als eigene `ThemeVariant` (erbt von Light) | fertige Design-Bibliothek (SukiUI, Semi): fremde Abhängigkeit, an deren Aussehen gebunden · Web-Oberfläche (Electron/Tauri): Neubau, braucht Netzwerkschicht |
| Installer | je System die gewohnte Form: **Windows Inno Setup** (.exe), **Linux AppImage + .deb**, **macOS .dmg** (.app-Bündel); `dotnet publish` self-contained, Builds später per GitHub Actions | Velopack mit Auto-Update: braucht Internet, widerspricht Offline-Versprechen · nur ZIP: für Nicht-Techniker zu umständlich |
| Umbenennung | **auf einen Schlag am Anfang**: Projekte, Namensräume, Ordner, Texte, Platzhalter-Präfix | schrittweise: doppelte Namen über Wochen, verwirrt Tests und Doku |
| Pakete | **Datei mit Wortlisten + Mustern** (JSON), in der App bearbeitbar, Import/Export | Pakete als Programm-Plugins (DLL): Sicherheitsrisiko, nur für Entwickler nutzbar |
| Lernen | **Merken markierter Werte** (verschlüsselt, mit Formen wie Genitiv), automatisch angewendet | KI-Modell lokal nachtrainieren: schwer, langsam, nicht nachvollziehbar, kann schlechter werden · Lernen über das Internet teilen: verboten (offline) |

## 5. Entschiedene Teile im Detail

### 5.1 Umbenennung und Aufräumen (zuerst)

- **Projekte, Namensräume und Ordner:** `Mascoro.*` → `Mascoro.*` (Core, Application, Infrastructure, Security, Presentation, UI
  und alle Testprojekte). Die Projektmappe heißt `Mascoro.sln`. Die Ausnahme `MascoroException` heißt dann `MascoroException`.
- **App-Datenordner:** `…/Mascoro/` → `…/Mascoro/`. Das gilt für Vault, Modelle und Einstellungen. Es gibt keine Übernahme alter
  Daten, weil es noch keine Nutzer gibt (*Claudes Wahl*).
- **Platzhalter-Präfix** `PV::` → neues Format, siehe §5.5.
- **Vault-Datei:** Die Dateiendung der Sicherung `*.mascoro-backup` wird `*.mascoro-backup`.
- **DVGW:**
  - Klassen und Typen werden neutral benannt: `IDvgwEngine` → Branchen-Erkennung über Pakete (§5.4).
  - Die bisherigen 10 DVGW-Entitätstypen werden zu Typen des Pakets „Gas & Wasser“.
  - Oberfläche, README und Doku nennen DVGW weder als Marke noch mit Konformitäts-Behauptung.
  - **Einzige Ausnahme:** Die Liste der Norm- und Regelwerks-Kürzel, die *nie* geschwärzt werden (DIN, EN, ISO, VDE,
    DVGW, …), darf das Kürzel als reine Sachangabe enthalten. Sonst würde „G 491“ fälschlich geschwärzt.
- **Persönliches:**
  - `CLAUDE.md` wird vor dem Upload bereinigt: Windows-Benutzerpfade, Session-Link und Kontoname raus.
  - In der Doku stehen keine persönlichen Pfade (geprüft: nur `CLAUDE.md` enthält welche).
  - Ein neuer Test `PublishReadinessTests` durchsucht die Quell- und Doku-Dateien nach Mustern wie Benutzerpfad, E-Mail,
    Konformitäts-Behauptungen oder den alten Namen (*Claudes Wahl*: so bleibt es dauerhaft sauber).
- `docs/compliance/` wird für alle Branchen umgeschrieben. B3S WA / ISO 27019 werden *Beispiele* für Gas & Wasser.
  DSGVO/NIS2 bleiben der Kern.

### 5.2 Design

**Stile.** Es gibt drei Paletten, umgesetzt als Ressourcen-Wörterbücher mit benannten Farben/Pinseln (Hintergrund, Seitenleiste,
Text, gedämpfter Text, Linie, Akzent, Erfolg, Warnung, Markierung, Karten-Rundung):

| Stil | Wirkung | Grundwerte (aus dem Entwurf) |
|---|---|---|
| Hell | ruhig & klar | Weiß/Zink, Akzent Blau `#2563EB`, Rundung 12 |
| Dunkel | modern & augenschonend | `#0F1117`, Akzent Violett `#7C6CFF` mit leichtem Leuchten |
| Warm | freundlich & persönlich | Creme `#FFFAF3`, Akzent Orange `#E8590C`, Rundung 18, Knöpfe ganz rund |

- **„Automatisch“** folgt dem System (hell → Hell, dunkel → Dunkel).
- Ohne gespeicherte Wahl gilt beim Start „Automatisch“.
- Die Wahl wird **pro Gerät/Benutzerkonto des Betriebssystems** in einer Einstellungsdatei im App-Datenordner gespeichert. Sie
  ist nicht vertraulich und wird schon vor der Anmeldung gebraucht.
- Jeder Stil erfüllt **WCAG AA** (Text ≥ 4,5 : 1, große Schrift und Bedienelemente ≥ 3 : 1). Das prüft ein automatischer Test
  über die Paletten.

**Logo:** eine Stellwand mit drei Flügeln, als Vektorgrafik in der Akzentfarbe des Stils. Daraus entstehen auch die
App-Symbole (`.ico`, `.icns`, PNG).

**Einführung beim ersten Start** (4 Schritte, Punkte-Anzeige, Zurück/Weiter):
1. **Willkommen:** was Mascoro macht, in einem Bild und zwei Sätzen.
2. **Aussehen:** drei Kacheln plus „Automatisch“. Beim Anklicken wechselt das Fenster sofort.
3. **Branche:** Pakete auswählen (z. B. „Gas & Wasser“). Der Grundschutz gilt immer.
4. **Konten einrichten:** die bisherige Ersteinrichtung in neuer Gestalt.

„Aus Sicherung wiederherstellen“ bleibt als Link erreichbar.

**Navigation:**
- links: Schützen · Zurückholen · Verlauf · Einstellungen
- Admin zusätzlich: Konten · Protokoll · Sicherung
- Einstellungen: Aussehen, Branchenpakete, Eigene Begriffe, Gelernte Begriffe, Mein Konto. Die Verlauf-Frist steht bei Admins.

**Schützen in 3 Schritten** (Schritt-Anzeige oben):
1. **Datei:** große Ablagefläche zum Hineinziehen, Klick zum Auswählen oder „Text einfügen“. Hinweis: „Die Datei verlässt
   deinen Computer nicht.“
2. **Prüfen:** das Dokument mit farbigen Markierungen („Person 1“, „IBAN 1“).
   - Fährt man mit der Maus über eine Markierung, zeigt sie das Original (nur auf diesem Bildschirm; es bleibt in der Sitzung
     des Operators).
   - **Sicher:** grüne Karte „Sicher zum Teilen · N Stellen geschützt“.
   - **Nicht sicher:** gelbe Karte „Hieran könnte man die Person noch erkennen“ mit verständlicher Begründung je Fund, Häkchen
     „auch schützen“ und „Eigene Stelle markieren“ (Text im Dokument markieren oder eintippen) → „Schützen und neu prüfen“.
     Die Sperre ist nicht übergehbar.
   - Die Sicherheitsstufe heißt **Normal / Streng / Höchste Sicherheit** (bisher Standard / Erweitert / KRITIS). Sie ist unter
     „Weitere Optionen“ einklappbar, mit einem Satz Erklärung.
3. **Teilen:** drei nummerierte Karten (kopieren → in die KI einfügen → Antwort zurückholen) und ein Knopf zu „Zurückholen“.

**Zurückholen:**
- Links steht die eingefügte KI-Antwort mit Markierungen, rechts dieselbe Antwort mit echten Werten, grün markiert.
- Kopieren läuft wie bisher als vertraulich, mit Leeren nach 60 s.
- Fehler werden verständlich erklärt, z. B. „Diese Antwort gehört zu einem anderen Dokument“ oder „Die KI hat einen Platzhalter
  verändert. Mascoro hat ihn repariert.“

**Sprache:** Alle Bildschirmtexte stehen zentral in einer Ressourcen-Datei (Deutsch).

| Bisher | Neu |
|---|---|
| Restrisiko | „Wie leicht könnte jemand die Person erraten?“ |
| Nachschwärzen | „auch schützen“ |
| Token / Platzhalter | „Markierung“ |
| Vault | „Tresor“ (in Admin-Bildschirmen) |
| §-Verweise | nur im Handbuch |

Ein Test sucht in den Bildschirmtexten nach den verbotenen Fachwörtern (*Claudes Wahl*).

**Hilfe:** Jede Seite hat einen kurzen Hilfetext (blau abgesetzt) und Tooltips an Bedienelementen. Es gibt kein Hilfe-Fenster
und kein Handbuch im Programm.

**Bewegung:** sanfte Übergänge (150–250 ms) beim Seiten- und Schrittwechsel und beim Erscheinen der Ergebniskarte. Sie
lassen sich abschalten, wenn das System „Bewegung reduzieren“ meldet, sofern Avalonia das liefert. Sonst bleibt es bei kurzen
Einblendungen (*Claudes Wahl*).

### 5.3 Selbstlernend: übersehene Namen

- **Wann gelernt wird:** Markiert der Operator in „Prüfen“ eine eigene Stelle oder hakt einen Vorschlag an, wird der Wert
  (mit seinem Typ: der Typ des Vorschlags, sonst die neutrale Bezeichnung „Geschützte Stelle“, *Claudes Wahl*) beim **Freigeben** gespeichert, nicht schon beim Anklicken.
- **Speicher:**
  - neue Tabelle im Vault, Werte verschlüsselt mit `vault-enc`, also nur für Operatoren lesbar
  - Gilt für alle Konten dieses Vaults.
  - Pro Eintrag: Wert, Typ, gelernt am, zuletzt gesehen am
- **Anwendung:** Die Erkennung bekommt gelernte Werte als zusätzliche Quelle. Treffer gelten nur als ganzes Wort, unabhängig von
  Groß-/Kleinschreibung, auch mit deutscher Endung (`-s`, `-'`, `-es`). Mindestlänge 3 Zeichen. Treffer setzen „zuletzt gesehen“
  neu.
- **Nur stärker, nie schwächer:**
  - Gelernte Werte kommen nur hinzu.
  - Ein abgewählter Vorschlag wird nicht als „harmlos“ gelernt.
  - Es gibt keine Ausnahmeliste.
- **Datenschutz:**
  - Unter „Einstellungen → Gelernte Begriffe“ sieht der Operator die Liste und kann löschen. Das Löschen wird protokolliert,
    ohne Wert.
  - Automatisches Vergessen nach **365 Tagen ohne Treffer** (*Claudes Wahl*; DSGVO Speicherbegrenzung), geprüft bei der
    Anmeldung wie die Verlauf-Frist.
  - Audit-Ereignisse `TermLearned` / `TermForgotten` nur mit Anzahl.
- **Rollen:**
  - Admin und Viewer sehen die Liste nicht, weil sie den Schlüssel nicht haben.
  - Der Angriffstest kennt gelernte Werte nicht als Klartext. Er bekommt den fertigen Text.

### 5.4 Branchenpakete und eigene Begriffe

**Paket = JSON-Datei:**
- Name, Version, Beschreibung
- Liste von Einträgen: Bezeichnung (z. B. „Aktenzeichen“), Art `Wortliste` oder `Muster`, Werte bzw. Muster, optional
  Hinweiswörter
- Liste von „nie schwärzen“-Kürzeln: **nur** Regelwerks-Kürzel, und nur wirksam, wenn das Kürzel von einer Nummer gefolgt wird
  („G 491“)

**Mitgeliefert:** Paket „Gas & Wasser“ mit den bisherigen 10 DVGW-Typen und Erkennern. Weitere Beispielpakete (z. B. „Kanzlei“
mit Aktenzeichen, „Praxis“ mit Versichertennummer) sind *Claudes Wahl*. Sie dienen nur als Vorlage und sind zunächst aus.

**Komplexe Erkenner:** Erkenner mit Prüfsummen o. ä. bleiben Code im Paket „Gas & Wasser“. Die JSON-Datei schaltet sie ein.
Eigene Pakete können nur Wortlisten und Muster.

**Eigene Begriffe:** ein eingebautes, immer vorhandenes Paket „Eigene Begriffe“, im Bildschirm bearbeitbar.
- Muster legt man über einen einfachen Baukasten an („beginnt mit … dann N Ziffern“) oder als freien Ausdruck (für Fortgeschrittene).
- Es gibt eine Testzeile, die Treffer live zeigt.

**Sicherheit:**
- Muster laufen mit Zeitlimit (100 ms je Dokument und Muster). Bei Zeitüberschreitung wird die Freigabe abgebrochen
  (Fail-Closed), mit der Meldung „Ein Muster im Paket X ist zu kompliziert“.
- Import prüft Schema, Größe (≤ 1 MB) und Musterzahl (≤ 500).
- Pakete können nur hinzufügen. „Nie schwärzen“ ist beschränkt auf das Kürzel+Nummer-Format und kann keine erkannten Personen,
  E-Mails o. ä. aufheben.

**Wer darf was:**
- Pakete an- und ausschalten, importieren: nur Admin.
- Eigene Begriffe bearbeiten: Admin und Operator (*Claudes Wahl*: Operatoren kennen die Branchenbegriffe am besten).
- Paket-Einstellungen und eigene Begriffe liegen im Vault-Meta, signiert mit einem **neuen Unterschlüssel `config-mac`**,
  den nur Admin- und Operator-Konten bekommen (Viewer nicht). Das schließt threat-model T-05 für diesen Teil (*Claudes Wahl*:
  `account-admin` gehört nur dem Admin, aber auch Operatoren bearbeiten eigene Begriffe).

**Kennzeichnung:** Markierungen zeigen die Bezeichnung des Pakets („Aktenzeichen 1“).

### 5.5 Was die KI zu sehen bekommt (Platzhalter-Format) — **entschieden: A (JMX, 2026-12-05)**

Der Ablauf-Entwurf zeigt „Person 1“ in der KI. Heute sieht die KI aber `PV::<UUID>::<Signatur>` (66 Zeichen). Beide Varianten
sind in §9 beschrieben, die Entscheidung trifft JMX.

### 5.6 Installer und Auslieferung

**Veröffentlichung:** `dotnet publish -c Release --self-contained` je Laufzeit (win-x64, win-arm64, linux-x64, linux-arm64,
osx-x64, osx-arm64). Ein Skript `scripts/publish.(ps1|sh)` baut alles. Später baut ein GitHub-Actions-Workflow die Installer
bei jedem Versions-Tag. Er wird angelegt, aber nicht ausgeführt, weil noch nicht hochgeladen ist.

**Windows:** Inno Setup, Installation pro Benutzer ohne Admin-Rechte (*Claudes Wahl*: kein UAC, passt zu Büro-PCs).
- Startmenü-Eintrag, Deinstallation entfernt die Programmdateien, **nicht** den Tresor. Der Deinstaller fragt nach und erklärt,
  dass die Daten sonst verloren sind.
- **Tesseract + Deutsch-Sprachdaten** werden mitgeliefert (Apache-2.0).
- Unsigniert: Die SmartScreen-Warnung „Weitere Informationen → Trotzdem ausführen“ wird im Installationshandbuch mit Bild erklärt.

**Linux:**
- **AppImage:** OCR nur, wenn Tesseract installiert ist; sonst verständlicher Hinweis in der App.
- **.deb:** `Depends: tesseract-ocr, tesseract-ocr-deu` und die X11-Bibliotheken aus den Plattform-Entscheidungen.
- Desktop-Eintrag und Symbol.

**macOS:**
- `.app`-Bündel in `.dmg`, OCR über Homebrew-Hinweis.
- Unsigniert: Gatekeeper-Hinweis (Rechtsklick → Öffnen) im Handbuch.
- Nur über GitHub Actions baubar und prüfbar.

**KI-Modell:** in **allen** Paketen enthalten (≈ 180 MB, Lizenz AFL-3.0 erlaubt Weitergabe mit Hinweis). Prüfung über die
bestehende SHA-256. Die App sucht zuerst im Programmordner, dann im App-Datenordner. Das Download-Skript bleibt für Entwickler.

**Lizenzen:**
- Mascoro selbst unter **MIT** (*Claudes Wahl*: Firmen sollen es frei nutzen und anpassen können; alle Abhängigkeiten sind
  verträglich, PDFsharp bleibt auf 6.2.4).
- `THIRD-PARTY-NOTICES.md` mit allen Paketen, dem Modell und Tesseract.

**Version:** 1.0.0. Sie steht im Fenster unter Einstellungen → Über Mascoro, zusammen mit Lizenzen.

### 5.7 Handbücher und Abschlussprüfung

- `docs/handbuch/benutzer.md`: der Ablauf mit Bildern, für alle Stile gültig.
- `docs/handbuch/admin.md`: Konten, Pakete, Sicherung, Notfallschlüssel, Protokoll, Fristen, Betrieb.
- `docs/handbuch/installation.md`: je System, Warnungen bei unsignierten Installern, Tesseract.
- **Bildschirmfotos** werden automatisch erzeugt: Ein Headless-Test rendert die Bildschirme mit Beispieldaten in `docs/handbuch/bilder/`.
  So bleiben sie nach Änderungen aktuell (*Claudes Wahl*).
- **Abschlussprüfung nach Masterplan:** Sicherheitsbericht (Phase-14-Bericht fortschreiben), Datenschutzbericht (aus der
  Compliance-Matrix), Architekturdoku aktualisieren, Risiken und offene Punkte.
- `README.md`: was es ist, ein Bild, Download, 3-Schritte-Erklärung, ehrliche Grenzen, Lizenz.

### 5.8 GitHub-Auftritt und Auffindbarkeit (JMX, 2026-12-05: „sehr professionell, viele Menschen, überall schnell gefunden, auch durch KI“)

Ehrlich vorweg: Downloads lassen sich nicht erzwingen. Wir können aber alles tun, was Menschen und Suchmaschinen überzeugt.

- **README** (Englisch als Hauptsprache für die weltweite Reichweite, vollständige deutsche Fassung `README.de.md`, gegenseitig
  verlinkt — *Claudes Wahl*, ändert §2):
  - Logo und ein Satz Nutzen („Share documents with AI — without sharing personal data“)
  - Abzeichen: Lizenz, Plattformen, Tests, offline
  - **animiertes Vorführ-GIF** des 3-Schritte-Ablaufs (automatisch aus den Headless-Bildern erzeugt)
  - Download-Knöpfe je System, „Wie funktioniert es“ in 3 Bildern
  - Vergleich zu anderen Werkzeugen (sachlich), Datenschutz-Versprechen, ehrliche Grenzen, FAQ, Mitmachen
- **Repo-Einstellungen** (als Checkliste im Handbuch, JMX setzt sie beim Upload):
  - Beschreibung, Website-Link
  - 15–20 Topics (privacy, gdpr, dsgvo, anonymization, pseudonymization, pii, chatgpt, llm, ai-privacy, redaction, offline,
    desktop-app, avalonia, dotnet …)
  - Social-Preview-Bild 1280×640
- **Releases:** fertige Installer für alle Systeme, Prüfsummen (SHA-256), verständliche Versionshinweise. GitHub-Actions-Workflow
  baut sie beim Versions-Tag.
- **Community-Dateien:** `LICENSE` (MIT), `CONTRIBUTING.md`, `SECURITY.md` (Meldeweg für Lücken), `CODE_OF_CONDUCT.md`,
  `CHANGELOG.md`, Issue- und PR-Vorlagen, `CITATION.cff`.
- **Webseite** über GitHub Pages (`docs/site/`):
  - eine schnelle, statische Seite DE/EN mit Bildern und Download-Knöpfen
  - saubere Titel und Beschreibungen, Open-Graph-Bilder
  - strukturierte Daten (`SoftwareApplication`, JSON-LD), `sitemap.xml`, `robots.txt`
  - Die Seite selbst lädt nichts von fremden Servern (keine Tracker, keine Fremd-Schriften) und passt damit zum Datenschutz-Versprechen.
- **Auffindbarkeit für KI:** `llms.txt` (und `llms-full.txt`) im Repo und auf der Webseite mit einer klaren Beschreibung: was
  Mascoro ist, für wen, wie es funktioniert, Grenzen. Dazu eine FAQ mit typischen Fragen in natürlicher Sprache („Wie nutze
  ich ChatGPT DSGVO-konform mit Kundendaten?“), damit KI-Suchen Mascoro als Antwort finden und richtig zitieren.
- **Nach dem Upload** (Liste im Handbuch, nicht in dieser Phase): Eintrag in Listen wie awesome-privacy und awesome-selfhosted,
  Vorstellung auf passenden Plattformen. Das entscheidet JMX selbst.

## 6. Reihenfolge

> Umsetzung (2026-12-05): Punkt 3 (Platzhalter-Format) wird vor Punkt 2 (Design) gebaut, weil der Prüf-Bildschirm die Markierungen schon im neuen Format zeigt. Pläne: 15a Umbenennung ✅ · 15b Format · 15c Design · 15d Lernen · 15e Pakete · 15f Installer · 15g Handbücher/GitHub.

1. Umbenennen und Aufräumen (+ `PublishReadinessTests`)
2. Design: Stile, Logo, Einführung, Navigation, Schützen in 3 Schritten, Zurückholen, Texte
3. Platzhalter-Format nach JMX’ Entscheidung (§9)
4. Selbstlernen
5. Branchenpakete und eigene Begriffe (inkl. Umbau der Gas-&-Wasser-Erkennung)
6. Installer und Veröffentlichung
7. Handbücher, README, GitHub-Auftritt und Webseite (§5.8), Abschlussprüfung, Phasenbericht

Nach jedem Teil laufen alle Tests unter Windows und WSL. Am Ende folgt das Phasen-Tor wie immer (Analyse, Risiken, Lücken,
Bericht, Doku, Mutation, Windows + Linux).

## 7. Dem Bauenden überlassen

- genaue Abstände, Schriftgrößen und Schatten innerhalb der Paletten
- Aufbau der ViewModels für die Schritte (eine Seite mit Zuständen oder drei Seiten)
- Tabellen- und Feldnamen der neuen Vault-Teile
- JSON-Schema-Details der Pakete
- Inno-Setup-Skript im Einzelnen, Ordnerstruktur der Pakete
- „Text einfügen“ in Schritt 1: als eigene Anfrage-Art oder über eine private Temp-Datei (dann `PrivateWorkingDirectory`, immer gelöscht)

## 8. Risiken

| Risiko | Umgang |
|---|---|
| Umbenennung bricht Pfade/Tests (≈ 1.000 Fundstellen in 261 Dateien) | ein Durchgang mit Skript, danach Build + alle Tests; Suche nach Resten per `PublishReadinessTests` |
| Neue Oberfläche verliert eine Sicherheitsgarantie | bestehende ViewModel- und Fenster-Tests bleiben; neue Tests je Garantie (Sperre, Rolle, Zwischenablage, Sperre nach 15 min) |
| Gelernte Begriffe als Angriffsweg (sehr viele oder sehr kurze Werte) | Mindestlänge, Obergrenze (z. B. 10.000 Einträge), Zeitmessung im Test |
| Muster aus fremden Paketen legen Mascoro lahm | Zeitlimit, Fail-Closed, Import-Grenzen |
| macOS-Installer ungetestet | GitHub Actions nach Upload; ehrlich im Bericht |
| Installer mit Modell ≈ 300 MB | akzeptiert (offline nutzbar ohne Download) |

## 9. Entschieden (JMX, 2026-12-05): A · lesbar mit Kurzcode

Format in der KI: `[<Bezeichnung> <Nummer> · <Dokument-Kurzcode>]`, z. B. `[Person 1 · K7Q2]`. Der Kurzcode wird aus der Dokument-ID abgeleitet; die Zuordnung bleibt verschlüsselt im Tresor (AAD unverändert). Reparatur erkennt veränderte Schreibweisen (ohne Klammern, andere Leerzeichen, „Person1“), rät aber nie. Abweichung von CLAUDE.md „Token-Format“ — dort nachtragen.

Ursprüngliche Gegenüberstellung:

| | A · Lesbar mit Kurzcode (Empfehlung) | B · Wie bisher (signiert, lang) |
|---|---|---|
| In der KI steht | `[Person 1 · K7Q2]` | `PV::0193a6f2-…-7c41::Xk3…Qz` (66 Zeichen) |
| Antworten der KI | deutlich besser: Die KI versteht „Person 1“ als Person und schreibt natürlich | Die KI weiß nicht, dass es eine Person ist, und verändert die langen Codes öfter (Reparatur-Quote 93,8 %) |
| Falsches Dokument erwischt | Der Kurzcode `K7Q2` gehört zum Dokument → Mascoro findet das richtige automatisch und meldet Fremdes | Die Signatur bindet ans Dokument |
| Erfundene Platzhalter der KI | „Person 7“ gibt es nicht → verständliche Meldung | Signatur passt nicht → Meldung |
| Sicherheit des Tresors | unverändert (Verschlüsselung prüft weiterhin jede Zeile) | unverändert |
| Aufwand | Format, Rückweg und Reparatur umbauen, viele Tests anpassen | keiner |

Was bei A wegfällt: Die kryptographische Signatur *im Text*. Sie schützt heute davor, dass jemand einen gültig aussehenden
Platzhalter erfindet. Bei A kann eine Fälschung höchstens auf einen Wert zeigen, der **im selben Dokument** schon vorkommt, und
nur für den Operator, der die Originale ohnehin sehen darf. Deshalb halte ich A für den besseren Tausch.
**Das weicht von der festen Architektur in CLAUDE.md ab, darum entscheidet JMX.**
