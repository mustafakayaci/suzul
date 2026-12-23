# The setup

`Suzul-Setup-<version>.exe` is one file. It brings everything with it, does not use the internet and needs no administrator rights.

<picture><source media="(prefers-color-scheme: dark)" srcset="images/setup-dark.png"><img src="images/setup.png" alt="The setup window: four languages to choose from, one button Install, and behind it the same window while it works"></picture>

## What it does

- **Install.** Süzül goes to `%LOCALAPPDATA%\Programs\Suzul` and gets an entry in the Start menu and in the list of installed apps. Another folder, a desktop icon and starting with Windows are under **Options**; both switches are off until you turn them on.
- **Update.** Open the setup of a newer version. An open Süzül is asked to close, and your settings and everything it learned stay. Files that have not changed are not written again.
- **Repair.** Open the setup of the version you have. Missing and damaged files are written again.
- **Move.** Open the setup and choose another folder. The files in the old one go.
- **Remove.** Windows Settings → Apps → Süzül → Uninstall. Your settings stay unless you choose to delete them too. Files that do not belong to Süzül are never deleted.

Every file is checked with SHA-256 while it is unpacked. The new files only take their places when all of them are there. If something fails before the end, the setup puts back what was there and tells you why.

## When Windows warns

The setup is not signed, because a certificate costs money every year. Windows will probably say “Windows protected your PC” the first time. That means that Windows does not know the file yet, not that something was found in it.

1. Download it only from the Releases page of this repository.
2. Compare it with `SHA256SUMS` on the same page. In PowerShell, in the folder of the download:

   ```powershell
   Get-FileHash .\Suzul-Setup-*.exe
   ```

3. When the two numbers are the same and you trust the source, press **More info**, then **Run anyway**.

If they differ, or if Windows says that this app cannot run on your PC, the download is not complete: delete the file and download it again. If you would rather not run it, you can [build Süzül yourself](../CONTRIBUTING.md).

## Without a window

For package managers, and for people with many PCs.

| Switch | What it does |
|---|---|
| `/S` | No window and no questions |
| `/D=C:\folder` | Exactly this folder; also with spaces and without quotes, then as the last switch |
| `/LANG=en` | The language: `en`, `tr`, `de` or `zh`. Without it a language that was chosen before stays |
| `/DESKTOP`, `/STARTUP` | With a desktop icon; start with Windows |
| `/DOWNGRADE` | Also replace a newer version |
| `/uninstall` | Remove. With `/S` your settings always stay |

`uninstall.exe` in the folder of Süzül removes it as well, `uninstall.exe /S` without a window.

| Exit code | Meaning |
|---|---|
| 0 | Done |
| 1 | It failed. `Suzul-Setup-*.log` in your temporary folder says why |
| 2 | A switch it does not know, or it was cancelled, or another setup is open |
| 3 | A newer version is already there |

## Build it

`scripts\package.ps1 -Version 1.2.0` makes the setup, the zip and `SHA256SUMS` in `release\`. `scripts\setup.ps1 -From <folder>` makes only the setup, from a folder with the files to install. The code is in `src/Setup`; `tests/SetupTests.cs` runs all of it in a folder and a registry key of its own.
