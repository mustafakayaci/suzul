# Makes the files for a release: release\Suzul-Setup-<version>.exe, release\Suzul-<version>.zip and the SHA-256 of both.
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot
$bin = "$root\build\bin"                                        # not dist: Süzül may be running from there
& "$root\build.ps1" -Out $bin -Tests -Again
if (-not (Test-Path "$root\voice\ggml-base-q5_1.bin")) { throw 'Run scripts\get-voice.ps1 first: a release includes speech recognition.' }
$stage = Join-Path $root "build\Suzul-$Version"; if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force "$stage\voice", "$root\release" | Out-Null
Copy-Item "$bin\Suzul.exe", "$bin\suzul-cli.exe", "$root\LICENSE", "$root\THIRD-PARTY.md", "$root\README*.md" $stage
Copy-Item "$root\voice\*" "$stage\voice"; Copy-Item "$root\plugin" $stage -Recurse; Copy-Item "$root\scripts\install.ps1" $stage
$zip = "$root\release\Suzul-$Version.zip"; if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive "$stage\*" $zip; $h = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
# The setup gets only what belongs into the program folder; it adds uninstall.exe itself.
$inside = Join-Path $root "build\Setup-$Version"; if (Test-Path $inside) { Remove-Item $inside -Recurse -Force }
New-Item -ItemType Directory -Force "$inside\voice" | Out-Null; Copy-Item "$stage\Suzul.exe", "$stage\suzul-cli.exe", "$stage\LICENSE", "$stage\THIRD-PARTY.md" $inside; Copy-Item "$stage\voice\*" "$inside\voice"
$setup = "$root\release\Suzul-Setup-$Version.exe"; if (Test-Path $setup) { Remove-Item $setup }; & "$PSScriptRoot\setup.ps1" -From $inside -Out "$root\release"
if (-not (Test-Path $setup)) { throw "Suzul.exe has another version than $Version. It stands in src\UI\Program.cs." }
"$((Get-FileHash $setup -Algorithm SHA256).Hash.ToLower())  $(Split-Path $setup -Leaf)", "$h  $(Split-Path $zip -Leaf)" | ForEach-Object { "$_`n" } | Set-Content "$root\release\SHA256SUMS" -Encoding ascii -NoNewline      # plain line ends: sha256sum reads it too
"$zip  $([math]::Round((Get-Item $zip).Length/1MB)) MB  $h"
