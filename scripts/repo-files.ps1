# For the other scripts: the files that belong to the repository, without what .gitignore leaves out. Works without git.
function Get-RepoFiles([string]$Root) {
  $Root = [IO.Path]::GetFullPath($Root).TrimEnd('\')
  $out = @(Get-Content "$Root\.gitignore" -Encoding UTF8 | Where-Object { $_ -match '^/.+/$' } | ForEach-Object { $Root + $_.TrimEnd('/').Replace('/', '\') + '\' }) + "$Root\.git\"
  $names = @(Get-Content "$Root\.gitignore" -Encoding UTF8 | Where-Object { $_ -match '^\*\.\w+$|^\w[\w.]*$' })
  Get-ChildItem $Root -Force | Where-Object { $_.Name -ne '.git' -and $out -notcontains "$($_.FullName)\" } | ForEach-Object { if ($_.PSIsContainer) { Get-ChildItem $_.FullName -Recurse -Force -File } else { $_ } } |
    Where-Object { $f = $_; -not @($out | Where-Object { $f.FullName.StartsWith($_, 'OrdinalIgnoreCase') }).Count -and -not @($names | Where-Object { $f.Name -like $_ }).Count }
}
function Get-RepoText([string]$Root) { Get-RepoFiles $Root | Where-Object { $_.Extension -in '.md', '.json', '.yml', '.cs', '.ps1', '.txt', '.xaml', '.svg', '.manifest', '.editorconfig', '.gitattributes', '.gitignore', '' } }
