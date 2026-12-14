# Mascoro – Handbuch für Bearbeiter

Mascoro ersetzt Namen, Adressen, Telefonnummern, Bankdaten und andere persönliche Angaben durch Markierungen wie
`[Person 1 · K7Q2]`, **bevor** du einen Text mit einer KI wie ChatGPT oder Copilot teilst. Die Antwort der KI bekommst du danach
mit den echten Angaben zurück. Alles passiert auf deinem Computer – Mascoro schickt nichts ins Internet.

> Die Bilder zeigen den Stil „Hell“. In „Dunkel“ und „Warm“ sieht alles gleich aufgebaut aus.

![Ablauf in vier Schritten](bilder/ablauf.gif)

## Inhalt

1. [Erster Start](#1-erster-start)
2. [Anmelden](#2-anmelden)
3. [Schützen in drei Schritten](#3-schützen-in-drei-schritten)
4. [Zurückholen](#4-zurückholen)
5. [Verlauf](#5-verlauf)
6. [Einstellungen](#6-einstellungen)
7. [Was Mascoro kann – und was nicht](#7-was-mascoro-kann--und-was-nicht)
8. [Häufige Fragen](#8-häufige-fragen)

## 1. Erster Start

Beim allerersten Start führt dich Mascoro durch vier kurze Schritte:

| Schritt | Was passiert |
|---|---|
| Willkommen | Kurze Erklärung, was Mascoro macht. |
| Aussehen | Wähle „Hell“, „Dunkel“, „Warm“ oder „Automatisch“ (folgt deinem System). Die Wahl wirkt sofort. |
| Branche | Optional: Gas & Wasser, Kanzlei oder Praxis. Namen, Adressen, Telefonnummern und Bankdaten schützt Mascoro ohnehin immer. |
| Konten anlegen | Ein **Admin** und ein **Bearbeiter**, jeweils mit eigenem Passwort (mindestens 12 Zeichen). |

![Willkommen](bilder/01-willkommen-hell.png)
![Branche wählen](bilder/03-branche-hell.png)

Hast du Mascoro schon einmal benutzt und eine Sicherung? Dann wähle unten **„Schon einmal benutzt? Aus Sicherung wiederherstellen …“**
(siehe [Admin-Handbuch](admin.md#sicherung-einspielen)).

## 2. Anmelden

Jede Person meldet sich mit **eigenem** Namen und Passwort an. Was du darfst, hängt von deiner Rolle ab:

| Rolle | Darf |
|---|---|
| **Bearbeiter** | Dokumente schützen, Antworten zurückholen, Verlauf, eigene Begriffe |
| **Admin** | Konten, Protokoll, Sicherung, Branchenpakete – kann selbst **nicht** zurückholen |
| **Nur lesen** | Verlauf ansehen |

Nach 15 Minuten ohne Eingabe sperrt sich Mascoro von selbst. Nach mehreren falschen Passwörtern wartet Mascoro immer länger,
bevor es den nächsten Versuch erlaubt.

![Anmelden](bilder/04-anmelden-hell.png)

## 3. Schützen in drei Schritten

### Schritt 1 – Datei

Ziehe eine Datei in das Fenster, wähle sie mit **„Datei auswählen …“** oder füge Text mit **„Text einfügen“** ein.
Mascoro liest Word, Excel, PDF, Text, E-Mails (`.eml`) und Scans (Bilder, gescannte PDFs).

![Schützen](bilder/05-schuetzen-hell.png)

Unter **„Weitere Optionen“** wählst du die **Sicherheitsstufe**:

| Stufe | Wofür | Höchstens … Chance, die Person zu erraten |
|---|---|---|
| Normal | die meisten Dokumente | 10 % |
| Streng | vertrauliche Dokumente | 5 % |
| Höchste Sicherheit | besonders schützenswerte Unterlagen | 1 % |

In jeder Stufe sucht Mascoro **alles**; die Stufe entscheidet nur, wie streng die anschließende Prüfung ist.

### Schritt 2 – Prüfen

Mascoro markiert, was es gefunden hat, und prüft danach selbst, ob man die Person trotzdem noch erkennen könnte (etwa über
Ort + Beruf). Fahre mit der Maus über eine Markierung, um zu sehen, was dahinter steckt – das siehst nur du.

![Prüfen](bilder/06-pruefen-hell.png)

- **„Sicher zum Teilen“** – du kannst weiter.
- **„Hieran könnte man die Person noch erkennen“** – Mascoro zeigt Stellen mit **„auch schützen“**. Wähle sie aus und klicke
  **„Schützen und neu prüfen“**. Eine eigene Stelle markierst du mit dem Feld **„Wort oder Zahl aus dem Dokument“** und **„Hinzufügen“**.
  Gesperrt bleibt gesperrt – es gibt keinen Knopf „trotzdem teilen“.

Was du zusätzlich schützt, **merkt sich Mascoro** und erkennt es künftig von selbst – auch mit Endung („Müllers“). Du siehst es
unter Einstellungen → [Gelernte Begriffe](#gelernte-begriffe).

**Vergröbern:** Ort, Datum und Beruf verraten zusammen oft, wer gemeint ist – auch ohne Namen („der Elektriker aus Visselhövede,
Unfall am 14.03.2026“). Mascoro kann sie durch grobe Angaben ersetzen, die die KI trotzdem versteht:
„[Kleinstadt in Niedersachsen 1 · K7Q2]“, „[Tag im März 2026 1 · K7Q2]“, „[Handwerksberuf 1 · K7Q2]“. Beim Zurückholen
kommt das Original wieder.

- Stufe **Normal**: Mascoro zeigt die Karte **„Diese Angaben verraten zusammen viel – vergröbern?“**. Lass die Häkchen stehen
  und klicke **„Vergröbern“**.
- Stufen **Streng** und **Höchste Sicherheit**: Mascoro vergröbert von selbst; in der höchsten Stufe bleibt vom Datum nur das Jahr.
- **Firmen und Einrichtungen** werden zu ihrer Art: „Stadtwerke Celle“ → „[Energieversorger in Niedersachsen 1 · K7Q2]“,
  „Elektro Hansen GmbH“ → „[Handwerksbetrieb 1 · K7Q2]“. Das Bundesland bleibt nur, wenn es dort mindestens fünf dieser Art gibt
  („Flughafen Saarbrücken“ → „Flughafen in Deutschland“). Allgemeine Wörter allein („die Stadtwerke“, „bei der Bank“) und öffentliche
  Stellen wie TÜV oder Feuerwehr bleiben stehen.
- **Haustiere und seltene Hobbys**: Der Name eines Tiers wird ersetzt, die Tierart bleibt – „unser Kater Moritz“ →
  „unser Kater [Haustier 1 · K7Q2]“. Mascoro erkennt ihn, wenn „mein/unser …“ oder „heißt/namens“ dabeisteht. Seltene Hobbys werden
  zu ihrer Gruppe: „Falknerei“ → „[Tierhobby 1 · K7Q2]“, „Bogenschießen“ → „[Sporthobby 1 · K7Q2]“. Häufige Hobbys (Fußball, Lesen,
  Wandern) bleiben stehen – das machen so viele, dass sie niemanden verraten.
- Ein Ort wird nie so genau benannt, dass nur er übrig bleibt („Großstadt im Saarland“ wäre Saarbrücken – Mascoro schreibt dann
  „Großstadt in Deutschland“). Orte außerhalb Deutschlands heißen einfach „Ort“.

### Schritt 3 – Teilen

1. **„Geschützten Text kopieren“**
2. In ChatGPT, Copilot oder eine andere KI einfügen und deine Frage stellen.
3. Die Antwort der KI kopieren und **„Antwort zurückholen“**.

![Teilen](bilder/07-teilen-hell.png)

## 4. Zurückholen

Füge die Antwort der KI ein und klicke **„Echte Angaben einsetzen“**. Mascoro erkennt am Code (z. B. `K7Q2`) automatisch, zu welchem
Dokument die Antwort gehört.

![Zurückholen](bilder/08-zurueckholen-hell.png)

- Hat die KI eine Markierung leicht verändert (`[person 1 · k7q2]`, fehlende Klammer), repariert Mascoro sie und sagt es dir.
- Ist eine Markierung so verändert, dass sie nicht mehr eindeutig ist, bricht Mascoro ab, statt zu raten.
- Fehlt der Code ganz (`[Person 1]`), wähle das Dokument unter **„Zu welchem Dokument gehört die Antwort?“**.
- **„Ergebnis kopieren“**: Die Zwischenablage wird nach 60 Sekunden geleert und der Text erscheint nicht im Zwischenablage-Verlauf.

## 5. Verlauf

Alle Texte, die du geschützt hast – so, wie sie an die KI gegangen sind, **ohne** echte Angaben. Der Admin legt fest, wie lange sie
aufbewahrt werden (Standard 90 Tage).

![Verlauf](bilder/09-verlauf-hell.png)

## 6. Einstellungen

![Einstellungen](bilder/10-einstellungen-hell.png)

| Reiter | Inhalt |
|---|---|
| Aussehen | Stil wählen |
| Mein Konto | eigenes Passwort ändern |
| Mein Protokoll | was du wann gemacht hast (ohne Inhalte), als CSV speicherbar |
| Gelernte Begriffe | was Mascoro sich gemerkt hat |
| Branchenpakete | welche Pakete an sind (ändern kann nur der Admin) |
| Eigene Begriffe | Begriffe, die in deinem Betrieb immer geschützt werden |
| Über Mascoro | Version und Lizenzen |

### Gelernte Begriffe

Jeder Begriff mit Datum „gemerkt am“ und „zuletzt gesehen“. Mit **„Begriff löschen“** vergisst Mascoro ihn sofort. Was ein Jahr
lang in keinem Text mehr vorkommt, vergisst Mascoro von selbst.

![Gelernte Begriffe](bilder/11-gelernte-begriffe-hell.png)

### Eigene Begriffe

Für Dinge, die Mascoro nicht kennen kann – Projektnamen, Auftragsnummern, interne Kürzel:

1. **Bezeichnung** eingeben, z. B. „Projekt“ oder „Auftrag“. So heißt die Markierung später: `[Auftrag 1 · K7Q2]`.
2. Art wählen:
   - **Wörter** – mit Komma getrennt, z. B. „Sonnenhof, Blaue Lagune“.
   - **Nummer** – „beginnt mit `AU-` dann `5` Ziffern“.
   - **Freier Ausdruck** – für Fachleute (regulärer Ausdruck; ohne Rückverweise und Vor-/Rückschau).
3. In **„Ausprobieren“** einen Beispieltext eingeben – Mascoro zeigt sofort die Treffer.
4. **„Hinzufügen“**.

![Eigene Begriffe](bilder/13-eigene-begriffe-hell.png)

## 7. Was Mascoro kann – und was nicht

- Mascoro findet sehr viel, aber **nicht garantiert alles**. Schau dir im Schritt „Prüfen“ die Markierungen an, bevor du teilst.
- Die Prüfung schätzt, wie leicht jemand die Person erraten könnte – eine Schätzung, kein Beweis.
- Bilder in Dokumenten (z. B. Unterschriften, Fotos) werden nicht geschützt – nur Text.
- Ausgabe ist immer **Text**, nicht das Originalformat.
- Wer Mascoro benutzt, bleibt für die Weitergabe verantwortlich (DSGVO). Mascoro hilft dabei, ersetzt aber keine Datenschutzberatung.
- **Pseudonymisiert, nicht anonym:** Mascoro ersetzt Angaben durch Markierungen, die sich auf deinem Computer zurückholen lassen.
  Nach der DSGVO ist das eine *Pseudonymisierung* – die geschützte Fassung gilt weiter als personenbezogen, solange die Zuordnung
  besteht. Manches bleibt außerdem absichtlich stehen (z. B. Normen und Fachbegriffe). Wer geschützte Dokumente als **Testdaten**
  für Software verwenden möchte, klärt das vorher mit der oder dem Datenschutzbeauftragten – meist sind erfundene Testdaten der bessere Weg.
- **Was die KI trotzdem über dich weiß:** Mascoro schützt den *Inhalt*. Der Anbieter der KI sieht aber auch deine **Verbindung**:
  die IP-Adresse (ungefähre Region – im Firmennetz oft sogar deine Firma), dein **Konto** (Name, E-Mail) und den **Zeitpunkt**.
  Vergröbern schützt deshalb vor allem, wenn der Text weitergegeben, zum Trainieren verwendet oder gestohlen wird. Nutze das KI-Angebot,
  das dein Arbeitgeber freigegeben hat (mit Vertrag zur Auftragsverarbeitung), und schalte das Training mit deinen Daten ab.
  Ein VPN verbirgt nur die IP-Adresse, nicht dein Konto.
- **Kleinigkeiten verraten zusammen viel:** Forschung von 2026 zeigt, dass KI-Programme Menschen oft an einer Kombination von
  Kleinigkeiten wiedererkennen – Wohnort, Beruf, Zeitpunkt, Hobby, Haustier, ein besonderes Erlebnis. Ort, Datum und Beruf vergröbert
  Mascoro, ebenso Firmen und Einrichtungen, Haustiernamen und seltene Hobbys; **besondere Erlebnisse erkennt es nicht** (nur deren Ort
  und Datum). Lies den Text vor dem Teilen darauf durch und schütze solche
  Stellen selbst („Wort oder Zahl aus dem Dokument“) oder lass sie weg, wenn die KI sie nicht braucht.

## 8. Häufige Fragen

**Sieht die KI meine echten Daten?** Nein. Die KI sieht nur Markierungen wie `[Person 1 · K7Q2]`. Die Zuordnung zu den echten
Angaben liegt verschlüsselt auf deinem Computer.

**Braucht Mascoro Internet?** Nein. Auch die Namenserkennung (ein kleines KI-Modell) läuft auf deinem Computer.

**Ich habe mein Passwort vergessen.** Der Admin kann dir ein neues Konto anlegen. Weiß *kein* Bearbeiter mehr sein Passwort, hilft der
Notfallschlüssel (siehe [Admin-Handbuch](admin.md#notfallschlüssel)).

**Warum darf der Admin nicht zurückholen?** Absicht: Wer Konten verwaltet, soll die echten Angaben nicht sehen können. Der Admin
besitzt den Schlüssel dafür gar nicht.
