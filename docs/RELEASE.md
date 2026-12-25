# How to publish Süzül

For the owner of the repository. The first time takes about half an hour, a later version a few minutes. Nothing here happens by itself: each step is yours.

- [Before the first time](#before-the-first-time)
- [1. Make the repository](#1-make-the-repository)
- [2. Put in your address](#2-put-in-your-address)
- [3. Look once more](#3-look-once-more)
- [4. First upload](#4-first-upload)
- [5. Dress the page](#5-dress-the-page)
- [6. The first release](#6-the-first-release)
- [A later version](#a-later-version)

## Before the first time

**Keep your mail address private.** Every commit carries a name and a mail address that everybody can read, for good.

1. On GitHub open **Settings → Emails**. Switch on **Keep my email addresses private** and **Block command line pushes that expose my email**.
2. The same page shows your address for commits. It looks like `12345678+name@users.noreply.github.com`. You need it in step 4.

**Do not upload the folder by dragging it into the browser.** The website does not read `.gitignore`. The drafts, tests and builds that lie beside the source would all go along, among them things that are only yours. Use the commands below.

You need [Git for Windows](https://git-scm.com/download/win).

## 1. Make the repository

Open [github.com/new](https://github.com/new).

| Field | What to enter |
|---|---|
| Repository name | `suzul` |
| Description | `Say it, and it glides. A free voice and text assistant for the Windows desktop, with your own Claude, ChatGPT, API key or local model.` |
| Visibility | Public |
| README, .gitignore, license | none of them, they are here already |

## 2. Put in your address

In PowerShell, in the folder of the source, with the name of your GitHub account:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\set-repo.ps1 -User your-name
```

It changes the address in all links, badges, forms, in the plugin and in the page **About** of Süzül, and says that no placeholder is left.

## 3. Look once more

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\check-docs.ps1 -Published -Private 'Your Name','your@mail'
.\build.ps1 -Tests
```

The first line is only for this window. The second looks at links, pictures and versions, and whether your name, your mail address, your Windows user name or the name of this PC stands in any file. The third builds everything and runs the tests.

## 4. First upload

Replace the name and the address in the first lines by your own. The address is the one from GitHub that ends in `users.noreply.github.com`.

```powershell
git init -b main
git config user.name "your-name"
git config user.email "12345678+your-name@users.noreply.github.com"
git add .
git status --short
```

Read the list. `dist`, `build`, `release`, `voice`, `hiz-denemesi` and `docs/taslak` must **not** be in it. Then:

```powershell
git commit -m "Süzül 1.2.0"
git remote add origin https://github.com/mustafakayaci/suzul.git
git push -u origin main
```

A window of Git asks you to sign in to GitHub. Afterwards open the tab **Actions**: the first run takes a few minutes and should become green. If it does not, look there first; nothing is released yet.

## 5. Dress the page

- **About** (the gear beside it, on the right of the first page). Description: the sentence from step 1. Topics:
  `windows` `voice-assistant` `desktop-assistant` `automation` `claude` `chatgpt` `whisper` `speech-recognition` `accessibility` `wpf` `csharp` `turkish` `german` `chinese`
- **Settings → General → Social preview → Edit → Upload an image:** [docs/images/social-preview.png](images/social-preview.png). This picture appears when somebody shares the link.
- **Settings → Security**: switch on **Private vulnerability reporting**. [SECURITY.md](../SECURITY.md) sends people there.
- **Settings → Actions → General → Workflow permissions**: **Read repository contents** is enough. The one job that needs more asks for it itself.
- **Settings → General → Features**: Wikis and Projects can go. Discussions are good if you like to talk.

## 6. The first release

```powershell
git tag v1.2.0
git push origin v1.2.0
```

**Actions** now builds everything once more, fetches the speech engine and makes a **draft** with `Suzul-Setup-1.2.0.exe`, `Suzul-1.2.0.zip` and `SHA256SUMS`. The text comes from [CHANGELOG.md](../CHANGELOG.md).

1. Open **Releases**. Only you see the draft.
2. Download the setup from there and try it, best on another PC. Windows will warn, because the file is not signed: **More info → Run anyway**.
3. Press **Edit**, then **Publish release**. From this moment the yellow button of the README works.
4. Open the README once in the light and once in the dark theme, and once on a phone.

Sign the files later if many people use them. A certificate costs money every year, and with it the warning goes away after some time.

## A later version

1. Write what is new at the top of [CHANGELOG.md](../CHANGELOG.md), as `## 1.3.0`.
2. Put the number into `src/UI/Program.cs`, `src/Cli/Program.cs`, `assets/app.manifest`, `plugin/.claude-plugin/plugin.json` and `.claude-plugin/marketplace.json`.
3. `.\scripts\check-docs.ps1 -Published -Version 1.3.0` finds what you forgot.
4. If the look has changed: `.\scripts\make-pictures.ps1`.
5. Commit, push, wait for green, then `git tag v1.3.0` and `git push origin v1.3.0`. Look at the draft, publish it.

## The Mac version

The same tag also makes `Suzul-1.3.0-mac-apple-silicon.dmg` and `Suzul-1.3.0-mac-intel.dmg` on a Mac of GitHub. The number for them stands in `src/Mac/Suzul.Mac.csproj`.

**Once, before the first one:** macOS remembers permissions together with the signature of a program. Without a signature that stays the same, every update would lose them.

1. In Git Bash: `bash scripts/mac-make-cert.sh ~/suzul-imza`. It makes a certificate in a folder outside of the repository. Keep this folder and show it to nobody.
2. On GitHub under **Settings → Secrets and variables → Actions → New repository secret**: `MAC_CERT_P12` with the text from `MAC_CERT_P12.txt`, then `MAC_CERT_PASSWORD` with the one from `MAC_CERT_PASSWORD.txt`.

This is no registration with Apple, so people still have to press **Open Anyway** once. An Apple developer account costs $99 a year; with it the warning would go.

To make the files on your own PC instead: `.\scripts\package.ps1 -Version 1.3.0`. They stand in `release\` afterwards.
