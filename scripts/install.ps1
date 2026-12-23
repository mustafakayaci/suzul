# Copies Süzül to your own programs folder and adds a Start menu shortcut. No administrator rights, no registry changes.
#   .\install.ps1              install or update      .\install.ps1 -Remove    remove (keeps your settings)
param([switch]$Remove)
$ErrorActionPreference = 'Stop'
$to = Join-Path $env:LOCALAPPDATA 'Programs\Suzul'; $link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Süzül.lnk'
$from = if (Test-Path "$PSScriptRoot\Suzul.exe") { $PSScriptRoot } else { Join-Path (Split-Path $PSScriptRoot) 'dist' }
Get-Process Suzul -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$to\*" } | ForEach-Object { Stop-Process -Id $_.Id -Confirm:$false; $_.WaitForExit(5000) | Out-Null }
if ($Remove) {
  Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Suzul -ErrorAction SilentlyContinue
  Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Suzul' -Recurse -ErrorAction SilentlyContinue      # when the setup was used before
  $icon = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Süzül.lnk'; if (Test-Path $icon) { Remove-Item $icon }; if (Test-Path $link) { Remove-Item $link }
  # Only the files of Süzül. What somebody else put into this folder stays.
  $ours = 'Suzul.exe', 'suzul-cli.exe', 'uninstall.exe', 'installed.txt', 'LICENSE', 'THIRD-PARTY.md', 'voice\ggml-base-q5_1.bin', 'voice\whisper-LICENSE.txt', 'voice\whisper-server.exe', 'voice\whisper-server-compat.exe'
  foreach ($n in $ours) { if (Test-Path -LiteralPath "$to\$n") { Remove-Item -LiteralPath "$to\$n" -Force } }
  if (Test-Path -LiteralPath $to) { Get-ChildItem -LiteralPath $to -File | Where-Object { $_.Name -match '^(Suzul|suzul-cli)\.exe\.[0-9a-f]{1,14}\.old$' } | Remove-Item -Force }
  foreach ($d in "$to\voice", $to) { if ((Test-Path -LiteralPath $d) -and -not @(Get-ChildItem -LiteralPath $d -Force).Count) { Remove-Item -LiteralPath $d } }
  if (Test-Path -LiteralPath $to) { "Süzül was removed. Other files are still in $to." } else { 'Süzül was removed.' }; return
}
if (-not (Test-Path "$from\Suzul.exe")) { throw 'Suzul.exe was not found. Run build.ps1 first.' }
New-Item -ItemType Directory -Force $to | Out-Null
# A program that is still running cannot be overwritten, but it can be renamed; the old file goes the next time.
Get-ChildItem $to -Filter '*.old' | Remove-Item -ErrorAction SilentlyContinue
foreach ($n in 'Suzul.exe','suzul-cli.exe') { if (Test-Path "$to\$n") { Move-Item "$to\$n" "$to\$n.$(Get-Date -Format yyyyMMddHHmmss).old" } }
foreach ($n in 'Suzul.exe','suzul-cli.exe','voice','LICENSE','THIRD-PARTY.md') { if (Test-Path "$from\$n") { Copy-Item "$from\$n" $to -Recurse -Force } }
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link); $s.TargetPath = "$to\Suzul.exe"; $s.WorkingDirectory = $to; $s.Description = 'Süzül'; $s.Save()
"Installed: $to`nOpen it from the Start menu: Süzül"
