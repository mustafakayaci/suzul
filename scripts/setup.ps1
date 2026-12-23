# Builds the setup, one file for a double click: Suzul-Setup-<version>.exe. package.ps1 calls it; it also runs on its own.
#   .\scripts\setup.ps1 -From C:\temp\Suzul-1.2.0 -Out .\release
# -From: a folder with exactly the files that shall be installed. The version is the one of its Suzul.exe.
param([Parameter(Mandatory)][string]$From, [string]$Out = "$(Split-Path $PSScriptRoot)\release", [string]$Name)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$From = (Resolve-Path -LiteralPath $From).Path.TrimEnd('\'); if (-not (Test-Path -LiteralPath "$From\Suzul.exe")) { throw "Suzul.exe is not in $From." }
$v = (Get-Item -LiteralPath "$From\Suzul.exe").VersionInfo; $version = '{0}.{1}.{2}' -f $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart
New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path -LiteralPath $Out).Path; $work = Join-Path $Out ".setup-$PID"; New-Item -ItemType Directory -Force $work | Out-Null
try {
  $utf8 = New-Object Text.UTF8Encoding $true
  $about = "using System.Reflection; [assembly: AssemblyTitle(""Süzül setup"")] [assembly: AssemblyProduct(""Süzül"")] [assembly: AssemblyCompany(""Süzül contributors"")] [assembly: AssemblyDescription(""Süzül setup"")] [assembly: AssemblyCopyright(""(c) 2026 mustafakayaci, PolyForm Noncommercial License 1.0.0"")] [assembly: AssemblyVersion(""$version.0"")] [assembly: AssemblyFileVersion(""$version.0"")] [assembly: AssemblyInformationalVersion(""$version"")]"
  [IO.File]::WriteAllText("$work\About.cs", $about, $utf8)
  # The drawing of the bar, the theme and the languages come from Süzül itself; Alone.cs replaces the rest of it.
  $ui = 'UiAssembly','UiNative','Theme','Season','GlideLine','Character','CharacterGlider','CharacterPlayful','CharacterMinimal'
  $files = @(Get-ChildItem "$root\src\Setup" -Filter *.cs | ForEach-Object FullName) + @($ui | ForEach-Object { "$root\src\UI\$_.cs" }) + "$root\src\Core\Tongue.cs" + "$work\About.cs"
  $refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Xaml.dll','WPF\PresentationFramework.dll','WPF\PresentationCore.dll','WPF\WindowsBase.dll','WPF\UIAutomationTypes.dll','WPF\UIAutomationProvider.dll') | ForEach-Object { "/r:""$fw\$_""" }
  $inside = @("$root\src\UI\Styles.xaml,Styles.xaml", "$root\src\Setup\Setup.xaml,Setup.xaml", "$root\assets\suzul.ico,suzul.ico") + @(Get-ChildItem "$root\lang" -Filter '*.txt' | Where-Object { $_.Name -match '^\w+\.txt$' } | ForEach-Object { "$($_.FullName),lang.$($_.Name)" })
  function Build([string]$exe, [string[]]$more) {
    $a = @('/nologo','/target:winexe','/optimize+','/platform:x64','/codepage:65001','/warn:3','/nowarn:1701,1702', "/out:""$exe""", "/win32manifest:""$root\assets\app.manifest""", "/win32icon:""$root\assets\suzul.ico""") + $refs
    foreach ($r in $inside + $more) { $i = $r.LastIndexOf(','); $a += '/resource:"' + $r.Substring(0, $i) + '",' + $r.Substring($i + 1) }
    [IO.File]::WriteAllLines("$work\setup.rsp", ($a + ($files | ForEach-Object { """$_""" })), $utf8); & "$fw\csc.exe" "@$work\setup.rsp"; if ($LASTEXITCODE) { throw "Build failed: $exe" }
  }
  # The same program without the files inside is what removes Süzül later, so it is one of the files.
  Build "$work\uninstall.exe" @()
  if (-not ('Suzul.SetupPack' -as [type])) { Add-Type -Path "$root\src\Setup\SetupPack.cs" }
  $names = New-Object Collections.Generic.List[string]; $paths = New-Object Collections.Generic.List[string]
  # The program first, the big speech files last: the window says what is on its way.
  $all = @(Get-ChildItem -LiteralPath $From -Recurse -File | ForEach-Object { [pscustomobject]@{ Name = $_.FullName.Substring($From.Length + 1); Path = $_.FullName } }) + [pscustomobject]@{ Name = 'uninstall.exe'; Path = "$work\uninstall.exe" }
  $all | Sort-Object @{ e = { $_.Name -like 'voice\*' } }, Name | ForEach-Object { $names.Add($_.Name); $paths.Add($_.Path) }
  $s = [IO.File]::Create("$work\suzul.pack"); try { [Suzul.SetupPack]::Write($s, $version, $names, $paths) } finally { $s.Dispose() }
  if (-not $Name) { $Name = "Suzul-Setup-$version.exe" }; $exe = Join-Path $Out $Name; if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
  Build $exe @("$work\suzul.pack,suzul.pack")
  "$exe  $([math]::Round((Get-Item -LiteralPath $exe).Length/1MB, 1)) MB  $((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLower())"
} finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
