#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$PackageRoot,[string]$Iscc=$env:UMI_ISCC)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=(Get-Content -LiteralPath "$root\package.json" -Raw |ConvertFrom-Json).version
if($version -cnotmatch '^[1-9][0-9]{0,2}\.[0-9]{1,2}\.[0-9]{1,2}$'){throw 'Invalid setup version'}
$parts=[version]$version
$dir=(Resolve-Path -LiteralPath $PackageRoot).Path
$local=(Resolve-Path -LiteralPath "$root\.local").Path
if([IO.Path]::GetRelativePath($local,$dir) -cnotmatch '^bundle-[0-9a-f]{32}\\Umi Link$' -or
   (Get-Item -LiteralPath $dir).LinkType -or (Get-Item -LiteralPath (Split-Path $dir)).LinkType){throw 'Expected a new release stage'}
if((Get-Item -LiteralPath "$dir\UmiLink.exe").VersionInfo.ProductVersion -ne $version){throw 'Setup and Windows versions differ'}
# Build the installer only from the same files verified against the archive.
$archive=[IO.Compression.ZipFile]::OpenRead("$root\dist\UmiLink-$version-windows-x64.zip")
try{
    $files=@(Get-ChildItem -LiteralPath $dir -Recurse -Force)
    if($files.Where({$_.LinkType}).Count -or $files.Where({!$_.PSIsContainer}).Count -ne $archive.Entries.Count){throw 'Release stage changed'}
    foreach($entry in $archive.Entries){
        if(!$entry.FullName.StartsWith('Umi Link/') -or $entry.FullName.Contains('..') -or $entry.FullName.Contains('\')){throw 'Unexpected package entry'}
        $inputStream=$entry.Open()
        try{$digest=(Get-FileHash -InputStream $inputStream -Algorithm SHA256).Hash}finally{$inputStream.Dispose()}
        if((Get-FileHash -LiteralPath "$dir\$($entry.FullName.Substring(9))" -Algorithm SHA256).Hash -ne $digest){throw 'Setup content mismatch'}
    }
}finally{$archive.Dispose()}
if(!$Iscc){
    $Iscc=@((Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
       "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","$env:LOCALAPPDATA\Programs\UmiBuild-Inno\ISCC.exe",
       "$([Environment]::GetFolderPath('ProgramFilesX86'))\Inno Setup 6\ISCC.exe") |
       Where-Object {$_ -and (Test-Path -LiteralPath $_ -PathType Leaf)} |Select-Object -First 1
}
if(!$Iscc){throw 'Inno Setup 6 required. Set UMI_ISCC to the full path of the official ISCC.exe.'}
$sig=Get-AuthenticodeSignature -LiteralPath $Iscc
if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '(?:^|, )CN=(?:Pyrsys B\.V\.|Jordan Russell)(?:,|$)'){throw 'Unverified Inno Setup compiler'}
& $Iscc '/Q' "/O$root\dist" "/DPackageRoot=$dir" "/DAppVer=$version" "/DMajorMinor=$($parts.Major*65536+$parts.Minor)" "/DPatchRevision=$($parts.Build*65536)" "$PSScriptRoot\windows.iss"
if($LASTEXITCODE){throw 'Setup compilation failed'}
$installer=Get-Item -LiteralPath "$root\dist\UmiLink-$version-Setup-x64.exe"
if($installer.VersionInfo.FileVersion.Trim() -ne "$version.0" -or $installer.Length -lt 1000000 -or $installer.Length -gt 210MB){throw 'Unexpected setup file'}
"Verified setup $($installer.Name)"
