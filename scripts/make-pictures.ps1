# Draws the pictures in docs\images anew, with the drawing code of Süzül itself. Uses only what is part of Windows; no window opens.
#   .\scripts\make-pictures.ps1                     all of them
#   .\scripts\make-pictures.ps1 -Only hero,card     only these: see the list at the top of scripts\pictures\Pictures.cs
param([string]$Only = '', [string]$Out)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; if (-not $Out) { $Out = "$root\docs\images" }
$work = Join-Path ([IO.Path]::GetTempPath()) ('suzul-pictures-' + [Guid]::NewGuid().ToString('N')); New-Item -ItemType Directory -Force $work, "$work\home", $Out | Out-Null
$homeBefore = $env:SUZUL_HOME
try {
  # A build of single files has no resources, so what the program reads lies beside it under the names it asks for.
  Copy-Item "$root\src\UI\*.xaml", "$root\src\Setup\*.xaml", "$root\assets\suzul.ico" $work; Get-ChildItem "$root\lang" -Filter *.txt | ForEach-Object { Copy-Item $_.FullName "$work\lang.$($_.Name)" }
  $files = @("$root\src\Contracts.cs") + @(Get-ChildItem "$root\src\Core", "$root\src\Windows", "$root\src\Voice", "$root\src\UI", "$root\src\Brains", "$root\src\Setup", "$PSScriptRoot\pictures" -Filter *.cs | Where-Object { $_.FullName -ne "$root\src\UI\Program.cs" -and $_.Name -ne 'Alone.cs' } | ForEach-Object FullName)
  if ($files -match ',') { throw 'The path of this folder contains a comma; build.ps1 cannot take a list of files then.' }
  & "$root\build.ps1" -Out $work -Sources ($files -join ',') -Name pictures.exe -Console
  $env:SUZUL_HOME = "$work\home"                                 # not the settings of the person who draws
  & "$work\pictures.exe" $work $Out $Only; if ($LASTEXITCODE -ne 0) { throw 'The pictures could not be drawn.' }
} finally { $env:SUZUL_HOME = $homeBefore; Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
Get-ChildItem $Out | ForEach-Object { '{0,-24}{1,6:n0} KB' -f $_.Name, ($_.Length / 1KB) }
