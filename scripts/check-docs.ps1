# Checks the documents without the internet: every link and picture is there, every picture is used and small enough, the version is the same everywhere,
# and nothing in the repository names the person or the computer it was made on.
#   .\scripts\check-docs.ps1
#   .\scripts\check-docs.ps1 -Published -Version 1.2.0        also: no placeholder for the address is left, and this is the version
#   .\scripts\check-docs.ps1 -Private 'Ada Lovelace','ada@'   also: these words are in no file
param([switch]$Published, [string]$Version, [string[]]$Private = @())
$ErrorActionPreference = 'Stop'; $root = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot)); . "$PSScriptRoot\repo-files.ps1"
$bad = New-Object Collections.Generic.List[string]; $links = 0; $placeholder = 'GITHUB_' + 'USER'
$files = @(Get-RepoFiles $root); $texts = @(Get-RepoText $root); $docs = @($texts | Where-Object { $_.Extension -eq '.md' })
$real = @{}; foreach ($f in $files) { $p = $f.FullName.Substring($root.Length + 1).Replace('\', '/'); $real[$p] = $true; for ($d = Split-Path $p; $d; $d = Split-Path $d) { $real[$d.Replace('\', '/')] = $true } }
$known = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal); foreach ($k in $real.Keys) { [void]$known.Add($k) }      # GitHub tells README.md from readme.md

function Get-Plain([string]$md) { [regex]::Replace([regex]::Replace($md, '(?ms)^\s*(```|~~~).*?^\s*\1\s*$', ''), '`[^`\n]*`', '') }
# The names GitHub gives to headings.
function Get-Anchors([string]$md) {
  $seen = @{}; foreach ($m in [regex]::Matches([regex]::Replace($md, '(?ms)^\s*(```|~~~).*?^\s*\1\s*$', ''), '(?m)^#{1,6}\s+(.+?)\s*#*\s*$|<h[1-6][^>]*>(.*?)</h[1-6]>')) {
    $t = [regex]::Replace([regex]::Replace($m.Groups[1].Value + $m.Groups[2].Value, '\[([^\]]*)\]\([^)]*\)', '$1'), '<[^>]+>', ''); $a = [regex]::Replace($t.ToLowerInvariant(), '[^\p{L}\p{N}\p{M}_\- ]', '').Trim().Replace(' ', '-')
    if ($seen.ContainsKey($a)) { $seen[$a]++; "$a-$($seen[$a])" } else { $seen[$a] = 0; $a }
  }
}

$used = @{}; $anchors = @{}; foreach ($d in $docs) { $anchors[$d.FullName.Substring($root.Length + 1).Replace('\', '/')] = @(Get-Anchors ([IO.File]::ReadAllText($d.FullName).Replace("`r", ''))) }
foreach ($d in $docs) {
  $name = $d.FullName.Substring($root.Length + 1).Replace('\', '/'); $text = Get-Plain ([IO.File]::ReadAllText($d.FullName).Replace("`r", '')); $here = (Split-Path $name).Replace('\', '/')
  foreach ($m in [regex]::Matches($text, '\]\(\s*<?([^)\s>]+)>?(?:\s+"[^"]*")?\s*\)|(?:src|href|srcset)="([^"]+)"')) {
    $links++; $to = $m.Groups[1].Value + $m.Groups[2].Value
    if ($to -match '^(https?:|mailto:)') { if ($to -match '^https?:' -and -not [Uri]::IsWellFormedUriString($to, 'Absolute')) { $bad.Add("${name}: not an address: $to") }; continue }
    $path, $at = $to.Split('#', 2); $path = [Uri]::UnescapeDataString($path); $at = if ($at) { [Uri]::UnescapeDataString($at) } else { $at }
    $file = if (-not $path) { $name } else { $parts = New-Object Collections.Generic.List[string]; foreach ($s in ("$here/$path").Split('/')) { if ($s -eq '..') { if ($parts.Count) { $parts.RemoveAt($parts.Count - 1) } } elseif ($s -and $s -ne '.') { $parts.Add($s) } }; $parts -join '/' }
    if (-not $known.Contains($file)) { $bad.Add("${name}: there is no $to"); continue }; $used[$file] = $true
    if ($at -and $anchors.ContainsKey($file) -and $anchors[$file] -cnotcontains $at) { $bad.Add("${name}: $file has no heading #$at") }
  }
  foreach ($m in [regex]::Matches($text, '<img\b[^>]*>')) { if ($m.Value -notmatch '\balt="') { $bad.Add("${name}: a picture without a description (alt): $($m.Value)") } }
}
foreach ($f in $texts | Where-Object { $_.Extension -in '.md', '.yml', '.json' }) {
  foreach ($m in [regex]::Matches([IO.File]::ReadAllText($f.FullName), 'github\.com/[\w-]+/suzul/(?:blob|tree)/main/([^\s)"#]+)')) { $links++; if (-not $known.Contains($m.Groups[1].Value)) { $bad.Add("$($f.Name): there is no $($m.Groups[1].Value)") } }
}

# Pictures on the page of a release are named in the script that writes it.
$release = [IO.File]::ReadAllText("$root\scripts\release-notes.ps1"); foreach ($p in @($known | Where-Object { $_ -like 'docs/images/*' })) { if ($release.Contains('/' + (Split-Path $p -Leaf))) { $used[$p] = $true } }
foreach ($f in $files | Where-Object { $_.Extension -in '.png', '.gif', '.jpg', '.svg' -and $_.FullName -like "$root\docs\*" }) {
  $name = $f.FullName.Substring($root.Length + 1).Replace('\', '/'); if (-not $used[$name]) { $bad.Add("Nobody uses $name") }
  $most = if ($f.Extension -eq '.gif') { 2MB } else { 1MB }; if ($f.Length -gt $most) { $bad.Add("$name is larger than $($most / 1MB) MB") }
}

# The version stands in five files, and the newest entry of the changelog is about it.
$places = @{ 'src/UI/Program.cs' = 'AssemblyInformationalVersion\("([\d.]+)"'; 'src/Cli/Program.cs' = 'AssemblyFileVersion\("(\d+\.\d+\.\d+)'; 'assets/app.manifest' = '<assemblyIdentity version="(\d+\.\d+\.\d+)\.0" name="Suzul"'; 'plugin/.claude-plugin/plugin.json' = '"version": "([\d.]+)"'; '.claude-plugin/marketplace.json' = '"version": "([\d.]+)"'; 'CHANGELOG.md' = '(?m)^## (\d+\.\d+\.\d+)' }
$want = $Version; foreach ($p in $places.Keys | Sort-Object) { $m = [regex]::Match([IO.File]::ReadAllText("$root\$p"), $places[$p]); if (-not $m.Success) { $bad.Add("${p}: no version found"); continue }; $v = $m.Groups[1].Value; if (-not $want) { $want = $v } elseif ($v -ne $want) { $bad.Add("${p} says version $v, not $want") } }

$secret = @($Private) + @($env:USERNAME, $env:COMPUTERNAME | Where-Object { $_ -and $_.Length -ge 4 -and $_ -notin 'admin', 'user', 'runneradmin' }) | Where-Object { $_ }
foreach ($f in $texts) {
  $t = [IO.File]::ReadAllText($f.FullName); $name = $f.FullName.Substring($root.Length + 1)
  foreach ($s in $secret) { if ($t -match '(?i)(?<![\p{L}\p{N}])' + [regex]::Escape($s)) { $bad.Add("$name contains a private word: $($s.Substring(0, 2))...") } }
  if ($Published -and $t.Contains($placeholder)) { $bad.Add("$name still has the placeholder for the address. Run scripts\set-repo.ps1.") }
}

$size = ($files | Measure-Object Length -Sum).Sum
"$($docs.Count) documents, $links links, $($files.Count) files, $([math]::Round($size / 1MB, 1)) MB, version $want"
if ($bad.Count) { $bad | Sort-Object -Unique | ForEach-Object { "  $_" }; throw "$(@($bad | Sort-Object -Unique).Count) things to repair in the documents" }
'The documents are in order.'
