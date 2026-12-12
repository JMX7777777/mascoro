# Mascoro – Handbuch für Admins

Der Admin richtet Mascoro ein und hält es in Betrieb: Konten, Branchenpakete, Protokoll, Sicherung, Notfallschlüssel und Fristen.
Der Admin kann **keine** Antworten zurückholen – er besitzt den Schlüssel dafür gar nicht (Rollentrennung).

## Inhalt

1. [Rollen und Schlüssel](#rollen-und-schlüssel)
2. [Konten](#konten)
3. [Branchenpakete](#branchenpakete)
4. [Eigene Begriffe](#eigene-begriffe)
5. [Protokoll und KRITIS-Bericht](#protokoll-und-kritis-bericht)
6. [Sicherung](#sicherung)
7. [Sicherung einspielen](#sicherung-einspielen)
8. [Notfallschlüssel](#notfallschlüssel)
9. [Fristen und Löschen](#fristen-und-löschen)
10. [Betrieb – Checkliste](#betrieb--checkliste)

## Rollen und Schlüssel

Jedes Konto bekommt beim Anlegen nur die Schlüssel seiner Rolle, verpackt mit dem eigenen Passwort (Argon2id). Es gibt keinen
Generalschlüssel.

| Rolle | Schützen/Zurückholen | Konten | Pakete schalten | Eigene Begriffe | Protokoll | Sicherung | Verlauf |
|---|---|---|---|---|---|---|---|
| Admin | – | ✔ | ✔ | ✔ | alles | ✔ | ✔ |
| Bearbeiter | ✔ | eigenes Passwort | ansehen | ✔ | eigene Einträge | – | ✔ |
| Nur lesen | – | eigenes Passwort | – | – | – | – | ✔ |

## Konten

Navigation → **Konten**. Hier legst du Konten an, löschst sie und änderst dein eigenes Passwort.

![Konten](bilder/15-konten-hell.png)

- **Neuer Bearbeiter nur zu zweit:** Ein vorhandener Bearbeiter bestätigt mit Name und Passwort („Vier-Augen“). Nur er besitzt
  die Schlüssel, die der neue Bearbeiter braucht.
- Der letzte Admin und der letzte Bearbeiter lassen sich nicht löschen.
- Passwörter: mindestens 12 Zeichen, nirgends sonst benutzt.

## Branchenpakete

Einstellungen → **Branchenpakete**. Der Grundschutz (Namen, Adressen, Telefonnummern, E-Mail, Bankdaten …) gilt immer. Pakete ergänzen
Fachwissen:

| Paket | Schützt zusätzlich |
|---|---|
| Gas & Wasser | Stationen, Leitungsabschnitte, Druckwerte, Zählernummern, Flurstücke |
| Kanzlei | Aktenzeichen von Gerichten |
| Praxis | Versichertennummern der Krankenkassen |

![Branchenpakete](bilder/12-branchenpakete-hell.png)

**Paket aus Datei hinzufügen …** spielt ein eigenes Paket (JSON, höchstens 1 MB) ein. Gleiche Kennung ersetzt die ältere Fassung.
Beispiel (auch als Datei: [beispiel-paket.json](beispiel-paket.json)):

```json
{
  "id": "steuerbuero",
  "name": "Steuerbüro",
  "version": "1.0",
  "description": "Mandanten- und Steuernummern",
  "entries": [
    { "label": "Mandant", "kind": "pattern", "pattern": "\\bM-\\d{6}\\b", "hints": ["Mandant", "Mandantennr"] },
    { "label": "Steuernummer", "kind": "pattern", "pattern": "\\b\\d{2,3}/\\d{3}/\\d{5}\\b" },
    { "label": "Projekt", "kind": "words", "values": ["Sonnenhof", "Blaue Lagune"] }
  ],
  "neverRedact": ["AO", "UStG"]
}
```

| Feld | Bedeutung |
|---|---|
| `id` | Kleinbuchstaben, Ziffern, Bindestriche; nicht `gas-wasser`, `kanzlei`, `praxis` |
| `label` | Bezeichnung in der Markierung, ein oder zwei Wörter, höchstens 30 Zeichen |
| `kind` | `words` (feste Wörter, je ≥ 3 Zeichen) oder `pattern` (regulärer Ausdruck) |
| `hints` | optional: Muster zählt nur, wenn eines dieser Wörter höchstens 40 Zeichen davor steht |
| `neverRedact` | Kürzel, die mit Nummer nie geschützt werden (z. B. Normen „DIN 1988“) |

Muster laufen mit einer Technik, die auch bei bösartigen Mustern nicht hängen bleibt (linear, mit Zeitlimit). Nicht erlaubt sind
Rückverweise, Vor-/Rückschau und Muster, die leeren Text treffen; höchstens 500 Muster je Paket.

Die Paketwahl ist **signiert** gespeichert. Verändert jemand sie außerhalb von Mascoro, bricht das Schützen mit einem Hinweis ab –
dann eine Sicherung einspielen.

## Eigene Begriffe

Einstellungen → **Eigene Begriffe** – für Admin und Bearbeiter. Bedienung wie im [Benutzer-Handbuch](benutzer.md#eigene-begriffe).
Im Protokoll steht nur „Eigene Begriffe: +1 Muster“, nie der Begriff selbst.

## Protokoll und KRITIS-Bericht

Navigation → **Protokoll**. Wer hat wann was gemacht – ohne Inhalte, ohne Dateinamen. Die Einträge sind verkettet und signiert;
niemand kann sie unbemerkt ändern oder löschen.

![Protokoll](bilder/16-protokoll-hell.png)

- **Als CSV-Datei speichern** – enthält Benutzernamen, nur intern weitergeben.
- **KRITIS-Bericht erstellen und speichern** – Kennzahlen des Zeitraums als HTML (im Browser als PDF druckbar).
  Der Bericht enthält einen **Prüfanker**. Lege ihn mit dem Bericht ab und gib ihn beim nächsten Bericht ein: So fällt auf, wenn das
  Protokoll zwischendurch abgeschnitten oder eine alte Sicherung eingespielt wurde.

## Sicherung

Navigation → **Sicherung**. Eine Datei mit allem (Zuordnungen, Konten, Protokoll, Verlauf, Einstellungen) – weiter verschlüsselt.

![Sicherung](bilder/17-sicherung-hell.png)

- Am besten auf einen USB-Stick, der danach **offline** verwahrt wird.
- Die Quittung nennt Stand, Anzahl der Einträge und eine Prüfsumme (SHA-256) – mit der Sicherung ablegen.
- Die Sicherung enthält die Konten mit ihren damaligen Passwörtern. Lege Löschfristen für alte Sicherungen fest.

## Sicherung einspielen

Auf dem Anmelde- oder Einführungsbildschirm: **„Aus Sicherung wiederherstellen …“**. Nur **zu zweit**: ein Admin und ein Bearbeiter,
angemeldet mit ihren Passwörtern *aus der Sicherung*. Mascoro prüft die Sicherung vollständig, bevor es sie übernimmt; der alte Stand
bleibt als `vault.db.pre-restore-<Zeit>` liegen.

## Notfallschlüssel

Für den Fall, dass **kein Bearbeiter** mehr sein Passwort weiß – sonst wären die Zuordnungen verloren.

1. Sicherung → **Neuen Notfallschlüssel erstellen** – ein Bearbeiter bestätigt.
2. Der Schlüssel hat **zwei Teile für zwei verschiedene Personen**. Sie werden nur dieses eine Mal angezeigt: ausdrucken oder
   abschreiben und getrennt verwahren (z. B. zwei Tresore).
3. Im Notfall: **„Notfall: neues Bearbeiter-Konto mit beiden Teilen anlegen“** – Admin + beide Teile.

## Fristen und Löschen

| Was | Frist | Einstellbar |
|---|---|---|
| Verlauf (geschützte Texte) | Standard 90 Tage, 1–3650 | Sicherung → Aufbewahrungsfrist |
| Gelernte Begriffe | 365 Tage ohne Treffer | nein; einzeln löschbar (Bearbeiter) |
| Zuordnungen nach einer Sperre | sofort gelöscht | – |
| Protokoll | nie gelöscht | – |

Gelöschtes wird in der Datenbank überschrieben (`secure_delete`).

## Betrieb – Checkliste

- [ ] Mindestens zwei Bearbeiter-Konten (Ausfall, Urlaub)
- [ ] Notfallschlüssel erstellt, Teile getrennt verwahrt
- [ ] Sicherung regelmäßig (z. B. wöchentlich) auf Offline-Datenträger, Wiederherstellung einmal geübt
- [ ] Löschfristen für alte Sicherungen festgelegt
- [ ] KRITIS-Bericht regelmäßig, Prüfanker abgelegt
- [ ] Festplattenverschlüsselung des Geräts an (BitLocker, FileVault, LUKS)
- [ ] Mehrfaktor-Anmeldung am Gerät bzw. im Firmennetz (Mascoro selbst hat keine)
- [ ] Optional: ausgehende Verbindungen für Mascoro in der Firewall sperren. Mascoro braucht kein Netz; die Regel sichert
      zusätzlich die mitgelieferten Fremdbausteine ab (Windows: „Windows Defender Firewall mit erweiterter Sicherheit“ →
      Ausgehende Regeln → Programm `%LOCALAPPDATA%\Programs\Mascoro\Mascoro.UI.exe` → Verbindung blockieren)
- [ ] Zwischenablage-Verlauf und -Synchronisierung per Richtlinie aus (Windows: Win+V-Verlauf, Cloud-Zwischenablage).
      Mascoro bittet das System darum, fremde Verlaufs-Werkzeuge können das aber übergehen
- [ ] Datenschutz-Folgenabschätzung: Vorlage `docs/compliance/dsfa-vorlage.md`
- [ ] Prüf-Unterlagen: `docs/compliance/compliance-matrix.md` (DSGVO, NIS2, ISO 27001/27019, B3S)

**Wo liegen die Daten?** Im App-Datenordner des Benutzers: Windows `%LOCALAPPDATA%\Mascoro`, macOS
`~/Library/Application Support/Mascoro`, Linux `~/.local/share/Mascoro`. Deinstallieren lässt sie liegen (unter Windows nach Rückfrage).
