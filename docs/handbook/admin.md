# Mascoro – guide for admins

The admin sets Mascoro up and keeps it running: accounts, industry packages, activity log, backup, emergency key and
retention periods. The admin can **not** get answers back – they do not even have the key for it (separation of roles).

## Contents

1. [Roles and keys](#roles-and-keys)
2. [Accounts](#accounts)
3. [Industry packages](#industry-packages)
4. [Own terms](#own-terms)
5. [Activity log and KRITIS report](#activity-log-and-kritis-report)
6. [Backup](#backup)
7. [Restoring a backup](#restoring-a-backup)
8. [Emergency key](#emergency-key)
9. [Retention and deletion](#retention-and-deletion)
10. [Operation – checklist](#operation--checklist)

## Roles and keys

When an account is created it only gets the keys of its role, wrapped with its own password (Argon2id). There is no
master key.

| Role | Protect/get back | Accounts | Switch packages | Own terms | Activity log | Backup | History |
|---|---|---|---|---|---|---|---|
| Admin | – | ✔ | ✔ | ✔ | everything | ✔ | ✔ |
| Editor | ✔ | own password | view | ✔ | own entries | – | ✔ |
| Read only | – | own password | – | – | – | – | ✔ |

## Accounts

Navigation → **Accounts**. Here you create and delete accounts and change your own password.

![Accounts](images/15-accounts-light.png)

- **A new editor only with two people:** an existing editor confirms with name and password (“four eyes”). Only they hold
  the keys the new editor needs.
- The last admin and the last editor cannot be deleted.
- Passwords: at least 12 characters, not used anywhere else.

## Industry packages

Settings → **Industry packages**. The basic protection (names, addresses, phone numbers, e-mail, bank details …) always
applies. Packages add expert knowledge:

| Package | Also protects |
|---|---|
| Gas & water | stations, pipe sections, pressure values, meter numbers, land parcels |
| Law firm | court file numbers (German format) |
| Medical practice | health-insurance numbers (German format) |

![Industry packages](images/12-industry-packages-light.png)

**Add package from file …** adds your own package (JSON, at most 1 MB). The same id replaces the older version.
Example (also as a file: [example-package.json](example-package.json)):

```json
{
  "id": "tax-office",
  "name": "Tax office",
  "version": "1.0",
  "description": "Client and tax numbers",
  "entries": [
    { "label": "Client", "kind": "pattern", "pattern": "\\bM-\\d{6}\\b", "hints": ["Client", "Client no"] },
    { "label": "Tax number", "kind": "pattern", "pattern": "\\b\\d{2,3}/\\d{3}/\\d{5}\\b" },
    { "label": "Project", "kind": "words", "values": ["Sunnyside", "Blue Lagoon"] }
  ],
  "neverRedact": ["ISO", "DIN"]
}
```

| Field | Meaning |
|---|---|
| `id` | lower-case letters, digits, hyphens; not `gas-wasser`, `kanzlei`, `praxis` |
| `label` | name in the marker, one or two words, at most 30 characters |
| `kind` | `words` (fixed words, each ≥ 3 characters) or `pattern` (regular expression) |
| `hints` | optional: a pattern only counts if one of these words is at most 40 characters before it |
| `neverRedact` | abbreviations that are never protected together with a number (e.g. standards “DIN 1988”) |

Labels of your own packages appear exactly as written, in either screen language.

Patterns run with a technique that does not get stuck even on malicious patterns (linear, with a time limit). Not
allowed are back-references, look-ahead/look-behind and patterns that match empty text; at most 500 patterns per package.

The package choice is stored **signed**. If someone changes it outside Mascoro, protecting stops with a notice –
then restore a backup.

## Own terms

Settings → **Own terms** – for admin and editor. Used as described in the [user guide](user.md#own-terms).
The activity log only says “Own terms: +1 pattern”, never the term itself.

## Activity log and KRITIS report

Navigation → **Activity log**. Who did what and when – without content, without file names. The entries are chained
and signed; nobody can change or delete them unnoticed.

![Activity log](images/16-activity-log-light.png)

- **Save as CSV file** – contains user names, share it internally only.
- **Create and save KRITIS report** – key figures for the period as HTML (printable to PDF in the browser).
  The report contains a **check anchor**. Keep it with the report and enter it for the next report: that way you notice
  if the activity log was cut off in between or an old backup was restored.
  (KRITIS is the German term for critical infrastructure; the report itself is in German.)

## Backup

Navigation → **Backup**. One file with everything (links, accounts, activity log, history, settings) – still encrypted.

![Backup](images/17-backup-light.png)

- Ideally onto a USB stick that is then kept **offline**.
- The receipt names the date, the number of entries and a checksum (SHA-256) – keep it with the backup.
- The backup contains the accounts with their passwords at that time. Set deletion periods for old backups.

## Restoring a backup

On the sign-in or welcome screen: **“Restore from backup …”**. Only **with two people**: an admin and an editor,
signed in with their passwords *from the backup*. Mascoro checks the backup completely before taking it over; the old
state stays as `vault.db.pre-restore-<time>`.

## Emergency key

For the case that **no editor** remembers their password – otherwise the links would be lost.

1. Backup → **Create a new emergency key** – an editor confirms.
2. The key has **two parts for two different people**. They are shown only this once: print them or write them down
   and keep them apart (e.g. two safes).
3. In an emergency: **“Emergency: create a new editor account with both parts”** – admin + both parts.

## Retention and deletion

| What | Period | Adjustable |
|---|---|---|
| History (protected texts) | 90 days by default, 1–3650 | Backup → How long the history is kept |
| Learned terms | 365 days without a match | no; can be deleted one by one (editor) |
| Links after a block | deleted at once | – |
| Activity log | never deleted | – |

Deleted data is overwritten in the database (`secure_delete`).

## Operation – checklist

- [ ] At least two editor accounts (absence, holidays)
- [ ] Emergency key created, parts kept apart
- [ ] Regular backup (e.g. weekly) onto an offline medium, restoring practised once
- [ ] Deletion periods for old backups set
- [ ] KRITIS report regularly, check anchor kept
- [ ] Disk encryption of the device on (BitLocker, FileVault, LUKS)
- [ ] Multi-factor sign-in on the device or company network (Mascoro itself has none)
- [ ] Optional: block outgoing connections for Mascoro in the firewall. Mascoro needs no network; the rule additionally
      secures the bundled third-party components (Windows: “Windows Defender Firewall with Advanced Security” →
      Outbound Rules → program `%LOCALAPPDATA%\Programs\Mascoro\Mascoro.UI.exe` → Block the connection)
- [ ] Clipboard history and sync switched off by policy (Windows: Win+V history, cloud clipboard).
      Mascoro asks the system to skip it, but third-party history tools can ignore that
- [ ] Data-protection impact assessment: template `docs/compliance/dsfa-vorlage.md` (German)
- [ ] Audit documents: `docs/compliance/compliance-matrix.md` (GDPR, NIS2, ISO 27001/27019, B3S; German)

**Where is the data?** In the user's app data folder: Windows `%LOCALAPPDATA%\Mascoro`, macOS
`~/Library/Application Support/Mascoro`, Linux `~/.local/share/Mascoro`. Uninstalling leaves it in place (on Windows after asking).
