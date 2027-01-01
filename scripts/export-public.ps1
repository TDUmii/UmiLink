#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
$base=[IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$out=[IO.Path]::GetFullPath($Destination)
if((Test-Path -LiteralPath $out) -and ((Get-Item -LiteralPath $out).LinkType -or (Get-ChildItem -LiteralPath $out -Force|Select-Object -First 1))){
    throw 'A new or empty destination is required.'
}
$files=@(Get-Content -LiteralPath "$PSScriptRoot\public-files.txt" -Encoding UTF8 |Where-Object {$_})
if(($files|Sort-Object -Unique).Count -ne $files.Count){throw 'Duplicate public entry'}
$binary='^(art/umi\.ico|android/res/drawable-nodpi/umi(?:_monochrome|_foreground)?\.png|docs/preview/(?:android|windows)(?:-[a-z0-9-]+)?\.png)$'
$text='^(?:(?:host|ui|tests|android|art|docs|scripts)/[a-zA-Z0-9_./-]+\.(?:java|txt|css|html|cs|csproj|ts|tsx|mjs|svg|xml|md|manifest|ps1|iss)|native/(?:Cargo\.(?:lock|toml)|src/lib\.rs)|(?:host|tests)/packages\.lock\.json|(?:package(?:-lock)?|tsconfig|global)\.json|(?:README|SECURITY|CHANGELOG|THIRD-PARTY)\.md|\.gitignore|\.gitattributes)$'
$blocked='(?i)(?:-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----|(?:github_pat_|gh[pousr]_|sk-proj-)[A-Za-z0-9_\-]{20,}|(?<!\w)Bearer\s+[A-Za-z0-9_.\-]{24,}|[a-z]:[/\\]+users[/\\]+[^\\/\s]+[/\\]|[a-z]:[/\\]+(?:code|applications)[/\\]+|https?://[^\s/@]+:[^\s/@]+@)'
$workflow='.github/workflows/check-clean-windows.yml'
$contact='(?i)(?:codex-clipboard-[0-9a-f-]{27,}|[\w.+-]{1,96}@(?:gmail|hotmail|outlook|yahoo)\.com\b|ntfy\.sh/umi-[0-9a-f]{48}|https?://[a-z0-9-]{7,63}\.trycloudflare\.com\b|sk-svcacct-[A-Za-z0-9_-]{20,})'
foreach($name in $files){
    if($name.Contains('..') -or $name -match '(?:^|/)(?:\.|bin/|obj/|dist/|www/|node_modules/)' -and $name -cnotin '.gitignore','.gitattributes',$workflow){throw "Unpublishable path $name"}
    if($name -cne $workflow -and $name -cnotmatch $text -and $name -cnotmatch $binary){throw "Unknown file category $name"}
    $path=Join-Path $base $name
    $item=Get-Item -LiteralPath $path -Force
    if($item.PSIsContainer -or $item.LinkType -or $item.Length -gt 2500000){throw "Unreviewed source $name"}
    for($dir=$item.Directory;$dir -and $dir.FullName -ne $base;$dir=$dir.Parent){
        if($dir.LinkType){throw "Linked source directory for $name"}
    }
    if($name -cnotmatch $binary){
        $body=[IO.File]::ReadAllText($path,[Text.UTF8Encoding]::new($false,$true))
        if($body -match $blocked -or $body -match $contact -or $body.IndexOf([char]0) -ge 0){throw "Review private or binary data in $name"}
    }
}
New-Item -ItemType Directory -Path $out -Force|Out-Null
foreach($name in $files){
    $src=Join-Path $base $name
    $dst=Join-Path $out $name
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst))|Out-Null
    [IO.File]::Copy($src,$dst,$false)
    if((Get-FileHash -LiteralPath $src).Hash -ne (Get-FileHash -LiteralPath $dst).Hash){throw "Copy mismatch $name"}
}
"Exported $($files.Count) reviewed paths with no Git history. Inspect the output before publishing."
