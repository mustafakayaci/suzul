# Prints what CHANGELOG.md says about one version, for the page of the release.
#   .\scripts\release-notes.ps1 -Version 1.2.0 [-Out notes.md]
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [string]$Out)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot
$text = [IO.File]::ReadAllText("$root\CHANGELOG.md").Replace("`r", '')
$m = [regex]::Match($text, '(?ms)^## ' + [regex]::Escape($Version) + '\s*\n(.*?)(?=^## |\z)')
if (-not $m.Success -or -not $m.Groups[1].Value.Trim()) { throw "CHANGELOG.md says nothing about $Version." }
$at = "https://raw.githubusercontent.com/mustafakayaci/suzul/v$Version/docs/images"
$picture = "<picture><source media=""(prefers-color-scheme: dark)"" srcset=""$at/setup-dark.png""><img src=""$at/setup.png"" width=""700"" alt=""The setup window""></picture>`n`n"
$notes = $picture + $m.Groups[1].Value.Trim() + "`n`n---`n`nDownload **Suzul-Setup-$Version.exe** and open it. The files are not signed: if Windows warns you, press **More info**, then **Run anyway**. ``SHA256SUMS`` has the checksums.`n"
if ($Out) { [IO.File]::WriteAllText([IO.Path]::GetFullPath((Join-Path (Get-Location).ProviderPath $Out)), $notes, (New-Object Text.UTF8Encoding $false)) } else { $notes }
