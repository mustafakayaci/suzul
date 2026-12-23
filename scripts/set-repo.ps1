# Puts the address of the repository into every file: links, badges, the plugin, the forms, the program.
#   .\scripts\set-repo.ps1 -User your-github-name
# Until then the files say GITHUB_ USER (in one word) instead of the name. The address in use stands in plugin\.claude-plugin\plugin.json, so this also works a second time.
param([Parameter(Mandatory)][string]$User)
$ErrorActionPreference = 'Stop'; $Root = Split-Path $PSScriptRoot
. "$PSScriptRoot\repo-files.ps1"
# Compared with regard to case, because on a Turkish Windows a comparison without it does not find the I between A and Z.
if ($User -cnotmatch '^[A-Za-z0-9](-?[A-Za-z0-9]){0,38}$') { throw "'$User' is not a name on GitHub: letters, digits and single hyphens, 39 at most." }
$json = "$Root\plugin\.claude-plugin\plugin.json"
if ([IO.File]::ReadAllText($json) -cnotmatch 'https://github\.com/([A-Za-z0-9_-]+)/suzul"') { throw "There is no address of a repository in $json." }
$old = $Matches[1] + '/suzul'; $new = "$User/suzul"; $placeholder = 'GITHUB_' + 'USER'
# Read and written byte by byte: the address is plain ASCII, and nothing else of a file may change, neither its line ends nor its mark for UTF-8.
$bytes = [Text.Encoding]::GetEncoding(28591); $changed = 0; $left = @()
foreach ($f in Get-RepoText $Root) {
  $was = $bytes.GetString([IO.File]::ReadAllBytes($f.FullName)); $now = [regex]::Replace($was, '(?<![A-Za-z0-9_-])' + [regex]::Escape($old) + '(?![A-Za-z0-9_-])', $new)
  if ($now -cne $was) { [IO.File]::WriteAllBytes($f.FullName, $bytes.GetBytes($now)); $changed++; "  $($f.FullName.Substring($Root.Length + 1))" }
  if ($now.Contains($placeholder)) { $left += $f.FullName.Substring($Root.Length + 1) }
}
if ($left) { throw "The placeholder is still in: $($left -join ', ')" }
"$old -> $new in $changed files. The placeholder is nowhere any more."
