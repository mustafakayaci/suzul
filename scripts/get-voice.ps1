# Puts the speech engine and its model into <repo>\voice, so that build.ps1 can package them.
#   .\scripts\get-voice.ps1              copies them from an installed Opensky (MIT)
#   .\scripts\get-voice.ps1 -Download    when Opensky isn't installed: fetches its official 0.9.9 archive (224 MB)
# Every file is checked before it is used: the model by SHA-256, the engines by their Authenticode signature.
param([switch]$Download, [string]$From = "$env:LOCALAPPDATA\Programs\opensky\resources\whisper", [string]$To = "$PSScriptRoot\..\voice")
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$model = 'ggml-base-q5_1.bin'
$modelHash = '422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898'
$engines = 'whisper-server.exe', 'whisper-server-compat.exe'
$publisher = 'Monstar Lab Pte Ltd'
$archive = 'https://github.com/saadkamal/opensky/releases/download/v0.9.9/Opensky-0.9.9-win-x64.zip'
$archiveHash = '8af986f00fcaccaeedea71f595df0e7ea56a0ddef0fd42cc787b8063681ee7a9'
$names = @($engines) + $model + 'LICENSE'

function Assert-Hash($path, $want) {
  $got = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
  if ($got -ne $want) { throw "$([IO.Path]::GetFileName($path)) does not match its checksum. Expected $want, got $got." }
}
function Assert-Voice($folder) {
  Assert-Hash (Join-Path $folder $model) $modelHash
  foreach ($e in $engines) {
    $s = Get-AuthenticodeSignature -LiteralPath (Join-Path $folder $e)
    $who = if ($s.SignerCertificate) { $s.SignerCertificate.GetNameInfo('SimpleName', $false) } else { 'nobody' }
    if ($s.Status -ne 'Valid' -or $who -ne $publisher) { throw "$e is not correctly signed by $publisher (status $($s.Status), signed by $who)." }
  }
}

$To = [IO.Path]::GetFullPath($To)
$work = Join-Path ([IO.Path]::GetTempPath()) ('suzul-voice-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
  $files = Join-Path $work 'files'; New-Item -ItemType Directory $files | Out-Null
  $missing = @($names | Where-Object { -not (Test-Path -LiteralPath (Join-Path $From $_) -PathType Leaf) })
  if (-not $missing) {
    foreach ($n in $names) { Copy-Item -LiteralPath (Join-Path $From $n) -Destination $files }
    $source = $From
  } elseif ($Download) {
    $zip = Join-Path $work 'opensky.zip'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    Write-Host "Downloading $archive"
    Invoke-WebRequest -Uri $archive -OutFile $zip -UseBasicParsing
    Assert-Hash $zip $archiveHash
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
      foreach ($n in $names) {
        $entry = @($z.Entries | Where-Object { $_.FullName.Replace('\', '/') -match "(^|/)resources/whisper/$([regex]::Escape($n))$" })
        if ($entry.Count -ne 1) { throw "The archive does not contain $n." }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0], (Join-Path $files $n))
      }
    } finally { $z.Dispose() }
    $source = $archive
  } else {
    throw "Not found in ${From}: $($missing -join ', '). Install Opensky 0.9.9, or run this script with -Download."
  }
  # Check the copies, not the originals: these exact bytes are what gets packaged.
  Assert-Voice $files
  New-Item -ItemType Directory -Force $To | Out-Null
  foreach ($n in $names) {
    $target = if ($n -eq 'LICENSE') { 'whisper-LICENSE.txt' } else { $n }
    Move-Item -LiteralPath (Join-Path $files $n) -Destination (Join-Path $To $target) -Force
  }
  "Voice is ready in $To (from $source)"
} finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
