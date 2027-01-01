#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][string]$Android
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$web=@('app.css','app.js','index.html','mark.svg','notices.txt','update-key.txt')
foreach($set in 'latin','vietnamese'){
    foreach($weight in 400,500,600,700){$web+="be-vietnam-pro-$set-$weight-normal.woff2"}
    $web+="jetbrains-mono-$set-wght-normal.woff2"
}
$apkFiles=@('AndroidManifest.xml','classes.dex','resources.arsc',
    'res/drawable/ic_link_notice.xml','res/drawable/ic_reply_notice.xml',
    'res/drawable-nodpi-v4/umi.png','res/drawable-nodpi-v4/umi_foreground.png','res/drawable-nodpi-v4/umi_monochrome.png',
    'res/mipmap-anydpi-v26/umi_launcher.xml','res/mipmap-anydpi-v33/umi_launcher.xml',
    'META-INF/services/org.slf4j.spi.SLF4JServiceProvider','META-INF/MANIFEST.MF','META-INF/UMI.RSA','META-INF/UMI.SF')
$apkFiles+=@($web|ForEach-Object {"assets/$_"})
$docs=@(Get-Content -LiteralPath "$PSScriptRoot/public-files.txt" | Where-Object {
    $_ -cmatch '^(?:(?:README|CHANGELOG|SECURITY|THIRD-PARTY)\.md|android/NOTICES\.txt|docs/(?:HUONG-DAN|KIEM-THU)\.md|docs/preview/(?:android|windows)(?:-[a-z0-9-]+)?\.png)$'
})
$windowsFiles=$docs+@('UmiLink.exe','UmiLink.apk','UmiLink.ico','Notices/interface.txt','Notices/dependencies.txt','Notices/Apache-2.0.txt')
function Get-UmiMemberHash($Entry) {
    $stream=$Entry.Open()
    try { (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
}
function Assert-UmiContents([string]$Path,[string[]]$Names,[bool]$IsApk) {
    $file=Get-Item -LiteralPath $Path -Force
    if($file.LinkType -or $file.PSIsContainer){throw 'Unexpected archive path'}
    $zip=[IO.Compression.ZipFile]::OpenRead($file.FullName)
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    try {
        foreach($entry in $zip.Entries){
            $name=$entry.FullName
            if(!$IsApk){
                if(!$name.StartsWith('Umi Link/',[StringComparison]::Ordinal)){throw 'Unexpected Windows root'}
                $name=$name.Substring(9)
            }
            if(!$seen.Add($name) -or $name.Contains('..') -or $name.Contains('\') -or $entry.Length -lt 1 -or $entry.Length -gt 210MB){
                throw 'Unsafe or duplicate archive entry'
            }
            if($name -cnotin $Names){
                if(!$IsApk -and $name -cmatch '^Notices/(?:WebView2|dotnet/[a-zA-Z0-9][a-zA-Z0-9.-]*)/(?i:LICENSE|NOTICE|THIRD-PARTY-NOTICES)(?i:\.txt|\.md)?$'){continue}
                throw "Unexpected distribution entry in $($file.Name)"
            }
            $source=$null
            if($IsApk){
                if($name -ceq 'assets/update-key.txt'){$source=Join-Path $root 'art/update-public.txt'}
                elseif($name.StartsWith('assets/') -and (Test-Path -LiteralPath "$root/www/app.js")){
                    $source=Join-Path "$root/www" $name.Substring(7)
                }
            }elseif($name -ceq 'UmiLink.apk'){$source=$Android}
            elseif($name -ceq 'UmiLink.ico'){$source=Join-Path $root 'art/umi.ico'}
            elseif($name -cin $docs){$source=Join-Path $root $name}
            if($source){
                $item=Get-Item -LiteralPath $source -Force
                if($item.LinkType -or (Get-UmiMemberHash $entry) -ne (Get-FileHash -LiteralPath $item.FullName).Hash){
                    throw "Distribution content mismatch for $name"
                }
            }
        }
        foreach($name in $Names){if(!$seen.Contains($name)){throw "Missing distribution entry $name"}}
        "Verified $($seen.Count) approved entries in $($file.Name)"
    } finally { $zip.Dispose() }
}
Assert-UmiContents $Android $apkFiles $true
Assert-UmiContents $Archive $windowsFiles $false
