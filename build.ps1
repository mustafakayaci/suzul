# Builds Süzül with the C# compiler that is part of Windows. Nothing to install.
#   .\build.ps1                 dist\Suzul.exe and dist\suzul-cli.exe
#   .\build.ps1 -Tests          also builds and runs the automatic tests
#   .\build.ps1 -Tests -Only Answer,Ui                                      only these suites
#   .\build.ps1 -Tests -Again                                               a suite that fails gets a second try, alone
#   .\build.ps1 -Out C:\temp\x -Sources a.cs,b.cs -Name part.exe -Console     one part on its own
param([string]$Out = "$PSScriptRoot\dist", [string[]]$Sources, [string]$Name = 'part.exe', [switch]$Console, [switch]$Tests, [string]$Only = '*', [switch]$Again)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wm = "$env:WINDIR\System32\WinMetadata"; $csc = "$fw\csc.exe"
if (-not (Test-Path $csc)) { throw 'The .NET Framework 4.8 compiler was not found. It is part of Windows 10 and 11.' }
New-Item -ItemType Directory -Force $Out | Out-Null
$refs = @('System.dll','System.Core.dll','System.Data.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll','System.Xaml.dll','System.Net.Http.dll','System.Runtime.dll','System.Runtime.WindowsRuntime.dll') | ForEach-Object { "/r:$fw\$_" }
$refs += @('PresentationFramework.dll','PresentationCore.dll','WindowsBase.dll','UIAutomationClient.dll','UIAutomationTypes.dll','UIAutomationProvider.dll') | ForEach-Object { "/r:$fw\WPF\$_" }
$refs += @('Windows.Foundation','Windows.Media','Windows.Graphics','Windows.Globalization','Windows.Storage','Windows.Data') | ForEach-Object { "/r:$wm\$_.winmd" }
function Invoke-Csc($target, $exe, $files, $extra) {
  $a = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/warn:3','/nowarn:1701,1702',"/target:$target","/out:$exe") + $refs + $extra + $files
  $rsp = Join-Path $Out ([IO.Path]::GetFileNameWithoutExtension($exe) + '.rsp')
  [IO.File]::WriteAllLines($rsp, ($a | ForEach-Object { if ($_ -match '^/resource:(.+),([^,]+)$') { '/resource:"' + $Matches[1] + '",' + $Matches[2] } elseif ($_ -match '^/(out|r|win32manifest|win32icon):') { $i = $_.IndexOf(':'); $_.Substring(0, $i + 1) + '"' + $_.Substring($i + 1) + '"' } elseif ($_ -notmatch '^/') { '"' + $_ + '"' } else { $_ } }), (New-Object Text.UTF8Encoding $true))
  & $csc "@$rsp"; $code = $LASTEXITCODE; Remove-Item $rsp -ErrorAction SilentlyContinue
  if ($code -ne 0) { throw "Build failed: $([IO.Path]::GetFileName($exe))" }
}
# A program that is running cannot be overwritten, but it can be renamed; the old file goes the next time.
Get-ChildItem $Out -Filter '*.old' -ErrorAction SilentlyContinue | Remove-Item -ErrorAction SilentlyContinue
foreach ($n in 'Suzul.exe','suzul-cli.exe') { if (-not $Sources -and (Test-Path "$Out\$n")) { try { Remove-Item "$Out\$n" -ErrorAction Stop } catch { Move-Item "$Out\$n" "$Out\$n.$(Get-Random).old" } } }
if ($Sources) { Invoke-Csc $(if ($Console) { 'exe' } else { 'winexe' }) (Join-Path $Out $Name) (($Sources -split ',') | ForEach-Object { (Resolve-Path -LiteralPath $_.Trim()).Path }) @(); return }
$src = @("$PSScriptRoot\src\Contracts.cs") + @(Get-ChildItem "$PSScriptRoot\src\Core","$PSScriptRoot\src\Windows","$PSScriptRoot\src\Voice","$PSScriptRoot\src\UI","$PSScriptRoot\src\Brains" -Filter *.cs | ForEach-Object FullName)
$extra = @(Get-ChildItem "$PSScriptRoot\src\UI" -Filter *.xaml | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$extra += @(Get-ChildItem "$PSScriptRoot\lang" -Filter *.txt | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" })
if (Test-Path "$PSScriptRoot\assets\app.manifest") { $extra += "/win32manifest:$PSScriptRoot\assets\app.manifest" }
if (Test-Path "$PSScriptRoot\assets\suzul.ico") { $extra += "/win32icon:$PSScriptRoot\assets\suzul.ico"; $extra += "/resource:$PSScriptRoot\assets\suzul.ico,suzul.ico" }
Invoke-Csc 'winexe' "$Out\Suzul.exe" $src $extra
Invoke-Csc 'exe' "$Out\suzul-cli.exe" (@(Get-ChildItem "$PSScriptRoot\src\Cli" -Filter *.cs | ForEach-Object FullName) + "$PSScriptRoot\src\Brains\BrainManual.cs") @()
if (Test-Path "$PSScriptRoot\voice") { New-Item -ItemType Directory -Force "$Out\voice" | Out-Null; Copy-Item "$PSScriptRoot\voice\*" "$Out\voice" -Force }
"Built: $Out"
if ($Tests) {
  $t = @(Get-ChildItem "$PSScriptRoot\tests" -Filter *.cs | ForEach-Object FullName)
  # The setup is a program of its own (scripts\setup.ps1); here it is only tested. Alone.cs replaces parts of Süzül in it and stays out.
  $setup = @(Get-ChildItem "$PSScriptRoot\src\Setup" -Filter *.cs | Where-Object { $_.Name -ne 'Alone.cs' } | ForEach-Object FullName)
  Invoke-Csc 'exe' "$Out\suzul-tests.exe" ($t + $setup + ($src | Where-Object { $_ -notlike '*\UI\Program.cs' })) @(@($extra | Where-Object { $_ -like '/resource:*' }) + "/resource:$PSScriptRoot\src\Setup\Setup.xaml,Setup.xaml")
  # Each suite is independent, so they run side by side: on a small machine only a few at a time, because many of them look at the clock.
  $most = [Math]::Max(4, 2 * [Environment]::ProcessorCount); $going = New-Object Collections.ArrayList
  $runs = foreach ($f in (Get-ChildItem "$PSScriptRoot\tests" -Filter '*Tests.cs' | Where-Object { $n = $_.BaseName; @($Only -split ',' | Where-Object { $n -like "$($_.Trim())Tests" }).Count })) {
    while (@($going | Where-Object { -not $_.HasExited }).Count -ge $most) { Start-Sleep -Milliseconds 50 }
    $log = Join-Path $Out ($f.BaseName + '.log'); $p = Start-Process "$Out\suzul-tests.exe" -ArgumentList $f.BaseName -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput $log
    $null = $p.Handle; $null = $going.Add($p); [pscustomobject]@{ Process = $p; Log = $log; Name = $f.BaseName }
  }
  if (-not $runs) { throw "There is no test suite called '$Only'. The names are those of tests\*Tests.cs without Tests." }
  $failed = @()
  foreach ($r in $runs) { if (-not $r.Process.WaitForExit(120000)) { $r.Process.Kill(); "$($r.Name) did not finish"; $failed += $r.Name } elseif ($r.Process.ExitCode -ne 0) { $failed += $r.Name; if ($env:GITHUB_ACTIONS) { "::warning title=$($r.Name), first try::" + (@(Get-Content $r.Log -Encoding UTF8 | Where-Object { $_ -match 'FAILED' } | Select-Object -First 10) -join '%0A') } }; Get-Content $r.Log -Encoding UTF8 | Where-Object { $_ -notmatch '^All ' }; Remove-Item $r.Log -ErrorAction SilentlyContinue }
  # Many suites look at the clock. On a small machine one can miss a limit only because all of them run at once; then its result alone counts, and it is said.
  if ($Again -and $failed) { Push-Location $PSScriptRoot; try { $failed = @(foreach ($n in $failed) {
    "Once more, alone: $n" | Out-Host; & "$Out\suzul-tests.exe" $n | Tee-Object -Variable said | Out-Host
    if ($LASTEXITCODE -ne 0) { $n; if ($env:GITHUB_ACTIONS) { "::error title=${n}::" + ((@($said) | Where-Object { $_ -match 'FAILED|^\s+(at|konum:) ' } | Select-Object -First 25) -join '%0A') | Out-Host } }      # shown on the page of the run, also to people who are not signed in
  }) } finally { Pop-Location } }
  if ($failed) { throw "$($failed.Count) test suite(s) failed" } else { 'All tests passed.' }
}
