# Mascoro – guide for editors

Mascoro replaces names, addresses, phone numbers, bank details and other personal details with markers like
`[Person 1 · K7Q2]` **before** you share a text with an AI such as ChatGPT or Copilot. You then get the AI's answer back
with the real details. Everything happens on your computer – Mascoro sends nothing to the internet.

> The pictures show the “Light” style. “Dark” and “Warm” are laid out the same way.
> Mascoro speaks English and German: choose the language on the welcome page or under Settings → Appearance.

![Protect, check, share, get back](images/demo.gif)

## Contents

1. [First start](#1-first-start)
2. [Signing in](#2-signing-in)
3. [Protecting in three steps](#3-protecting-in-three-steps)
4. [Getting the answer back](#4-getting-the-answer-back)
5. [History](#5-history)
6. [Settings](#6-settings)
7. [What Mascoro can and cannot do](#7-what-mascoro-can-and-cannot-do)
8. [Frequently asked questions](#8-frequently-asked-questions)

## 1. First start

On the very first start Mascoro guides you through four short steps:

| Step | What happens |
|---|---|
| Welcome | A short explanation of what Mascoro does, and the language. |
| Appearance | Choose “Light”, “Dark”, “Warm” or “Automatic” (follows your system). The choice takes effect at once. |
| Industry | Optional: Gas & water, Law firm or Medical practice. Mascoro always protects names, addresses, phone numbers and bank details anyway. |
| Create accounts | An **admin** and an **editor**, each with their own password (at least 12 characters). |

![Welcome](images/01-welcome-light.png)
![Choose an industry](images/03-industry-light.png)

Have you used Mascoro before and have a backup? Then choose **“Used it before? Restore from backup …”** at the bottom
(see the [admin guide](admin.md#restoring-a-backup)).

## 2. Signing in

Everyone signs in with **their own** name and password. What you may do depends on your role:

| Role | May |
|---|---|
| **Editor** | protect documents, get answers back, history, own terms |
| **Admin** | accounts, activity log, backup, industry packages – can **not** get answers back |
| **Read only** | view the history |

After 15 minutes without input Mascoro locks itself. After several wrong passwords Mascoro waits longer and longer
before it allows the next attempt.

![Sign in](images/04-sign-in-light.png)

## 3. Protecting in three steps

### Step 1 – File

Drag a file into the window, pick it with **“Choose file …”** or insert text with **“Paste text”**.
Mascoro reads Word, Excel, PDF, text, e-mails (`.eml`) and scans (images, scanned PDFs).

![Protect](images/05-protect-light.png)

Under **“More options”** you choose the **security level**:

| Level | For | At most … chance of guessing the person |
|---|---|---|
| Normal | most documents | 10 % |
| Strict | confidential documents | 5 % |
| Highest security | particularly sensitive records | 1 % |

At every level Mascoro looks for **everything**; the level only decides how strict the check afterwards is.

### Step 2 – Check

Mascoro marks what it found and then checks by itself whether the person could still be recognised (for example
through town + job). Move the mouse over a marker to see what is behind it – only you can see that.

![Check](images/06-check-light.png)

- **“Safe to share”** – you can go on.
- **“This could still give the person away”** – Mascoro shows places with **“also protect”**. Select them and click
  **“Protect and check again”**. You mark a place yourself with the field **“Word or number from the document”** and **“Add”**.
  Blocked stays blocked – there is no “share anyway” button.

**Mascoro remembers** what you protect in addition and recognises it by itself in future – also with endings (“Miller's”).
You find it under Settings → [Learned terms](#learned-terms).

**Making details less precise:** Together, place, date and job often reveal who is meant – even without a name (“the electrician
from Visselhövede, accident on 14 March 2026”). Mascoro can replace them with rough details the AI still understands:
“[Small town in Lower Saxony 1 · K7Q2]”, “[Day in March 2026 1 · K7Q2]”, “[Skilled trade 1 · K7Q2]”. When you get the text
back, the original returns.

- Level **Normal**: Mascoro shows the card **“Together, these details reveal a lot – make them less precise?”**. Leave the ticks
  and click **“Make less precise”**.
- Levels **Strict** and **Highest security**: Mascoro does it by itself; at the highest level only the year of a date is kept.
- **Companies and organisations** become their kind: “Stadtwerke Celle” → “[Energy supplier in Lower Saxony 1 · K7Q2]”,
  “Hansen Electrical Ltd” → “[Trade business 1 · K7Q2]”. The federal state is kept only if there are at least five of that kind there
  (“Saarbrücken Airport” → “Airport in Germany”). General words on their own (“the utilities”, “at the bank”) and public bodies such
  as the fire brigade stay.
- **Pets and rare hobbies**: a pet's name is replaced, the kind of animal stays – “our cat Moritz” → “our cat [Pet 1 · K7Q2]”.
  Mascoro recognises it when “my/our …” or “called/named” is there. Rare hobbies become their group: “falconry” →
  “[Animal hobby 1 · K7Q2]”, “archery” → “[Sports hobby 1 · K7Q2]”. Common hobbies (football, reading, hiking) stay – so many people do
  them that they reveal no one.
- A place is never named so precisely that only one is left (“city in Saarland” would be Saarbrücken – Mascoro then writes
  “city in Germany”). Places outside Germany are simply called “place”.

On the English screen the markers are English too (`[Email 1 · K7Q2]`); on the German screen they are German
(`[E-Mail 1 · K7Q2]`). Mascoro understands both when you get an answer back.

### Step 3 – Share

1. **“Copy protected text”**
2. Paste it into ChatGPT, Copilot or another AI and ask your question.
3. Copy the AI's answer and click **“Get the answer back”**.

![Share](images/07-share-light.png)

## 4. Getting the answer back

Paste the AI's answer and click **“Put real details back”**. Mascoro uses the code (e.g. `K7Q2`) to find out by itself
which document the answer belongs to.

![Get back](images/08-get-back-light.png)

- If the AI changed a marker slightly (`[person 1 · k7q2]`, a missing bracket), Mascoro repairs it and tells you.
- If a marker is changed so much that it is no longer unambiguous, Mascoro stops instead of guessing.
- If the code is missing altogether (`[Person 1]`), choose the document under **“Which document does the answer belong to?”**.
- **“Copy result”**: the clipboard is cleared after 60 seconds and the text does not appear in the clipboard history.

## 5. History

All texts you have protected – as they went to the AI, **without** the real details. The admin decides how long they
are kept (90 days by default).

![History](images/09-history-light.png)

## 6. Settings

![Settings](images/10-settings-light.png)

| Tab | Content |
|---|---|
| Appearance | choose style and language |
| My account | change your own password |
| My activity | what you did and when (without content), can be saved as CSV |
| Learned terms | what Mascoro has remembered |
| Industry packages | which packages are on (only the admin can change them) |
| Own terms | terms that are always protected in your organisation |
| About Mascoro | version and licences |

### Learned terms

Every term with the dates “remembered on” and “last seen”. With **“Delete term”** Mascoro forgets it at once.
Whatever has not appeared in any text for a year, Mascoro forgets by itself.

![Learned terms](images/11-learned-terms-light.png)

### Own terms

For things Mascoro cannot know – project names, order numbers, internal abbreviations:

1. Enter a **label**, e.g. “Project” or “Order”. That is what the marker will be called: `[Order 1 · K7Q2]`.
2. Choose the kind:
   - **Words** – separated by commas, e.g. “Sunnyside, Blue Lagoon”.
   - **Number** – “starts with `AU-` then `5` digits”.
   - **Free expression** – for experts (regular expression; without back-references and look-ahead/look-behind).
3. Enter a sample text in **“Try it”** – Mascoro shows the matches straight away.
4. **“Add”**.

![Own terms](images/13-own-terms-light.png)

## 7. What Mascoro can and cannot do

- Mascoro finds a lot, but **not guaranteed everything**. Look at the markers in the “Check” step before you share.
- The check estimates how easily someone could guess the person – an estimate, not a proof.
- Pictures in documents (e.g. signatures, photos) are not protected – only text.
- The output is always **text**, not the original format.
- Recognition works for **German and English** documents (UK, US, Ireland): names, addresses and postcodes, phone numbers,
  National Insurance and Social Security numbers, dates of birth, account and reference numbers. Scans are read with German
  language data, which also reads English letters.
- Whoever uses Mascoro remains responsible for sharing (GDPR). Mascoro helps, but does not replace data-protection advice.
- **Pseudonymised, not anonymous:** Mascoro replaces details with markers that can be turned back on your computer. Under the
  GDPR this is *pseudonymisation* – the protected version still counts as personal data as long as the link exists. Some things are
  also left in on purpose (e.g. standards and technical terms). If you want to use protected documents as **test data** for
  software, check with your data protection officer first – made-up test data is usually the better choice.
- **What the AI still knows about you:** Mascoro protects the *content*. But the AI provider also sees your **connection**: the IP
  address (rough region – on a company network often your company itself), your **account** (name, email) and the **time**. So making
  details less precise mainly protects you when the text is passed on, used for training or stolen. Use the AI service your employer
  has approved (with a data processing agreement) and switch off training with your data. A VPN hides only the IP address, not your account.
- **Small details add up:** research from 2026 shows that AI programs often recognise people from a combination of small details –
  where they live, their job, a point in time, a hobby, a pet, a special event. Mascoro makes place, date, job, organisations, pet names and rare hobbies
  less precise; **it does not recognise special events** (only their place and date). Read the text before sharing and protect such parts yourself (“Word or number
  from the document”) or leave them out if the AI does not need them.

## 8. Frequently asked questions

**Does the AI see my real data?** No. The AI only sees markers like `[Person 1 · K7Q2]`. The link to the real
details is stored encrypted on your computer.

**Does Mascoro need the internet?** No. The name recognition (a small AI model) also runs on your computer.

**I have forgotten my password.** The admin can create a new account for you. If *no* editor remembers their password,
the emergency key helps (see the [admin guide](admin.md#emergency-key)).

**Why may the admin not get answers back?** On purpose: whoever manages accounts should not be able to see the real
details. The admin does not even have the key for it.
